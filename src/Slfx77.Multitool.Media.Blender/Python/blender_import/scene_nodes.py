# SPDX-License-Identifier: 0BSD
"""Scene nodes for the Multitool Blender importer."""

import bpy
from mathutils import Matrix, Vector

from .animation_values import _animation_matrix
from .contract import BONE_DISPLAY_METERS, PackageError, _construction_version, _evaluation_version
from .render_state import _never_drawn
from .scene import _root_scale
from .transforms import _clip_name, _has_shear, _is_identity, _to_matrix
from .values import (
    _enum, _matrix_from_row_major, _matrix_to_row_major, _progress, _set_prop, _trs_from_manifest, _vec,
)


# ---------------------------------------------------------------------------
# Objects: one per node, real parenting under mt_root
# ---------------------------------------------------------------------------


NODE_ROLES = ("Transform", "Joint", "Helper", "Marker", "Collision", "NoDraw")
BILLBOARD_AIMS = ("CameraPlane", "CameraPosition")
BILLBOARD_ROLLS = ("Camera", "FixedUp")
BILLBOARD_MODES = ("None", "AxialY", "CameraPlane")
LAYER_SELECTION_MODES = ("Default", "All", "Explicit")


class _NodeRecord:
    """A node's objects, its exact document-world matrix and what its children compose with."""

    __slots__ = ("index", "entry", "object", "world", "child_inverse", "owned", "presentation", "pivot", "anchor",
                 "attach")

    def __init__(self, index, entry, obj, world, child_inverse):
        self.index = index
        self.entry = entry
        self.object = obj                   # the controller: node identity, exact source transform, every action
        self.world = world                  # document-space world matrix W (without the root)
        self.child_inverse = child_inverse  # matrix_parent_inverse every object parented to ``attach`` uses
        self.owned = [obj]                  # Blender objects that belong to this node (layer sets)
        self.presentation = None            # a camera-facing node's <name>.mt_facing child: anchor and constraint
        self.pivot = None                   # its constant <name>.mt_pivot empty, when the child inverse is not identity
        self.anchor = None                  # its <name>.mt_anchor empty under mt_root, for a nonzero document anchor
        self.attach = obj                   # what the node's children and primitives parent to


def _node_local(entry, index):
    """(local matrix L, translation, rotation, scale, residual) for one node.

    Authored TRS is used as stored. A matrix node is decomposed into
    location, rotation and scale (a reflection becomes negative scale); a
    shear the decomposition cannot hold is the residual X = D^-1 * L, which
    the node's children apply through matrix_parent_inverse (D:580).
    """
    local = _matrix_from_row_major(entry.get("localMatrix"))
    if entry.get("trs") is not None:
        translation, rotation, scale = _trs_from_manifest(entry["trs"])
        return local, translation, rotation, scale, Matrix.Identity(4)
    translation, rotation, scale = local.decompose()
    if not _has_shear(local):
        return local, translation, rotation, scale, Matrix.Identity(4)
    basis = Matrix.LocRotScale(translation, rotation, scale)
    try:
        residual = basis.inverted() @ local
    except ValueError:
        raise PackageError("Node %d has a singular local matrix." % index)
    return local, translation, rotation, scale, residual


def _node_worlds(ctx):
    """Document-world matrices W_i = W_parent * L_i for every node (no root), cycle-checked."""
    nodes = ctx.manifest.get("nodes") or []
    worlds = [None] * len(nodes)
    for start in range(len(nodes)):
        chain = []
        index = start
        while index is not None and worlds[index] is None:
            if index in chain:
                raise PackageError("Node %d is its own ancestor." % index)
            chain.append(index)
            parent = nodes[index].get("parent")
            if parent is not None and not 0 <= int(parent) < len(nodes):
                raise PackageError("Node %d names the absent parent %s." % (index, parent))
            index = None if parent is None else int(parent)
        for index in reversed(chain):
            parent = nodes[index].get("parent")
            local = _matrix_from_row_major(nodes[index].get("localMatrix"))
            worlds[index] = local if parent is None else worlds[int(parent)] @ local
    return worlds


def _camera_facing(entry):
    """Whether a node is camera-facing: a typed billboard, or a legacy presentation billboard other than None.

    Mirrors BlendBillboardConstraints.IsCameraFacing. Such a node is split into its controller and a presentation child.
    """
    if entry.get("billboard") is not None:
        return True
    presentation = entry.get("presentation") or {}
    return _enum(presentation.get("legacyBillboard"), BILLBOARD_MODES, "None", "billboard mode") != "None"


