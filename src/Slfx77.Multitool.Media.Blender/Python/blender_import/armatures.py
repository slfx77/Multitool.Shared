# SPDX-License-Identifier: 0BSD
"""Armatures for the Multitool Blender importer."""

import numpy as np
import bpy

from .animation_values import _animation_matrix, _animation_skin_helper
from .bind_pose import _bone_names, _joint_parent, _skin_joint_plan
from .contract import BONE_DISPLAY_METERS, PackageError, _evaluation_version
from .scene import _root_scale
from .skin_geometry import _animation_skin_groups
from .skin_normal_transport import _animation_normal_install
from .stored_rest import _armature_static_bounds, _verify_armature_static_matrix
from .transforms import _clip_name, _from_matrix, _to_matrix
from .values import _optional_int, _set_prop


def _create_armature_rest(name, names, parents, rests, length, root, numeric, lengths=None):
    """Use the same native edit-bone construction for preparation and final import, including parent finalization."""
    data = bpy.data.armatures.new(name)
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = root
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    try:
        created = []
        for index, bone_name in enumerate(names):
            bone = data.edit_bones.new(bone_name)
            bone.head = (0.0, 0.0, 0.0)
            bone.tail = (0.0, length if lengths is None else lengths[index], 0.0)
            bone.matrix = _to_matrix(rests[index])
            created.append(bone)
        for index, bone in enumerate(created):
            if parents[index] is not None:
                bone.parent = created[parents[index]]
            if numeric:
                bone.use_connect = False
                bone.inherit_scale = "NONE"
        names = [bone.name for bone in created]
    finally:
        bpy.ops.object.mode_set(mode="OBJECT")
    return obj, names


def _create_armature_helper(bone_name, parent, child_inverse, helper_matrix, length):
    """Store the actual helper parent inverse through native RNA in both preparation and final import."""
    target = bpy.data.objects.new(_clip_name("%s mt_bind" % bone_name), None)
    target.empty_display_type = "PLAIN_AXES"
    target.empty_display_size = length
    bpy.context.scene.collection.objects.link(target)
    target.parent = parent
    target.matrix_parent_inverse = child_inverse @ _to_matrix(helper_matrix)
    return target


def _make_armature(ctx, skin_index, skin):
    """One armature per skin under mt_root; bones rest at the rigid bind pose and copy their joints."""
    static_bounds = _armature_static_bounds(ctx.manifest, skin_index, skin) if skin.get("staticBounds") is not None else None
    mode, joints, binds, plan = _skin_joint_plan(ctx, skin_index, skin)
    name = str(skin.get("name") or ("skin_%04d" % skin_index))
    names = _bone_names(ctx, joints)
    length = BONE_DISPLAY_METERS / max(_root_scale(ctx.manifest), 1e-30)
    parents = [_joint_parent(ctx, joints, index) for index in range(len(joints))]
    obj, names = _create_armature_rest(name, names, parents, [row[0] for row in plan], length, ctx.root,
                                     _evaluation_version(ctx.manifest) == 4)
    data = obj.data

    joint_rows = []
    for joint_index, bone_name in enumerate(names):
        node_index = joints[joint_index]
        record = ctx.nodes[node_index]
        _rest, helper_matrix, method = plan[joint_index]
        if _evaluation_version(ctx.manifest) == 4:
            inverse_bind = (np.eye(4) if mode == "JointLocalIdentity" else
                            _animation_matrix(binds[joint_index], "animated inverse bind"))
            if static_bounds is not None:
                _verify_armature_static_matrix(static_bounds, joint_index, data.bones[bone_name].matrix_local, False)
            helper_matrix = _animation_skin_helper(inverse_bind, _from_matrix(data.bones[bone_name].matrix_local))
        # A joint follows the node's attach object: the controller of an ordinary node; for a camera-facing node the
        # presentation child (which carried the node's constraint before the controller split), or the pivot empty
        # under it, whose world already composes the residual that record.child_inverse (now identity) used to add.
        target = record.attach
        if helper_matrix is not None:
            target = _create_armature_helper(bone_name, record.attach, record.child_inverse, helper_matrix, length)
            if static_bounds is not None:
                _verify_armature_static_matrix(static_bounds, joint_index, target.matrix_parent_inverse, True)
            _set_prop(target, "mt_name", bone_name)
            _set_prop(target, "mt_bind", "helper")
            _set_prop(target, "mt_skin_index", skin_index)
            _set_prop(target, "mt_joint_index", joint_index)
            record.owned.append(target)
        pose_bone = obj.pose.bones[bone_name]
        pose_bone.rotation_mode = "QUATERNION"
        if method != "singular":
            constraint = pose_bone.constraints.new("COPY_TRANSFORMS")
            constraint.name = "mt_joint"
            constraint.target = target
            constraint.target_space = "WORLD"
            constraint.owner_space = "WORLD"
            constraint.mix_mode = "REPLACE"
            if _evaluation_version(ctx.manifest) == 4:
                constraint.influence = 1.0
                constraint.remove_target_shear = False
        _set_prop(pose_bone, "mt_joint_index", joint_index)
        bone = data.bones[bone_name]
        _set_prop(bone, "mt_name", str(ctx.manifest["nodes"][node_index].get("name") or ""))
        _set_prop(bone, "mt_joint_index", joint_index)
        _set_prop(bone, "mt_node_index", node_index)
        joint_rows.append({"joint": joint_index, "node": node_index, "bone": bone_name, "method": method})

    _set_prop(obj, "mt_name", name)
    _set_prop(obj, "mt_skin_index", skin_index)
    _set_prop(obj, "mt_bind", "jointLocalIdentity" if mode == "JointLocalIdentity" else "inverseBind")
    _set_prop(obj, "mt_bind_matrices", binds)
    _set_prop(obj, "mt_bind_projection", skin.get("bindProjection"))
    _set_prop(obj, "mt_bind_joints", joint_rows)
    _set_prop(obj, "mt_skeleton_root", skin.get("skeletonRoot"))
    _set_prop(obj, "mt_extras", skin.get("extras"))
    _set_prop(data, "mt_name", name)
    _set_prop(data, "mt_skin_index", skin_index)
    owner = skin.get("skeletonRoot")
    ctx.nodes[int(owner if owner is not None else joints[0])].owned.append(obj)
    ctx.armatures[skin_index] = (obj, names)


