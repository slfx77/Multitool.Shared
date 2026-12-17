# SPDX-License-Identifier: 0BSD
"""Saved native forward transport of original corner normals through a qualified linear skin.

This component consumes already-associated original corner slots. It neither admits a package nor changes
positions, source normals, pose channels or vertex groups. The graph evaluates Blender's stored deformation
channels and its own Float32 arithmetic; it is not a claim of bitwise original-engine normal execution.
"""

import math

import bpy
import numpy as np

from blender_import.runtime_api import _runtime_api_require


NORMAL_TRANSPORT_ROUTES = ("normalTransport",)
MAXIMUM_JOINTS = 1024  # Nine scalar drivers per joint; avoid an unbounded saved native graph.
MAXIMUM_SLOTS = 4     # The current qualified original raw pipeline has at most four ordered slots.
MAXIMUM_BYTES = 64 * 1024 * 1024
MAXIMUM_ANIMATION_ACTIONS = 1024
MAXIMUM_ANIMATION_ITEMS = 65536  # Aggregate tracks, strips, layers, bags, F-curves and drivers on both children.
SOURCE_ATTRIBUTE = "mt_source_normal"
RAW_ATTRIBUTE = "mt_skin_normal_raw"
MODIFIER_NAME = "mt_skin_normal_transport"
JOINT_PREFIX = "mt_skin_normal_joint_"
WEIGHT_PREFIX = "mt_skin_normal_weight_"


class SkinNormalError(RuntimeError):
    """The requested native transport cannot retain its declared bounded source/coordinate contract."""


def _identity(matrix):
    """Require exact stored identity, including a finite homogeneous border, without decomposition."""
    return all(math.isfinite(matrix[row][column])
               and matrix[row][column] == (1.0 if row == column else 0.0)
               for row in range(4) for column in range(4))


def _animation_items(items, remaining):
    """Charge complete collections before inspecting any member, including muted or unmapped animation."""
    remaining[0] -= len(items)
    if remaining[0] < 0:
        raise SkinNormalError("Normal transport exceeds its bounded animation inspection allowance.")
    return items


def _pose_curves(curves, remaining):
    """Object-owned animation may change bones, but cannot invalidate either identity child transform."""
    for curve in _animation_items(curves, remaining):
        if not curve.data_path.startswith("pose.bones["):
            raise SkinNormalError("Normal transport child animation must target pose bones only.")


def _action(action, seen, remaining):
    """Check every action bag, independently of the currently assigned slot or NLA evaluation state."""
    if action is None:
        return
    identity = action.as_pointer()
    if identity in seen:
        return
    if len(seen) >= MAXIMUM_ANIMATION_ACTIONS:
        raise SkinNormalError("Normal transport exceeds its bounded action count.")
    seen.add(identity)
    if action.is_empty:
        return
    # Blender 5 converts legacy F-curves to layered actions on load; only empty actions remain legacy.
    # Visit all channelbags rather than selecting the active slot, so an unmapped slot cannot hide a transform.
    if not action.is_action_layered:
        raise SkinNormalError("Normal transport cannot inspect this nonempty action representation.")
    for layer in _animation_items(action.layers, remaining):
        for strip in _animation_items(layer.strips, remaining):
            if strip.type != "KEYFRAME":
                raise SkinNormalError("Normal transport requires inspectable keyframe action strips.")
            for bag in _animation_items(strip.channelbags, remaining):
                _pose_curves(bag.fcurves, remaining)


def _animation(owner, seen, remaining):
    """Inspect active actions, every NLA clip and object drivers without mutating animation or following META trees."""
    data = owner.animation_data
    if data is None:
        return
    _pose_curves(data.drivers, remaining)
    _action(data.action, seen, remaining)
    for track in _animation_items(data.nla_tracks, remaining):
        for strip in _animation_items(track.strips, remaining):
            if strip.type != "CLIP" or strip.action is None:
                raise SkinNormalError("Normal transport requires explicit NLA action clips; META strips are unsupported.")
            _action(strip.action, seen, remaining)


