# SPDX-License-Identifier: 0BSD
"""Collections for the Multitool Blender importer."""

import bpy

from .contract import PackageError
from .scene_nodes import LAYER_SELECTION_MODES
from .transforms import _clip_name
from .values import _enum, _set_prop


# ---------------------------------------------------------------------------
# Layer sets: collections mt_layer:<id>, hidden unless selected
# ---------------------------------------------------------------------------


def _layer_visibility(layer_sets, selection):
    """Visible flag per set: Default and All show default-on sets, Explicit exactly the selected ids."""
    mode = _enum(selection.get("mode"), LAYER_SELECTION_MODES, "Default", "layer selection mode")
    selected = [str(identity) for identity in (selection.get("ids") or [])]
    known = {str(layer.get("id")) for layer in layer_sets}
    for identity in selected:
        if identity not in known:
            raise PackageError("The selected layer '%s' is not in this model." % identity)
    if mode == "Explicit":
        return mode, [str(layer.get("id")) in selected for layer in layer_sets]
    return mode, [bool(layer.get("defaultOn", False)) for layer in layer_sets]


def _enclosing_set(ctx, membership, layer_index, members):
    """The set enclosing a set: the one listing the nearest proper ancestor of its first member."""
    if not members:
        return None
    parent = ctx.manifest["nodes"][members[0]].get("parent")
    seen = set()
    while parent is not None and parent not in seen:
        seen.add(parent)
        owners = [index for index in membership.get(int(parent), []) if index != layer_index]
        if owners:
            return owners[0]
        parent = ctx.manifest["nodes"][int(parent)].get("parent")
    return None


def _make_layer_collections(ctx):
    """One collection per layer set, nested by node ancestry; every owned object moves into its sets."""
    layer_sets = ctx.manifest.get("layerSets") or []
    if not layer_sets:
        return
    mode, visible = _layer_visibility(layer_sets, ctx.manifest.get("layerSelection") or {})
    membership = {}
    members_by_set = []
    for layer_index, layer in enumerate(layer_sets):
        members = [int(member) for member in (layer.get("members") or [])]
        for member in members:
            if not 0 <= member < len(ctx.nodes):
                raise PackageError("Layer set '%s' names the absent node %d." % (layer.get("id"), member))
            if layer_index not in membership.setdefault(member, []):
                membership[member].append(layer_index)
        members_by_set.append(members)

    collections = []
    for layer_index, layer in enumerate(layer_sets):
        identity = str(layer.get("id"))
        collection = bpy.data.collections.new(_clip_name("mt_layer:" + identity))
        collection.hide_viewport = not visible[layer_index]
        collection.hide_render = not visible[layer_index]
        _set_prop(collection, "mt_name", str(layer.get("label") or ""))
        _set_prop(collection, "mt_layer_id", identity)
        _set_prop(collection, "mt_default_on", bool(layer.get("defaultOn", False)))
        _set_prop(collection, "mt_exclusive_group", layer.get("exclusiveGroup"))
        _set_prop(collection, "mt_source_kind", str(layer.get("sourceKind") or ""))
        _set_prop(collection, "mt_members", members_by_set[layer_index])
        _set_prop(collection, "mt_visible", visible[layer_index])
        _set_prop(collection, "mt_layer_selection_mode", mode)
        collections.append(collection)

    parents = [_enclosing_set(ctx, membership, index, members_by_set[index]) for index in range(len(layer_sets))]
    for layer_index, collection in enumerate(collections):
        parent, seen = parents[layer_index], {layer_index}
        while parent is not None and parent not in seen:
            seen.add(parent)
            parent = parents[parent]
        owner = collections[parents[layer_index]] if parents[layer_index] is not None and parent is None \
            else bpy.context.scene.collection
        owner.children.link(collection)

    scene_collection = bpy.context.scene.collection
    for record in ctx.nodes:
        owners = _nearest_membership(ctx, membership, record.index)
        if not owners:
            continue
        for obj in record.owned:
            for layer_index in owners:
                collections[layer_index].objects.link(obj)
            if scene_collection.objects.get(obj.name) is not None:
                scene_collection.objects.unlink(obj)


def _nearest_membership(ctx, membership, node_index):
    """Sets listing the node itself or its nearest ancestor that any set lists."""
    index = node_index
    seen = set()
    while index is not None and index not in seen:
        seen.add(index)
        if index in membership:
            return membership[index]
        parent = ctx.manifest["nodes"][index].get("parent")
        index = None if parent is None else int(parent)
    return []
