# SPDX-License-Identifier: 0BSD
"""Sample a saved animated .blend at writer-chosen times, without changing or saving the file.

The writer chooses every sample time and passes it as Float32 bits; this script never builds a
schedule. The request names the route the writer used to build the file:

  directActions      one editable pose action per (direct rig, clip). For each requested clip the
                     script assigns that clip's action to every direct rig.
  matrixControllers  per-node object actions driving matrix controllers, one stashed action per
                     (animated object, clip) on muted NLA tracks. For each requested clip the script
                     makes that clip's stashed action the active action of every animated object.
  ordinary           ordinary objects, armatures and actions: one stashed object action per
                     (animated object, clip) and one stashed shape-key action per (shape-key
                     datablock, clip), on muted NLA tracks. For each requested clip the script makes
                     that clip's stashed action the active action of every such owner. Material
                     node-tree actions move no vertex and no normal, so they are left as saved.

It then sets each time with frame_set(frame, subframe=...) and writes the evaluated world-space
vertex positions of every mesh object to a binary receipt, one object block after another. A
small JSON receipt carries the structure report and the index the writer needs to read the
binary receipt one time block at a time, and the version and build of the Blender that measured
the file (blenderVersion, buildHash), which the writer states in its measured rows.

Any Blender at or above 5.0 may sample: before opening the file, main() refuses only a Blender that
lacks an API this script uses (blender_import/runtime_api.py, route savedPoseSampler), by name.

Binary receipt (little-endian, no header, no padding):
  identity section, objects in index order:
    rest positions: vertexCount x 3 float32, the saved mesh datablock's own vertex co
    point identities: vertexCount int32 of the evaluated mt_point_index attribute, only when pointsRead
  position section, clips in request order, then times in request order, then objects in index order:
    vertexCount x 3 float32 world positions (evaluated co moved by the evaluated matrix_world)
    only when normalsRead: cornerCount int32 evaluated corner vertex indices, then cornerCount x 3
    float32 world corner normals (evaluated corner_normals moved by the inverse transpose of the
    evaluated matrix_world, not renormalized)

Positions and point identities come from the same evaluated object, so they share its vertex order.

Normals: when the request asks for them, every unwelded mesh object whose datablock records
mt_normal_mode "Vertex" has its corner normals read. They are Blender's own evaluated corner
normals, whatever modifiers produced them; this script applies no transport rule of its own. The
corner vertex indices are read at every time, because a later modifier (the reflected-face Flip
Faces graph) may reorder a face's corners while its normals follow their corners.

Visibility: the view-layer depsgraph leaves out an object or collection whose hide_viewport is set,
so its evaluated mesh would stay at its stored rest. The importer hides never-drawn primitives,
unselected layer sets and, through drivers, animated-invisible geometry; none of these changes a
position or a normal of the source pose. This process removes the hide_viewport drivers and clears
hide_viewport on every object and collection before the first evaluation, reports how many it
changed, and never saves.

Depth bias: the importer gives every primitive of a depth-biased material an mt_depth_bias DISPLACE
modifier that pushes it 0.5 mm x option scale along its normal, an approved offset the writer
reports as an approximation of its own. That offset equals the acceptance limit, so sampling it
would refuse correct files. This process hides those modifiers in the viewport before the first
evaluation, measures the skinned surface without them, reports how many it hid, and never saves.
"""

import hashlib
import json
import math
import os
import re
import struct
import sys

import numpy as np

