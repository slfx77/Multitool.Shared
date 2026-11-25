# SPDX-License-Identifier: 0BSD
"""Consume explicitly prepared direct-rig packages without rebuilding source animation.

All controls are post-rest local pose channels. Preparation owns the change of
basis and fidelity decision; this module checks its stored rest correspondence,
retains native controls, and never substitutes the constraint-based importer.
"""

import math

import bpy
import numpy as np
from mathutils import Matrix
import direct_rig_native
import direct_rig_hierarchy


PACKAGE_TYPE = "multitool.blender-direct-rig/1"
PACKAGE_VERSION = 20
WIDTHS = {"location": 3, "rotation_quaternion": 4, "scale": 3}
REST_PROPERTIES = {"location": "location", "rotation_quaternion": "rotationQuaternion", "scale": "scale"}
MAXIMUM_ITEMS = 65536
# (feature, target kind or None for every phase) -> (reason, outcome) of each pre-sampling geometry row. A row
# pending its sample is Degraded until the writer replaces it; a row that is not measured is Metadata without bounds.
# The writer samples every clip's positions and corner normals, so both clip rows are pending; the rest rows are not.
DIRECT_GEOMETRY = {
    ("geometry/native-position", "Document"): ("direct-geometry-rest-position-unmeasured", "Metadata"),
    ("geometry/native-position", "Animation"): ("direct-geometry-position-sample-pending", "Degraded"),
    ("geometry/native-normal", "Animation"): ("direct-geometry-normal-sample-pending", "Degraded"),
    ("geometry/native-normal", None): ("direct-geometry-normal-unmeasured", "Metadata"),
    ("geometry/native-normal-amplitude", None): ("direct-geometry-normal-amplitude-unmeasured", "Metadata"),
    ("geometry/native-zero-normals", None): ("direct-geometry-zero-normals-unmeasured", "Metadata"),
}
# reason -> outcome of each pre-sampling node world row.
DIRECT_WORLD = {"direct-world-composition-sample-pending": "Degraded",
                "direct-world-composition-unmeasured": "Metadata"}
LEGACY_REASONS = ("bind-native-measured", "node-world-composition-bounded", "native-geometry-raw-weights")


def matches(manifest):
    return (manifest.get("packageType") == PACKAGE_TYPE
            and type(manifest.get("packageVersion")) is int and manifest["packageVersion"] == PACKAGE_VERSION)


def _require(model, condition, message):
    if not condition:
        raise model.PackageError("Direct rig: " + message)


def _index(model, value, count, label):
    _require(model, type(value) is int and 0 <= value < count, "invalid " + label + ".")
    return value


def _vector(model, value, width, label):
    _require(model, isinstance(value, list) and len(value) == width, "incomplete " + label + ".")
    result = [model._animation_number(v, label) for v in value]
    _require(model, all(abs(v) <= float(np.finfo(np.float32).max) for v in result), label + " exceeds Float32.")
    return result


def _parents(model, values, count):
    _require(model, isinstance(values, list) and len(values) == count, "incomplete bone parent palette.")
    for parent in values:
        if parent is not None:
            _index(model, parent, count, "bone parent")
    complete = set()
    for joint in range(count):
        visiting = set()
        while joint is not None and joint not in complete:
            _require(model, joint not in visiting, "cyclic bone parents.")
            visiting.add(joint)
            joint = values[joint]
        complete.update(visiting)


def _check_fidelity(model, rows):
    """Accept geometry and world rows only in the form the writer packages before it samples the saved file.

    The writer no longer proves geometry before Blender runs. It packages each clip's position and normal
    rows as pending their saved-file sample, and the rest, rest-normal, amplitude and zero-normal rows as
    not measured (Metadata, without bounds); after the save it opens the file, compares every vertex and
    every corner normal with its source and replaces the clip rows in its own report. Matrix-route proof
    evidence never describes a direct rig.
    """
    for row in rows:
        _require(model, isinstance(row, dict), "fidelity rows must be objects.")
        _require(model, row.get("reasonCode") not in LEGACY_REASONS,
                 "legacy hierarchy, constraint-bind or native-geometry evidence cannot describe direct actions.")
        feature = str(row.get("featureId", ""))
        target = row.get("target")
        kind = target.get("kind") if isinstance(target, dict) else None
        if feature == "transform/world-composition":
            _require(model, row.get("pending") is False and row.get("reasonCode") in DIRECT_WORLD
                     and row.get("outcome") == DIRECT_WORLD[row.get("reasonCode")]
                     and row.get("observedError") is None and row.get("maximumError") is None,
                     "direct world rows must carry their pre-sampling form without bounds.")
            continue
        if not feature.startswith("geometry/native-"):
            continue
        expected = DIRECT_GEOMETRY.get((feature, kind)) or DIRECT_GEOMETRY.get((feature, None))
        _require(model, expected is not None and kind in ("Document", "Animation") and row.get("pending") is False
                 and (row.get("reasonCode"), row.get("outcome")) == expected and row.get("observedError") is None,
                 "direct geometry rows must carry their pre-sampling form; the saved file is measured after saving.")
        _require(model, expected[1] != "Metadata"
                 or (row.get("boundsDomain") is None and row.get("maximumError") is None),
                 "a direct geometry row that is not measured cannot declare a bound.")


