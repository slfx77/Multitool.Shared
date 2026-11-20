# SPDX-License-Identifier: 0BSD
"""Actions for the Multitool Blender importer."""

import math
import numpy as np
import bpy

from .animation_keys import _animation_coordinates, _animation_morph_defaults
from .contract import ANIMATION_FPS, F32, PackageError, _construction_version
from .scene_nodes import _matrix_keys_location
from .transforms import _clip_name
from .values import _set_prop


def _animation_fcurve(container, path, index, channel, component):
    """Write one native scalar FCurve with held extrapolation and free cubic handles in frame units."""
    curve = container.fcurves.new(data_path=path, index=index)
    curve.extrapolation = "CONSTANT"
    points, left, right = _animation_coordinates(channel, component)
    curve.keyframe_points.add(count=len(points))
    curve.keyframe_points.foreach_set("co", points.ravel())
    modes = {"Step": "CONSTANT", "Linear": "LINEAR", "CubicSpline": "BEZIER"}
    segments = channel.get("segmentInterpolations")
    for index, key in enumerate(curve.keyframe_points):
        mode = segments[index] if segments is not None and index < len(segments) else channel["interpolation"]
        key.interpolation = modes[mode]
        if left is not None:
            key.handle_left_type = "FREE"
            key.handle_right_type = "FREE"
    if left is not None:
        curve.keyframe_points.foreach_set("handle_left", left.ravel())
        curve.keyframe_points.foreach_set("handle_right", right.ravel())
    # The admitted times are already strictly sorted and cubic handles are FREE.
    # FCurve.update() deduplicates nearby keys and recalculates handles, erasing
    # adjacent-Float32 boundary pairs and changing their neighboring cubics.
    # Preserve the explicitly supplied coordinates for evaluation and storage.
    return curve


def _animation_parent_inverse_rest(obj):
    """The object's actual static matrix_parent_inverse as the 16 rest components, in the channels' flat order.

    The flat order is the manifest's row-major row-vector order, which is Blender's column-major storage of the
    column-vector matrix (component i is row i % 4, column i // 4). A TRS node's and a camera-facing controller's parent
    inverse is identity and any other v4 matrix node's is its local matrix (a camera-facing parent's pivot or residual
    lives on its pivot empty), so the values match the previous identity / localMatrix rests; keying the stored value
    keeps that true for any structure.
    """
    matrix = obj.matrix_parent_inverse
    return tuple(float(matrix[row][column]) for column in range(4) for row in range(4))


def _animation_rest_curve(container, path, index, value):
    """Restore an unanimated component explicitly so selecting another clip cannot carry forward a prior value."""
    channel = {"times": np.array([0], dtype=F32), "values": np.array([value], dtype=F32),
               "width": 1, "interpolation": "Step"}
    _animation_fcurve(container, path, index, channel, 0)


def _animation_action(owner, id_type, clip, node_index=None, primitive_index=None, material_index=None, variant=None):
    """Create one persistent Blender 5 slotted action for an exact source owner and clip identity."""
    name = ("mt_clip_%04d_material_%04d_%s_%s" % (clip["sourceIndex"], material_index, variant[0], variant[1])
            if material_index is not None else "mt_clip_%04d_node_%04d" % (clip["sourceIndex"], node_index))
    if primitive_index is not None:
        name += "_primitive_%04d" % primitive_index
    action = bpy.data.actions.new(name=_clip_name(name + ":" + str(clip["source"].get("name") or "")))
    action.use_fake_user = True
    slot = action.slots.new(id_type=id_type, name=name)
    layer = action.layers.new(name="Source clip")
    strip = layer.strips.new(type="KEYFRAME")
    container = strip.channelbag(slot, ensure=True)
    action.use_frame_range = True
    action.frame_start = 0
    action.frame_end = max(1.0, clip["duration"] * ANIMATION_FPS)
    _set_prop(action, "mt_animation_index", clip["sourceIndex"])
    _set_prop(action, "mt_node_index", node_index)
    _set_prop(action, "mt_primitive_index", primitive_index)
    _set_prop(action, "mt_material_index", material_index)
    if variant is not None:
        _set_prop(action, "mt_vertex_color_variant", {"domain": variant[0], "storage": variant[1]})
    _set_prop(action, "mt_name", str(clip["source"].get("name") or ""))
    _set_prop(action, "mt_duration_seconds", clip["duration"])
    # The full source declaration is stored once on the scene, indexed by
    # mt_animation_index; duplicating it per node/primitive defeats its budget.
    return action, slot, container


