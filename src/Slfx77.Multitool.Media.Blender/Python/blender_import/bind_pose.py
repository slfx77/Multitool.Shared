# SPDX-License-Identifier: 0BSD
"""Bind pose for the Multitool Blender importer."""

import math
import numpy as np

from .animation_values import _animation_matrix, _animation_skin_rest
from .contract import (
    BIND_PROJECTION_MAXIMUM_JOINTS, BIND_PROJECTION_TOLERANCE, F32, PackageError, _evaluation_version,
)
from .transforms import _clip_name, _from_matrix, _is_identity, _is_rigid, _rigid_part, _row_major_array
from .values import _enum


# ---------------------------------------------------------------------------
# Skins: armatures, helper empties, vertex groups
# ---------------------------------------------------------------------------


SKIN_BIND_MODES = ("InverseBind", "JointLocalIdentity")


def _projection_number(value, what):
    """Require a finite nonnegative numeric recipe value, excluding JSON booleans and numeric strings."""
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or value < 0:
        raise PackageError("%s must be a finite nonnegative number." % what)
    return float(value)


def _projection_matrix(values, what, single=False):
    """Decode a finite affine recipe/source matrix, rounding declared Float32 fields before double arithmetic."""
    if (not isinstance(values, list) or len(values) != 16
            or any(isinstance(value, bool) or not isinstance(value, (int, float))
                   or not math.isfinite(value) for value in values)):
        raise PackageError("%s must contain sixteen finite numeric matrix values." % what)
    matrix = np.asarray(values, dtype=np.float64).reshape(4, 4).T
    if single:
        if np.max(np.abs(matrix)) > np.finfo(np.float32).max:
            raise PackageError("%s exceeds its Float32 matrix domain." % what)
        matrix = matrix.astype(F32).astype(np.float64)
    if not np.array_equal(matrix[3], np.array([0.0, 0.0, 0.0, 1.0])):
        raise PackageError("%s is not affine." % what)
    return matrix


def _projection_source_worlds(manifest):
    """Compose original packed Float32 local matrices in double, independently of Blender object decomposition."""
    nodes = manifest.get("nodes") or []
    worlds = [None] * len(nodes)
    for start in range(len(nodes)):
        chain, seen = [], set()
        index = start
        while index is not None and worlds[index] is None:
            if index in seen:
                raise PackageError("A bind projection source hierarchy contains a cycle.")
            seen.add(index)
            chain.append(index)
            parent = nodes[index].get("parent")
            if parent is not None and (isinstance(parent, bool) or not isinstance(parent, int)
                                       or not 0 <= parent < len(nodes)):
                raise PackageError("A bind projection source hierarchy has an invalid parent.")
            index = parent
        for index in reversed(chain):
            local = _projection_matrix(nodes[index].get("localMatrix"), "projection node %d" % index, single=True)
            parent = nodes[index].get("parent")
            worlds[index] = local if parent is None else worlds[parent] @ local
            if not np.all(np.isfinite(worlds[index])):
                raise PackageError("A bind projection source world matrix is nonfinite.")
    return worlds


def _projection_fidelity_row(ctx, skin_index, allowed, analytic_error):
    """Require the single planned approximation row matching this recipe and its accepted output-space bound."""
    rows = [row for row in ctx.manifest.get("fidelity") or []
            if (row.get("target") or {}).get("kind") == "Skin"
            and (row.get("target") or {}).get("index") == skin_index and row.get("featureId") == "bind"]
    if (len(rows) != 1 or rows[0].get("pending") or rows[0].get("outcome") != "Approximated"
            or rows[0].get("reasonCode") != "bind-rigid-projected"
            or rows[0].get("boundsDomain") != "position" or rows[0].get("boundsUnit") != "m"
            or _projection_number(rows[0].get("maximumError"), "bind fidelity maximumError") != allowed
            or _projection_number(rows[0].get("observedError"), "bind fidelity observedError") != analytic_error):
        raise PackageError("Skin %d has no matching bounded bind-projection fidelity row." % skin_index)
    return rows[0]