def check_manifest(model, manifest):
    """Reject an unsupported representation before any scene or source stream is changed."""
    _require(model, matches(manifest) and manifest.get("evaluationVersion") == 4
             and type(manifest.get("evaluationVersion")) is int and "constructionVersion" not in manifest,
             "requires the exact version 20 type and evaluationVersion 4.")
    _require(model, not manifest.get("animations") and not manifest.get("cameras")
             and not manifest.get("layerSets") and manifest.get("reflectedFaces") is None,
             "object animations, cameras, layer sets and reflected-face rules need another representation.")
    _check_fidelity(model, manifest.get("fidelity") or [])
    nodes, skins, rigs = (manifest.get(key) for key in ("nodes", "skins", "directRigs"))
    _require(model, isinstance(nodes, list) and 0 < len(nodes) <= MAXIMUM_ITEMS
             and isinstance(skins, list) and isinstance(rigs, list) and 0 < len(skins) == len(rigs) <= MAXIMUM_ITEMS,
             "requires complete bounded node, skin and rig arrays.")
    meshes = manifest.get("meshes") or []
    _require(model, isinstance(meshes, list) or getattr(meshes, "_package_rows", False), "invalid mesh array.")
    count = model._animation_integer(manifest.get("animationCount"), "direct rig animationCount", 1)
    _require(model, count <= MAXIMUM_ITEMS, "too many source clips.")
    scale = model._root_scale(manifest)
    _require(model, math.isfinite(scale) and scale > 0, "root scale must be positive and finite.")
    model._animation_matrix((manifest.get("root") or {}).get("matrix"), "direct rig root")
    for node in nodes:
        _require(model, isinstance(node, dict), "node declarations must be objects.")
        _require(model, node.get("billboard") is None and not model._camera_facing(node)
                 and node.get("camera") is None and node.get("directMatrix") is not True
                 and node.get("rigidSkinBinding") is None and model._animation_visibility_rest(node) == 1,
                 "node execution needs an unsupported attachment or presentation transform.")
        if node.get("mesh") is not None:
            _index(model, node["mesh"], len(meshes), "mesh instance")
            _index(model, node.get("skin"), len(skins), "mesh skin")
    for mesh in meshes:
        _require(model, isinstance(mesh, dict) and isinstance(mesh.get("primitives"), list), "invalid mesh primitives.")
        for primitive in mesh["primitives"]:
            _require(model, isinstance(primitive, dict) and not primitive.get("morphs")
                     and isinstance(primitive.get("influences"), dict), "requires skinned primitives without morph targets.")
            if str(primitive.get("normalMode", "Vertex")).lower() == "vertex":
                _require(model, isinstance(primitive.get("normalInfluences"), dict),
                         "every skinned vertex-normal primitive needs its original normal slots.")
    total_joints = 0
    clip_identities = None
    for skin_index, (skin, rig) in enumerate(zip(skins, rigs)):
        _require(model, isinstance(skin, dict) and isinstance(rig, dict) and rig.get("skin") == skin_index
                 and type(rig.get("skin")) is int, "rigs must retain exact skin order.")
        _require(model, skin.get("bindProjection") is None and skin.get("staticBounds") is None,
                 "legacy constraint/static-bind evidence does not describe a direct rig.")
        joints = rig.get("boneNodes")
        _require(model, isinstance(joints, list) and 0 < len(joints) <= MAXIMUM_ITEMS
                 and joints == skin.get("joints"), "incomplete original joint palette.")
        for node in joints:
            _index(model, node, len(nodes), "bone source node")
        _require(model, len(set(joints)) == len(joints), "repeated original joint identity.")
        total_joints += len(joints)
        _require(model, total_joints <= MAXIMUM_ITEMS, "aggregate joint limit exceeded.")
        _parents(model, rig.get("boneParents"), len(joints))
        direct_rig_native.validate_root(model, rig.get("evaluatedRoot"))
        direct_rig_native.validate(model, rig.get("nativeParenting"), len(joints))
        for field in ("restMatrices", "storedRestMatrices"):
            matrices = rig.get(field)
            _require(model, isinstance(matrices, list) and len(matrices) == len(joints), "incomplete " + field + ".")
            for values in matrices:
                matrix = model._animation_matrix(values, "direct rig " + field)
                axes = matrix[:3, :3]
                _require(model, np.linalg.det(axes) > 0, "bone rest must preserve orientation.")
                if field == "restMatrices":
                    # Edit-bone orientations are built from Float32 quaternion products.
                    _require(model, np.max(np.abs(axes.T @ axes - np.eye(3))) <= 32 * np.finfo(np.float32).eps,
                             "requested bone rest must be a rotation and translation.")
        lengths = rig.get("boneLengths")
        if lengths is not None:
            _require(model, isinstance(lengths, list) and len(lengths) == len(joints), "incomplete display lengths.")
            _require(model, all(0 < model._animation_number(v, "direct bone length") <= np.finfo(np.float32).max
                                for v in lengths), "display lengths must be positive finite Float32 values.")
        rests = rig.get("restLocal")
        _require(model, isinstance(rests, list) and len(rests) == len(joints), "incomplete local pose defaults.")
        for rest in rests:
            _require(model, isinstance(rest, dict), "local pose defaults must be objects.")
            for prop, width in WIDTHS.items():
                values = _vector(model, rest.get(REST_PROPERTIES[prop]), width, "rest " + prop)
                if prop == "rotation_quaternion":
                    _require(model, any(values), "zero local rest quaternion.")
        clips = rig.get("animations")
        _require(model, isinstance(clips, list) and len(clips) == count, "every original clip needs an executable action.")
        identities = []
        for clip in clips:
            _require(model, isinstance(clip, dict) and isinstance(clip.get("name"), str)
                     and isinstance(clip.get("channels"), list), "incomplete armature action.")
            source_index = _index(model, clip.get("sourceIndex"), count, "clip source index")
            duration = model._animation_number(clip.get("durationSeconds"), "direct clip duration")
            _require(model, duration >= 0, "negative clip duration.")
            identities.append((source_index, clip["name"], duration))
            targets = set()
            for channel in clip["channels"]:
                _require(model, isinstance(channel, dict), "channel must be an object.")
                joint = _index(model, channel.get("joint"), len(joints), "channel joint")
                prop = channel.get("property")
                _require(model, prop in WIDTHS and (joint, prop) not in targets, "unknown or repeated pose channel.")
                targets.add((joint, prop))
        _require(model, [identity[0] for identity in identities] == list(range(count)),
                 "source clips must retain their complete original order.")
        if clip_identities is None:
            clip_identities = identities
        _require(model, identities == clip_identities, "every rig must carry the same ordered clip identities.")
    direct_rig_hierarchy.validate(model, manifest, rigs)
    for material in manifest.get("materials") or []:
        limitation = model._clearcoat_limitation(material)
        _require(model, limitation is None, limitation or "invalid clearcoat material.")
    return rigs


