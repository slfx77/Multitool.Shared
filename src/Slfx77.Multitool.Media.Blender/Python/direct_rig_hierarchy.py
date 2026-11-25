# SPDX-License-Identifier: 0BSD
"""Inspectable original helper objects, separate from the prepared skin deformation graph."""

import numpy as np


MAXIMUM_NODES = 65536
MAXIMUM_BIND_TEXT = 1024


def _require(model, condition, message):
    if not condition:
        raise model.PackageError("Direct source hierarchy: " + message)


def _validate_binds(model, rigs):
    """Require each rig's optional Granny 1 bind metadata to be one bounded text or null per joint."""
    for rig in rigs:
        binds = rig.get("granny1Binds")
        _require(model, binds is None or (isinstance(binds, list) and len(binds) == len(rig["boneNodes"]) and all(
            bind is None or (isinstance(bind, str) and len(bind) <= MAXIMUM_BIND_TEXT) for bind in binds)),
            "invalid Granny 1 bind metadata.")


def _folded(model, value, count, nodes):
    """Read the folded Granny 1 split nodes: ascending distinct indices whose local matrix is the identity."""
    folded = value.get("folded")
    if folded is None:
        return set()
    _require(model, isinstance(folded, list) and all(type(index) is int and 0 <= index < count for index in folded)
             and folded == sorted(set(folded)), "invalid folded split-node list.")
    for index in folded:
        local = model._animation_matrix(nodes[index].get("localMatrix"), "folded split-node local matrix")
        _require(model, np.array_equal(np.asarray(local, dtype=np.float64), np.eye(4))
                 and nodes[index].get("mesh") is None and nodes[index].get("skin") is None,
                 "a folded split node must be an identity node without geometry.")
    return set(folded)


def validate(model, manifest, rigs):
    """Require a complete static nonjoint forest; absent metadata retains the older direct layout.

    A Granny 1 split rig places an identity node between a parent joint and its child joint. The writer folds
    such a node into the child bone's parenting operand and lists it under ``folded`` instead of giving it a row,
    so no object is created for it. Any other nonjoint node below a joint still needs a bone attachment and is
    refused.
    """
    _validate_binds(model, rigs)
    value = manifest.get("directHierarchy")
    if value is None:
        return None
    nodes = manifest.get("nodes")
    _require(model, isinstance(nodes, list) and 0 < len(nodes) <= MAXIMUM_NODES, "invalid node table.")
    _require(model, isinstance(value, dict) and type(value.get("version")) is int and value["version"] == 1
             and isinstance(value.get("nodes"), list), "unsupported declaration.")
    count = len(nodes)
    joints = {node for rig in rigs for node in rig["boneNodes"]}
    parents = [None] * count
    for index, node in enumerate(nodes):
        _require(model, isinstance(node, dict), "invalid node declaration.")
        children = node.get("children")
        _require(model, isinstance(children, list) and len(children) <= count, "invalid child list.")
        for child in children:
            _require(model, type(child) is int and 0 <= child < count and parents[child] is None,
                     "absent or multiply parented child.")
            parents[child] = index
    folded = _folded(model, value, count, nodes)
    below = joints | folded
    for index, node in enumerate(nodes):
        parent = node.get("parent")
        _require(model, (parent is None or type(parent) is int) and parent == parents[index],
                 "parent and child declarations disagree.")
        if index in folded:
            _require(model, index not in joints and parent in below, "a folded split node must sit below a joint.")
        else:
            _require(model, index in joints or parent not in below,
                     "a nonjoint child needs animated source-bone attachment.")
    pending = [index for index, parent in enumerate(parents) if parent is None]
    cursor = 0
    while cursor < len(pending):
        pending.extend(nodes[pending[cursor]]["children"])
        cursor += 1
    _require(model, cursor == count, "cyclic source parents.")
    expected = [index for index in range(count) if index not in joints and index not in folded]
    rows = value["nodes"]
    _require(model, len(rows) == len(expected), "incomplete nonjoint node table.")
    for index, row in zip(expected, rows):
        _require(model, isinstance(row, dict) and type(row.get("node")) is int and row["node"] == index,
                 "nonjoint nodes must retain complete source order.")
        model._animation_matrix(nodes[index].get("localMatrix"), "source helper local matrix")
        model._animation_matrix(row.get("localMatrix"), "effective source helper local matrix")
        model._animation_matrix(row.get("worldMatrix"), "source helper world matrix")
    return rows