REQUEST_VERSION = 3
RECEIPT_VERSION = 3
MAXIMUM_REQUEST_BYTES = 64 * 1024 * 1024
MAXIMUM_INDEX_BYTES = 16 * 1024 * 1024
MAXIMUM_CLIPS = 65536
MAXIMUM_TIMES = 1 << 18
MAXIMUM_LISTED = 64
MAXIMUM_FRAME = 1_048_574
POINT_ATTRIBUTE = "mt_point_index"
DEPTH_BIAS_MODIFIER = "mt_depth_bias"
DIRECT_BIND = "directPoseChannels"
MATRIX_BINDS = ("inverseBind", "jointLocalIdentity")
DIRECT_ROUTE = "directActions"
MATRIX_ROUTE = "matrixControllers"
ORDINARY_ROUTE = "ordinary"
VERTEX_NORMALS = "Vertex"
POSE_PATH = re.compile(r'pose\.bones\["(?:[^"\\]|\\.)+"\]\.(?:location|rotation_quaternion|scale)')
_BITS = struct.Struct("<I")
_FLOAT = struct.Struct("<f")
_F32 = np.dtype("<f4")
_I32 = np.dtype("<i4")
_COUNTS = ("missingCount", "duplicatedCount", "extraActionCount", "foreignCurveCount",
           "slotProblemCount", "unmutedTrackCount")
_BUILD_HASH = re.compile(r"[0-9A-Za-z]{1,64}")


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


def _build_hash(bpy):
    """The measuring build's bpy.app.build_hash as plain text, or "unknown" when it reports none or another shape."""
    build = getattr(bpy.app, "build_hash", b"")
    if isinstance(build, bytes):
        build = build.decode("ascii", errors="replace")
    return build if isinstance(build, str) and _BUILD_HASH.fullmatch(build) else "unknown"


def _single(bits):
    """Return the exact value of a Float32 bit pattern."""
    return _FLOAT.unpack(_BITS.pack(bits))[0]


def frame_of(bits, fps):
    """Convert one requested time to Blender's (integer frame, subframe); the only such conversion.

    ``bits`` is the Float32 bit pattern of a clip-local time in seconds. Both importer routes key
    every action at frame = time x fps in Float32 (the writer states the same rate as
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
    """Return (route, normals, fps, receipt bound, vertex bound, [(clip index, bits, frames)]) before scene work."""
    if (not isinstance(request, dict) or type(request.get("version")) is not int
            or request["version"] != REQUEST_VERSION):
        raise ValueError("Unknown saved-pose request version.")
    route = request.get("route")
    if route not in (DIRECT_ROUTE, MATRIX_ROUTE, ORDINARY_ROUTE):
        raise ValueError("Unknown saved-pose route.")
    normals = request.get("normals")
    if type(normals) is not bool:
        raise ValueError("Invalid saved-pose normal selection.")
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
    return route, normals, fps, maximum_bytes, maximum_vertices, plans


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


def _rigs(scene, binds):
    """Rigs of the route's bind kinds by skin index, and the names of rigs whose skin index is absent or repeated."""
    rigs, repeated = {}, []
    for obj in scene.objects:
        if obj.type != "ARMATURE" or obj.get("mt_bind") not in binds:
            continue
        skin = _int_property(obj, "mt_skin_index")
        if skin is None or skin in rigs:
            _listed(repeated, obj.name)
            continue
        rigs[skin] = obj
    return rigs, repeated


def _report(rigs, repeated):
    """The empty structure report both routes fill; every list is bounded and every count is complete."""
    return {"rigs": [{"name": rig.name, "skinIndex": skin} for skin, rig in sorted(rigs.items())],
            "repeatedRigs": repeated, "actionCount": 0, "curveCount": 0, "ownerCount": 0,
            "missing": [], "missingCount": 0, "duplicated": [], "duplicatedCount": 0,
            "extraActions": [], "extraActionCount": 0, "foreignCurves": [], "foreignCurveCount": 0,
            "slotProblems": [], "slotProblemCount": 0, "unmutedTracks": [], "unmutedTrackCount": 0}


def _count(report, wanted, owner, found):
    """Report each requested clip that an owner holds no action for, or more than one."""
    for clip in wanted:
        count = len(found.get(clip, ()))
        if count == 0:
            report["missingCount"] += 1
            _listed(report["missing"], [owner, clip])
        elif count > 1:
            report["duplicatedCount"] += 1
            _listed(report["duplicated"], [owner, clip])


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