def _stream(model, package, entry, width, count, label):
    model._animation_normal_stream(entry, "Float32", width, count, label)
    values = package.read_stream(entry, "Float32", width, count, label).reshape(count, width)
    _require(model, np.all(np.isfinite(values)), label + " contains nonfinite values.")
    return values


def _qualified_raw_primitives(model, manifest):
    """Select the unchanged raw-slot validator only for owned direct geometry observations."""
    result = set()
    meshes = manifest.get("meshes") or []
    for row in manifest.get("fidelity") or []:
        if row.get("reasonCode") != "direct-geometry-raw-weights":
            continue
        target = row.get("target") or {}
        mesh, primitive = target.get("index"), target.get("primitiveIndex")
        _require(model, target.get("kind") == "Primitive" and type(mesh) is int and type(primitive) is int
                 and 0 <= mesh < len(meshes) and 0 <= primitive < len(meshes[mesh].get("primitives") or [])
                 and row.get("featureId") in ("skin/weightSum", "skin/vertexGroups"),
                 "direct raw-lane observations require an exact original primitive identity.")
        result.add((mesh, primitive))
    return result


def prepare(model, ctx):
    """Read bounded native controls once, before clearing the scene; do no resampling or proof search."""
    rigs = check_manifest(model, ctx.manifest)
    model._animation_normal_preflight(ctx.manifest, ctx.package)
    native_raw = _qualified_raw_primitives(model, ctx.manifest)
    checked_meshes = set()
    for node in ctx.manifest["nodes"]:
        if node.get("mesh") is None:
            continue
        mesh_index, skin_index = node["mesh"], node["skin"]
        if (mesh_index, skin_index) in checked_meshes:
            continue
        checked_meshes.add((mesh_index, skin_index))
        for primitive_index, primitive in enumerate(ctx.manifest["meshes"][mesh_index]["primitives"]):
            model._animation_skin_weights(ctx.package, primitive, len(ctx.manifest["skins"][skin_index]["joints"]),
                                          native_raw=(mesh_index, primitive_index) in native_raw)
    plans, total_bytes, total_keys = [], 0, 0
    for rig in rigs:
        clips = []
        for entry in rig["animations"]:
            channels = []
            duration = entry["durationSeconds"]
            for source in entry["channels"]:
                width = WIDTHS[source["property"]]
                times_entry = source.get("times")
                _require(model, isinstance(times_entry, dict), "channel needs an explicit time stream.")
                count = model._animation_integer(times_entry.get("count"), "direct key count", 1)
                modes = source.get("segmentInterpolations")
                _require(model, isinstance(modes, list) and len(modes) == count - 1
                         and all(mode in ("BEZIER", "LINEAR", "CONSTANT") for mode in modes),
                         "one native interpolation mode is required per interval.")
                bezier = "BEZIER" in modes
                total_keys += count * width
                total_bytes += count * (width + 1) * 4 * (3 if bezier else 1)
                _require(model, total_keys <= model.ANIMATION_MAXIMUM_KEYS and total_bytes <= model.ANIMATION_MAXIMUM_BYTES,
                         "complete direct action controls exceed their bounded domain.")
                times = _stream(model, ctx.package, times_entry, 1, count, "direct times")[:, 0]
                values = _stream(model, ctx.package, source.get("values"), width, count, "direct values")
                _require(model, np.all(times >= 0) and np.all(times <= duration) and np.all(np.diff(times) > 0),
                         "key times must increase within the original clip.")
                frames = (times * np.float32(model.ANIMATION_FPS)).astype(np.float32)
                _require(model, np.all(np.isfinite(frames)) and np.all(np.diff(frames) > 0), "native frame times collapse.")
                channel = {"joint": source["joint"], "property": source["property"], "frames": frames,
                           "values": values, "modes": modes}
                if bezier:
                    left_times = _stream(model, ctx.package, source.get("handleLeftTimes"), 1, count, "direct left times")[:, 0]
                    right_times = _stream(model, ctx.package, source.get("handleRightTimes"), 1, count, "direct right times")[:, 0]
                    left_values = _stream(model, ctx.package, source.get("handleLeftValues"), width, count, "direct left values")
                    right_values = _stream(model, ctx.package, source.get("handleRightValues"), width, count, "direct right values")
                    left_frames = (left_times * np.float32(model.ANIMATION_FPS)).astype(np.float32)
                    right_frames = (right_times * np.float32(model.ANIMATION_FPS)).astype(np.float32)
                    _require(model, np.all(np.isfinite(left_frames)) and np.all(np.isfinite(right_frames)),
                             "native handle times overflow.")
                    for i, mode in enumerate(modes):
                        if mode == "BEZIER":
                            _require(model, frames[i] <= right_frames[i] <= left_frames[i + 1] <= frames[i + 1],
                                     "Bézier time controls are not ordered within their native interval.")
                    channel.update(left_frames=left_frames, right_frames=right_frames,
                                   left_values=left_values, right_values=right_values)
                channels.append(channel)
            clips.append({"source": entry, "channels": channels})
        plans.append({"source": rig, "clips": clips})
    return plans