def _matrix_keys_location(entry):
    """Whether a node's complete-matrix channels key its controller's location: a camera-facing node without authored TRS.

    Its controller holds the decomposition of its local matrix in every package version (the facing constraint on its
    presentation child must see an unsheared basis; a shear residual lives on the pivot empty below it), so an admitted
    complete-matrix track, whose every key keeps the rest basis (_animation_presentation_check), is its translation lanes
    M41..M43 and nothing else. Mirrors the C# AnimationMatrixLocation row.
    """
    return entry.get("trs") is None and _camera_facing(entry)


def _billboard_offset(entry):
    """(pivot, anchor) vectors when a typed billboard declares a nonzero one, else None."""
    billboard = entry.get("billboard")
    if billboard is None:
        return None
    pivot = Vector(_vec(billboard.get("pivot"), 3, (0.0, 0.0, 0.0)))
    anchor = Vector(_vec(billboard.get("anchor"), 3, (0.0, 0.0, 0.0)))
    if pivot.length_squared == 0.0 and anchor.length_squared == 0.0:
        return None
    return pivot, anchor


def _display_size(ctx):
    """Empty display size: BONE_DISPLAY_METERS in document units under the root."""
    return BONE_DISPLAY_METERS / max(_root_scale(ctx.manifest), 1e-30)


def _create_node_object(ctx, index, entry, world):
    """Create a node's controller, and for a camera-facing node its presentation child and pivot empty.

    v4 static affine matrices live on the controller's parent inverse without TRS decomposition. A completely
    certified native hierarchy uses this layout even when original TRS is retained as metadata; its all-clip
    admission prohibits component/Euler/basis animation. Ordinary authored TRS keeps its original layout. Except on a
    camera-facing node: its facing constraint on the presentation child must see the decomposed, unsheared basis (Blender's
    COPY_ROTATION and TRACK_TO rebuild from location, rotation and size and would discard a shear, and DAMPED_TRACK and
    LOCKED_TRACK would read their axes from it), so it keeps the v2/v3 decomposition in every version, its shear residual on
    the pivot empty below the constraint, and its complete-matrix channels key the controller's location
    (_matrix_keys_location). A camera-facing controller is never the single mesh object; its primitives are separate
    children of the presentation child (or of the pivot empty), so geometry never carries mt_primitive_index without the
    node's own mt_node_index.
    """
    name = str(entry.get("name") or ("node_%04d" % index))
    mesh_index = entry.get("mesh")
    primitives = []
    if mesh_index is not None:
        if not 0 <= int(mesh_index) < len(ctx.manifest.get("meshes") or []):
            raise PackageError("Node %d names the absent mesh %s." % (index, mesh_index))
        primitives = ctx.manifest["meshes"][int(mesh_index)].get("primitives") or []
    facing = _camera_facing(entry)
    if _construction_version(ctx.manifest) in (13, 14, 15, 16, 17):
        direct_matrix = index in ctx.direct_matrix_nodes
    else:
        direct_matrix = (_evaluation_version(ctx.manifest) == 4 and not facing
                         and (entry.get("trs") is None or getattr(ctx, "native_hierarchy", False)))
    if direct_matrix:
        _local = _to_matrix(_animation_matrix(entry.get("localMatrix"), "native matrix node %d" % index))
        translation, rotation, scale, residual = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1), Matrix.Identity(4)
    else:
        _local, translation, rotation, scale, residual = _node_local(entry, index)
    offset = _billboard_offset(entry)
    single = (len(primitives) == 1 and entry.get("skin") is None and _is_identity(residual) and offset is None
              and not ctx.visibility_enabled and not facing
              and not (_construction_version(ctx.manifest) in (7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17) and ctx.manifest.get("reflectedFaces") is not None
                       and _never_drawn(ctx, entry, primitives[0])))
    data = ctx.geometry[(int(mesh_index), 0)].mesh if single else None
    obj = bpy.data.objects.new(name, data)
    if data is None:
        obj.empty_display_type = "PLAIN_AXES"
        obj.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(obj)
    obj.rotation_mode = "QUATERNION"
    obj.location = translation
    obj.rotation_quaternion = rotation
    obj.scale = scale
    if direct_matrix:
        obj.matrix_parent_inverse = _local
    child_inverse = residual
    if offset is not None:
        child_inverse = residual @ Matrix.Translation(-offset[0])
    record = _NodeRecord(index, entry, obj, world, child_inverse)

    _set_prop(obj, "mt_name", name)
    _set_prop(obj, "mt_node_index", index)
    _set_prop(obj, "mt_local_matrix", [float(value) for value in entry.get("localMatrix") or []])
    if direct_matrix and entry.get("trs") is not None:
        _set_prop(obj, "mt_source_trs", entry["trs"])
    _set_prop(obj, "mt_world_composition", entry.get("worldComposition"))
    _set_prop(obj, "mt_granny2_transform", entry.get("granny2Transform"))
    _set_prop(obj, "mt_rigid_skin_binding", entry.get("rigidSkinBinding"))
    if entry.get("role") is not None:
        _set_prop(obj, "mt_role", _enum(entry.get("role"), NODE_ROLES, what="node role"))
    _set_prop(obj, "mt_presentation", entry.get("presentation"))
    _set_prop(obj, "mt_billboard", entry.get("billboard"))
    if entry.get("morphWeights") is not None:
        _set_prop(obj, "mt_morph_weights", [float(weight) for weight in entry["morphWeights"]])
    if mesh_index is not None:
        _set_prop(obj, "mt_mesh_index", int(mesh_index))
    if entry.get("skin") is not None:
        _set_prop(obj, "mt_skin_index", int(entry["skin"]))
    if not _is_identity(residual):
        _set_prop(obj, "mt_shear_residual", _matrix_to_row_major(residual))
    _set_prop(obj, "mt_extras", entry.get("extras"))
    if facing:
        _create_presentation_objects(ctx, record, name)
    if single:
        _set_prop(obj, "mt_primitive_index", 0)
        ctx.primitive_objects.append((index, int(mesh_index), 0, obj))
    return record, primitives