def _direct_structure(bpy, scene, clip_indices):
    """Report one action per (rig, clip) and pose-bone-only F-curves; return (report, assign)."""
    rigs, repeated = _rigs(scene, (DIRECT_BIND,))
    wanted = set(clip_indices)
    found = {}
    report = _report(rigs, repeated)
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
        _count(report, clip_indices, skin, {clip: values for (owner, clip), values in found.items() if owner == skin})
        data = rigs[skin].animation_data
        for track in (data.nla_tracks if data is not None else ()):
            if not track.mute:
                report["unmutedTrackCount"] += 1
                _listed(report["unmutedTracks"], rigs[skin].name)
    report["ownerCount"] = len(rigs)
    report["valid"] = bool(rigs) and not repeated and not any(report[name] for name in _COUNTS)
    actions = {key: values[0] for key, values in found.items() if len(values) == 1}

    def assign(clip_index):
        """Make each rig's action for this clip the active action with its only slot."""
        for skin, rig in rigs.items():
            action = actions[(skin, clip_index)]
            data = rig.animation_data_create()
            data.action = action
            data.action_slot = action.slots[0]
            if data.action != action or data.action_slot != action.slots[0]:
                raise ValueError("Blender did not assign clip %d's action to rig %r." % (clip_index, rig.name))

    return report, assign


def _stashed_structure(scene, clip_indices, owners):
    """Report one stashed action per (animated owner, clip), every track muted; return (report, assign).

    ``owners`` yields (owner, label) pairs. Both stashing importers key each animated owner with one
    action per clip (mt_animation_index, mt_node_index), stash every one on a muted NLA track and
    make the first clip active. An owner whose tracks hold no such action is not animated and is
    left as saved. A rig carries no action on these routes: its pose bones follow the node objects
    through constraints, so the rigs are only listed for the writer's skin correspondence.
    """
    rigs, repeated = _rigs(scene, MATRIX_BINDS)
    wanted = set(clip_indices)
    report = _report(rigs, repeated)
    animated = []
    for owner, label in owners:
        data = getattr(owner, "animation_data", None)
        tracks = data.nla_tracks if data is not None else ()
        node = _int_property(owner, "mt_node_index")
        found = {}
        for track in tracks:
            if not track.mute:
                report["unmutedTrackCount"] += 1
                _listed(report["unmutedTracks"], label)
            for strip in track.strips:
                action = strip.action
                report["actionCount"] += 1
                clip = None if action is None else _int_property(action, "mt_animation_index")
                if (action is None or clip not in wanted or node is None
                        or _int_property(action, "mt_node_index") != node):
                    report["extraActionCount"] += 1
                    _listed(report["extraActions"], label if action is None else action.name)
                    continue
                if len(action.slots) != 1:
                    report["slotProblemCount"] += 1
                    _listed(report["slotProblems"], action.name)
                found.setdefault(clip, []).append((action, strip.action_slot))
        if not found:
            continue
        _count(report, clip_indices, node, found)
        animated.append((owner, label, {clip: values[0] for clip, values in found.items() if len(values) == 1}))
    report["ownerCount"] = len(animated)
    report["valid"] = not repeated and not any(report[name] for name in _COUNTS)

    def assign(clip_index):
        """Make each animated owner's stashed action for this clip its active action and slot."""
        for owner, label, actions in animated:
            action, slot = actions[clip_index]
            data = owner.animation_data
            data.action = action
            data.action_slot = slot
            if data.action != action or data.action_slot != slot:
                raise ValueError("Blender did not assign clip %d's action to %r." % (clip_index, label))

    return report, assign


def _matrix_structure(scene, clip_indices):
    """The matrix-controller structure: every animated owner is a scene object (a node controller)."""
    return _stashed_structure(scene, clip_indices, ((obj, obj.name) for obj in scene.objects))