def _animation_stash(owner, action, slot, active):
    """Persist each clip on a muted NLA track; activate only the globally first packaged clip."""
    data = owner.animation_data_create()
    track = data.nla_tracks.new()
    track.name = action.name
    track.mute = True
    strip = track.strips.new(action.name, 0, action)
    strip.action_slot = slot
    strip.action_frame_start = 0
    strip.action_frame_end = action.frame_end
    strip.frame_start = 0
    strip.frame_end = action.frame_end
    strip.extrapolation = "NOTHING"
    strip.blend_type = "REPLACE"
    if active:
        data.action = action
        data.action_slot = slot


def _animation_morph_owners(ctx):
    """Isolate shape-key datablocks before animation and apply exact per-node rest overrides to every primitive."""
    targeted = {channel["node"] for clip in ctx.animations for channel in clip["channels"]
                if channel["property"] == "MorphWeights"}
    result = {}
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        if obj.data.shape_keys is None:
            continue
        if node_index not in targeted and ctx.nodes[node_index].entry.get("morphWeights") is None:
            continue
        defaults, _ = _animation_morph_defaults(ctx.manifest, node_index)
        original_key = obj.data.shape_keys
        if obj.data.users > 1:
            obj.data = obj.data.copy()
            if obj.data.shape_keys is original_key:
                raise PackageError("Copying an animated mesh failed to isolate its shape-key datablock.")
        key = obj.data.shape_keys
        if len(key.key_blocks) != len(defaults) + 1:
            raise PackageError("An animated primitive's shape-key indices differ from its source target indices.")
        for index, value in enumerate(defaults):
            block = key.key_blocks[index + 1]
            block.slider_min = min(0.0, value)
            block.slider_max = max(1.0, value)
            block.value = value
        _set_prop(key, "mt_node_index", node_index)
        _set_prop(key, "mt_morph_weights", defaults)
        if node_index in targeted:
            result.setdefault(node_index, []).append((primitive_index, key, defaults))
    return result


def _animation_driver(owner, path, variables, expression):
    """A persistent simple-expression driver: no handlers, Python namespace, timers or playback script."""
    driver = owner.driver_add(path).driver
    driver.type = "SCRIPTED"
    for name, target, data_path in variables:
        variable = driver.variables.new()
        variable.name = name
        variable.type = "SINGLE_PROP"
        variable.targets[0].id = target
        variable.targets[0].data_path = data_path
    driver.expression = expression


def _animation_visibility_rest(entry):
    """Read authored local rest, retaining visible as the backward-compatible omitted default."""
    visible = entry.get("visible", True)
    if not isinstance(visible, bool):
        raise PackageError("Node rest visibility must be a boolean.")
    return 1.0 if visible else 0.0


def _animation_visibility_owners(ctx):
    """Keep local visibility on controllers and propagate an O(nodes) inherited product to geometry only."""
    targeted = {channel["node"] for clip in ctx.animations for channel in clip["channels"]
                if channel["property"] == "NodeVisibility"}
    if not targeted and not any(_animation_visibility_rest(record.entry) == 0 for record in ctx.nodes):
        return targeted
    for record in ctx.nodes:
        record.object["mt_visibility"] = _animation_visibility_rest(record.entry)
        record.object["mt_effective_visibility"] = 1.0
    for record in ctx.nodes:
        variables = [("own", record.object, '["mt_visibility"]')]
        parent = record.entry.get("parent")
        if parent is not None:
            variables.append(("parent", ctx.nodes[int(parent)].object, '["mt_effective_visibility"]'))
        _animation_driver(record.object, '["mt_effective_visibility"]', variables,
                          "own*parent" if parent is not None else "own")
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        record = ctx.nodes[node_index]
        if obj is record.object:
            raise PackageError("Animated visibility geometry must be separate from its transform controller.")
        primitive = ctx.manifest["meshes"][mesh_index]["primitives"][primitive_index]
        material_index = primitive.get("material")
        material = {} if material_index is None else ctx.manifest["materials"][int(material_index)]
        never_drawn = (primitive.get("purpose") == "NoDraw" or record.entry.get("role") == "NoDraw"
                       or (material.get("renderState") or {}).get("cull") == "FrontAndBack")
        for path in ("hide_render", "hide_viewport"):
            hidden = bool(getattr(obj, path)) or never_drawn
            _animation_driver(obj, path, [("visible", record.object, '["mt_effective_visibility"]')],
                              "1" if hidden else "visible<0.5")
        _set_prop(obj, "mt_visibility_node_index", node_index)
    return targeted