def _make_armatures(ctx):
    """Build every skin's armature in index order."""
    for skin_index, skin in enumerate(ctx.manifest.get("skins") or []):
        _make_armature(ctx, skin_index, skin)


def _write_weights(ctx, obj, geometry, influences, joint_count):
    """N influence lanes per vertex as vertex-group weights; duplicate joints in one vertex are summed.

    Zero sums add no membership. Blender stores weights in [0, 1]; the count
    of sums it had to clamp is returned so the object can record it. The writer
    lowers an admitted signed lane (BlendSkinLaneLowering: a negative weight on a
    joint none of the vertex's positive lanes uses, whose lanes sum to one within
    the unchanged tolerance, is written as 0 and the vertex's positive lanes are
    rescaled, reported with a measured row), so this clamp never meets such a
    lane. It still meets the negative lanes the writer does not admit: a negative
    weight on a joint that also carries a positive lane, or a signed vertex whose
    lanes miss one. An animated package refuses those primitives, but a static
    package writes their lanes as stored, and the clamp records them here.
    """
    lanes = _optional_int(influences.get("influencesPerVertex"), 0)
    if lanes < 1:
        raise PackageError("%s declares %d influences per vertex." % (geometry.label, lanes))
    count = geometry.vertex_count
    joints = ctx.package.read_stream(influences.get("joints"), "Int32", lanes, count, geometry.label + " skin joints")
    weights = ctx.package.read_stream(influences.get("weights"), "Float32", lanes, count,
                                      geometry.label + " skin weights")
    joints = joints.reshape((count, lanes))
    weights = weights.reshape((count, lanes))
    if count and (int(joints.min()) < 0 or int(joints.max()) >= joint_count):
        raise PackageError("%s references a joint outside its skin's %d joints." % (geometry.label, joint_count))
    joints = geometry.to_blender(joints, "skin joints")
    weights = geometry.to_blender(weights, "skin weights")
    vertices = np.repeat(np.arange(len(joints), dtype=np.int64), lanes)
    keys = vertices * joint_count + joints.ravel().astype(np.int64)
    unique, inverse = np.unique(keys, return_inverse=True)
    sums = np.zeros(len(unique), dtype=np.float64)
    np.add.at(sums, inverse, weights.ravel().astype(np.float64))
    keep = sums != 0.0
    unique = unique[keep]
    sums = sums[keep]
    clamped = int(np.count_nonzero((sums < 0.0) | (sums > 1.0)))
    groups = obj.vertex_groups
    member_vertices = unique // joint_count
    member_joints = unique % joint_count
    for joint in np.unique(member_joints):
        mask = member_joints == joint
        joint_vertices = member_vertices[mask]
        joint_weights = sums[mask].astype(np.float32)
        for weight in np.unique(joint_weights):
            groups[int(joint)].add(joint_vertices[joint_weights == weight].tolist(), float(weight), "REPLACE")
    return clamped


def _bind_skin(ctx, obj, geometry, primitive, skin_index):
    """Vertex groups named after the bones (group index = joint index) and an Armature modifier."""
    if skin_index not in ctx.armatures:
        raise PackageError("A node names the absent skin %d." % skin_index)
    armature, names = ctx.armatures[skin_index]
    influences = primitive.get("influences")
    _set_prop(obj, "mt_skin_index", skin_index)
    if influences is None:
        _set_prop(obj, "mt_bind", "noInfluences")
        return
    if _evaluation_version(ctx.manifest) == 4:
        write_weights = _animation_skin_groups(obj, names)
    else:
        for bone_name in names:
            obj.vertex_groups.new(name=bone_name)
        write_weights = geometry.label not in ctx.weighted_meshes
    if write_weights:
        clamped = _write_weights(ctx, obj, geometry, influences, len(names))
        ctx.weighted_meshes.add(geometry.label)
        if clamped:
            _set_prop(obj.data if _evaluation_version(ctx.manifest) == 4 else geometry.mesh, "mt_skin_weights_clamped", clamped)
    modifier = obj.modifiers.new(name="Armature", type="ARMATURE")
    modifier.object = armature
    modifier.use_vertex_groups = True
    modifier.use_bone_envelopes = False
    if _evaluation_version(ctx.manifest) == 4:
        modifier.use_deform_preserve_volume = False
    if "normalInfluences" in primitive:
        _animation_normal_install(obj, armature, names, primitive)
