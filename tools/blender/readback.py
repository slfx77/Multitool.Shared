# SPDX-License-Identifier: 0BSD
"""Deterministic readback of a .blend (or an imported GLB) for the Media.Blender hops D and F.

Run inside Blender 5.0 or newer:

    blender --background --factory-startup --python-exit-code 1 --python tools/blender/readback.py -- \\
        (--blend <file.blend> | --import-glb <file.glb>) --out <dump.json> [options]

or with the .blend on Blender's own command line::

    blender --background <file.blend> --python tools/blender/readback.py -- --out <dump.json>

in which case the already loaded file is read.

The dump follows the schema ``multitool.blender-readback/1``. Every list is sorted by ordinal name (Python's
default code-point ordering), every scalar is Blender's stored value, and every bulk array is reported as
the SHA-256 of its little-endian packed bytes plus its element count. ``--include-values`` embeds the arrays
themselves for tolerance comparisons, such as the 0.1 degree custom-normal tolerance, which the caller
applies; this script never rounds. Nothing is written back to the .blend.

Animation: every action with its slots, layers and strips (layer and strip settings as every scalar RNA property the
running Blender exposes, so a version that adds or drops one changes the dump instead of failing it; Blender 5.1's
``ActionLayer`` has no ``influence``), each F-curve's keys, and ``animation_data`` for every ID that has one: objects,
materials and their node trees, meshes, armatures, cameras, lights, worlds and their node trees, scenes, shape-key
blocks, node groups, textures, curves, lattices, metaballs and speakers (the active action and slot, every scalar
AnimData setting, NLA tracks and strips, drivers with their variables and validity). Each shape-key block also records
``value_path``, its own ``path_from_id("value")``, so a caller never re-derives Blender's name escaping. With ``--include-values`` an F-curve also carries its handles, per-key interpolation and handle types,
and ``evaluated``: ``FCurve.evaluate`` at every key, at one, two and three quarters of every key interval and one frame
beyond each end, each frame rounded to Float32 first so the recorded frame is the one Blender evaluated.

Exit codes: 0 success; 2 usage or Blender version failure; 3 an ``--expect-*`` assertion failed (the dump is
still written first); 1 any unhandled error (Blender's ``--python-exit-code``).

Only the standard library plus bpy, mathutils and addon_utils are used. The Blender version gate in ``main``
runs before any other bpy use; nothing here asserts, because ``-O`` strips assertions.
"""

import argparse
import array
import base64
import hashlib
import json
import os
import runpy
import struct
import sys
import zipfile
from collections import Counter

SCHEMA = "multitool.blender-readback/1"
MINIMUM_BLENDER = (5, 0, 0)
DEFAULT_TOLERANCE = 1e-6
UPSTREAM_SEARCH_DEPTH = 8
SOURCE_CARRIER_MAXIMUM_BYTES = 128 * 1024 * 1024
SOURCE_CARRIER_MAXIMUM_JSON_BYTES = 4 * 1024 * 1024
SOURCE_CARRIER_MAXIMUM_ENTRIES = 16384
SOURCE_CARRIER_MAXIMUM_CHUNKS = 16384
SOURCE_CARRIER_MAXIMUM_VALUES = 1048576

# Attribute data types that foreach_get can fill into a typed array: (RNA property, array typecode, components).
_FOREACH_ATTRIBUTE_LAYOUTS = {
    "FLOAT": ("value", "f", 1),
    "INT": ("value", "i", 1),
    "FLOAT_VECTOR": ("vector", "f", 3),
    "FLOAT_COLOR": ("color", "f", 4),
    "BYTE_COLOR": ("color_srgb", "f", 4),
    "FLOAT2": ("vector", "f", 2),
    "INT32_2D": ("value", "i", 2),
    "QUATERNION": ("value", "f", 4),
    "FLOAT4X4": ("value", "f", 16),
}

# Constraint fields worth reporting for the billboard constraints import_model.py creates (use_offset: the anchor's
# COPY_LOCATION; the custom-space object is reported by name beside the target).
_CONSTRAINT_FIELDS = (
    "subtarget", "track_axis", "up_axis", "lock_axis", "use_target_z",
    "use_x", "use_y", "use_z", "invert_x", "invert_y", "invert_z",
    "mix_mode", "target_space", "owner_space", "use_offset",
)


def _sha256(data):
    return hashlib.sha256(data).hexdigest()


def _packed_bytes(typecode, values):
    packed = array.array(typecode, values)
    if sys.byteorder != "little":
        packed.byteswap()
    return packed.tobytes()


def _typed_buffer(typecode, count):
    zero = 0.0 if typecode in ("f", "d") else 0
    return array.array(typecode, [zero]) * count


def _bulk(collection, attribute, typecode, components, include_values):
    """Report one foreach_get-able property as count, SHA-256 and optionally the flat values."""
    count = len(collection)
    buffer = _typed_buffer(typecode, count * components)
    if count > 0:
        collection.foreach_get(attribute, buffer)
    entry = {"count": count, "components": components, "sha256": _sha256(_packed_bytes(typecode, buffer))}
    if include_values:
        entry["values"] = [float(v) if typecode == "f" else int(v) for v in buffer]
    return entry


def _bulk_list(values, typecode, components, include_values):
    """Report values gathered by a Python loop (bool, int8 and other non-foreach properties)."""
    entry = {
        "count": len(values) // components if components else len(values),
        "components": components,
        "sha256": _sha256(_packed_bytes(typecode, values)),
    }
    if include_values:
        entry["values"] = list(values)
    return entry


def _vector(value):
    return [float(component) for component in value]


def _matrix(value):
    return [[float(value[row][column]) for column in range(4)] for row in range(4)]


def _property_value(value):
    if value is None or isinstance(value, (bool, int, float, str)):
        return value
    if hasattr(value, "to_dict"):
        converted = value.to_dict()
        return {key: _property_value(converted[key]) for key in sorted(converted)}
    if hasattr(value, "to_list"):
        return [_property_value(item) for item in value.to_list()]
    if isinstance(value, (bytes, bytearray)):
        return {"bytes_sha256": _sha256(bytes(value)), "length": len(value)}
    try:
        return [_property_value(item) for item in value]
    except TypeError:
        return repr(value)


def _custom_properties(id_block):
    return {key: _property_value(id_block[key]) for key in sorted(id_block.keys()) if key.startswith("mt_")}


def _socket_default(socket):
    if not hasattr(socket, "default_value"):
        return None
    value = socket.default_value
    if isinstance(value, (bool, int, float, str)):
        return value
    try:
        return [float(component) for component in value]
    except TypeError:
        return repr(value)


def _dump_modifier(modifier):
    entry = {"name": modifier.name, "type": modifier.type, "show_viewport": modifier.show_viewport,
             "show_render": modifier.show_render}
    target = getattr(modifier, "object", None)
    entry["object"] = target.name if target is not None else None
    if modifier.type == "ARMATURE":
        entry["use_vertex_groups"] = modifier.use_vertex_groups
        entry["use_bone_envelopes"] = modifier.use_bone_envelopes
        entry["use_deform_preserve_volume"] = modifier.use_deform_preserve_volume
    return entry


def _dump_constraint(constraint):
    entry = {"name": constraint.name, "type": constraint.type, "mute": constraint.mute,
             "influence": float(constraint.influence)}
    target = getattr(constraint, "target", None)
    entry["target"] = target.name if target is not None else None
    space_object = getattr(constraint, "space_object", None)
    entry["space_object"] = space_object.name if space_object is not None else None
    for field in _CONSTRAINT_FIELDS:
        if hasattr(constraint, field):
            entry[field] = _property_value(getattr(constraint, field))
    return entry


def _vertex_group_weights(obj, include_values):
    """Per-group (vertex index, weight) pairs read from the mesh's deform layer, sorted by group index."""
    if obj.type != "MESH" or len(obj.vertex_groups) == 0:
        return []
    indices = {group.index: array.array("i") for group in obj.vertex_groups}
    weights = {group.index: array.array("f") for group in obj.vertex_groups}
    for vertex in obj.data.vertices:
        for element in vertex.groups:
            if element.group in indices:
                indices[element.group].append(vertex.index)
                weights[element.group].append(element.weight)
    groups = []
    for group in sorted(obj.vertex_groups, key=lambda g: g.index):
        entry = {
            "name": group.name,
            "index": group.index,
            "lock_weight": group.lock_weight,
            "count": len(indices[group.index]),
            "sha256": _sha256(_packed_bytes("i", indices[group.index]) + _packed_bytes("f", weights[group.index])),
        }
        if include_values:
            entry["vertices"] = list(indices[group.index])
            entry["weights"] = [float(w) for w in weights[group.index]]
        groups.append(entry)
    return groups


def _dump_object(obj, include_values):
    data = obj.data
    return {
        "name": obj.name,
        "type": obj.type,
        "data": data.name if data is not None else None,
        "parent": obj.parent.name if obj.parent is not None else None,
        "parent_type": obj.parent_type,
        "parent_bone": obj.parent_bone,
        "matrix_local": _matrix(obj.matrix_local),
        "matrix_parent_inverse": _matrix(obj.matrix_parent_inverse),
        "matrix_world": _matrix(obj.matrix_world),
        "location": _vector(obj.location),
        "rotation_mode": obj.rotation_mode,
        "scale": _vector(obj.scale),
        "hide_viewport": obj.hide_viewport,
        "hide_render": obj.hide_render,
        "hide_select": obj.hide_select,
        "empty_display_type": obj.empty_display_type if obj.type == "EMPTY" else None,
        "collections": sorted(collection.name for collection in obj.users_collection),
        "material_slots": [slot.material.name if slot.material is not None else None for slot in obj.material_slots],
        "modifiers": [_dump_modifier(modifier) for modifier in obj.modifiers],
        "constraints": [_dump_constraint(constraint) for constraint in obj.constraints],
        "vertex_groups": _vertex_group_weights(obj, include_values),
        "properties": _custom_properties(obj),
    }