def _objects(obj, armature):
    """Admit the importer's common-root identity children so no root or object transform is reapplied."""
    if obj.type != "MESH" or armature.type != "ARMATURE":
        raise SkinNormalError("Normal transport requires a mesh object and an armature object.")
    if obj.parent != armature.parent:
        raise SkinNormalError("Normal transport requires the same mesh and armature parent.")
    seen, remaining = set(), [MAXIMUM_ANIMATION_ITEMS]
    for owner in (obj, armature):
        if (owner.parent_type != "OBJECT" or len(owner.constraints)
                or not _identity(owner.matrix_basis) or not _identity(owner.matrix_parent_inverse)):
            raise SkinNormalError("Normal transport requires unconstrained identity child transforms.")
        _animation(owner, seen, remaining)
    if armature.data.pose_position != "POSE":
        raise SkinNormalError("Normal transport requires evaluated pose channels.")
    if len(obj.modifiers) != 1 or obj.modifiers[0].type != "ARMATURE":
        raise SkinNormalError("Normal transport requires Armature as the only existing modifier.")
    modifier = obj.modifiers[0]
    if (modifier.object != armature or not modifier.use_vertex_groups
            or modifier.use_bone_envelopes or modifier.use_deform_preserve_volume):
        raise SkinNormalError("Normal transport requires a linear vertex-group Armature modifier.")


def _palette(armature, names):
    """Retain exact original palette order and resolve escaped final-channel RNA paths once."""
    if (not isinstance(names, (list, tuple)) or not 1 <= len(names) <= MAXIMUM_JOINTS
            or any(not isinstance(name, str) or not name for name in names)):
        raise SkinNormalError("Normal transport requires a bounded ordered bone-name palette.")
    if len(set(names)) != len(names):
        raise SkinNormalError("Normal transport bone names are repeated.")
    paths = []
    for name in names:
        bone = armature.pose.bones.get(name)
        if bone is None or not bone.bone.use_deform or bone.bone.bbone_segments != 1:
            raise SkinNormalError("Normal transport requires existing ordinary deform bones.")
        if any(not math.isfinite(bone.matrix_channel[row][column]) for row in range(3) for column in range(3)):
            raise SkinNormalError("Normal transport has a nonfinite evaluated deformation channel.")
        paths.append(bone.path_from_id("matrix_channel"))
    return paths


def _arrays(mesh, joints, weights, joint_count):
    """Check complete original corner arrays before allocating scratch or mutating any native data."""
    if (not isinstance(joints, np.ndarray) or not isinstance(weights, np.ndarray)
            or joints.dtype != np.dtype("<i4") or weights.dtype != np.dtype("<f4")
            or joints.ndim != 2 or weights.shape != joints.shape
            or joints.shape[0] != len(mesh.loops) or not 1 <= joints.shape[1] <= MAXIMUM_SLOTS):
        raise SkinNormalError("Normal transport requires matching Int32/Float32 corner arrays with one to four slots.")
    corners = joints.shape[0]
    # Original input arrays, one source-normal read, one scalar scratch lane, and both evaluated normal outputs.
    # Native slot attributes add at most the original arrays' size; include them even when an instance reuses them.
    required = 2 * (joints.nbytes + weights.nbytes) + corners * (12 + 4 + 12 + 12)
    if required > MAXIMUM_BYTES:
        raise SkinNormalError("Normal transport exceeds its 64 MiB array and stored-field allowance.")
    if (np.any(joints < 0) or np.any(joints >= joint_count) or not np.all(np.isfinite(weights))
            or np.any(weights < 0) or np.any(weights > 1)):
        raise SkinNormalError("Normal transport requires valid original joint indices and finite weights in [0, 1].")
    source = mesh.attributes.get(SOURCE_ATTRIBUTE)
    if (source is None or source.data_type != "FLOAT_VECTOR" or source.domain != "CORNER"
            or len(source.data) != corners):
        raise SkinNormalError("Normal transport requires the complete source corner-normal attribute.")
    values = np.empty(corners * 3, dtype="<f4")
    source.data.foreach_get("vector", values)
    if not np.all(np.isfinite(values)):
        raise SkinNormalError("Normal transport source corner normals must be finite.")
    if mesh.attributes.get(RAW_ATTRIBUTE) is not None:
        raise SkinNormalError("The reserved transported-normal attribute already exists on the source mesh.")


def _attributes(mesh, joints, weights):
    """Validate reusable linked-mesh slot attributes bitwise and return only the missing declarations."""
    pending = []
    for slot in range(joints.shape[1]):
        for prefix, data_type, values in ((JOINT_PREFIX, "INT", joints[:, slot]),
                                          (WEIGHT_PREFIX, "FLOAT", weights[:, slot])):
            name = prefix + str(slot)
            existing = mesh.attributes.get(name)
            if existing is None:
                pending.append((name, data_type, values))
                continue
            if existing.domain != "CORNER" or existing.data_type != data_type or len(existing.data) != len(values):
                raise SkinNormalError("An existing normal-transport slot has incompatible storage.")
            stored = np.empty(len(values), dtype=values.dtype)
            existing.data.foreach_get("value", stored)
            if not np.array_equal(stored.view("<u4"), values.view("<u4")):
                raise SkinNormalError("Linked mesh normal transport has different original ordered slots.")
    return pending


