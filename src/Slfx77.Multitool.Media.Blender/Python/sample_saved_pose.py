# SPDX-License-Identifier: 0BSD
"""Sample a saved direct-rig .blend at writer-chosen times, without changing or saving the file.

The writer chooses every sample time and passes it as Float32 bits; this script never builds a
schedule. For each requested clip it assigns that clip's action to every direct rig, sets each
time with frame_set(frame, subframe=...), and writes the evaluated world-space vertex positions
of every mesh object to a binary receipt, one object block after another. A small JSON receipt
carries the structure report (one action per rig and clip, F-curves only on pose-bone channels)
and the index the writer needs to read the binary receipt one time block at a time.

Binary receipt (little-endian, no header, no padding):
  identity section, objects in index order:
    rest positions: vertexCount x 3 float32, the saved mesh datablock's own vertex co
    point identities: vertexCount int32 of the evaluated mt_point_index attribute, only when pointsRead
  position section, clips in request order, then times in request order, then objects in index order:
    vertexCount x 3 float32 world positions (evaluated co moved by the evaluated matrix_world)

Positions and point identities come from the same evaluated object, so they share its vertex order.

Depth bias: the importer gives every primitive of a depth-biased material an mt_depth_bias DISPLACE
modifier that pushes it 0.5 mm x option scale along its normal, an approved offset the writer
reports as an approximation of its own. That offset equals the acceptance limit, so sampling it
would refuse correct files. This process hides those modifiers in the viewport before the first
evaluation, measures the skinned surface without them, reports how many it hid, and never saves.
"""

import hashlib
import json
import math
import re
import struct
import sys

import numpy as np

REQUEST_VERSION = 1
RECEIPT_VERSION = 1
MAXIMUM_REQUEST_BYTES = 64 * 1024 * 1024
MAXIMUM_INDEX_BYTES = 16 * 1024 * 1024
MAXIMUM_CLIPS = 65536
MAXIMUM_TIMES = 1 << 18
MAXIMUM_LISTED = 64
MAXIMUM_FRAME = 1_048_574
POINT_ATTRIBUTE = "mt_point_index"
DEPTH_BIAS_MODIFIER = "mt_depth_bias"
DIRECT_BIND = "directPoseChannels"
POSE_PATH = re.compile(r'pose\.bones\["(?:[^"\\]|\\.)+"\]\.(?:location|rotation_quaternion|scale)')
_BITS = struct.Struct("<I")
_FLOAT = struct.Struct("<f")
_F32 = np.dtype("<f4")
_I32 = np.dtype("<i4")


def _object(pairs):
    """Reject a repeated request property instead of keeping the last one."""
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Repeated saved-pose request property: %s." % key)
        result[key] = value
    return result


def _integer(value, low, high, label):
    """Require an exact integer, never a bool or a float, inside its declared domain."""
    if type(value) is not int or not low <= value <= high:
        raise ValueError("Invalid saved-pose %s." % label)
    return value


def _single(bits):
    """Return the exact value of a Float32 bit pattern."""
    return _FLOAT.unpack(_BITS.pack(bits))[0]


def frame_of(bits, fps):
    """Convert one requested time to Blender's (integer frame, subframe); the only such conversion.

    ``bits`` is the Float32 bit pattern of a clip-local time in seconds. The direct-rig importer
    keys every action at frame = time x fps in Float32 (armature_actions.prepare multiplies the
    times by float32(ANIMATION_FPS), and the writer states the same rate as
    BlendAnimationAdmission.FramesPerSecond). The rate is a power of two, so time x fps is exact
    in binary64 and equals the keyed Float32 frame bit for bit. The integer part and the
    fraction of an exact Float32 frame are both exact Float32 values, and frame_set stores the
    fraction as the scene subframe; Blender's ctime is then float(frame) + subframe in single
    precision, which rebuilds the same frame for every frame below 2^24 (the bound here is
    1,048,574, Blender's scene frame limit).
    """
    if type(fps) is not int or fps < 1 or fps & (fps - 1):
        raise ValueError("The saved-pose frame rate must be a positive power of two.")
    if type(bits) is not int or not 0 <= bits <= 0x7f7fffff:
        raise ValueError("A saved-pose time must be a finite nonnegative Float32 bit pattern.")
    frame = _single(bits) * fps
    if frame > MAXIMUM_FRAME:
        raise ValueError("A saved-pose time lies beyond Blender's scene frame limit.")
    whole = math.floor(frame)
    return whole, frame - whole