def _dump_attribute(attribute, include_values):
    entry = {
        "name": attribute.name,
        "domain": attribute.domain,
        "data_type": attribute.data_type,
        "is_internal": attribute.is_internal,
        "is_required": attribute.is_required,
    }
    layout = _FOREACH_ATTRIBUTE_LAYOUTS.get(attribute.data_type)
    if layout is not None:
        rna_property, typecode, components = layout
        entry["values"] = _bulk(attribute.data, rna_property, typecode, components, include_values)
    elif attribute.data_type == "BOOLEAN":
        entry["values"] = _bulk_list([1 if item.value else 0 for item in attribute.data], "b", 1, include_values)
    elif attribute.data_type == "INT8":
        entry["values"] = _bulk_list([int(item.value) for item in attribute.data], "b", 1, include_values)
    elif attribute.data_type == "STRING":
        joined = "\0".join(item.value for item in attribute.data).encode("utf-8")
        entry["values"] = {"count": len(attribute.data), "components": 1, "sha256": _sha256(joined)}
    else:
        entry["values"] = {"count": len(attribute.data), "components": None, "sha256": None,
                           "unsupported_data_type": attribute.data_type}
    return entry


def _dump_shape_keys(mesh, include_values):
    key = mesh.shape_keys
    if key is None:
        return None
    blocks = []
    for index, block in enumerate(key.key_blocks):
        blocks.append({
            "index": index,
            "name": block.name,
            "relative_key": block.relative_key.name if block.relative_key is not None else None,
            "value": float(block.value),
            "mute": block.mute,
            "slider_min": float(block.slider_min),
            "slider_max": float(block.slider_max),
            "vertex_group": block.vertex_group,
            "interpolation": block.interpolation,
            "value_path": block.path_from_id("value"),
            "coordinates": _bulk(block.data, "co", "f", 3, include_values),
        })
    return {
        "name": key.name,
        "use_relative": key.use_relative,
        "reference_key": key.reference_key.name if key.reference_key is not None else None,
        "eval_time": float(key.eval_time),
        "key_blocks": blocks,
        "properties": _custom_properties(key),
    }


def _dump_mesh(mesh, include_values, object_names):
    polygon_sizes = _typed_buffer("i", len(mesh.polygons))
    if len(mesh.polygons) > 0:
        mesh.polygons.foreach_get("loop_total", polygon_sizes)
    histogram = Counter(int(size) for size in polygon_sizes)
    uv_maps = []
    for layer in sorted(mesh.uv_layers, key=lambda item: item.name):
        uv_maps.append({
            "name": layer.name,
            "active": layer.active,
            "active_render": layer.active_render,
            "values": _bulk(layer.uv, "vector", "f", 2, include_values),
        })
    colors = []
    for attribute in sorted(mesh.color_attributes, key=lambda item: item.name):
        rna_property = "color_srgb" if attribute.data_type == "BYTE_COLOR" else "color"
        colors.append({
            "name": attribute.name,
            "domain": attribute.domain,
            "data_type": attribute.data_type,
            "source_property": rna_property,
            "values": _bulk(attribute.data, rna_property, "f", 4, include_values),
        })
    active_color = mesh.color_attributes.active_color
    render_color = mesh.color_attributes.render_color_index
    return {
        "name": mesh.name,
        "users": mesh.users,
        "objects": sorted(object_names),
        "vertex_count": len(mesh.vertices),
        "edge_count": len(mesh.edges),
        "loop_count": len(mesh.loops),
        "polygon_count": len(mesh.polygons),
        "polygon_size_histogram": [[size, histogram[size]] for size in sorted(histogram)],
        "positions": _bulk(mesh.vertices, "co", "f", 3, include_values),
        "loop_vertex_indices": _bulk(mesh.loops, "vertex_index", "i", 1, include_values),
        "polygon_loop_starts": _bulk(mesh.polygons, "loop_start", "i", 1, include_values),
        "polygon_loop_totals": _bulk_list(polygon_sizes, "i", 1, include_values),
        "polygon_material_indices": _bulk(mesh.polygons, "material_index", "i", 1, include_values),
        "polygon_use_smooth": _bulk_list([1 if polygon.use_smooth else 0 for polygon in mesh.polygons], "b", 1,
                                         include_values),
        "uv_maps": uv_maps,
        "color_attributes": colors,
        "active_color_attribute": active_color.name if active_color is not None else None,
        "render_color_index": render_color,
        "custom_normals": {
            "has_custom_normals": mesh.has_custom_normals,
            "corner_normals": _bulk(mesh.corner_normals, "vector", "f", 3, include_values),
        },
        "attributes": [_dump_attribute(attribute, include_values)
                       for attribute in sorted(mesh.attributes, key=lambda item: item.name)],
        "shape_keys": _dump_shape_keys(mesh, include_values),
        "materials": [material.name if material is not None else None for material in mesh.materials],
        "properties": _custom_properties(mesh),
    }


def _dump_node(node):
    entry = {
        "name": node.name,
        "type": node.bl_idname,
        "label": node.label,
        "mute": node.mute,
        "inputs": [],
        "outputs": [socket.identifier for socket in node.outputs],
    }
    for socket in sorted(node.inputs, key=lambda item: item.identifier):
        entry["inputs"].append({
            "identifier": socket.identifier,
            "name": socket.name,
            "type": socket.type,
            "is_linked": socket.is_linked,
            "enabled": socket.enabled,
            "default_value": _socket_default(socket),
        })
    if node.bl_idname == "ShaderNodeBsdfPrincipled":
        entry["principled"] = {socket.name: _socket_default(socket) for socket in node.inputs}
    if node.bl_idname == "ShaderNodeTexImage":
        entry["image"] = node.image.name if node.image is not None else None
        entry["interpolation"] = node.interpolation
        entry["extension"] = node.extension
        entry["projection"] = node.projection
    if node.bl_idname == "ShaderNodeGroup":
        entry["node_tree"] = node.node_tree.name if node.node_tree is not None else None
    if node.bl_idname == "ShaderNodeMath":
        entry["operation"] = node.operation
        entry["use_clamp"] = node.use_clamp
    if node.bl_idname == "ShaderNodeMix":
        entry["data_type"] = node.data_type
        entry["blend_type"] = node.blend_type
        entry["clamp_factor"] = node.clamp_factor
        entry["clamp_result"] = node.clamp_result
    if node.bl_idname == "ShaderNodeAttribute":
        entry["attribute_name"] = node.attribute_name
        entry["attribute_type"] = node.attribute_type
    if node.bl_idname == "ShaderNodeUVMap":
        entry["uv_map"] = node.uv_map
    if node.bl_idname == "ShaderNodeVectorMath":
        entry["operation"] = node.operation
    return entry


def _dump_node_tree(tree):
    if tree is None:
        return None
    links = []
    for link in tree.links:
        links.append({
            "from_node": link.from_node.name,
            "from_socket": link.from_socket.identifier,
            "to_node": link.to_node.name,
            "to_socket": link.to_socket.identifier,
            "is_valid": link.is_valid,
        })
    links.sort(key=lambda item: (item["from_node"], item["from_socket"], item["to_node"], item["to_socket"]))
    output = tree.get_output_node("ALL") if hasattr(tree, "get_output_node") else None
    return {
        "name": tree.name,
        "nodes": [_dump_node(node) for node in sorted(tree.nodes, key=lambda item: item.name)],
        "links": links,
        "output_node": output.name if output is not None else None,
        "node_type_histogram": [[kind, count] for kind, count in
                                sorted(Counter(node.bl_idname for node in tree.nodes).items())],
    }


def _dump_material(material):
    return {
        "name": material.name,
        "fake_user": material.use_fake_user,
        "use_nodes": material.use_nodes,
        "surface_render_method": material.surface_render_method,
        "blend_method": getattr(material, "blend_method", None),
        "shadow_method": getattr(material, "shadow_method", None),
        "use_backface_culling": material.use_backface_culling,
        "use_backface_culling_shadow": getattr(material, "use_backface_culling_shadow", None),
        "use_transparent_shadow": getattr(material, "use_transparent_shadow", None),
        "pass_index": material.pass_index,
        "diffuse_color": _vector(material.diffuse_color),
        "node_tree": _dump_node_tree(material.node_tree if material.use_nodes else None),
        "properties": _custom_properties(material),
    }


def _dump_image(image):
    packed = image.packed_file
    return {
        "name": image.name,
        "fake_user": image.use_fake_user,
        "source": image.source,
        "file_format": image.file_format,
        "filepath_basename": os.path.basename(image.filepath_raw) if image.filepath_raw else None,
        "is_packed": packed is not None,
        "packed_length": packed.size if packed is not None else None,
        "packed_sha256": _sha256(bytes(packed.data)) if packed is not None else None,
        "colorspace": image.colorspace_settings.name,
        "alpha_mode": image.alpha_mode,
        "size": [int(image.size[0]), int(image.size[1])],
        "channels": image.channels,
        "depth": image.depth,
        "is_float": image.is_float,
        "properties": _custom_properties(image),
    }