def _make_armatures(model, ctx, plans):
    ctx.direct_node_owners = {}
    for plan in plans:
        rig = plan["source"]
        direct_rig_native.verify_root(model,
                                     ctx.root.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world,
                                     rig.get("evaluatedRoot"))
        skin_index, joints = rig["skin"], rig["boneNodes"]
        skin = ctx.manifest["skins"][skin_index]
        names = model._bone_names(ctx, joints)
        name = str(skin.get("name") or ctx.manifest.get("name") or ("skin_%04d" % skin_index))
        length = model.BONE_DISPLAY_METERS / model._root_scale(ctx.manifest)
        rests = [model._animation_matrix(values, "direct rest") for values in rig["restMatrices"]]
        owner, names = model._create_armature_rest(name, names, rig["boneParents"], rests, length, ctx.root,
                                                 False, lengths=rig.get("boneLengths"))
        direct_rig_native.verify(model, [owner.data.bones[bone_name] for bone_name in names], rig.get("nativeParenting"))
        for joint, (node, name) in enumerate(zip(joints, names)):
            bone, pose = owner.data.bones[name], owner.pose.bones[name]
            # The package uses round-trip Float32 decimals. Compare in native storage,
            # including the accumulated rounding of Blender's parented bone matrices.
            actual = np.asarray(model._matrix_to_row_major(bone.matrix_local), dtype=np.float32)
            expected = np.asarray(rig["storedRestMatrices"][joint], dtype=np.float32)
            _require(model, np.array_equal(actual.view(np.uint32), expected.view(np.uint32)),
                     "native rest differs from its prepared control basis.")
            _require(model, bone.inherit_scale == "FULL" and bone.use_inherit_rotation and bone.use_local_location,
                     "native bone inheritance differs from the prepared direct rig.")
            pose.rotation_mode = "QUATERNION"
            for prop in WIDTHS:
                setattr(pose, prop, rig["restLocal"][joint][REST_PROPERTIES[prop]])
            for target in (bone, pose):
                model._set_prop(target, "mt_node_index", node)
                model._set_prop(target, "mt_joint_index", joint)
                model._set_prop(target, "mt_name", str(ctx.manifest["nodes"][node].get("name") or ""))
            model._set_prop(bone, "mt_extras", ctx.manifest["nodes"][node].get("extras"))
            ctx.direct_node_owners.setdefault(node, []).append(bone)
        model._set_prop(owner, "mt_name", str(skin.get("name") or ""))
        model._set_prop(owner, "mt_skin_index", skin_index)
        model._set_prop(owner, "mt_bind", "directPoseChannels")
        model._set_prop(owner, "mt_bind_matrices", skin.get("inverseBinds"))
        model._set_prop(owner, "mt_extras", skin.get("extras"))
        ctx.armatures[skin_index] = (owner, names)


