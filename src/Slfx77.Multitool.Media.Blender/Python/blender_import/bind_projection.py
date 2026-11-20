# SPDX-License-Identifier: 0BSD
"""Bind projection for the Multitool Blender importer."""

import math
from contextlib import closing
import numpy as np
import bpy

from .bind_pose import _projection_matrix
from .contract import (
    BIND_PROJECTION_BATCH_BYTES, BIND_PROJECTION_BATCH_VERTICES, BIND_PROJECTION_MAXIMUM_JOINTS, F32, I32,
    PackageError,
)
from .transforms import _from_matrix
from .values import _optional_int, _set_prop


def _projection_read_batch(stream, dtype, count, components, what):
    """Read exactly one bounded source batch, retaining its original scalar bits until explicit promotion."""
    length = count * components * dtype.itemsize
    data = stream.read(length)
    if len(data) != length:
        raise PackageError("%s ended before its declared source vertex domain." % what)
    return np.frombuffer(data, dtype=dtype).reshape(count, components)


def _projection_vertex_batches(ctx, primitive, geometry):
    """Stream original skin lanes once in bounded vertex batches; the initial recipe excludes morphs and point welding."""
    influences = primitive.get("influences")
    if primitive.get("points") is not None or primitive.get("morphs"):
        raise PackageError("%s bind projection does not support point welding or morph deformation." % geometry.label)
    if not isinstance(influences, dict):
        raise PackageError("%s bind projection has no original influences." % geometry.label)
    lanes = _optional_int(influences.get("influencesPerVertex"), 0)
    if not 1 <= lanes <= BIND_PROJECTION_MAXIMUM_JOINTS:
        raise PackageError("%s bind projection exceeds its bounded influence domain." % geometry.label)
    count = geometry.vertex_count
    size = min(BIND_PROJECTION_BATCH_VERTICES, max(1, BIND_PROJECTION_BATCH_BYTES // (4 * lanes)))
    with ctx.package.open_stream(influences.get("joints"), "Int32", lanes, count,
                                 geometry.label + " projection joints") as joints_stream:
        with ctx.package.open_stream(influences.get("weights"), "Float32", lanes, count,
                                     geometry.label + " projection weights") as weights_stream:
            for start in range(0, count, size):
                length = min(size, count - start)
                joints = _projection_read_batch(joints_stream, I32, length, lanes, geometry.label + " joints")
                weights = _projection_read_batch(weights_stream, F32, length, lanes, geometry.label + " weights")
                yield start, joints, weights
            if joints_stream.read(1) or weights_stream.read(1):
                raise PackageError("%s has trailing skin samples outside its declared domain." % geometry.label)


def _projection_expected_positions(positions, joints, weights, transforms, root):
    """Evaluate the original complete weighted skin in double; no group merging, clamping or renormalization changes the reference."""
    positions = np.asarray(positions, dtype=np.float64)
    weights = weights.astype(np.float64)
    if (not np.all(np.isfinite(positions)) or not np.all(np.isfinite(weights))
            or np.any(joints < 0) or np.any(joints >= len(transforms))):
        raise PackageError("Bind projection has invalid source positions, weights or joint indices.")
    count, lanes = joints.shape
    # Admission requires every merged group to be representable and a nonzero normalized Blender row.
    keys = np.repeat(np.arange(count, dtype=np.int64), lanes) * len(transforms) + joints.ravel()
    unique, inverse = np.unique(keys, return_inverse=True)
    groups = np.zeros(len(unique), dtype=np.float64)
    np.add.at(groups, inverse, weights.ravel())
    if np.any(groups < 0) or np.any(groups > 1):
        raise PackageError("Bind projection would clamp an authored vertex-group weight.")
    sums = np.zeros(count, dtype=np.float64)
    np.add.at(sums, unique // len(transforms), groups.astype(F32).astype(np.float64))
    if np.any(sums <= 0) or not np.all(np.isfinite(sums)):
        raise PackageError("Bind projection has a vertex without representable nonzero influences.")
    result = np.zeros((count, 3), dtype=np.float64)
    for lane in range(lanes):
        transform = transforms[joints[:, lane]]
        moved = np.einsum("bij,bj->bi", transform[:, :3, :3], positions) + transform[:, :3, 3]
        result += weights[:, lane, None] * moved
    result = result @ root[:3, :3].T + root[:3, 3]
    if not np.all(np.isfinite(result)):
        raise PackageError("Bind projection source evaluation produced nonfinite world positions.")
    return result


def _projection_residual(expected, actual, allowed, what):
    """Reject changed domains and any nonfinite or out-of-budget measured world-space position error."""
    actual = np.asarray(actual, dtype=np.float64)
    if actual.shape != expected.shape or not np.all(np.isfinite(actual)) or not np.all(np.isfinite(expected)):
        raise PackageError("%s has a changed or nonfinite evaluated vertex domain." % what)
    differences = actual - expected
    # Scaling the norm avoids squaring otherwise representable large finite residuals.
    scale = np.max(np.abs(differences), axis=1) if len(differences) else np.empty(0)
    nonzero = scale != 0
    lengths = np.zeros(len(scale), dtype=np.float64)
    lengths[nonzero] = scale[nonzero] * np.sqrt(np.sum((differences[nonzero] / scale[nonzero, None]) ** 2, axis=1))
    error = float(np.max(lengths)) if len(lengths) else 0.0
    if not math.isfinite(error) or error > allowed:
        raise PackageError("%s measured bind-projection error %.17g m exceeds %.17g m." % (what, error, allowed))
    return error


def _measure_bind_projection(ctx, node_index, mesh_index, primitive_index, obj, skin_index, recipe, depsgraph, root):
    """Measure one actual evaluated skin instance while releasing Blender's temporary mesh on every exit."""
    node = ctx.manifest["nodes"][node_index]
    mesh_entry = ctx.manifest["meshes"][mesh_index]
    primitive = mesh_entry["primitives"][primitive_index]
    geometry = ctx.geometry[(mesh_index, primitive_index)]
    if node.get("morphWeights") or mesh_entry.get("morphWeights") or primitive.get("morphs"):
        raise PackageError("%s bind projection does not support rest morph weights." % geometry.label)
    modifiers = list(obj.modifiers)
    reflection = (len(modifiers) == 2 and modifiers[1].type == "NODES"
                  and ctx.reflected_face_group is not None
                  and modifiers[1].node_group == ctx.reflected_face_group[0])
    if ((len(modifiers) != 1 and not reflection) or modifiers[0].type != "ARMATURE"
            or modifiers[0].object != ctx.armatures[skin_index][0]):
        raise PackageError("%s bind projection has an unsupported modifier stack." % geometry.label)
    evaluated = obj.evaluated_get(depsgraph)
    evaluated_mesh = evaluated.to_mesh()
    try:
        if evaluated_mesh is None or len(evaluated_mesh.vertices) != len(geometry.representatives):
            raise PackageError("%s bind projection changed the evaluated vertex count." % geometry.label)
        if len(geometry.vertex_to_blender) != geometry.vertex_count:
            raise PackageError("%s bind projection has an incomplete representative map." % geometry.label)
        actual_world = _from_matrix(evaluated.matrix_world)
        transforms = np.asarray([world @ inverse_bind for world, inverse_bind
                                 in zip(recipe["worlds"], recipe["inverseBinds"], strict=True)])
        maximum = 0.0
        with closing(_projection_vertex_batches(ctx, primitive, geometry)) as batches:
            for start, joints, weights in batches:
                stop = start + len(joints)
                mapped = geometry.vertex_to_blender[start:stop]
                if np.any(mapped < 0) or np.any(mapped >= len(evaluated_mesh.vertices)):
                    raise PackageError("%s bind projection has an invalid representative map." % geometry.label)
                expected = _projection_expected_positions(geometry.positions[start:stop], joints, weights, transforms, root)
                actual = np.asarray([tuple(evaluated_mesh.vertices[int(index)].co) for index in mapped], dtype=np.float64)
                actual = actual @ actual_world[:3, :3].T + actual_world[:3, 3]
                maximum = max(maximum, _projection_residual(expected, actual, recipe["allowed"], geometry.label))
        return maximum
    finally:
        evaluated.to_mesh_clear()


def _verify_bind_projections(ctx):
    """Verify every projected skin against actual dependency-graph output before updating fidelity or permitting a save."""
    if not ctx.bind_projections:
        return
    root = _projection_matrix((ctx.manifest.get("root") or {}).get("matrix"), "projection output root", single=True)
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    errors = {index: 0.0 for index in ctx.bind_projections}
    instances = {index: 0 for index in ctx.bind_projections}
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        skin_index = ctx.manifest["nodes"][node_index].get("skin")
        recipe = ctx.bind_projections.get(skin_index)
        if recipe is None:
            continue
        error = _measure_bind_projection(ctx, node_index, mesh_index, primitive_index, obj, skin_index,
                                         recipe, depsgraph, root)
        errors[skin_index] = max(errors[skin_index], error)
        instances[skin_index] += 1
    if any(count == 0 for count in instances.values()):
        raise PackageError("A bind projection has no evaluated skin instance; its runtime error cannot be established.")
    description = (" Blender's static dependency-graph world positions were compared with the original skin after import; "
                   "the reported maximum is the measured output error in meters. Posed error is not established.")
    for skin_index, error in errors.items():
        row = ctx.bind_projections[skin_index]["row"]
        row["observedError"] = error
        row["description"] = row.get("description", "") + description
        fidelity = ctx.manifest.get("fidelity")
        if getattr(fidelity, "_package_rows", False):
            fidelity.replace(row._transport_row_index, row)
        _set_prop(ctx.armatures[skin_index][0], "mt_bind_projection_error_meters", error)
    _set_prop(ctx.root, "mt_fidelity", ctx.manifest.get("fidelity"))
    ctx.bind_projection_errors = [{"skinIndex": index, "maximumErrorMeters": error} for index, error in errors.items()]