def _animation_material_actions(ctx, first_clip):
    """Fan out exact source property identities across every material's actual vertex-color variants."""
    for material_index, targets in ctx.property_targets.items():
        for variant in ctx.material_keys[material_index]:
            material = ctx.materials[material_index, variant]
            owner = material.node_tree
            bindings = ctx.property_bindings[material_index, variant]
            missing = targets.difference(bindings)
            if missing:
                raise PackageError("Material %d has no native binding for source properties %s."
                                   % (material_index, sorted(missing)))
            _set_prop(owner, "mt_material_index", material_index)
            _set_prop(owner, "mt_vertex_color_variant", {"domain": variant[0], "storage": variant[1]})
            for clip in ctx.animations:
                channels = [channel for channel in clip["channels"] if channel["target"] is not None
                            and channel["property"] != "NodeVisibility" and channel["target"][1] == material_index]
                action, slot, container = _animation_action(owner, "NODETREE", clip,
                                                             material_index=material_index, variant=variant)
                animated = set()
                for channel in channels:
                    kind, _, layer = channel["target"]
                    destinations = bindings[kind, layer]
                    if len(destinations) != channel["width"]:
                        raise PackageError("A native material binding differs from its original component domain.")
                    for component, (path, index, _) in enumerate(destinations):
                        _animation_fcurve(container, path, index, channel, component)
                        animated.add((path, index))
                rests = []
                for kind, layer in sorted(targets):
                    for component, (path, index, value) in enumerate(bindings[kind, layer]):
                        if (path, index) not in animated:
                            _animation_rest_curve(container, path, index, value)
                            rests.append({"dataPath": path, "component": index, "restValue": value,
                                          "target": {"kind": kind, "index": material_index, "layerIndex": layer},
                                          "sourceComponent": component})
                _set_prop(action, "mt_animation_channels", [channel["source"] for channel in channels])
                _set_prop(action, "mt_animation_rest_components", rests)
                _animation_stash(owner, action, slot, clip["sourceIndex"] == first_clip)