def create(model, ctx, rigs):
    """Create only source carriers, preserving matrix storage and real helper parenting without driving geometry."""
    rows = validate(model, ctx.manifest, rigs)
    if not rows:
        return {}
    import bpy
    from mathutils import Matrix

    collection = bpy.data.collections.new("Source hierarchy")
    bpy.context.scene.collection.children.link(collection)
    model._set_prop(collection, "mt_source_hierarchy", 1)
    result = {}
    by_index = {row["node"]: row for row in rows}
    for row in rows:
        index = row["node"]
        entry = ctx.manifest["nodes"][index]
        name = str(entry.get("name") or ("node_%04d" % index))
        obj = bpy.data.objects.new(model._clip_name(name), None)
        collection.objects.link(obj)
        obj.empty_display_type = "PLAIN_AXES"
        obj.empty_display_size = model.BONE_DISPLAY_METERS / model._root_scale(ctx.manifest)
        obj.hide_render = True
        obj.rotation_mode = "QUATERNION"
        obj.matrix_basis = Matrix.Identity(4)
        local = np.asarray(row["localMatrix"], dtype=np.float32)
        world = np.asarray(row["worldMatrix"], dtype=np.float32)
        for key, value in (("mt_name", name), ("mt_node_index", index),
                           ("mt_source_parent_index", -1 if entry.get("parent") is None else entry["parent"]),
                           ("mt_source_children", entry["children"]), ("mt_local_matrix", local.tolist()),
                           ("mt_source_world_matrix", world.tolist()), ("mt_role", entry.get("role")),
                           ("mt_mesh_index", entry.get("mesh")), ("mt_skin_index", entry.get("skin")),
                           ("mt_granny2_transform", entry.get("granny2Transform")), ("mt_extras", entry.get("extras"))):
            model._set_prop(obj, key, value)
        if entry.get("granny2Transform") is not None:
            model._set_prop(obj, "mt_authored_local_matrix", entry["localMatrix"])
        result[index] = (obj, model._matrix_from_row_major(world.tolist()))
    for index, (obj, _) in result.items():
        entry = ctx.manifest["nodes"][index]
        parent = entry.get("parent")
        obj.parent = ctx.root if parent is None else result[parent][0]
        # Full source matrices, including shear, live in the same un-decomposed storage used
        # by ordinary matrix controllers. This changes no mesh/armature object transform.
        obj.matrix_parent_inverse = model._matrix_from_row_major(by_index[index]["localMatrix"])
        actual = np.asarray(model._matrix_to_row_major(obj.matrix_parent_inverse), dtype=np.float32)
        expected = np.asarray(by_index[index]["localMatrix"], dtype=np.float32)
        _require(model, np.array_equal(actual.view(np.uint32), expected.view(np.uint32)),
                 "native helper storage changed the source local matrix.")
    return result


def link_rigs(model, ctx, sources, rigs):
    """Provide real armature links and stable bone names/indices without duplicating bones or reparenting the rig.

    Each bone whose rest the writer read from a Granny 1 bind frame also keeps that frame, verbatim, as the
    source-only ``mt_granny1_bind`` text; it drives nothing.
    """
    for rig in rigs:
        binds = rig.get("granny1Binds")
        if binds is None:
            continue
        owner, names = ctx.armatures[rig["skin"]]
        for joint, bind in enumerate(binds):
            for target in (owner.data.bones[names[joint]], owner.pose.bones[names[joint]]):
                model._set_prop(target, "mt_granny1_bind", bind)
    if ctx.manifest.get("directHierarchy") is None:
        return
    joint_names = {}
    for rig in rigs:
        skin = rig["skin"]
        owner, names = ctx.armatures[skin]
        joint_names[skin] = dict(zip(rig["boneNodes"], names))
        for joint, node in enumerate(rig["boneNodes"]):
            parent = ctx.manifest["nodes"][node].get("parent")
            for target in (owner.data.bones[names[joint]], owner.pose.bones[names[joint]]):
                model._set_prop(target, "mt_source_parent_index", -1 if parent is None else parent)
                model._set_prop(target, "mt_source_children", ctx.manifest["nodes"][node]["children"])
            if parent in sources:
                source = sources[parent][0]
                source["mt_rig_%04d" % skin] = owner
                source["mt_joint_%04d_%04d" % (skin, joint)] = names[joint]
                owner["mt_source_parent_%04d" % joint] = source
    for index, (source, _) in sources.items():
        skin = ctx.manifest["nodes"][index].get("skin")
        if skin is not None:
            owner = ctx.armatures[skin][0]
            source["mt_rig_%04d" % skin] = owner
            prefix = "mt_source_mesh_" if ctx.manifest["nodes"][index].get("mesh") is not None else "mt_source_node_"
            owner[prefix + "%04d" % index] = source
    for node, _, _, obj in ctx.primitive_objects:
        skin = ctx.manifest["nodes"][node]["skin"]
        if node in joint_names[skin]:
            obj["mt_source_joint"] = joint_names[skin][node]