def _make_objects(model, ctx):
    sources = direct_rig_hierarchy.create(model, ctx, ctx.manifest["directRigs"])
    for index, entry in enumerate(ctx.manifest["nodes"]):
        owners = list(ctx.direct_node_owners.get(index) or [])
        source = sources.get(index)
        if source is not None:
            owners.insert(0, source[0])
        primitives = []
        if entry.get("mesh") is not None:
            mesh_index = entry["mesh"]
            for primitive_index in range(len(ctx.manifest["meshes"][mesh_index]["primitives"])):
                geometry = ctx.geometry[(mesh_index, primitive_index)]
                name = str(entry.get("name") or geometry.mesh.name)
                obj = bpy.data.objects.new(model._clip_name(name + ".%03d" % primitive_index), geometry.mesh)
                bpy.context.scene.collection.objects.link(obj)
                obj.parent = ctx.root
                if source is not None:
                    source[0]["mt_mesh_%04d" % primitive_index] = obj
                    obj["mt_source_node"] = source[0]
                obj["mt_source_rig"] = ctx.armatures[entry["skin"]][0]
                for prop, value in (("mt_name", name), ("mt_node_index", index),
                                    ("mt_mesh_index", mesh_index), ("mt_primitive_index", primitive_index)):
                    model._set_prop(obj, prop, value)
                owners.append(obj)
                primitives.append(obj)
                ctx.primitive_objects.append((index, mesh_index, primitive_index, obj))
        ctx.direct_node_owners[index] = owners or [ctx.root]
        record = model._NodeRecord(index, entry, (owners or [ctx.root])[0],
                                   source[1] if source is not None else Matrix.Identity(4), Matrix.Identity(4))
        record.owned = ([source[0]] if source is not None else []) + primitives
        ctx.nodes.append(record)
    direct_rig_hierarchy.link_rigs(model, ctx, sources, ctx.manifest["directRigs"])