def _validate(request):
    """Return (fps, receipt bound, vertex bound, [(clip index, bits, frames)]) before any scene work."""
    if (not isinstance(request, dict) or type(request.get("version")) is not int
            or request["version"] != REQUEST_VERSION):
        raise ValueError("Unknown saved-pose request version.")
    fps = request.get("framesPerSecond")
    frame_of(0, fps)
    maximum_bytes = _integer(request.get("maximumReceiptBytes"), 1, 1 << 40, "receipt bound")
    maximum_vertices = _integer(request.get("maximumVertices"), 1, 1 << 30, "vertex bound")
    clips = request.get("clips")
    if not isinstance(clips, list) or not 1 <= len(clips) <= MAXIMUM_CLIPS:
        raise ValueError("The saved-pose request needs a bounded nonempty clip list.")
    plans, previous = [], -1
    for clip in clips:
        if not isinstance(clip, dict):
            raise ValueError("Invalid saved-pose clip.")
        index = _integer(clip.get("clipIndex"), 0, MAXIMUM_CLIPS - 1, "clip index")
        if index <= previous:
            raise ValueError("Saved-pose clips must be distinct and ascending.")
        previous = index
        bits = clip.get("timeBits")
        if not isinstance(bits, list) or not 1 <= len(bits) <= MAXIMUM_TIMES:
            raise ValueError("A saved-pose clip needs a bounded nonempty time list.")
        frames = [frame_of(value, fps) for value in bits]
        # Nonnegative Float32 bit patterns order exactly as their values.
        if any(later <= earlier for earlier, later in zip(bits, bits[1:])):
            raise ValueError("Saved-pose times must be distinct and ascending.")
        plans.append((index, bits, frames))
    return fps, maximum_bytes, maximum_vertices, plans


def _int_property(owner, name):
    """Read an integer custom property, or None when it is absent or of another type."""
    try:
        value = owner.get(name)
    except (AttributeError, TypeError):
        return None
    return value if type(value) is int else None


def _listed(items, value):
    """Keep a report list bounded; the caller keeps the complete count separately."""
    if len(items) < MAXIMUM_LISTED:
        items.append(value)


def _require_timeline(scene, fps):
    """The saved scene must play at the rate the actions were keyed at, with no frame remapping."""
    render = scene.render
    if (render.fps != fps or float(render.fps_base) != 1.0 or render.frame_map_old != render.frame_map_new
            or _int_property(scene, "mt_animation_fps") != fps):
        raise ValueError("The saved scene does not play its actions at %d frames per second without remapping." % fps)


def _rigs(scene):
    """Direct rigs by original skin index, and the names of rigs whose skin index is absent or repeated."""
    rigs, repeated = {}, []
    for obj in scene.objects:
        if obj.type != "ARMATURE" or obj.get("mt_bind") != DIRECT_BIND:
            continue
        skin = _int_property(obj, "mt_skin_index")
        if skin is None or skin in rigs:
            _listed(repeated, obj.name)
            continue
        rigs[skin] = obj
    return rigs, repeated


def _curve_paths(action):
    """Yield every F-curve data path of every channelbag, or a marker for a representation that hides curves."""
    if action.is_empty:
        return
    if not action.is_action_layered:
        yield "(unlayered action)"
        return
    for layer in action.layers:
        for strip in layer.strips:
            if strip.type != "KEYFRAME":
                yield "(%s strip)" % strip.type
                continue
            for bag in strip.channelbags:
                for curve in bag.fcurves:
                    yield curve.data_path