def _dump_bone(bone, bone_type):
    axis, roll = bone_type.AxisRollFromMatrix(bone.matrix_local.to_3x3())
    return {
        "name": bone.name,
        "parent": bone.parent.name if bone.parent is not None else None,
        "head_local": _vector(bone.head_local),
        "tail_local": _vector(bone.tail_local),
        "roll": float(roll),
        "axis": _vector(axis),
        "length": float(bone.length),
        "use_connect": bone.use_connect,
        "use_deform": bone.use_deform,
        "use_inherit_rotation": bone.use_inherit_rotation,
        "inherit_scale": bone.inherit_scale,
        "use_local_location": bone.use_local_location,
        "matrix_local": _matrix(bone.matrix_local),
        "properties": _custom_properties(bone),
    }


def _dump_armature(obj, bone_type):
    armature = obj.data
    pose_bones = []
    if obj.pose is not None:
        for pose_bone in sorted(obj.pose.bones, key=lambda item: item.name):
            pose_bones.append({
                "name": pose_bone.name,
                "rotation_mode": pose_bone.rotation_mode,
                "location": _vector(pose_bone.location),
                "rotation_quaternion": _vector(pose_bone.rotation_quaternion),
                "rotation_euler": _vector(pose_bone.rotation_euler),
                "scale": _vector(pose_bone.scale),
                "matrix_basis": _matrix(pose_bone.matrix_basis),
                "properties": _custom_properties(pose_bone),
            })
    return {
        "object": obj.name,
        "name": armature.name,
        "pose_position": armature.pose_position,
        "bones": [_dump_bone(bone, bone_type) for bone in sorted(armature.bones, key=lambda item: item.name)],
        "pose_bones": pose_bones,
        "properties": _custom_properties(armature),
    }


def _dump_collection(collection):
    return {
        "name": collection.name,
        "hide_viewport": collection.hide_viewport,
        "hide_render": collection.hide_render,
        "hide_select": collection.hide_select,
        "objects": sorted(obj.name for obj in collection.objects),
        "children": sorted(child.name for child in collection.children),
        "properties": _custom_properties(collection),
    }


def _dump_layer_collection(layer_collection):
    return {
        "name": layer_collection.name,
        "exclude": layer_collection.exclude,
        "hide_viewport": layer_collection.hide_viewport,
        "holdout": layer_collection.holdout,
        "indirect_only": layer_collection.indirect_only,
        "is_visible": layer_collection.is_visible,
        "children": [_dump_layer_collection(child)
                     for child in sorted(layer_collection.children, key=lambda item: item.name)],
    }


_RNA_SCALAR_TYPES = ("BOOLEAN", "INT", "FLOAT", "STRING", "ENUM")


def _float32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def _rna_scalars(value):
    """Every scalar RNA property of ``value`` except rna_type, name-sorted (arrays as lists, flag enums sorted)."""
    result = {}
    for prop in value.bl_rna.properties:
        if prop.identifier == "rna_type" or prop.type not in _RNA_SCALAR_TYPES:
            continue
        item = getattr(value, prop.identifier)
        if prop.type == "ENUM" and prop.is_enum_flag:
            item = sorted(item)
        elif prop.type in ("BOOLEAN", "INT", "FLOAT") and getattr(prop, "array_length", 0):
            item = [float(v) if prop.type == "FLOAT" else v for v in item]
        elif prop.type == "FLOAT":
            item = float(item)
        result[prop.identifier] = item
    return dict(sorted(result.items()))


def _evaluation_frames(keys):
    """Float32 frames: every key, one to three quarters of every nonempty interval, one frame beyond each end."""
    frames = [keys[index] for index in range(0, len(keys), 2)]
    if not frames:
        return []
    wanted = [_float32(frames[0] - 1.0)]
    for index, frame in enumerate(frames):
        wanted.append(frame)
        if index + 1 < len(frames) and frames[index + 1] > frame:
            span = frames[index + 1] - frame
            wanted.extend(_float32(frame + span * quarter) for quarter in (0.25, 0.5, 0.75))
    wanted.append(_float32(frames[-1] + 1.0))
    return wanted


def _dump_fcurve(fcurve, include_values):
    keys = _typed_buffer("f", len(fcurve.keyframe_points) * 2)
    if len(fcurve.keyframe_points) > 0:
        fcurve.keyframe_points.foreach_get("co", keys)
    entry = {
        "data_path": fcurve.data_path,
        "array_index": fcurve.array_index,
        "extrapolation": fcurve.extrapolation,
        "mute": fcurve.mute,
        "group": fcurve.group.name if fcurve.group is not None else None,
        "keyframe_count": len(fcurve.keyframe_points),
        "keyframes_sha256": _sha256(_packed_bytes("f", keys)),
        "interpolation_histogram": [[kind, count] for kind, count in
                                    sorted(Counter(point.interpolation for point in fcurve.keyframe_points).items())],
    }
    if include_values:
        entry["keyframes"] = [float(value) for value in keys]
        left = _typed_buffer("f", len(fcurve.keyframe_points) * 2)
        right = _typed_buffer("f", len(fcurve.keyframe_points) * 2)
        if len(fcurve.keyframe_points) > 0:
            fcurve.keyframe_points.foreach_get("handle_left", left)
            fcurve.keyframe_points.foreach_get("handle_right", right)
        entry["handle_left"] = [float(value) for value in left]
        entry["handle_right"] = [float(value) for value in right]
        entry["interpolations"] = [point.interpolation for point in fcurve.keyframe_points]
        entry["handle_types"] = [[point.handle_left_type, point.handle_right_type] for point in fcurve.keyframe_points]
        entry["evaluated"] = [[frame, float(fcurve.evaluate(frame))] for frame in _evaluation_frames(keys)]
    return entry


def _dump_driver(fcurve):
    driver = fcurve.driver
    variables = []
    for variable in driver.variables:
        targets = list(variable.targets)[:1] if variable.type == "SINGLE_PROP" else list(variable.targets)
        variables.append({"name": variable.name, "type": variable.type, "is_name_valid": variable.is_name_valid,
                          "targets": [{"id": target.id.name if target.id is not None else None,
                                       "id_type": target.id_type, "data_path": target.data_path} for target in targets]})
    return {"data_path": fcurve.data_path, "array_index": fcurve.array_index, "type": driver.type,
            "expression": driver.expression, "is_valid": driver.is_valid,
            "variables": sorted(variables, key=lambda item: item["name"])}


def _dump_animation_owner(kind, owner_name, id_block, user=None):
    data = id_block.animation_data
    if data is None:
        return None
    tracks = []
    for track in data.nla_tracks:
        strips = []
        for strip in track.strips:
            strips.append({"name": strip.name, "action": strip.action.name if strip.action is not None else None,
                           "action_slot": strip.action_slot.identifier if strip.action_slot is not None else None,
                           "settings": _rna_scalars(strip)})
        tracks.append({"name": track.name, "mute": track.mute, "is_solo": track.is_solo, "strips": strips})
    return {"kind": kind, "owner": owner_name, "user": user, "settings": _rna_scalars(data),
            "action": data.action.name if data.action is not None else None,
            "action_slot": data.action_slot.identifier if data.action_slot is not None else None,
            "nla_tracks": tracks,
            "drivers": sorted((_dump_driver(fcurve) for fcurve in data.drivers),
                              key=lambda item: (item["data_path"], item["array_index"]))}


_ANIMATABLE_COLLECTIONS = (("objects", "OBJECT"), ("materials", "MATERIAL"), ("meshes", "MESH"),
                           ("armatures", "ARMATURE"), ("cameras", "CAMERA"), ("lights", "LIGHT"), ("worlds", "WORLD"),
                           ("scenes", "SCENE"), ("node_groups", "NODETREE"), ("textures", "TEXTURE"),
                           ("curves", "CURVE"), ("lattices", "LATTICE"), ("metaballs", "META"), ("speakers", "SPEAKER"))


def _dump_animation_data(bpy):
    owners = []
    for collection, kind in _ANIMATABLE_COLLECTIONS:
        items = getattr(bpy.data, collection, None)
        if items is None:
            continue
        for item in sorted(items, key=lambda value: value.name):
            if hasattr(item, "animation_data"):
                owners.append(_dump_animation_owner(kind, item.name, item))
            tree = getattr(item, "node_tree", None) if kind in ("MATERIAL", "WORLD") else None
            if tree is not None:
                owners.append(_dump_animation_owner("NODETREE", item.name, tree, kind))
    for key in sorted(bpy.data.shape_keys, key=lambda item: item.name):
        owners.append(_dump_animation_owner("KEY", key.name, key, key.user.name if key.user is not None else None))
    return [owner for owner in owners if owner is not None]


def _dump_action(action, include_values):
    entry = {
        "name": action.name,
        "frame_range": _vector(action.frame_range),
        "use_frame_range": action.use_frame_range,
        "properties": _custom_properties(action),
    }
    layers = getattr(action, "layers", None)
    slots = getattr(action, "slots", None)
    entry["slotted_api"] = layers is not None and slots is not None
    if not entry["slotted_api"]:
        return entry
    entry["slots"] = [{"identifier": slot.identifier, "target_id_type": slot.target_id_type}
                      for slot in sorted(slots, key=lambda item: item.identifier)]
    entry["layers"] = []
    for layer in layers:
        strips = []
        for strip in layer.strips:
            bags = []
            for bag in strip.channelbags:
                bags.append({
                    "slot": bag.slot.identifier if bag.slot is not None else None,
                    "fcurves": sorted((_dump_fcurve(fcurve, include_values) for fcurve in bag.fcurves),
                                      key=lambda item: (item["data_path"], item["array_index"])),
                })
            strips.append({"type": strip.type, "settings": _rna_scalars(strip), "channelbags": bags})
        entry["layers"].append({"name": layer.name, "settings": _rna_scalars(layer), "strips": strips})
    return entry