def _scalar_driver(socket, armature, path):
    """Read the final native channel with a saved simple expression and dependency-graph-owned timing."""
    driver = socket.driver_add("default_value").driver
    driver.type = "SCRIPTED"
    variable = driver.variables.new()
    variable.name, variable.type = "v", "SINGLE_PROP"
    variable.targets[0].id = armature
    variable.targets[0].data_path = path
    driver.expression = "v"


def _named(group, name, data_type):
    """Read an immutable original corner field by its exact retained attribute name."""
    node = group.nodes.new("GeometryNodeInputNamedAttribute")
    node.data_type = data_type
    node.label = name
    node.inputs["Name"].default_value = name
    return node.outputs["Attribute"]


def _matrices(group, armature, paths):
    """Construct each 3x3 palette entry once from the exact evaluated native chan_mat values."""
    matrices = []
    for joint, path in enumerate(paths):
        node = group.nodes.new("FunctionNodeCombineMatrix")
        node.label = "Original palette joint %d: evaluated deformation" % joint
        for row in range(3):
            for column in range(3):
                socket = node.inputs["Column %d Row %d" % (column + 1, row + 1)]
                # SINGLE_PROP indexes the RNA matrix's raw column-major array, unlike mathutils[row][column].
                # Feed Column C Row R from RNA[C][R]; native saved/reopen rotation readback detects a transpose.
                _scalar_driver(socket, armature, "%s[%d][%d]" % (path, column, row))
        matrices.append(node.outputs["Matrix"])
    return matrices


def _weighted_direction(group, matrices, source, slot):
    """Select one palette matrix per corner, then multiply by that original slot's untouched weight."""
    select = group.nodes.new("GeometryNodeIndexSwitch")
    select.data_type = "MATRIX"
    select.label = "Original ordered slot %d" % slot
    select.index_switch_items.clear()
    for _matrix in matrices:
        select.index_switch_items.new()
    group.links.new(_named(group, JOINT_PREFIX + str(slot), "INT"), select.inputs["Index"])
    for index, matrix in enumerate(matrices):
        group.links.new(matrix, select.inputs[index + 1])
    transform = group.nodes.new("FunctionNodeTransformDirection")
    group.links.new(source, transform.inputs["Direction"])
    group.links.new(select.outputs["Output"], transform.inputs["Transform"])
    scale = group.nodes.new("ShaderNodeVectorMath")
    scale.operation = "SCALE"
    group.links.new(transform.outputs["Direction"], scale.inputs[0])
    group.links.new(_named(group, WEIGHT_PREFIX + str(slot), "FLOAT"), scale.inputs["Scale"])
    return scale.outputs["Vector"]