def _make_animations(ctx):
    """Create per-owner native actions after static objects exist, preserving source clip and target identity."""
    visibility_nodes = _animation_visibility_owners(ctx)
    if not ctx.animations:
        return
    scene = bpy.context.scene
    scene.render.fps = ANIMATION_FPS
    scene.render.fps_base = 1.0
    first_clip = ctx.animations[0]["sourceIndex"]
    morph_owners = _animation_morph_owners(ctx)
    euler_nodes = {channel["node"] for clip in ctx.animations for channel in clip["channels"]
                   if channel["property"] == "EulerRotation"}
    object_channels = [channel for clip in ctx.animations for channel in clip["channels"]
                       if channel["target"] is None or channel["property"] == "NodeVisibility"]
    global_owners = dict.fromkeys((channel["node"], channel["property"] == "MorphWeights")
                                 for channel in object_channels)
    # A camera-facing node without authored TRS keeps its decomposed controller; its admitted complete-matrix channels
    # (every key on the rest basis) key only the location, from lanes M41..M43, and keep the ordinary TRS rests.
    location_matrices = {index for index, record in enumerate(ctx.nodes) if _matrix_keys_location(record.entry)}
    rests = {}
    for node_index in {channel["node"] for channel in object_channels
                       if channel["target"] is None and channel["property"] != "MorphWeights"}:
        obj = ctx.nodes[node_index].object
        if node_index in euler_nodes:
            rest_rotation = tuple(obj.rotation_quaternion.to_euler("XYZ"))
            obj.rotation_mode = "XYZ"
            obj.rotation_euler = rest_rotation
            rotation_path = "rotation_euler"
        else:
            rest_rotation = tuple(obj.rotation_quaternion)
            obj.rotation_mode = "QUATERNION"
            rotation_path = "rotation_quaternion"
        rests[node_index] = {"location": tuple(obj.location), "scale": tuple(obj.scale), rotation_path: rest_rotation,
                             "matrix_parent_inverse": _animation_parent_inverse_rest(obj)}
    for node_index in visibility_nodes:
        rests.setdefault(node_index, {})['["mt_visibility"]'] = (_animation_visibility_rest(ctx.nodes[node_index].entry),)
    for clip in ctx.animations:
        groups = {owner: [] for owner in global_owners}
        for channel in clip["channels"]:
            if channel["target"] is not None and channel["property"] != "NodeVisibility":
                continue
            groups.setdefault((channel["node"], channel["property"] == "MorphWeights"), []).append(channel)
        for (node_index, morph), channels in groups.items():
            owners = morph_owners.get(node_index, []) if morph else [(None, ctx.nodes[node_index].object, rests[node_index])]
            if not owners:
                raise PackageError("An animated morph node has no corresponding primitive shape-key owners.")
            for primitive_index, owner, defaults in owners:
                if (not morph and node_index not in location_matrices
                        and any(channel["property"] == "LocalMatrix" for channel in channels)):
                    rotation_path = "rotation_euler" if node_index in euler_nodes else "rotation_quaternion"
                    defaults = {"location": (0, 0, 0), "scale": (1, 1, 1),
                                rotation_path: (0, 0, 0) if node_index in euler_nodes else (1, 0, 0, 0),
                                "matrix_parent_inverse": defaults["matrix_parent_inverse"]}
                    if node_index in visibility_nodes:
                        defaults['["mt_visibility"]'] = (_animation_visibility_rest(ctx.nodes[node_index].entry),)
                action, slot, container = _animation_action(owner, "KEY" if morph else "OBJECT", clip, node_index, primitive_index)
                animated = set()
                for channel in channels:
                    lowered = not morph and channel["property"] == "LocalMatrix" and node_index in location_matrices
                    for component in (12, 13, 14) if lowered else range(channel["width"]):
                        index = channel["offset"] + component
                        if lowered:
                            path, array_index = "location", component - 12
                        elif morph:
                            block = owner.key_blocks[index + 1]
                            path = block.path_from_id("value")
                            point_arrays = _animation_coordinates(channel, component)
                            low = min(float(array[:, 1].min()) for array in point_arrays if array is not None)
                            high = max(float(array[:, 1].max()) for array in point_arrays if array is not None)
                            block.slider_min = min(block.slider_min, low)
                            block.slider_max = max(block.slider_max, high)
                            array_index = 0
                        else:
                            path = {"Translation": "location", "Scale": "scale", "EulerRotation": "rotation_euler",
                                    "Rotation": "rotation_quaternion", "LocalMatrix": "matrix_parent_inverse",
                                    "PostTransform": "matrix_parent_inverse", "NodeVisibility": '["mt_visibility"]'}[channel["property"]]
                            array_index = (1, 2, 3, 0)[component] if channel["property"] == "Rotation" else index
                        _animation_fcurve(container, path, array_index, channel, component)
                        animated.add((path, array_index))
                if morph:
                    remaining = [(owner.key_blocks[index + 1].path_from_id("value"), 0, value)
                                 for index, value in enumerate(defaults)]
                else:
                    remaining = [(path, index, value) for path, vector in defaults.items() for index, value in enumerate(vector)]
                rest_components = []
                for path, index, value in remaining:
                    if (path, index) not in animated:
                        _animation_rest_curve(container, path, index, value)
                        rest_components.append({"dataPath": path, "component": index, "restValue": value})
                _set_prop(action, "mt_animation_channels", [channel["source"] for channel in channels])
                _set_prop(action, "mt_animation_rest_components", rest_components)
                _animation_stash(owner, action, slot, clip["sourceIndex"] == first_clip)
    _animation_material_actions(ctx, first_clip)
    scene.frame_start = 0
    scene.frame_end = max(1, math.ceil(max(clip["duration"] for clip in ctx.animations) * ANIMATION_FPS))
    _set_prop(scene, "mt_animation_fps", ANIMATION_FPS)
    _set_prop(scene, "mt_active_animation_index", first_clip)
    if _construction_version(ctx.manifest) not in (12, 13, 14, 15, 16, 17):
        _set_prop(scene, "mt_animation_sources", [
            {"sourceIndex": clip["sourceIndex"], "name": clip["source"].get("name"),
             "durationSeconds": clip["duration"], "metadata": clip["source"].get("metadata"),
             "extras": clip["source"].get("extras")} for clip in ctx.animations])
    scene.frame_set(0)
