# SPDX-License-Identifier: 0BSD
"""Metadata for the Multitool Blender importer."""

import os
import bpy

from .contract import PackageError, _construction_version
from .runtime_api import _runtime_api_build_hash
from .transport import _PagedRows
from .values import _enum, _optional_int, _set_prop


# ---------------------------------------------------------------------------
# Native state and document metadata
# ---------------------------------------------------------------------------


ELEMENT_KINDS = ("Document", "Scene", "Node", "Mesh", "Primitive", "Material", "Image", "Sampler", "Skin",
                 "Animation", "MorphTarget", "Palette", "Camera")


def _native_owners(ctx, target):
    """The Blender datablocks that carry one native-state row's element (never dispatched on its kind)."""
    kind = _enum(target.get("kind"), ELEMENT_KINDS, what="element kind")
    index = _optional_int(target.get("index"))
    primitive = _optional_int(target.get("primitiveIndex"))

    def require(count, what):
        if index is None or not 0 <= index < count:
            raise PackageError("A native-state row names the absent %s %s." % (what, index))

    if kind == "Document":
        return [ctx.root]
    if kind == "Palette":
        if _construction_version(ctx.manifest) not in (8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 20):
            raise PackageError("Palette native-state targets require package version 8 through 17.")
        if (isinstance(target.get("index"), bool) or not isinstance(target.get("index"), int) or index < 0
                or primitive is not None or target.get("morphTargetIndex") is not None):
            raise PackageError("A palette native-state row requires its original nonnegative palette index.")
        # Palette declarations are explicitly omitted by fidelity rows; preserve the complete native target as metadata.
        return [bpy.context.scene]
    if kind in ("Scene", "Sampler", "Animation"):
        return [bpy.context.scene]
    if kind == "Node":
        require(len(ctx.nodes), "node")
        if getattr(ctx, "direct_node_owners", None) is not None:
            return ctx.direct_node_owners[index]
        return [ctx.nodes[index].object]
    if kind == "Camera":
        require(len(ctx.manifest.get("cameras") or []), "camera")
        data = ctx.camera_data[index]
        return [data if data is not None else bpy.context.scene]
    if kind == "Material":
        require(len(ctx.material_keys), "material")
        return [ctx.materials[(index, key)] for key in ctx.material_keys[index]]
    if kind == "Image":
        require(len(ctx.images), "image")
        variants = getattr(ctx, "image_variants", {})
        owners = [variants[index, mode] for mode in ("CHANNEL_PACKED", "PREMUL") if (index, mode) in variants]
        return owners or [ctx.images[index] if ctx.images[index] is not None else bpy.context.scene]
    if kind == "Skin":
        if index not in ctx.armatures:
            raise PackageError("A native-state row names the absent skin %s." % index)
        return [ctx.armatures[index][0]]
    require(len(ctx.manifest.get("meshes") or []), "mesh")
    primitives = ctx.manifest["meshes"][index].get("primitives") or []
    if kind == "Mesh":
        return [ctx.geometry[(index, position)].mesh for position in range(len(primitives))]
    if primitive is None or not 0 <= primitive < len(primitives):
        raise PackageError("A native-state row names the absent primitive %s of mesh %d." % (primitive, index))
    mesh = ctx.geometry[(index, primitive)].mesh
    if kind == "MorphTarget" and mesh.shape_keys is not None:
        return [mesh.shape_keys]
    return [mesh]


def _attach_native_states(ctx):
    """``mt_native`` on every element with native states: the rows verbatim, in source order."""
    rows_by_owner = {}
    owners = {}
    source_rows = ctx.manifest.get("nativeStates") or []
    paged = isinstance(source_rows, _PagedRows)
    for ordinal, row in enumerate(source_rows):
        for owner in _native_owners(ctx, row.get("target") or {}):
            key = owner.as_pointer()
            owners[key] = owner
            # Retain only ordinals for paged metadata, not all parsed native payloads.
            rows_by_owner.setdefault(key, []).append(ordinal if paged else row)
    for key, rows in rows_by_owner.items():
        if paged:
            owners[key]["mt_native"] = source_rows.json_text(rows)
        else:
            _set_prop(owners[key], "mt_native", rows)


def _apply_document_metadata(ctx):
    """Store document metadata and every v12Ã¢â‚¬â€œv15 source clip once on the scene, independently of executable actions."""
    scene = bpy.context.scene
    manifest = ctx.manifest
    _set_prop(scene, "mt_package_version", int(manifest.get("packageVersion")))
    _set_prop(scene, "mt_construction_version", manifest.get("constructionVersion"))
    _set_prop(scene, "mt_samplers", manifest.get("samplers") or None)
    missing = [{"index": index, "image": entry} for index, entry in enumerate(manifest.get("images") or [])
               if entry.get("missing") is not None]
    _set_prop(scene, "mt_missing_images", missing or None)
    count = _optional_int(manifest.get("animationCount"), 0)
    _set_prop(scene, "mt_animation_count", count)
    _set_prop(ctx.root, "mt_animation_count", count)
    if _construction_version(manifest) in (12, 13, 14, 15, 16, 17):
        _set_prop(scene, "mt_animation_sources", manifest.get("animationSources"))


def _summary(ctx, output_path):
    """The one-line JSON result for stdout, stating the Blender version and build that wrote the file."""
    result = {
        "schema": "multitool.blender-import/1",
        "output": os.path.basename(output_path),
        "blender": bpy.app.version_string,
        "blenderVersion": list(bpy.app.version),
        "buildHash": _runtime_api_build_hash(bpy),
        "packageVersion": ctx.manifest["packageVersion"],
        "nodes": len(ctx.nodes),
        "presentationObjects": sum(1 for record in ctx.nodes if record.presentation is not None),
        "pivotObjects": sum(1 for record in ctx.nodes if record.pivot is not None),
        "anchorObjects": sum(1 for record in ctx.nodes if record.anchor is not None),
        "primitiveMeshes": len(ctx.geometry),
        "primitiveObjects": len(ctx.primitive_objects),
        "materials": len(ctx.materials),
        "images": sum(1 for image in ctx.images if image is not None),
        "missingImages": sum(1 for image in ctx.images if image is None),
        "armatures": len(ctx.armatures),
        "layerSets": len(ctx.manifest.get("layerSets") or []),
        "animationCount": _optional_int(ctx.manifest.get("animationCount"), 0),
    }
    if ctx.bind_projection_errors:
        result["bindProjectionErrors"] = ctx.bind_projection_errors
    return result