def _structure(bpy, scene, clip_indices):
    """Report one action per (rig, clip) and pose-bone-only F-curves; return (report, rigs, actions)."""
    rigs, repeated = _rigs(scene)
    wanted = set(clip_indices)
    found = {}
    report = {"rigs": [{"name": rig.name, "skinIndex": skin} for skin, rig in sorted(rigs.items())],
              "repeatedRigs": repeated, "actionCount": 0, "curveCount": 0,
              "missing": [], "missingCount": 0, "duplicated": [], "duplicatedCount": 0,
              "extraActions": [], "extraActionCount": 0, "foreignCurves": [], "foreignCurveCount": 0,
              "slotProblems": [], "slotProblemCount": 0, "unmutedTracks": [], "unmutedTrackCount": 0}
    for action in bpy.data.actions:
        report["actionCount"] += 1
        key = (_int_property(action, "mt_skin_index"), _int_property(action, "mt_animation_index"))
        if key[0] in rigs and key[1] in wanted:
            found.setdefault(key, []).append(action)
            if len(action.slots) != 1:
                report["slotProblemCount"] += 1
                _listed(report["slotProblems"], action.name)
        else:
            report["extraActionCount"] += 1
            _listed(report["extraActions"], action.name)
        for path in _curve_paths(action):
            report["curveCount"] += 1
            if not POSE_PATH.fullmatch(path):
                report["foreignCurveCount"] += 1
                _listed(report["foreignCurves"], {"action": action.name, "dataPath": path})
    for skin in sorted(rigs):
        for clip in clip_indices:
            count = len(found.get((skin, clip), ()))
            if count == 0:
                report["missingCount"] += 1
                _listed(report["missing"], [skin, clip])
            elif count > 1:
                report["duplicatedCount"] += 1
                _listed(report["duplicated"], [skin, clip])
        data = rigs[skin].animation_data
        for track in (data.nla_tracks if data is not None else ()):
            if not track.mute:
                report["unmutedTrackCount"] += 1
                _listed(report["unmutedTracks"], rigs[skin].name)
    counts = ("missingCount", "duplicatedCount", "extraActionCount", "foreignCurveCount",
              "slotProblemCount", "unmutedTrackCount")
    report["valid"] = bool(rigs) and not repeated and not any(report[name] for name in counts)
    actions = {key: values[0] for key, values in found.items() if len(values) == 1}
    return report, rigs, actions


def _objects(scene):
    """Every mesh object, ordered by name, with the identities the writer pairs to source draws."""
    result = []
    for obj in sorted((item for item in scene.objects if item.type == "MESH"), key=lambda item: item.name):
        rig = obj.get("mt_source_rig")
        data = obj.data
        result.append((obj, {
            "name": obj.name,
            "nodeIndex": _int_property(obj, "mt_node_index"),
            "meshIndex": _int_property(obj, "mt_mesh_index"),
            "primitiveIndex": _int_property(obj, "mt_primitive_index"),
            "dataMeshIndex": _int_property(data, "mt_mesh_index"),
            "dataPrimitiveIndex": _int_property(data, "mt_primitive_index"),
            "rigSkinIndex": None if rig is None else _int_property(rig, "mt_skin_index"),
            "vertexCount": len(data.vertices),
            "welded": data.attributes.get(POINT_ATTRIBUTE) is not None,
            "pointsRead": False}))
    return result


def _hide_depth_bias(objects):
    """Hide every importer depth-bias offset from evaluation in this unsaved session; return how many were hidden.

    scene_attachments._apply_depth_offset names the modifier mt_depth_bias, makes it a DISPLACE
    along the normal and records mt_depth_bias_offset_meters on the object. Only a modifier with
    that name and type is hidden, so every other modifier still deforms the sampled surface.
    """
    hidden = 0
    for obj, _row in objects:
        for modifier in obj.modifiers:
            if modifier.name == DEPTH_BIAS_MODIFIER and modifier.type == "DISPLACE" and modifier.show_viewport:
                modifier.show_viewport = False
                hidden += 1
    return hidden


def _matrix(value):
    """A 4x4 float64 array from a mathutils Matrix or nested rows."""
    return np.array([[float(value[row][column]) for column in range(4)] for row in range(4)], dtype=np.float64)


def _write_identity(objects, graph, stream):
    """Write each object's stored rest co, then its evaluated point identities when present; return the byte count."""
    written = 0
    for obj, row in objects:
        count = row["vertexCount"]
        rest = np.empty(count * 3, dtype=_F32)
        obj.data.vertices.foreach_get("co", rest)
        stream.write(rest.tobytes())
        written += rest.nbytes
        evaluated = obj.evaluated_get(graph)
        # Generic attributes survive evaluation only when every data layer is kept.
        mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=graph)
        points = None
        try:
            if mesh is None or len(mesh.vertices) != count:
                raise ValueError("Mesh object %r changes its vertex count when evaluated." % row["name"])
            attribute = mesh.attributes.get(POINT_ATTRIBUTE)
            if (attribute is not None and attribute.domain == "POINT" and attribute.data_type == "INT"
                    and len(attribute.data) == count):
                points = np.empty(count, dtype=_I32)
                attribute.data.foreach_get("value", points)
        finally:
            evaluated.to_mesh_clear()
        if points is not None:
            stream.write(points.tobytes())
            written += points.nbytes
            row["pointsRead"] = True
    return written