def _create_presentation_objects(ctx, record, name):
    """The presentation child <name>.mt_facing of a camera-facing controller, and its pivot empty when needed.

    The presentation child has an identity parent inverse and an identity location, rotation and scale; a nonzero anchor
    is its first constraint (_place_billboard_anchor) and the facing constraint follows (_apply_billboards). When the
    node's children must compose with a pivot or shear residual, the constant empty <name>.mt_pivot under it carries
    ``residual @ Translation(-pivot)`` as its own matrix_parent_inverse, which no action ever keys, so a child's
    matrix_parent_inverse stays free for its own LocalMatrix F-curves and the node's children and primitives then use an
    identity parent inverse.
    """
    label = str(record.entry.get("name") or "")
    facing = bpy.data.objects.new(_clip_name(name + ".mt_facing"), None)
    facing.empty_display_type = "PLAIN_AXES"
    facing.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(facing)
    facing.parent = record.object
    facing.matrix_parent_inverse = Matrix.Identity(4)
    _set_prop(facing, "mt_name", label)
    _set_prop(facing, "mt_facing_node_index", record.index)
    record.presentation = facing
    record.attach = facing
    record.owned.append(facing)
    if _is_identity(record.child_inverse):
        return
    pivot = bpy.data.objects.new(_clip_name(name + ".mt_pivot"), None)
    pivot.empty_display_type = "PLAIN_AXES"
    pivot.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(pivot)
    pivot.parent = facing
    pivot.matrix_parent_inverse = record.child_inverse
    _set_prop(pivot, "mt_name", label)
    _set_prop(pivot, "mt_pivot_node_index", record.index)
    record.pivot = pivot
    record.attach = pivot
    record.owned.append(pivot)
    record.child_inverse = Matrix.Identity(4)