def _read_bind_projection(ctx, skin_index, skin, joints, binds):
    """Validate an explicit C# rest recipe and source worlds without deriving another rest projection in Python."""
    projection = skin.get("bindProjection")
    if projection is None:
        return None
    if not isinstance(projection, dict) or not 1 <= len(joints) <= BIND_PROJECTION_MAXIMUM_JOINTS:
        raise PackageError("Skin %d has an invalid bind projection." % skin_index)
    rest_values = projection.get("restMatrices")
    world_values = projection.get("jointWorldMatrices")
    if (not isinstance(rest_values, list) or not isinstance(world_values, list)
            or len(rest_values) != len(joints) or len(world_values) != len(joints) or len(binds) != len(joints)):
        raise PackageError("Skin %d bind-projection matrix counts do not match its palette." % skin_index)
    error = _projection_number(projection.get("maximumErrorMeters"), "bind projection maximumErrorMeters")
    allowed = _projection_number(projection.get("maximumAllowedErrorMeters"), "bind projection maximumAllowedErrorMeters")
    option_scale = _projection_number((ctx.manifest.get("root") or {}).get("optionScale"), "root optionScale")
    if option_scale <= 0 or allowed <= 0 or allowed > 0.0005 * option_scale or error > allowed:
        raise PackageError("Skin %d bind projection exceeds its accepted position budget." % skin_index)
    row = _projection_fidelity_row(ctx, skin_index, allowed, error)
    for node in ctx.manifest.get("nodes") or []:
        if node.get("billboard") is not None or node.get("presentation") is not None:
            raise PackageError("Bind projection does not admit camera-dependent node presentation.")
    if ctx.bind_projection_worlds is None:
        ctx.bind_projection_worlds = _projection_source_worlds(ctx.manifest)
    source_worlds = ctx.bind_projection_worlds
    rests, worlds, inverse_binds = [], [], []
    for ordinal, joint in enumerate(joints):
        if not 0 <= joint < len(source_worlds):
            raise PackageError("Skin %d bind projection references an absent joint." % skin_index)
        rest = _projection_matrix(rest_values[ordinal], "projected rest %d" % ordinal, single=True)
        world = _projection_matrix(world_values[ordinal], "projected joint world %d" % ordinal)
        inverse_bind = _projection_matrix(binds[ordinal], "original inverse bind %d" % ordinal, single=True)
        for matrix, label in ((rest, "rest"), (inverse_bind, "inverse bind")):
            linear = matrix[:3, :3]
            if (np.max(np.abs(linear.T @ linear - np.eye(3))) > BIND_PROJECTION_TOLERANCE
                    or float(np.linalg.det(linear)) <= 0):
                raise PackageError("Skin %d projected %s is not a proper near-rigid matrix." % (skin_index, label))
        bind = np.linalg.inv(inverse_bind)
        if (np.max(np.abs(rest[:3, :3] - bind[:3, :3])) > 4 * BIND_PROJECTION_TOLERANCE
                or not np.allclose(rest[:3, 3], bind[:3, 3], rtol=4 * np.finfo(np.float32).eps,
                                   atol=4 * np.finfo(np.float32).eps)):
            raise PackageError("Skin %d projected rest does not match its original inverse bind." % skin_index)
        if not np.allclose(world, source_worlds[joint], rtol=1e-10, atol=1e-12):
            raise PackageError("Skin %d bind projection has a stale or mismatched joint world." % skin_index)
        rests.append(rest)
        worlds.append(world)
        inverse_binds.append(inverse_bind)
    result = {"rests": rests, "worlds": worlds, "inverseBinds": inverse_binds,
              "maximumErrorMeters": error, "allowed": allowed, "row": row}
    ctx.bind_projections[skin_index] = result
    return result