def _write_positions(obj, row, graph, buffer, stream):
    """Write one object's evaluated world positions at the current frame as one block, as bind_projection reads them."""
    evaluated = obj.evaluated_get(graph)
    mesh = evaluated.to_mesh()
    try:
        if mesh is None or len(mesh.vertices) != row["vertexCount"]:
            raise ValueError("Mesh object %r changed its evaluated vertex count while sampling." % row["name"])
        mesh.vertices.foreach_get("co", buffer)
        world = _matrix(evaluated.matrix_world)
    finally:
        evaluated.to_mesh_clear()
    placed = buffer.reshape(-1, 3).astype(np.float64) @ world[:3, :3].T + world[:3, 3]
    stream.write(np.ascontiguousarray(placed, dtype=_F32).tobytes())


def _assign(rigs, actions, clip_index):
    """Make each rig's action for this clip the active action with its only slot."""
    for skin, rig in rigs.items():
        action = actions[(skin, clip_index)]
        data = rig.animation_data_create()
        data.action = action
        data.action_slot = action.slots[0]
        if data.action != action or data.action_slot != action.slots[0]:
            raise ValueError("Blender did not assign clip %d's action to rig %r." % (clip_index, rig.name))


def sample(request, raw, bpy, positions):
    """Check structure, then stream the identity section and every time block to ``positions``; return the index."""
    fps, maximum_bytes, maximum_vertices, plans = _validate(request)
    scene = bpy.context.scene
    _require_timeline(scene, fps)
    clip_indices = [plan[0] for plan in plans]
    structure, rigs, actions = _structure(bpy, scene, clip_indices)
    index = {"version": RECEIPT_VERSION, "requestHash": hashlib.sha256(raw).hexdigest(),
             "blenderVersion": list(bpy.app.version), "framesPerSecond": fps, "structure": structure,
             "sampled": False, "objects": [], "clips": [], "depthBiasHidden": 0, "identityBytes": 0,
             "blockBytes": 0, "length": 0}
    if not structure["valid"]:
        return index
    objects = _objects(scene)
    vertices = sum(row["vertexCount"] for _, row in objects)
    times = sum(len(plan[1]) for plan in plans)
    # The identity section is at most 16 bytes per vertex; the bound is checked before any byte is written.
    if vertices > maximum_vertices or vertices * 16 + times * vertices * 12 > maximum_bytes:
        raise ValueError("Sampling %d vertices at %d times exceeds the saved-pose receipt bound of %d bytes."
                         % (vertices, times, maximum_bytes))
    # Before the first evaluation, so no sampled position or identity carries the depth-bias offset.
    index["depthBiasHidden"] = _hide_depth_bias(objects)
    graph = bpy.context.evaluated_depsgraph_get()
    identity = _write_identity(objects, graph, positions)
    buffers = [np.empty(row["vertexCount"] * 3, dtype=_F32) for _, row in objects]
    for clip_index, bits, frames in plans:
        _assign(rigs, actions, clip_index)
        for frame, subframe in frames:
            scene.frame_set(frame, subframe=subframe)
            graph = bpy.context.evaluated_depsgraph_get()
            for (obj, row), buffer in zip(objects, buffers):
                _write_positions(obj, row, graph, buffer, positions)
        index["clips"].append({"clipIndex": clip_index, "timeCount": len(bits)})
    index.update(sampled=True, objects=[row for _, row in objects], identityBytes=identity,
                 blockBytes=vertices * 12, length=identity + times * vertices * 12)
    return index


def main():
    """Blender --background --python this_file -- staged.blend request.json receipt.json positions.bin; no save."""
    import bpy

    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arguments) != 4:
        raise ValueError("Saved-pose sampling requires the staged file, request, receipt and positions paths.")
    blend, request_path, index_path, positions_path = arguments
    with open(request_path, "rb") as stream:
        raw = stream.read(MAXIMUM_REQUEST_BYTES + 1)
    if len(raw) > MAXIMUM_REQUEST_BYTES:
        raise ValueError("The saved-pose request exceeds its byte allowance.")
    request = json.loads(raw, object_pairs_hook=_object)
    _validate(request)
    bpy.ops.wm.open_mainfile(filepath=blend)
    with open(positions_path, "xb") as positions:
        index = sample(request, raw, bpy, positions)
    encoded = json.dumps(index, allow_nan=False, separators=(",", ":")).encode("utf-8")
    if len(encoded) > MAXIMUM_INDEX_BYTES:
        raise ValueError("The saved-pose receipt index exceeds its byte allowance.")
    _write_new(index_path, encoded)


def _write_new(path, data):
    """Create the receipt index exclusively so a stale file can never be read as this run's answer."""
    with open(path, "xb") as stream:
        stream.write(data)


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