def _dump_scene(scene, view_layer):
    units = scene.unit_settings
    view = scene.view_settings
    markers = sorted(({"name": marker.name, "frame": marker.frame,
                       "camera": marker.camera.name if marker.camera is not None else None}
                      for marker in scene.timeline_markers), key=lambda item: (item["frame"], item["name"]))
    return {
        "name": scene.name,
        "unit_settings": {
            "system": units.system,
            "scale_length": float(units.scale_length),
            "length_unit": units.length_unit,
            "system_rotation": units.system_rotation,
            "mass_unit": units.mass_unit,
            "time_unit": units.time_unit,
            "temperature_unit": units.temperature_unit,
        },
        "view_settings": {
            "view_transform": view.view_transform,
            "look": view.look,
            "exposure": float(view.exposure),
            "gamma": float(view.gamma),
        },
        "display_device": scene.display_settings.display_device,
        "frame_start": scene.frame_start,
        "frame_end": scene.frame_end,
        "frame_current": scene.frame_current,
        "fps": scene.render.fps,
        "fps_base": float(scene.render.fps_base),
        "markers": markers,
        "objects": sorted(obj.name for obj in scene.objects),
        "collection": scene.collection.name,
        "layer_collections": _dump_layer_collection(view_layer.layer_collection),
        "properties": _custom_properties(scene),
    }


def _dump_roots(objects):
    roots = []
    for obj in objects:
        if "mt_units" in obj.keys() or "mt_basis" in obj.keys():
            roots.append({
                "name": obj.name,
                "type": obj.type,
                "matrix_world": _matrix(obj.matrix_world),
                "matrix_local": _matrix(obj.matrix_local),
                "properties": _custom_properties(obj),
            })
    return roots


def build_dump(bpy, mode, include_values):
    """Build the whole readback dictionary from the currently loaded data."""
    object_names_by_mesh = {}
    for obj in bpy.data.objects:
        if obj.type == "MESH" and obj.data is not None:
            object_names_by_mesh.setdefault(obj.data.name, []).append(obj.name)
    objects = sorted(bpy.data.objects, key=lambda item: item.name)
    node_groups = []
    for tree in sorted(bpy.data.node_groups, key=lambda item: item.name):
        if tree.bl_idname == "ShaderNodeTree":
            node_groups.append(_dump_node_tree(tree))
    return {
        "schema": SCHEMA,
        "mode": mode,
        "blender_version": list(bpy.app.version),
        "blender_version_string": bpy.app.version_string,
        "include_values": include_values,
        "scenes": [_dump_scene(scene, scene.view_layers[0]) for scene in
                   sorted(bpy.data.scenes, key=lambda item: item.name)],
        "roots": _dump_roots(objects),
        "objects": [_dump_object(obj, include_values) for obj in objects],
        "meshes": [_dump_mesh(mesh, include_values, object_names_by_mesh.get(mesh.name, []))
                   for mesh in sorted(bpy.data.meshes, key=lambda item: item.name)],
        "materials": [_dump_material(material) for material in
                      sorted(bpy.data.materials, key=lambda item: item.name)],
        "node_groups": node_groups,
        "images": [_dump_image(image) for image in sorted(bpy.data.images, key=lambda item: item.name)],
        "armatures": [_dump_armature(obj, bpy.types.Bone) for obj in objects if obj.type == "ARMATURE"],
        "collections": [_dump_collection(collection) for collection in
                        sorted(bpy.data.collections, key=lambda item: item.name)],
        "actions": [_dump_action(action, include_values) for action in
                    sorted(bpy.data.actions, key=lambda item: item.name)],
        "animation_data": _dump_animation_data(bpy),
    }


def _source_text_within(text, maximum):
    """Count separators as well as content before allocating Text.as_string()."""
    length = max(0, len(text.lines) - 1)
    if length > maximum:
        return False
    for line in text.lines:
        length += len(line.body)
        if length > maximum:
            return False
    return True


def _source_chunk_data(bpy, name):
    """Decode one actual saved persistent Text chunk under its existing 64 KiB source bound."""
    if not isinstance(name, str):
        raise ValueError("invalid carrier chunk identity")
    text = bpy.data.texts.get(name)
    if text is None or not text.use_fake_user:
        raise ValueError("missing or nonpersistent carrier text: " + name)
    if not _source_text_within(text, 87384):
        raise ValueError("carrier chunk exceeds the encoded 64 KiB limit")
    data = base64.b64decode(text.as_string(), validate=True)
    if not data or len(data) > 65536:
        raise ValueError("invalid carrier chunk length: " + name)
    return data


def _source_carrier_chunks(bpy, entry):
    """Decode saved bytes independently, resolving logical ranges without scanning their entire packed member."""
    if "_physicalRange" in entry:
        yield from _source_range_chunks(bpy, entry)
        return
    seen = set()
    for ordinal, name in enumerate(entry["chunks"]):
        if not isinstance(name, str) or name in seen:
            raise ValueError("duplicate or invalid carrier chunk identity")
        seen.add(name)
        data = _source_chunk_data(bpy, name)
        if len(data) != min(65536, entry["byteLength"] - ordinal * 65536):
            raise ValueError("source carrier chunks do not form the canonical 64 KiB partition")
        yield data


class _SourceTransportRows(list):
    """Independently read one saved metadata page at a time in its declared original order."""

    def __init__(self, bpy, entries, section, references, assigned):
        # list identity lets the existing json.dump stream this iterable without
        # materializing another full copy of material/image provenance in the report.
        super().__init__()
        self.bpy, self.entries, self.section, self.references = bpy, entries, section, references
        self.count = 0
        self._cached_index, self._cached_rows = None, None
        if not isinstance(references, list) or len(references) > SOURCE_CARRIER_MAXIMUM_ENTRIES:
            raise ValueError("invalid saved transport page references")
        for ordinal, row in enumerate(references):
            if (not isinstance(row, dict) or set(row) != {"path", "first", "count", "byteLength"}
                    or row["path"] != "metadata/%s-%04d.json" % (section, ordinal)
                    or row["path"] in assigned or row["path"] not in entries
                    or type(row["first"]) is not int or row["first"] != self.count
                    or type(row["count"]) is not int or row["count"] < 1
                    or type(row["byteLength"]) is not int
                    or not 1 <= row["byteLength"] <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES
                    or row["count"] > row["byteLength"] // 2
                    or entries[row["path"]]["byteLength"] != row["byteLength"]):
                raise ValueError("saved transport pages are missing, duplicated or inconsistent")
            assigned.add(row["path"])
            self.count += row["count"]
            if self.count > SOURCE_CARRIER_MAXIMUM_VALUES:
                raise ValueError("saved transport row count exceeds its bounded work domain")

    def _load(self, page_index):
        if self._cached_index != page_index:
            reference = self.references[page_index]
            page = _source_transport_json(self.bpy, self.entries[reference["path"]])
            if (not isinstance(page, dict) or set(page) != {self.section}
                    or not isinstance(page[self.section], list)
                    or len(page[self.section]) != reference["count"]
                    or any(not isinstance(row, dict) for row in page[self.section])):
                raise ValueError("saved transport page rows differ from their declared section")
            self._cached_index, self._cached_rows = page_index, page[self.section]
        return self._cached_rows

    def __iter__(self):
        for page_index in range(len(self.references)):
            yield from self._load(page_index)

    def __getitem__(self, index):
        if type(index) is not int or not 0 <= index < self.count:
            raise IndexError("saved transport row index is outside its declared section")
        low, high = 0, len(self.references)
        while low + 1 < high:
            middle = (low + high) // 2
            if self.references[middle]["first"] <= index:
                low = middle
            else:
                high = middle
        return self._load(low)[index - self.references[low]["first"]]

    def __len__(self):
        return self.count


class _SourceTransportEntries(dict):
    """Physical identities remain authoritative; only descriptor lookup resolves validated logical ranges."""

    def __init__(self, physical, ranges):
        super().__init__(physical)
        self.ranges = ranges

    def __missing__(self, key):
        if key not in self.ranges:
            raise KeyError(key)
        return self.ranges[key]


def _source_transport_json(bpy, entry):
    """Bound bytes and object nesting before independently parsing a saved physical JSON member."""
    if not 0 <= entry["byteLength"] <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
        raise ValueError("saved transport JSON exceeds 4 MiB")
    data = b"".join(_source_carrier_chunks(bpy, entry))
    text = data.decode("utf-8")
    quoted = escaped = False
    depth = visits = 0
    for char in text:
        if quoted:
            if escaped:
                escaped = False
            elif char == "\\":
                escaped = True
            elif char == '"':
                quoted = False
        elif char == '"':
            quoted = True
            visits += 1
        elif char in "[{":
            depth += 1
            visits += 1
        elif char in "]}":
            depth -= 1
        elif char in ",:":
            visits += 1
        if depth > 64 or visits > SOURCE_CARRIER_MAXIMUM_VALUES:
            raise ValueError("saved transport JSON exceeds the bounded nesting/work domain")

    def object_pairs(pairs):
        result = {}
        for key, value in pairs:
            if key in result:
                raise ValueError("duplicate saved transport JSON member")
            result[key] = value
        return result

    def invalid_constant(value):
        raise ValueError("nonfinite saved transport JSON value: " + value)

    return json.loads(text, object_pairs_hook=object_pairs, parse_constant=invalid_constant)