def _skin_joint_plan(ctx, skin_index, skin):
    """Per joint: (rest matrix, helper local matrix or None, method), with the exact deformation math.

    The deformation is P_j * R_j^-1 with P_j the pose bone's armature-space
    matrix and R_j its rest. Pose bones copy a world transform, so P_j is
    the joint node's document-world matrix J_j, or J_j * H_j through a helper
    empty. Choosing H_j = IB_j * R_j makes P_j * R_j^-1 = J_j * IB_j exactly
    for any rest R_j; the rest is the rigid part of the bind pose, and a
    helper is needed only when that part differs from the bind pose.
    """
    mode = _enum(skin.get("bindMode"), SKIN_BIND_MODES, "InverseBind", "skin bind mode")
    joints = [int(joint) for joint in (skin.get("joints") or [])]
    binds = skin.get("inverseBinds") or []
    if not joints:
        raise PackageError("Skin %d has no joints." % skin_index)
    if binds and len(binds) != len(joints):
        raise PackageError("Skin %d has %d joints and %d inverse binds." % (skin_index, len(joints), len(binds)))
    if not binds and mode != "JointLocalIdentity":
        raise PackageError("Skin %d has no inverse binds but is not a joint-local identity skin." % skin_index)
    projection = _read_bind_projection(ctx, skin_index, skin, joints, binds)
    if projection is not None and mode != "InverseBind":
        raise PackageError("Only inverse-bind skins support a bind projection.")
    plan = []
    for joint_index, node_index in enumerate(joints):
        if not 0 <= node_index < len(ctx.nodes):
            raise PackageError("Skin %d names the absent joint node %d." % (skin_index, node_index))
        record = ctx.nodes[node_index]
        if _evaluation_version(ctx.manifest) == 4:
            inverse_bind = (np.eye(4) if mode == "JointLocalIdentity" else
                            _animation_matrix(binds[joint_index], "animated inverse bind"))
            rest = _animation_skin_rest(inverse_bind)
            # The helper is finalized after edit mode from the actual native bone rest, not this request.
            method = "jointLocalIdentityAffineHelper" if mode == "JointLocalIdentity" else "animatedAffineHelper"
            plan.append((rest, None, method))
            continue
        if projection is not None:
            rest = projection["rests"][joint_index]
            helper = None if _is_identity(record.child_inverse) else np.eye(4)
            plan.append((rest, helper, "approximatedRigid"))
            continue
        inverse_bind = (_row_major_array(binds[joint_index], "skin %d inverse bind %d" % (skin_index, joint_index))
                        if binds else np.eye(4))
        if mode == "JointLocalIdentity":
            rest = _rigid_part(_from_matrix(record.world))
            method = "jointLocalIdentity"
        else:
            determinant = float(np.linalg.det(inverse_bind[:3, :3]))
            if determinant == 0.0 or not math.isfinite(determinant):
                plan.append((np.eye(4), None, "singular"))
                continue
            rest = _rigid_part(np.linalg.inv(inverse_bind))
            method = "rigid" if _is_rigid(inverse_bind) else "helper"
        helper = inverse_bind @ rest
        if method == "rigid" and np.array_equal(helper, np.eye(4)) and _is_identity(record.child_inverse):
            helper = None
        elif method == "rigid":
            method = "rigidHelper"
        plan.append((rest, helper, method))
    return mode, joints, binds, plan


def _bone_names(ctx, joints):
    """Unique bone names from the joint nodes' names, each within Blender's name limit."""
    names = []
    used = set()
    for joint_index, node_index in enumerate(joints):
        base = str(ctx.manifest["nodes"][node_index].get("name") or "")
        candidate = _clip_name(base) if base else "joint_%04d" % joint_index
        if candidate in used:
            suffix = ".j%04d" % joint_index
            candidate = _clip_name(base, 63 - len(suffix)) + suffix
        used.add(candidate)
        names.append(candidate)
    return names


def _joint_parent(ctx, joints, joint_index):
    """The joint index of the nearest ancestor node that is also a joint of this skin, or None."""
    positions = {node_index: index for index, node_index in enumerate(joints)}
    parent = ctx.manifest["nodes"][joints[joint_index]].get("parent")
    seen = set()
    while parent is not None and parent not in seen:
        seen.add(parent)
        if parent in positions:
            return positions[parent]
        parent = ctx.manifest["nodes"][int(parent)].get("parent")
    return None