def _ordinary_structure(bpy, scene, clip_indices):
    """The ordinary structure: animated scene objects and animated shape-key datablocks.

    actions._animation_morph_owners gives each animated primitive its own shape-key datablock with
    the node's mt_node_index, and actions._make_animations stashes one KEY action per (node,
    primitive, clip) on it, so a shape-key datablock is an owner like an object.
    """
    owners = [(obj, obj.name) for obj in scene.objects]
    owners.extend((key, "shape keys %s" % key.name) for key in bpy.data.shape_keys)
    return _stashed_structure(scene, clip_indices, owners)


def _deforming_rig(obj, route):
    """The skin index of the rig that deforms a mesh object, or None when no rig does."""
    if route == DIRECT_ROUTE:
        rig = obj.get("mt_source_rig")
    else:
        rig = next((modifier.object for modifier in obj.modifiers if modifier.type == "ARMATURE"), None)
    return None if rig is None else _int_property(rig, "mt_skin_index")


def _objects(scene, route, normals):
    """Every mesh object, ordered by name, with the identities the writer pairs to source draws."""
    result = []
    for obj in sorted((item for item in scene.objects if item.type == "MESH"), key=lambda item: item.name):
        data = obj.data
        welded = data.attributes.get(POINT_ATTRIBUTE) is not None
        result.append((obj, {
            "name": obj.name,
            "nodeIndex": _int_property(obj, "mt_node_index"),
            "meshIndex": _int_property(obj, "mt_mesh_index"),
            "primitiveIndex": _int_property(obj, "mt_primitive_index"),
            "dataMeshIndex": _int_property(data, "mt_mesh_index"),
            "dataPrimitiveIndex": _int_property(data, "mt_primitive_index"),
            "rigSkinIndex": _deforming_rig(obj, route),
            "vertexCount": len(data.vertices),
            "welded": welded,
            "pointsRead": False,
            "cornerCount": len(data.loops),
            "normalsRead": normals and not welded and data.get("mt_normal_mode") == VERTEX_NORMALS}))
    return result


def _block_bytes(row):
    """The bytes one object adds to a time block: its positions, and its corners and normals when read."""
    return row["vertexCount"] * 12 + (row["cornerCount"] * 16 if row["normalsRead"] else 0)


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


def _reveal(bpy, scene):
    """Make every object evaluate in this unsaved session; return (hidden states cleared, drivers removed)."""
    cleared = removed = 0
    for collection in getattr(bpy.data, "collections", ()):
        if collection.hide_viewport:
            collection.hide_viewport = False
            cleared += 1
    for obj in scene.objects:
        drivers = getattr(getattr(obj, "animation_data", None), "drivers", ())
        if any(driver.data_path == "hide_viewport" for driver in drivers):
            obj.driver_remove("hide_viewport")
            removed += 1
        if getattr(obj, "hide_viewport", False):
            obj.hide_viewport = False
            cleared += 1
    return cleared, removed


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


def _buffers(row):
    """Scratch arrays for one object: positions, and corner indices and normals when they are read."""
    corners = row["cornerCount"] if row["normalsRead"] else 0
    return (np.empty(row["vertexCount"] * 3, dtype=_F32), np.empty(corners, dtype=_I32),
            np.empty(corners * 3, dtype=_F32))


def _normal_matrix(linear):
    """The inverse of a 3x3 linear part, so that rows of normals move as N @ M^-1 = (M^-T n)^T; NaN when singular."""
    determinant = float(np.linalg.det(linear))
    if not math.isfinite(determinant) or determinant == 0.0:
        return np.full((3, 3), np.nan)
    return np.linalg.inv(linear)