def _build(group, armature, paths, slots):
    """Save O(joints + slots) nodes with indexed per-corner evaluation and no playback callback."""
    group.interface.new_socket(name="Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    group.interface.new_socket(name="Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    incoming = group.nodes.new("NodeGroupInput")
    outgoing = group.nodes.new("NodeGroupOutput")
    matrices = _matrices(group, armature, paths)
    source = _named(group, SOURCE_ATTRIBUTE, "FLOAT_VECTOR")
    total = _weighted_direction(group, matrices, source, 0)
    for slot in range(1, slots):
        add = group.nodes.new("ShaderNodeVectorMath")
        add.operation = "ADD"
        group.links.new(total, add.inputs[0])
        group.links.new(_weighted_direction(group, matrices, source, slot), add.inputs[1])
        total = add.outputs["Vector"]
    raw = group.nodes.new("GeometryNodeStoreNamedAttribute")
    raw.data_type, raw.domain = "FLOAT_VECTOR", "CORNER"
    raw.inputs["Name"].default_value = RAW_ATTRIBUTE
    group.links.new(incoming.outputs["Geometry"], raw.inputs["Geometry"])
    group.links.new(total, raw.inputs["Value"])
    normalize = group.nodes.new("ShaderNodeVectorMath")
    normalize.operation = "NORMALIZE"
    group.links.new(total, normalize.inputs[0])
    length = group.nodes.new("ShaderNodeVectorMath")
    length.operation = "LENGTH"
    group.links.new(total, length.inputs[0])
    positive = group.nodes.new("ShaderNodeMath")
    positive.operation = "GREATER_THAN"
    positive.inputs[1].default_value = 0.0
    group.links.new(length.outputs["Value"], positive.inputs[0])
    zero = group.nodes.new("GeometryNodeSwitch")
    zero.input_type = "VECTOR"
    zero.label = "Zero weighted direction stays zero; no source-normal fallback"
    zero.inputs["False"].default_value = (0.0, 0.0, 0.0)
    group.links.new(positive.outputs["Value"], zero.inputs["Switch"])
    group.links.new(normalize.outputs["Vector"], zero.inputs["True"])
    normal = group.nodes.new("GeometryNodeSetMeshNormal")
    normal.mode, normal.domain = "FREE", "CORNER"
    group.links.new(raw.outputs["Geometry"], normal.inputs["Mesh"])
    group.links.new(zero.outputs["Output"], normal.inputs["Custom Normal"])
    group.links.new(normal.outputs["Mesh"], outgoing.inputs["Geometry"])


def install(obj, armature, bone_names, corner_joints, corner_weights):
    """Append saved native normal transport immediately after the object's linear Armature modifier.

    ``bone_names`` is the unique ordered original palette. ``corner_joints`` and ``corner_weights`` must be
    matching little-endian Int32 and Float32 NumPy arrays of shape (mesh corner count, 1..4). The caller owns
    original vertex-to-corner correspondence and byte-weight decoding; this function never merges duplicate
    joints, normalizes a weight row, prunes zero slots, or reads vertex groups. Weights must lie in [0, 1], but
    their sum can be any value, including zero. Finite ``mt_source_normal`` CORNER vectors retain raw amplitude.

    Armature must be the only existing modifier. Mesh and armature must be identity children of the same parent,
    without object constraints. Their existing active/NLA actions and drivers may target pose bones only; every
    channelbag, including unmapped slots, is inspected within the action/item caps. Unknown or META strips fail.
    Their shared root therefore cancels between spaces; the graph reads the final native deformation matrix_channel and
    leaves the one outer root normal transformation to Blender. No matrix inverse or TRS reconstruction occurs.
    Execution is Float32 transform-each-slot, scale, ordered add, then normalize: this is the destination schedule,
    not bitidentical Granny SSE weighted-matrix arithmetic. Final writer comparison and error bounds remain open.
    Its output ``mt_skin_normal_raw`` retains the weighted vector for fidelity readback. ``custom_normal`` stores
    the native normalized direction; a zero weighted direction explicitly stores zero without a fallback.

    Complete input and reuse validation precedes scene mutation. Missing slot attributes are added to the mesh,
    including linked instances only when original arrays agree bitwise. The returned NODES modifier owns its saved
    node group and persistent simple-expression drivers. Construction failure retires only newly created data.
    Subsequent topology/deformation modifiers, arbitrary object edits and original-engine equivalence require
    separate admission/readback. Any Blender at or above 5.0 that offers the graph's API is accepted; a missing API
    is refused by name before anything is changed. This routine does not itself export or save a scene.
    """
    _runtime_api_require(bpy, NORMAL_TRANSPORT_ROUTES, SkinNormalError)
    _objects(obj, armature)
    paths = _palette(armature, bone_names)
    _arrays(obj.data, corner_joints, corner_weights, len(paths))
    pending = _attributes(obj.data, corner_joints, corner_weights)
    group, modifier, created = None, None, []
    try:
        group = bpy.data.node_groups.new(MODIFIER_NAME, "GeometryNodeTree")
        _build(group, armature, paths, corner_joints.shape[1])
        for name, data_type, values in pending:
            attribute = obj.data.attributes.new(name, data_type, "CORNER")
            created.append(attribute.name)
            if attribute.name != name:
                raise SkinNormalError("Blender did not retain the exact normal-transport slot name.")
            attribute.data.foreach_set("value", np.ascontiguousarray(values))
        modifier = obj.modifiers.new(name=MODIFIER_NAME, type="NODES")
        modifier.node_group = group
        return modifier
    except Exception:
        if modifier is not None:
            obj.modifiers.remove(modifier)
        for name in reversed(created):
            attribute = obj.data.attributes.get(name)
            if attribute is not None:
                obj.data.attributes.remove(attribute)
        if group is not None:
            bpy.data.node_groups.remove(group)
        raise