def _source_transport(bpy, entries, wrapper):
    """Resolve a saved v19 envelope without using importer code, claimed geometry or recorded stream hashes."""
    if (set(wrapper) != {"packageVersion", "transportVersion", "manifest", "sections", "streamRanges"}
            or type(wrapper.get("transportVersion")) is not int or wrapper["transportVersion"] != 1
            or wrapper.get("streamRanges") != "streams/ranges.json"):
        raise ValueError("unsupported saved transport envelope")
    manifest, sections = wrapper["manifest"], wrapper["sections"]
    if (not isinstance(manifest, dict) or type(manifest.get("packageVersion")) is not int
            or not (2 <= manifest["packageVersion"] <= 18 or
                    (manifest["packageVersion"] == 20 and manifest.get("packageType") == "multitool.blender-direct-rig/1"))
            or not isinstance(sections, dict)
            or not {"meshes", "fidelity"} <= set(sections) <= {
                "meshes", "fidelity", "materials", "images", "nativeStates", "scenes", "layerSets", "samplers", "cameras"}
            or any(manifest.get(section) != [] for section in sections)):
        raise ValueError("saved transport changed the original construction schema")
    table = _source_transport_json(bpy, entries[wrapper["streamRanges"]])
    if (not isinstance(table, dict) or set(table) != {"schemaVersion", "path", "byteLength", "ranges"}
            or type(table.get("schemaVersion")) is not int or table["schemaVersion"] != 1
            or table.get("path") != "streams/packed.bin" or table["path"] not in entries
            or type(table.get("byteLength")) is not int
            or table["byteLength"] != entries[table["path"]]["byteLength"]
            or not isinstance(table.get("ranges"), list)):
        raise ValueError("invalid saved packed stream table")
    packed = entries[table["path"]]
    ranges, offset = {}, 0
    for row in table["ranges"]:
        if (not isinstance(row, list) or len(row) != 3 or not isinstance(row[0], str)
                or not row[0].startswith("streams/") or len(row[0]) > 1024
                or row[0] in entries or row[0] in ranges or type(row[1]) is not int or row[1] != offset
                or type(row[2]) is not int or not 0 <= row[2] <= table["byteLength"] - offset):
            raise ValueError("saved logical ranges are duplicated, overlapping or outside packed bytes")
        ranges[row[0]] = {"byteLength": row[2], "_physicalRange": packed, "_offset": offset}
        offset += row[2]
    if offset != table["byteLength"]:
        raise ValueError("saved ranges do not cover the entire original packed member")
    assigned = {"manifest.json", "source/model-document.json", table["path"], wrapper["streamRanges"]}
    for section, references in sections.items():
        manifest[section] = _SourceTransportRows(bpy, entries, section, references, assigned)
    # Independent row traversal confirms that every referenced saved page exists and matches its count.
    for section in sections:
        for _ in manifest[section]:
            pass
    return manifest, _SourceTransportEntries(entries, ranges)


def _source_range_chunks(bpy, entry):
    """Seek directly to the affected saved 64 KiB chunks, with a two-chunk bounded decoded cache."""
    physical = entry["_physicalRange"]
    offset, remaining = entry["_offset"], entry["byteLength"]
    if type(offset) is not int or type(remaining) is not int or offset < 0 or remaining < 0 or offset + remaining > physical["byteLength"]:
        raise ValueError("saved logical range exceeds its physical source")
    cache = physical.setdefault("_rangeChunkCache", {})
    while remaining:
        ordinal, inside = divmod(offset, 65536)
        if ordinal not in cache:
            name = physical["chunks"][ordinal]
            data = _source_chunk_data(bpy, name)
            if len(data) != min(65536, physical["byteLength"] - ordinal * 65536):
                raise ValueError("saved source chunk is not the canonical bounded partition")
            if len(cache) == 2:
                cache.pop(next(iter(cache)))
            cache[ordinal] = data
        data = cache[ordinal]
        take = min(remaining, len(data) - inside)
        if take <= 0:
            raise ValueError("saved range cannot advance within its declared bytes")
        yield data[inside:inside + take]
        offset += take
        remaining -= take



def _source_stream(bpy, entries, descriptor, include_values, value_budget):
    """Independently reconstruct a declared stream from saved bytes, preserving stored component bits."""
    formats = {"Int8": "b", "UInt8": "B", "Int16": "h", "UInt16": "H", "Int32": "i",
               "UInt32": "I", "Int64": "q", "UInt64": "Q", "Float32": "f", "Float64": "d"}
    component = formats[descriptor["componentType"]]
    components, count = descriptor["components"], descriptor["count"]
    width = struct.calcsize("<" + component)
    stride = descriptor["byteStride"]
    if components < 1 or count < 0 or stride < width * components:
        raise ValueError("invalid source stream layout")
    entry = entries[descriptor["path"]]
    if entry["byteLength"] != descriptor["byteLength"] or entry["byteLength"] != count * stride:
        raise ValueError("source stream byte length does not match its declared domain")
    if "_physicalRange" in entry and "sha256" not in entry:
        digest = hashlib.sha256()
        for chunk in _source_range_chunks(bpy, entry):
            digest.update(chunk)
        entry["sha256"] = digest.hexdigest()
    result = {"componentType": descriptor["componentType"], "components": components, "count": count,
              "byteStride": stride, "sha256": entry["sha256"]}
    if include_values and count * components <= value_budget[0] and entry["byteLength"] <= value_budget[1]:
        value_budget[0] -= count * components
        value_budget[1] -= entry["byteLength"]
        data = b"".join(_source_carrier_chunks(bpy, entry))
        result["values"] = [list(struct.unpack_from("<" + component * components, data, index * stride))
                            for index in range(count)]
    elif include_values:
        result["valuesOmitted"] = "aggregate source value budget; exact bytes still compared independently"
    return result


