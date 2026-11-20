# SPDX-License-Identifier: 0BSD
"""Shape keys for the Multitool Blender importer."""

import numpy as np

from .contract import F32, PackageError
from .transforms import _clip_name
from .values import _set_prop


# ---------------------------------------------------------------------------
# Shape keys: stored-form morph targets
# ---------------------------------------------------------------------------


def _apply_shape_keys(ctx, obj, geometry, mesh_index, primitive_index):
    """Basis plus one shape key per target, absolute or base + delta in float32; all or nothing.

    Shape keys belong to the mesh datablock, so the first object that uses
    the primitive creates them for every instance. Values come from the
    mesh's rest weights; per-node overrides stay in the node's
    ``mt_morph_weights``.
    """
    if geometry.shape_keys_done:
        return
    mesh_entry = ctx.manifest["meshes"][mesh_index]
    targets = mesh_entry["primitives"][primitive_index].get("morphs") or []
    geometry.shape_keys_done = True
    if not targets:
        return
    weights = mesh_entry.get("morphWeights")
    if weights is None:
        weights = [0.0] * len(targets)
    if len(weights) != len(targets):
        raise PackageError("%s has %d morph targets and %d rest weights."
                           % (geometry.label, len(targets), len(weights)))
    coordinates = []
    rows = []
    for target_index, target in enumerate(targets):
        what = "%s morph %d" % (geometry.label, target_index)
        form = str(target.get("form"))
        if form == "absolute":
            values = ctx.package.read_stream(target.get("absolutePositions"), "Float32", 3, geometry.vertex_count,
                                             what + " positions")
        elif form == "relative":
            deltas = ctx.package.read_stream(target.get("positionDeltas"), "Float32", 3, geometry.vertex_count,
                                             what + " deltas")
            values = np.add(geometry.positions, deltas, dtype=F32)
        else:
            raise PackageError("%s has the unknown form '%s'." % (what, form))
        coordinates.append(np.ascontiguousarray(geometry.to_blender(values, "morph %d positions" % target_index),
                                                dtype=F32))
        rows.append({"name": target.get("name"), "form": form,
                     "normalDeltas": target.get("normalDeltas") is not None,
                     "tangentDeltas": target.get("tangentDeltas") is not None})
    obj.shape_key_add(name="Basis", from_mix=False)
    for target_index, target in enumerate(targets):
        block = obj.shape_key_add(name=_clip_name(str(target.get("name") or ("morph_%04d" % target_index))),
                                  from_mix=False)
        block.data.foreach_set("co", coordinates[target_index].ravel())
        weight = float(weights[target_index])
        block.slider_min = max(-10.0, min(0.0, weight))
        block.slider_max = min(10.0, max(1.0, weight))
        block.value = weight
    key = geometry.mesh.shape_keys
    _set_prop(key, "mt_name", str(mesh_entry.get("name") or ""))
    _set_prop(key, "mt_morph_targets", rows)
    _set_prop(key, "mt_morph_weights", [float(weight) for weight in weights])
    _set_prop(geometry.mesh, "mt_morph_weights", [float(weight) for weight in weights])