def _write_object(obj, row, graph, buffers, stream):
    """Write one object's evaluated world positions, then its corners and world normals when read, as one block."""
    positions, corners, normals = buffers
    evaluated = obj.evaluated_get(graph)
    mesh = evaluated.to_mesh()
    try:
        if mesh is None or len(mesh.vertices) != row["vertexCount"]:
            raise ValueError("Mesh object %r changed its evaluated vertex count while sampling." % row["name"])
        mesh.vertices.foreach_get("co", positions)
        if row["normalsRead"]:
            if len(mesh.loops) != row["cornerCount"]:
                raise ValueError("Mesh object %r changed its evaluated corner count while sampling." % row["name"])
            mesh.loops.foreach_get("vertex_index", corners)
            mesh.corner_normals.foreach_get("vector", normals)
        world = _matrix(evaluated.matrix_world)
    finally:
        evaluated.to_mesh_clear()
    placed = positions.reshape(-1, 3).astype(np.float64) @ world[:3, :3].T + world[:3, 3]
    stream.write(np.ascontiguousarray(placed, dtype=_F32).tobytes())
    if row["normalsRead"]:
        stream.write(np.ascontiguousarray(corners, dtype=_I32).tobytes())
        moved = normals.reshape(-1, 3).astype(np.float64) @ _normal_matrix(world[:3, :3])
        stream.write(np.ascontiguousarray(moved, dtype=_F32).tobytes())


def sample(request, raw, bpy, positions):
    """Check structure, then stream the identity section and every time block to ``positions``; return the index."""
    route, normals, fps, maximum_bytes, maximum_vertices, plans = _validate(request)
    scene = bpy.context.scene
    _require_timeline(scene, fps)
    clip_indices = [plan[0] for plan in plans]
    if route == DIRECT_ROUTE:
        structure, assign = _direct_structure(bpy, scene, clip_indices)
    elif route == MATRIX_ROUTE:
        structure, assign = _matrix_structure(scene, clip_indices)
    else:
        structure, assign = _ordinary_structure(bpy, scene, clip_indices)
    index = {"version": RECEIPT_VERSION, "requestHash": hashlib.sha256(raw).hexdigest(),
             "blenderVersion": list(bpy.app.version), "buildHash": _build_hash(bpy), "framesPerSecond": fps,
             "route": route,
             "normals": normals, "structure": structure, "sampled": False, "objects": [], "clips": [],
             "depthBiasHidden": 0, "hiddenCleared": 0, "visibilityDriversRemoved": 0,
             "identityBytes": 0, "blockBytes": 0, "length": 0}
    if not structure["valid"]:
        return index
    objects = _objects(scene, route, normals)
    vertices = sum(row["vertexCount"] for _, row in objects)
    block = sum(_block_bytes(row) for _, row in objects)
    times = sum(len(plan[1]) for plan in plans)
    # The identity section is at most 16 bytes per vertex; the bound is checked before any byte is written.
    if vertices > maximum_vertices or vertices * 16 + times * block > maximum_bytes:
        raise ValueError("Sampling %d block bytes at %d times exceeds the saved-pose receipt bound of %d bytes."
                         % (block, times, maximum_bytes))
    # Before the first evaluation, so no sampled position or identity carries the depth-bias offset, and every
    # object and collection is part of the evaluated graph.
    index["depthBiasHidden"] = _hide_depth_bias(objects)
    index["hiddenCleared"], index["visibilityDriversRemoved"] = _reveal(bpy, scene)
    graph = bpy.context.evaluated_depsgraph_get()
    identity = _write_identity(objects, graph, positions)
    buffers = [_buffers(row) for _, row in objects]
    for clip_index, bits, frames in plans:
        assign(clip_index)
        for frame, subframe in frames:
            scene.frame_set(frame, subframe=subframe)
            graph = bpy.context.evaluated_depsgraph_get()
            for (obj, row), scratch in zip(objects, buffers):
                _write_object(obj, row, graph, scratch, positions)
        index["clips"].append({"clipIndex": clip_index, "timeCount": len(bits)})
    index.update(sampled=True, objects=[row for _, row in objects], identityBytes=identity,
                 blockBytes=block, length=identity + times * block)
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
    # The probe beside the importer: any Blender at or above 5.0 that offers this script's API may sample.
    directory = os.path.dirname(os.path.abspath(__file__))
    if directory not in sys.path:
        sys.path.insert(0, directory)
    from blender_import.runtime_api import _runtime_api_require
    _runtime_api_require(bpy, ("savedPoseSampler",), ValueError)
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