def _source_geometry(bpy, entries, manifest, include_values):
    """Read original ordered faces/corners and every original attribute declaration independently of native meshes."""
    result = []
    value_budget = [SOURCE_CARRIER_MAXIMUM_VALUES, 16 * 1024 * 1024]
    meshes = manifest.get("meshes") or []
    rows = None
    if "readDocumentGeometry" in manifest:
        version = manifest.get("sourceSnapshotSchemaVersion")
        if (manifest["readDocumentGeometry"] is not True or version not in (1, 2)
                or manifest.get("sourceSnapshotPath") != "source/model-document.json"):
            raise ValueError("invalid canonical geometry source")
        path = "source/model-document.structure.bin" if version == 2 else manifest["sourceSnapshotPath"]
        helpers = runpy.run_path(os.path.join(os.path.dirname(__file__), "document_stream_readback.py"))
        rows = helpers["document_rows"](_source_carrier_chunks(bpy, entries[path]), meshes, include_values, value_budget)
    for mesh_index, mesh in enumerate(meshes):
        for primitive_index, primitive in enumerate(mesh.get("primitives") or []):
            streams = {}

            def visit(value, path):
                if isinstance(value, dict):
                    if "path" in value and "componentType" in value:
                        streams[path] = _source_stream(bpy, entries, value, include_values, value_budget)
                    else:
                        for key, child in value.items():
                            visit(child, path + "/" + key if path else key)
                elif isinstance(value, list):
                    for index, child in enumerate(value):
                        visit(child, path + "/" + str(index))

            if rows is None:
                visit(primitive, "")
                point_count = (primitive.get("points") or {}).get("pointCount")
            else:
                row = next(rows, None)
                if row is None or row[:2] != (mesh_index, primitive_index):
                    raise ValueError("original ModelDocument has different mesh or primitive ordering")
                streams, point_count = row[2:]
                for key, value in primitive.items():
                    if key == "uv":
                        for index, uv in enumerate(value, start=1):
                            visit(uv, "uv/" + str(index))
                    else:
                        visit(value, key)
            ordered_faces = None
            size_stream = streams.get("faces/sizes")
            corner_stream = streams["faces/corners" if size_stream is not None else "indices"]
            if "values" in corner_stream and (size_stream is None or "values" in size_stream):
                corners = [row[0] for row in corner_stream["values"]]
                sizes = ([row[0] for row in size_stream["values"]] if size_stream is not None
                         else [3] * (len(corners) // 3))
                if any(size < 3 for size in sizes) or sum(sizes) != len(corners):
                    raise ValueError("source face sizes do not partition ordered corners")
                ordered_faces, offset = [], 0
                for size in sizes:
                    ordered_faces.append(corners[offset:offset + size])
                    offset += size
            result.append({"meshIndex": mesh_index, "primitiveIndex": primitive_index,
                           "meshName": mesh.get("name"), "primitive": primitive,
                           "orderedFaces": ordered_faces, "pointCount": point_count, "streams": streams})
    if rows is not None and next(rows, None) is not None:
        raise ValueError("original ModelDocument contains additional geometry")
    return result


def _source_material_bindings(value):
    """Collect typed material bindings only; opaque extras/native payload keys never become executable policy."""
    for key in ("texture", "normalTexture", "metallicRoughnessTexture", "specularTexture", "specularColorTexture",
                "occlusionTexture", "emissiveTexture", "transmissionTexture", "clearcoatTexture",
                "clearcoatRoughnessTexture", "clearcoatNormalTexture"):
        if value.get(key) is not None:
            yield value[key]
    for layer in (value.get("source") or {}).get("layers") or []:
        if layer.get("binding") is not None:
            yield layer["binding"]


def _source_node_images(node, depth=0, visited=None, visits=None):
    """Read real image pointers through bounded native sampler groups, independent of retained binding claims."""
    visited = set() if visited is None else visited
    visits = [0] if visits is None else visits
    visits[0] += 1
    if depth > 8 or visits[0] > 4096:
        raise ValueError("native source-binding graph exceeds its traversal limit")
    if node.bl_idname == "ShaderNodeTexImage":
        yield node.image.get("mt_image_index") if node.image is not None else None
    elif node.bl_idname == "ShaderNodeGroup" and node.node_tree is not None:
        identity = node.node_tree.as_pointer()
        if identity in visited:
            raise ValueError("native source-binding graph contains a cycle")
        visited.add(identity)
        try:
            for child in node.node_tree.nodes:
                yield from _source_node_images(child, depth + 1, visited, visits)
        finally:
            visited.remove(identity)


def _source_required_bindings(material, images):
    """Native resource occurrences selected by source declarations, never by retained node claims or fidelity rows.

    A source material owns its layer list; portable aliases beside it are not additional native samplers.
    Missing images have no native pointer. This verifies resource occurrence identity, not shader socket/role parity.
    """
    source = material.get("source")
    if source is None:
        selected = _source_material_bindings(material)
    else:
        selected = (layer["binding"] for layer in source.get("layers") or []
                    if layer.get("binding") is not None)
    for binding in selected:
        image = binding.get("image")
        if type(image) is not int or not 0 <= image < len(images):
            raise ValueError("source material binding references an invalid image")
        if images[image].get("missing") is None:
            yield binding


def _source_resource_failures(bpy, manifest, entries):
    """Check actual surviving resource identities and packed bytes, including unreferenced resources."""
    failures = []
    materials = manifest.get("materials") or []
    if bpy.context.scene.get("mt_source_identity") != manifest.get("sourceIdentity"):
        failures.append("native scene source identity differs from reconstructed source identity")
    for index, source in enumerate(materials):
        owners = [item for item in bpy.data.materials if item.get("mt_material_index") == index]
        if not owners or any(not item.use_fake_user for item in owners):
            failures.append("material %d lost its persistent native identity" % index)
        declared = list(_source_material_bindings(source))
        allowed_images = {binding["image"] for binding in declared}
        required = list(_source_required_bindings(source, manifest.get("images") or []))
        for owner in owners:
            remaining = list(required)
            if owner.node_tree is None:
                if remaining:
                    failures.append("material %d lost a required native source binding" % index)
                continue
            for node in owner.node_tree.nodes:
                actual = list(_source_node_images(node))
                if any(image not in allowed_images for image in actual):
                    failures.append("material %d has an invented or swapped native image pointer" % index)
                retained = node.get("mt_source_binding")
                if retained is not None:
                    binding = json.loads(retained)
                    if binding not in declared or not actual or any(image != binding["image"] for image in actual):
                        failures.append("material %d native image pointer differs from its original binding" % index)
                    elif binding in remaining:
                        # One sampler root consumes one source occurrence, including repeated identical bindings.
                        # A retained claim without actual matching image pointers never consumes an occurrence.
                        remaining.remove(binding)
            if remaining:
                failures.append("material %d lost a required native source binding" % index)
    for index, entry in enumerate(manifest.get("images") or []):
        if entry.get("missing") is not None:
            continue
        owners = [item for item in bpy.data.images if item.get("mt_image_index") == index
                  and item.get("mt_alpha_mode") == "CHANNEL_PACKED"]
        if len(owners) != 1 or not owners[0].use_fake_user or owners[0].packed_file is None:
            failures.append("image %d lost its persistent canonical packed owner" % index)
        elif _sha256(bytes(owners[0].packed_file.data)) != entries[entry["path"]]["sha256"]:
            failures.append("image %d packed bytes differ from reconstructed source bytes" % index)
    for mesh in bpy.data.meshes:
        mesh_index, primitive_index = mesh.get("mt_mesh_index"), mesh.get("mt_primitive_index")
        if mesh_index is None or primitive_index is None:
            continue
        primitive = manifest["meshes"][mesh_index]["primitives"][primitive_index]
        expected = primitive.get("material")
        actual = [item.get("mt_material_index") if item is not None else None for item in mesh.materials]
        if actual != ([] if expected is None else [expected]):
            failures.append("mesh %d primitive %d has an altered material binding" % (mesh_index, primitive_index))
    return failures


def _source_snapshot_null_tokens(chunks, references):
    """Validate actual value tokens in one bounded pass, never accepting a null substring inside source text."""
    position = ordinal = remaining = 0
    quoted = escaped = need_delimiter = False
    previous = None
    for chunk in chunks:
        for byte in chunk:
            if ordinal < len(references) and position == references[ordinal][0]:
                if quoted or previous not in (ord("["), ord(":"), ord(",")):
                    raise ValueError("Source snapshot reference is not an unquoted JSON value token.")
                remaining = 4
                ordinal += 1
            if remaining:
                if byte != b"null"[4 - remaining]:
                    raise ValueError("Source snapshot reference is not the exact null token.")
                remaining -= 1
                if remaining == 0:
                    need_delimiter = True
            elif need_delimiter and byte not in b" \t\r\n":
                if byte not in b",]}":
                    raise ValueError("Source snapshot null token lacks its value delimiter.")
                need_delimiter = False
            if quoted:
                if escaped:
                    escaped = False
                elif byte == 92:
                    escaped = True
                elif byte == 34:
                    quoted = False
            elif byte == 34:
                quoted = True
            if not quoted and byte not in b" \t\r\n":
                previous = byte
            position += 1
        yield chunk
    if ordinal != len(references) or remaining or need_delimiter or quoted:
        raise ValueError("Source snapshot structure ended before its declared value tokens.")


def _source_snapshot_parts(bpy, entries, index_entry):
    """Validate a flat saved v2 index before allocating values or replaying any logical source bytes."""
    index = _source_transport_json(bpy, index_entry)
    if (not isinstance(index, dict) or set(index) != {"schemaVersion", "encoding", "logicalSchemaVersion",
            "logicalByteLength", "structure", "payloads", "references"}
            or type(index.get("schemaVersion")) is not int or index["schemaVersion"] != 2
            or index.get("encoding") != "image-payload-null-spans/1"
            or type(index.get("logicalSchemaVersion")) is not int or index["logicalSchemaVersion"] != 1
            or type(index.get("logicalByteLength")) is not int
            or not 1 <= index["logicalByteLength"] <= SOURCE_CARRIER_MAXIMUM_BYTES
            or not isinstance(index.get("payloads"), list) or len(index["payloads"]) > SOURCE_CARRIER_MAXIMUM_ENTRIES
            or not isinstance(index.get("references"), list) or len(index["references"]) > SOURCE_CARRIER_MAXIMUM_ENTRIES):
        raise ValueError("invalid bounded source snapshot replay index")
    parts = [index["structure"]] + index["payloads"]
    identities, physical = set(), index_entry["byteLength"]
    for ordinal, part in enumerate(parts):
        expected = ("source/model-document.structure.bin" if ordinal == 0
                    else "source/model-document.payload-%05d.bin" % (ordinal - 1))
        if (not isinstance(part, dict) or set(part) != {"path", "byteLength", "sha256"}
                or part.get("path") != expected or expected in identities or expected not in entries
                or type(part.get("byteLength")) is not int or not 1 <= part["byteLength"] <= SOURCE_CARRIER_MAXIMUM_BYTES
                or entries[expected]["byteLength"] != part["byteLength"]
                or not isinstance(part.get("sha256"), str) or len(part["sha256"]) != 64
                or any(value not in "0123456789abcdef" for value in part["sha256"])
                or entries[expected]["sha256"] != part["sha256"]):
            raise ValueError("saved source snapshot part is missing, duplicated or has altered bytes")
        identities.add(expected)
        physical += part["byteLength"]
    if physical > SOURCE_CARRIER_MAXIMUM_BYTES:
        raise ValueError("saved source snapshot physical parts exceed 128 MiB")
    structure, payloads = index["structure"], index["payloads"]
    end, logical, used = 0, structure["byteLength"], set()
    for ref in index["references"]:
        if (not isinstance(ref, list) or len(ref) != 2 or any(type(value) is not int for value in ref)
                or ref[0] < end or ref[0] > structure["byteLength"] - 4 or not 0 <= ref[1] < len(payloads)):
            raise ValueError("saved source snapshot references overlap, cycle or exceed their source")
        end = ref[0] + 4
        used.add(ref[1])
        logical += payloads[ref[1]]["byteLength"] - 4
        if logical > SOURCE_CARRIER_MAXIMUM_BYTES:
            raise ValueError("saved source snapshot logical replay exceeds 128 MiB")
    if logical != index["logicalByteLength"] or used != set(range(len(payloads))):
        raise ValueError("saved source snapshot logical count or reference coverage is inconsistent")
    for _ in _source_snapshot_null_tokens(_source_carrier_chunks(bpy, entries[structure["path"]]), index["references"]):
        pass
    return index, physical


def _source_snapshot_replay(bpy, entries, index):
    """Replay already-admitted exact v1 bytes in 64 KiB pieces, retaining only the structure's two-chunk cache."""
    structure = entries[index["structure"]["path"]]
    position, emitted = 0, 0
    for offset, payload_index in index["references"]:
        span = {"_physicalRange": structure, "_offset": position, "byteLength": offset - position}
        for chunk in _source_range_chunks(bpy, span):
            emitted += len(chunk)
            if emitted > index["logicalByteLength"]:
                raise ValueError("source snapshot replay exceeds its admitted logical length")
            yield chunk
        for chunk in _source_carrier_chunks(bpy, entries[index["payloads"][payload_index]["path"]]):
            emitted += len(chunk)
            if emitted > index["logicalByteLength"]:
                raise ValueError("source snapshot replay exceeds its admitted logical length")
            yield chunk
        position = offset + 4
    span = {"_physicalRange": structure, "_offset": position, "byteLength": structure["byteLength"] - position}
    for chunk in _source_range_chunks(bpy, span):
        emitted += len(chunk)
        if emitted > index["logicalByteLength"]:
            raise ValueError("source snapshot replay exceeds its admitted logical length")
        yield chunk
    if emitted != index["logicalByteLength"]:
        raise ValueError("source snapshot replay is shorter than its admitted logical length")


def _source_snapshot_v2(bpy, entries, path, include_values, expected_source_dump, failures):
    """Compare logical source independently; physical hashes have already been checked over every saved member."""
    index, physical = _source_snapshot_parts(bpy, entries, entries[path])
    digest, length, differs = hashlib.sha256(), 0, False
    values = bytearray() if include_values and index["logicalByteLength"] <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES else None
    original = open(expected_source_dump, "rb") if expected_source_dump is not None else None
    try:
        for chunk in _source_snapshot_replay(bpy, entries, index):
            digest.update(chunk)
            length += len(chunk)
            if original is not None:
                differs = original.read(len(chunk)) != chunk or differs
            if values is not None:
                values.extend(chunk)
        if original is not None:
            differs = bool(original.read(1)) or differs
    finally:
        if original is not None:
            original.close()
    result = {"present": True, "schemaVersion": 2, "logicalSchemaVersion": 1, "path": path,
              "byteLength": length, "sha256": digest.hexdigest(), "physicalByteLength": physical,
              "indexByteLength": entries[path]["byteLength"], "payloadCount": len(index["payloads"]),
              "payloadReferenceCount": len(index["references"])}
    if expected_source_dump is not None:
        result["originalCompared"] = True
        if differs:
            failures.append("original ModelDocument bytes differ")
    if values is not None:
        try:
            source = json.loads(values)
        except RecursionError as error:
            raise ValueError("reconstructed source snapshot exceeds parser nesting") from error
        if source.get("schemaVersion") != 1 or not isinstance(source.get("document"), dict):
            raise ValueError("invalid reconstructed original ModelDocument snapshot content")
        result["document"] = source["document"]
    elif include_values:
        result["valuesOmitted"] = "source JSON exceeds the 4 MiB inspection limit; streaming comparison remains available"
    return result


def _source_document_scenes(bpy, entries, manifest, failures):
    """Recover the original scene declarations independently from saved Text chunks."""
    if "readDocumentSceneHeader" not in manifest:
        return
    if manifest["readDocumentSceneHeader"] is not True or manifest.get("sourceSnapshotSchemaVersion") not in (1, 2):
        raise ValueError("invalid source document scene declaration")
    if manifest.get("scenes") or any(key in manifest for key in ("name", "sourceFormat", "sourceIdentity")):
        failures.append("saved manifest duplicates source document scene values")
    path = ("source/model-document.structure.bin" if manifest["sourceSnapshotSchemaVersion"] == 2
            else manifest["sourceSnapshotPath"])
    prefix = bytearray()
    # The compact schema-1 dump orders scenes immediately before nodes. Quotes inside a source
    # string (including scene extrasJson) are escaped and cannot make this member delimiter.
    delimiter = b',"nodes":'
    for chunk in _source_carrier_chunks(bpy, entries[path]):
        start = max(0, len(prefix) - len(delimiter) + 1)
        prefix.extend(chunk)
        end = prefix.find(delimiter, start)
        if end >= 0:
            prefix[end:] = b"}}"
            break
    else:
        raise ValueError("original document has no complete scene header")
    root = json.loads(prefix)
    if root.get("schemaVersion") != 1:
        raise ValueError("invalid original document scene header version")
    document = root["document"]

    def display(value):
        if isinstance(value, dict) and value.get("encoding") == "utf16le":
            return base64.b64decode(value["codeUnits"], validate=True).decode("utf-16-le", errors="replace")
        if value is None or isinstance(value, str):
            return value
        raise ValueError("invalid original scene text")

    scenes = []
    for scene in document["scenes"]:
        row = {"name": display(scene["name"]), "rootNodes": scene["rootNodeIndices"]}
        if scene["extrasJson"] is not None:
            row["extras"] = json.loads(display(scene["extrasJson"]))
        scenes.append(row)
    manifest.update(name=display(document["name"]), sourceIdentity=display(document["sourceIdentity"]),
                    sourceFormat=display(document["sourceFormat"]), scenes=scenes)


def _source_snapshot(bpy, entries, manifest, include_values, expected_source_dump, failures):
    """Compare recovered original source bytes independently of native package projections and carrier hashes."""
    path = manifest.get("sourceSnapshotPath")
    if path is None:
        if expected_source_dump is not None:
            failures.append("saved carrier has no original ModelDocument snapshot")
        return {"present": False}
    if (type(manifest.get("sourceSnapshotSchemaVersion")) is not int
            or manifest["sourceSnapshotSchemaVersion"] not in (1, 2) or path != "source/model-document.json" or path not in entries):
        raise ValueError("invalid original ModelDocument snapshot declaration")
    if manifest["sourceSnapshotSchemaVersion"] == 2:
        return _source_snapshot_v2(bpy, entries, path, include_values, expected_source_dump, failures)
    entry = entries[path]
    result = {"present": True, "schemaVersion": 1, "path": path,
              "byteLength": entry["byteLength"], "sha256": entry["sha256"]}
    if expected_source_dump is not None:
        with open(expected_source_dump, "rb") as original:
            differs = False
            for chunk in _source_carrier_chunks(bpy, entry):
                differs = original.read(len(chunk)) != chunk or differs
            differs = bool(original.read(1)) or differs
        result["originalCompared"] = True
        if differs:
            failures.append("original ModelDocument bytes differ")
    if include_values:
        # Literal fixture inspection is bounded separately from streaming full-source byte equality.
        if entry["byteLength"] <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            source = json.loads(b"".join(_source_carrier_chunks(bpy, entry)))
            if source.get("schemaVersion") != 1 or not isinstance(source.get("document"), dict):
                raise ValueError("invalid original ModelDocument snapshot content")
            result["document"] = source["document"]
        else:
            result["valuesOmitted"] = "source JSON exceeds the 4 MiB inspection limit; streaming comparison remains available"
    return result


def read_source_carrier(bpy, include_values=False, expected_package=None, expected_source_dump=None):
    """Reconstruct saved carriers and compare independent original source and optional native package bytes."""
    result = {"present": False, "failures": []}
    name = bpy.context.scene.get("mt_source_carrier")
    if name is None:
        if expected_package is not None or expected_source_dump is not None:
            result["failures"].append("saved scene has no source carrier")
        return result
    try:
        text = bpy.data.texts.get(name)
        if text is None or not text.use_fake_user:
            raise ValueError("source carrier index is missing or not persistent")
        if not _source_text_within(text, SOURCE_CARRIER_MAXIMUM_JSON_BYTES):
            raise ValueError("source carrier index exceeds 4 MiB")
        index = json.loads(text.as_string())
        if index.get("schema") != "multitool.blender-source-carrier/1":
            raise ValueError("unsupported source carrier schema")
        rows = index["entries"]
        if not isinstance(rows, list) or len(rows) > SOURCE_CARRIER_MAXIMUM_ENTRIES:
            raise ValueError("source carrier exceeds 16384 members")
        total_bytes, total_chunks = 0, 0
        for entry in rows:
            path, length, chunks = entry["path"], entry["byteLength"], entry["chunks"]
            if (not isinstance(path, str) or not path or len(path) > 1024 or type(length) is not int
                    or length < 0 or not isinstance(chunks, list)
                    or len(chunks) != (length + 65535) // 65536):
                raise ValueError("invalid source member identity, length or chunk count")
            total_bytes += length
            total_chunks += len(chunks)
        if total_bytes > SOURCE_CARRIER_MAXIMUM_BYTES or total_chunks > SOURCE_CARRIER_MAXIMUM_CHUNKS:
            raise ValueError("source carrier exceeds aggregate byte or chunk limits")
        entries = {entry["path"]: entry for entry in rows}
        if len(entries) != len(rows) or "manifest.json" not in entries:
            raise ValueError("missing or duplicate source member identity")
        if entries["manifest.json"]["byteLength"] > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            raise ValueError("source carrier manifest exceeds 4 MiB")
        chunk_names = [name for entry in rows for name in entry["chunks"]]
        if len(chunk_names) != len(set(chunk_names)):
            raise ValueError("a source chunk is assigned to multiple members")
        result.update({"present": True, "schema": index["schema"], "entries": []})
        # Recompute every digest from actual saved text data before trusting index metadata for native comparisons.
        for path, entry in entries.items():
            digest, length = hashlib.sha256(), 0
            for chunk in _source_carrier_chunks(bpy, entry):
                digest.update(chunk)
                length += len(chunk)
                if length > entry["byteLength"]:
                    raise ValueError("source member exceeds its declared byte limit: " + path)
            if length != entry["byteLength"] or digest.hexdigest() != entry["sha256"]:
                raise ValueError("source member length/hash mismatch: " + path)
            result["entries"].append({"path": path, "byteLength": length, "sha256": digest.hexdigest()})
        manifest = _source_transport_json(bpy, entries["manifest.json"])
        if manifest.get("packageVersion") == 19:
            manifest, entries = _source_transport(bpy, entries, manifest)
            result["packageTransportVersion"] = 19
            result["semanticPackageVersion"] = manifest["packageVersion"]
            digest, count = hashlib.sha256(), 0
            digest.update(b"[")
            for row in manifest["fidelity"]:
                if count:
                    digest.update(b",")
                digest.update(json.dumps(row, ensure_ascii=False, separators=(",", ":"), allow_nan=False).encode("utf-8"))
                count += 1
            digest.update(b"]")
            result["sourceFidelity"] = {"rowCount": count, "orderedSemanticSha256": digest.hexdigest()}
        _source_document_scenes(bpy, entries, manifest, result["failures"])
        result.update({"sourceIdentity": manifest.get("sourceIdentity"), "sourceFormat": manifest.get("sourceFormat"),
                       "geometry": _source_geometry(bpy, entries, manifest, include_values),
                       "materials": manifest.get("materials") or [], "images": manifest.get("images") or [],
                       "samplers": manifest.get("samplers") or [], "nativeStates": manifest.get("nativeStates") or [],
                       "scenes": manifest.get("scenes") or [], "layerSets": manifest.get("layerSets") or [],
                       "cameras": manifest.get("cameras") or []})
        result["failures"].extend(_source_resource_failures(bpy, manifest, entries))
        result["sourceSnapshot"] = _source_snapshot(bpy, entries, manifest, include_values,
                                                     expected_source_dump, result["failures"])
        if expected_package is not None:
            with zipfile.ZipFile(expected_package, "r") as source:
                expected_names = [item.filename for item in source.infolist() if not item.is_dir()]
                if len(expected_names) != len(set(expected_names)) or set(expected_names) != set(entries):
                    result["failures"].append("original package member identities differ")
                for path in sorted(set(expected_names) & set(entries)):
                    with source.open(path, "r") as original:
                        differs = False
                        for chunk in _source_carrier_chunks(bpy, entries[path]):
                            differs = original.read(len(chunk)) != chunk or differs
                        differs = bool(original.read(1)) or differs
                    if differs:
                        result["failures"].append("original package bytes differ: " + path)
    except (ValueError, KeyError, TypeError, IndexError, OSError, zipfile.BadZipFile, struct.error) as error:
        result["failures"].append("invalid source carrier: " + str(error))
    return result


def _principled(material_entry):
    tree = material_entry["node_tree"]
    if tree is None:
        return None, None
    for node in tree["nodes"]:
        if node["type"] == "ShaderNodeBsdfPrincipled":
            return node["name"], node["principled"]
    return None, None


def _upstream_image(material_entry, node_name, socket_identifier):
    """Find an Image Texture feeding the named socket through at most UPSTREAM_SEARCH_DEPTH nodes."""
    tree = material_entry["node_tree"]
    if tree is None:
        return None
    nodes = {node["name"]: node for node in tree["nodes"]}
    incoming = {}
    for link in tree["links"]:
        incoming.setdefault(link["to_node"], []).append(link)
    frontier = [(link["from_node"], 1) for link in incoming.get(node_name, [])
                if link["to_socket"] == socket_identifier]
    seen = set()
    while frontier:
        name, depth = frontier.pop(0)
        if name in seen or depth > UPSTREAM_SEARCH_DEPTH:
            continue
        seen.add(name)
        node = nodes.get(name)
        if node is not None and node["type"] == "ShaderNodeTexImage" and node.get("image"):
            return node["image"]
        frontier.extend((link["from_node"], depth + 1) for link in incoming.get(name, []))
    return None


def check_expectations(dump, args):
    """Return the list of failed --expect-* assertions; an empty list means every expectation held."""
    failures = []
    checks = [("Transmission Weight", args.expect_transmission), ("IOR", args.expect_ior),
              ("Roughness", args.expect_roughness), ("Metallic", args.expect_metallic)]
    if args.expect_opaque:
        checks.append(("Transmission Weight", 0.0))
    requested = any(expected is not None for _, expected in checks) or args.expect_base_color_image \
        or args.expect_emission_image or args.expect_material is not None
    if not requested:
        return failures
    candidates = [material for material in dump["materials"]
                  if args.expect_material is None or material["name"] == args.expect_material]
    if args.expect_material is not None and not candidates:
        failures.append("material '%s' was not found" % args.expect_material)
        return failures
    checked = 0
    for material in candidates:
        node_name, principled = _principled(material)
        if principled is None:
            if args.expect_material is not None:
                failures.append("material '%s' has no Principled BSDF node" % material["name"])
            continue
        checked += 1
        for name, expected in checks:
            if expected is None:
                continue
            actual = principled.get(name)
            if not isinstance(actual, (int, float)) or abs(float(actual) - expected) > args.expect_tolerance:
                failures.append("material '%s': %s is %r, expected %r (tolerance %r)"
                                % (material["name"], name, actual, expected, args.expect_tolerance))
        if args.expect_base_color_image and _upstream_image(material, node_name, "Base Color") is None:
            failures.append("material '%s': Base Color is not fed by an Image Texture" % material["name"])
        if args.expect_emission_image and _upstream_image(material, node_name, "Emission Color") is None:
            failures.append("material '%s': Emission Color is not fed by an Image Texture" % material["name"])
    if checked == 0:
        failures.append("no material with a Principled BSDF node was found")
    return failures


def parse_arguments(argv):
    parser = argparse.ArgumentParser(prog="readback.py", description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    source = parser.add_mutually_exclusive_group()
    source.add_argument("--blend", help="the .blend to open; omitted when Blender already loaded it")
    source.add_argument("--import-glb", help="a GLB to import through io_scene_gltf2 into an empty scene")
    parser.add_argument("--out", required=True, help="the JSON dump to write")
    parser.add_argument("--include-values", action="store_true", help="embed bulk arrays, not only their hashes")
    parser.add_argument("--expect-source-package", help="compare saved source carriers to every original package member")
    parser.add_argument("--expect-source-dump", help="compare recovered ModelDocument bytes to a separate original source dump")
    parser.add_argument("--expect-material", help="restrict --expect-* checks to one material name")
    parser.add_argument("--expect-transmission", type=float, help="required Principled Transmission Weight")
    parser.add_argument("--expect-ior", type=float, help="required Principled IOR")
    parser.add_argument("--expect-roughness", type=float, help="required Principled Roughness")
    parser.add_argument("--expect-metallic", type=float, help="required Principled Metallic")
    parser.add_argument("--expect-opaque", action="store_true", help="require Transmission Weight 0")
    parser.add_argument("--expect-base-color-image", action="store_true",
                        help="require Base Color to be fed by an Image Texture")
    parser.add_argument("--expect-emission-image", action="store_true",
                        help="require Emission Color to be fed by an Image Texture")
    parser.add_argument("--expect-tolerance", type=float, default=DEFAULT_TOLERANCE,
                        help="absolute tolerance for numeric expectations")
    return parser.parse_args(argv)


def _script_arguments():
    if "--" not in sys.argv:
        return []
    return sys.argv[sys.argv.index("--") + 1:]


def _load_source(bpy, args):
    if args.import_glb is not None:
        import addon_utils
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if addon_utils.enable("io_scene_gltf2", default_set=False) is None:
            sys.stderr.write("readback: the io_scene_gltf2 add-on could not be enabled\n")
            return None
        bpy.ops.import_scene.gltf(filepath=os.path.abspath(args.import_glb))
        return "glb"
    if args.blend is not None:
        bpy.ops.wm.open_mainfile(filepath=os.path.abspath(args.blend), load_ui=False)
        return "blend"
    if not bpy.data.filepath:
        sys.stderr.write("readback: pass --blend, --import-glb, or a .blend on Blender's command line\n")
        return None
    return "blend"


def main():
    import bpy
    version = tuple(bpy.app.version)
    if version < MINIMUM_BLENDER:
        sys.stderr.write("readback: Blender %d.%d.%d or newer is required; running %s\n"
                         % (MINIMUM_BLENDER + (bpy.app.version_string,)))
        return 2
    args = parse_arguments(_script_arguments())
    mode = _load_source(bpy, args)
    if mode is None:
        return 2
    dump = build_dump(bpy, mode, args.include_values)
    dump["source_carrier"] = read_source_carrier(bpy, args.include_values, args.expect_source_package,
                                                  args.expect_source_dump)
    failures = check_expectations(dump, args)
    failures.extend(dump["source_carrier"]["failures"])
    dump["expectations"] = {"checked": bool(failures) or _expectations_requested(args), "failures": failures}
    out_path = os.path.abspath(args.out)
    out_dir = os.path.dirname(out_path)
    if out_dir and not os.path.isdir(out_dir):
        os.makedirs(out_dir)
    with open(out_path, "w", encoding="utf-8", newline="\n") as stream:
        json.dump(dump, stream, indent=1, sort_keys=True, ensure_ascii=True)
        stream.write("\n")
    sys.stderr.write("readback: wrote %s\n" % out_path)
    if failures:
        for failure in failures:
            sys.stderr.write("readback: expectation failed: %s\n" % failure)
        return 3
    return 0


def _expectations_requested(args):
    """Report requested checks even when their successful comparison produces no failures."""
    return any(value is not None for value in (args.expect_transmission, args.expect_ior, args.expect_roughness,
                                                args.expect_metallic, args.expect_material, args.expect_source_package,
                                                args.expect_source_dump)) \
        or args.expect_opaque or args.expect_base_color_image or args.expect_emission_image


if __name__ == "__main__":
    sys.exit(main())