def _curve(container, path, component, channel, group):
    curve = container.fcurves.new(data_path=path, index=component, group_name=group)
    frames, values = channel["frames"], channel["values"][:, component]
    curve.keyframe_points.add(len(frames))
    curve.keyframe_points.foreach_set("co", np.column_stack((frames, values)).astype(np.float32).ravel())
    for index, key in enumerate(curve.keyframe_points):
        key.interpolation = channel["modes"][index] if index < len(channel["modes"]) else "CONSTANT"
        key.handle_left_type = key.handle_right_type = "FREE"
    if "left_frames" in channel:
        curve.keyframe_points.foreach_set("handle_left", np.column_stack(
            (channel["left_frames"], channel["left_values"][:, component])).astype(np.float32).ravel())
        curve.keyframe_points.foreach_set("handle_right", np.column_stack(
            (channel["right_frames"], channel["right_values"][:, component])).astype(np.float32).ravel())
    curve.extrapolation = "CONSTANT"
    curve.update()


def _pose_curves(bag, owner, names, rig, channels, animated):
    """Keep moving channels under their bones and put fixed clip values in one collapsed group."""
    def write(channel, group):
        bone = owner.pose.bones[names[channel["joint"]]]
        prop = channel["property"]
        for component in range(WIDTHS[prop]):
            _curve(bag, bone.path_from_id(prop), component, channel, group)

    fixed = []
    present = set()
    for channel in channels:
        joint, prop = channel["joint"], channel["property"]
        present.add((joint, prop))
        if len(channel["frames"]) == 1:
            fixed.append(channel)
        else:
            write(channel, names[joint])
    for joint, prop in sorted(animated - present):
        values = rig["restLocal"][joint][REST_PROPERTIES[prop]]
        fixed.append({"joint": joint, "property": prop, "frames": np.array([0], dtype=np.float32),
                      "values": np.array([values], dtype=np.float32), "modes": []})
    if fixed:
        group = bag.groups.new(name="Static pose")
        for channel in fixed:
            write(channel, group.name)
        group.show_expanded = group.show_expanded_graph = False


def _make_actions(model, ctx, plans):
    first = plans[0]["clips"][0]["source"]["sourceIndex"]
    for plan in plans:
        rig = plan["source"]
        owner, names = ctx.armatures[rig["skin"]]
        animated = {(c["joint"], c["property"]) for clip in plan["clips"] for c in clip["channels"]}
        for clip in plan["clips"]:
            source = clip["source"]
            action = bpy.data.actions.new(source["name"] or ("Animation %d" % source["sourceIndex"]))
            action.use_fake_user = True
            slot = action.slots.new(id_type="OBJECT", name=owner.name)
            bag = action.layers.new(name="Pose").strips.new(type="KEYFRAME").channelbag(slot, ensure=True)
            action.use_frame_range = True
            action.frame_start = 0
            action.frame_end = max(1.0, source["durationSeconds"] * model.ANIMATION_FPS)
            _pose_curves(bag, owner, names, rig, clip["channels"], animated)
            model._set_prop(action, "mt_name", source["name"])
            model._set_prop(action, "mt_animation_index", source["sourceIndex"])
            model._set_prop(action, "mt_skin_index", rig["skin"])
            model._set_prop(action, "mt_duration_seconds", source["durationSeconds"])
            model._animation_stash(owner, action, slot, source["sourceIndex"] == first)
    scene = bpy.context.scene
    scene.render.fps, scene.render.fps_base = model.ANIMATION_FPS, 1.0
    scene.frame_start = 0
    scene.frame_end = max(1, math.ceil(max(c["source"]["durationSeconds"] for c in plans[0]["clips"]) * model.ANIMATION_FPS))
    model._set_prop(scene, "mt_animation_fps", model.ANIMATION_FPS)
    model._set_prop(scene, "mt_active_animation_index", first)
    scene.frame_set(0)
    bpy.context.view_layer.update()


def build(model, ctx):
    plans = prepare(model, ctx)
    model._clear_scene()
    model._apply_scene_settings(ctx.manifest)
    ctx.root = model._make_root(ctx.manifest)
    ctx.images = model._load_images(ctx)
    model._make_materials(ctx)
    model._make_meshes(ctx)
    _make_armatures(model, ctx, plans)
    _make_objects(model, ctx)
    model._bind_all(ctx)
    model._attach_native_states(ctx)
    model._apply_document_metadata(ctx)
    model._set_prop(bpy.context.scene, "mt_animation_sources", ctx.manifest.get("animationSources"))
    model._set_prop(bpy.context.scene, "mt_direct_source_nodes", ctx.manifest["nodes"])
    model._set_prop(bpy.context.scene, "mt_package_type", PACKAGE_TYPE)
    _make_actions(model, ctx, plans)