def _create_primitive_objects(ctx, record, primitives):
    """One child object per primitive, under the node's attach object; skinned primitives sit under mt_root.

    The single-mesh test reads the attach object, the object that would hold the mesh: a camera-facing node's attach
    object is its presentation child or pivot empty, which never holds one, so its primitives are always separate.
    """
    entry = record.entry
    if not primitives or record.attach.data is not None:
        return
    mesh_index = int(entry["mesh"])
    name = record.object.name
    skinned = entry.get("skin") is not None
    for primitive_index in range(len(primitives)):
        geometry = ctx.geometry[(mesh_index, primitive_index)]
        obj = bpy.data.objects.new(_clip_name("%s.%03d" % (name, primitive_index)), geometry.mesh)
        bpy.context.scene.collection.objects.link(obj)
        if skinned:
            obj.parent = ctx.root
        else:
            obj.parent = record.attach
            obj.matrix_parent_inverse = record.child_inverse
        _set_prop(obj, "mt_name", str(entry.get("name") or ""))
        _set_prop(obj, "mt_node_index", record.index)
        _set_prop(obj, "mt_mesh_index", mesh_index)
        _set_prop(obj, "mt_primitive_index", primitive_index)
        record.owned.append(obj)
        ctx.primitive_objects.append((record.index, mesh_index, primitive_index, obj))


def _make_objects(ctx):
    """Create every node object in index order, then parent them, then their primitive objects."""
    nodes = ctx.manifest.get("nodes") or []
    worlds = _node_worlds(ctx)
    pending = []
    for index, entry in enumerate(nodes):
        record, primitives = _create_node_object(ctx, index, entry, worlds[index])
        ctx.nodes.append(record)
        pending.append(primitives)
    for record in ctx.nodes:
        parent = record.entry.get("parent")
        local_parent_inverse = record.object.matrix_parent_inverse.copy() if _evaluation_version(ctx.manifest) == 4 else None
        if parent is None:
            record.object.parent = ctx.root
            if local_parent_inverse is not None:
                record.object.matrix_parent_inverse = local_parent_inverse
        else:
            record.object.parent = ctx.nodes[int(parent)].attach
            parent_inverse = ctx.nodes[int(parent)].child_inverse
            # An identity parent inverse (every v4 parent: a pivot or residual lives on the parent's pivot empty) is not
            # multiplied in, so the stored matrix keeps the local matrix's exact bits, negative zeros included; the
            # animation rest keys read this stored value (_animation_parent_inverse_rest).
            if local_parent_inverse is None:
                record.object.matrix_parent_inverse = parent_inverse
            elif _is_identity(parent_inverse):
                record.object.matrix_parent_inverse = local_parent_inverse
            else:
                record.object.matrix_parent_inverse = parent_inverse @ local_parent_inverse
    for record, primitives in zip(ctx.nodes, pending):
        _place_billboard_anchor(ctx, record)
        _create_primitive_objects(ctx, record, primitives)
    _progress("import_model: %d nodes, %d primitive objects" % (len(ctx.nodes), len(ctx.primitive_objects)))


def _place_billboard_anchor(ctx, record):
    """Make a billboard's document-space anchor the presentation child's first constraint, never a stored offset.

    SceneBillboard.Anchor is the document-coordinate offset from the sampled node origin to the facing anchor. The empty
    <name>.mt_anchor sits under mt_root at that offset, and the presentation child's COPY_LOCATION ``mt_billboard_anchor``
    (use_offset, owner and target space CUSTOM with mt_root as the space object) adds it to the child's own document
    position: in mt_root's space the child lands at (node origin + anchor) whatever the node's or its ancestors' animated
    rotation, scale or shear, or an ancestor's facing constraint, while its orientation is untouched. The controller keeps
    the exact source transform, the facing constraint that follows turns about the anchor, and the pivot empty maps the
    node-local pivot onto it.
    """
    billboard = record.entry.get("billboard")
    if billboard is None or record.presentation is None:
        return
    anchor = _vec(billboard.get("anchor"), 3, (0.0, 0.0, 0.0))
    if not any(anchor):
        return
    empty = bpy.data.objects.new(_clip_name(record.object.name + ".mt_anchor"), None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(empty)
    empty.parent = ctx.root
    empty.matrix_parent_inverse = Matrix.Identity(4)
    empty.location = anchor
    _set_prop(empty, "mt_name", str(record.entry.get("name") or ""))
    _set_prop(empty, "mt_anchor_node_index", record.index)
    record.anchor = empty
    record.owned.append(empty)
    constraint = record.presentation.constraints.new("COPY_LOCATION")
    constraint.name = "mt_billboard_anchor"
    constraint.target = empty
    constraint.space_object = ctx.root
    constraint.owner_space = "CUSTOM"
    constraint.target_space = "CUSTOM"
    constraint.use_offset = True
