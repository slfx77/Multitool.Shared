# SPDX-License-Identifier: 0BSD
"""Stored rest for the Multitool Blender importer."""

import math
import numpy as np
import bpy

from .contract import PackageError, _construction_version, _evaluation_version


def _armature_static_number(value, what):
    """Read an exact finite binary64 recipe endpoint or scale without accepting JSON booleans or strings."""
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PackageError("%s must be a finite number." % what)
    try:
        number = float(value)
    except (OverflowError, ValueError):
        raise PackageError("%s must be a finite number." % what) from None
    if not math.isfinite(number):
        raise PackageError("%s must be a finite number." % what)
    return number


def _armature_static_palette(bounds, low_name, high_name, count):
    """Validate every exact affine endpoint and nonempty Float32 image before any scene data is changed."""
    lows, highs = bounds.get(low_name), bounds.get(high_name)
    if not isinstance(lows, list) or not isinstance(highs, list) or len(lows) != count or len(highs) != count:
        raise PackageError("Static armature bounds require complete original-joint palettes.")
    maximum = float(np.finfo(np.float32).max)
    for minimum, maximum_values in zip(lows, highs):
        if not isinstance(minimum, list) or not isinstance(maximum_values, list) or len(minimum) != 16 or len(maximum_values) != 16:
            raise PackageError("Every static armature matrix bound requires sixteen endpoints.")
        for lane, (low, high) in enumerate(zip(minimum, maximum_values)):
            low = _armature_static_number(low, "static armature minimum")
            high = _armature_static_number(high, "static armature maximum")
            if low > high or low < -maximum or high > maximum:
                raise PackageError("Static armature endpoints must be ordered inside finite Float32 storage.")
            if lane % 4 == 3 and (low != (1.0 if lane == 15 else 0.0) or high != low):
                raise PackageError("Static armature bounds require an exact affine border.")
            first, last = np.float32(low), np.float32(high)
            if float(first) < low:
                first = np.nextafter(first, np.float32(math.inf))
            if float(last) > high:
                last = np.nextafter(last, np.float32(-math.inf))
            if first > last:
                raise PackageError("A static armature lane %d contains no stored Float32 value: "
                                   "[%.17g, %.17g], stored [%.17g, %.17g]." %
                                   (lane, low, high, float(first), float(last)))


def _armature_static_channel(values, what="evaluated rest channel"):
    """Require every full runtime lane as exact finite Float32, without assuming an affine border."""
    if not isinstance(values, list) or len(values) != 16:
        raise PackageError("%s requires sixteen exact Float32 matrix values." % what)
    result = []
    maximum = float(np.finfo(np.float32).max)
    for lane, value in enumerate(values):
        value = _armature_static_number(value, what)
        if abs(value) > maximum or float(np.float32(value)) != value:
            raise PackageError("%s requires exact Float32 storage." % what)
        result.append(value)
    return result


def _armature_static_root(values, what="evaluated output root"):
    """Require sixteen exact finite Float32 affine lanes without rounding a claimed measurement."""
    result = _armature_static_channel(values, what)
    if any(value != (1.0 if lane == 15 else 0.0) for lane, value in enumerate(result) if lane % 4 == 3):
        raise PackageError("%s must be affine." % what)
    return result


def _verify_armature_evaluated_root(manifest, matrix):
    """Check the actual evaluated production root before any hierarchy can use its measured lanes."""
    skins = manifest.get("skins")
    if not isinstance(skins, list) or not skins or not isinstance(skins[0], dict):
        raise PackageError("A measured output root requires complete guarded skins.")
    bounds = skins[0].get("staticBounds")
    if not isinstance(bounds, dict):
        raise PackageError("A measured output root requires static armature bounds.")
    expected = _armature_static_root(bounds.get("evaluatedRoot"))
    if len(matrix) != 4 or any(len(row) != 4 for row in matrix):
        raise PackageError("An actual evaluated output root requires sixteen stored components.")
    actual = _armature_static_root([float(matrix[lane % 4][lane // 4]) for lane in range(16)])
    if np.asarray(actual, dtype="<f4").tobytes() != np.asarray(expected, dtype="<f4").tobytes():
        raise PackageError("The actual evaluated output root differs from its exact static measurement.")


def _armature_static_bounds(manifest, skin_index, skin):
    """Admit guarded static factors and measured roots without changing historical unguarded skin construction."""
    bounds = skin.get("staticBounds")
    if bounds is None:
        if _construction_version(manifest) in (14, 15, 16, 17):
            raise PackageError("Package versions 14 through 17 require complete static armature bounds for every skin.")
        return None
    if _construction_version(manifest) not in (14, 15, 16, 17):
        raise PackageError("Static armature bounds require package version 14, 15, 16 or 17.")
    if not isinstance(bounds, dict) or _evaluation_version(manifest) != 4:
        raise PackageError("Static armature bounds require an evaluation-version-four skin.")
    skins, nodes = manifest.get("skins"), manifest.get("nodes")
    if (isinstance(skin_index, bool) or not isinstance(skin_index, int) or not isinstance(skins, list)
            or not 0 <= skin_index < len(skins) or skins[skin_index] is not skin or not isinstance(nodes, list)):
        raise PackageError("Static armature bounds require their exact original skin and node domain.")
    claimed_index = bounds.get("skinIndex")
    if isinstance(claimed_index, bool) or not isinstance(claimed_index, int) or claimed_index != skin_index:
        raise PackageError("Static armature bounds name a different original skin.")
    root = manifest.get("root")
    if not isinstance(root, dict):
        raise PackageError("Static armature bounds require the exact package output scale.")
    scale = _armature_static_number(bounds.get("optionScale"), "static armature optionScale")
    output_scale = _armature_static_number(root.get("optionScale"), "root optionScale")
    if scale <= 0 or scale != output_scale:
        raise PackageError("Static armature bounds name a different package output scale.")
    joints, claimed = skin.get("joints"), bounds.get("jointNodeIndices")
    if (not isinstance(joints, list) or not 1 <= len(joints) <= 65_536
            or not isinstance(claimed, list) or len(claimed) != len(joints)):
        raise PackageError("Static armature bounds require one through 65,536 original joints.")
    seen = set()
    for joint, expected in zip(joints, claimed):
        if (isinstance(joint, bool) or not isinstance(joint, int) or not 0 <= joint < len(nodes)
                or isinstance(expected, bool) or not isinstance(expected, int) or joint != expected or joint in seen):
            raise PackageError("Static armature bounds must match unique present original joint nodes in order.")
        seen.add(joint)
    _armature_static_palette(bounds, "restMinimum", "restMaximum", len(joints))
    _armature_static_palette(bounds, "helperMinimum", "helperMaximum", len(joints))
    if _construction_version(manifest) in (16, 17):
        _armature_static_root(bounds.get("evaluatedRoot"))
    elif "evaluatedRoot" in bounds:
        raise PackageError("An evaluated output root requires package version 16 or 17.")
    if _construction_version(manifest) == 17:
        channels = bounds.get("restChannels")
        if not isinstance(channels, list) or len(channels) != len(joints):
            raise PackageError("Measured rest channels require the complete original-joint palette.")
        for channel in channels:
            _armature_static_channel(channel)
    elif "restChannels" in bounds:
        raise PackageError("Measured rest channels require package version 17.")
    return bounds


def _verify_armature_rest_channels(ctx):
    """Check exact evaluated REST channels before actions exist; never substitute a clip's first frame."""
    if _construction_version(ctx.manifest) != 17:
        return
    skins = ctx.manifest.get("skins") or []
    if len(ctx.armatures) != len(skins):
        raise PackageError("Measured rest channels require every original armature.")
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    for skin_index, skin in enumerate(skins):
        bounds = _armature_static_bounds(ctx.manifest, skin_index, skin)
        if skin_index not in ctx.armatures:
            raise PackageError("Measured rest channels name an absent original armature.")
        obj, names = ctx.armatures[skin_index]
        if len(names) != len(skin["joints"]):
            raise PackageError("Measured rest channels require the original joint order.")
        evaluated = obj.evaluated_get(graph)
        for joint_index, name in enumerate(names):
            matrix = evaluated.pose.bones[name].matrix_channel
            if len(matrix) != 4 or any(len(row) != 4 for row in matrix):
                raise PackageError("An evaluated rest channel requires sixteen stored components.")
            actual = _armature_static_channel([float(matrix[lane % 4][lane // 4]) for lane in range(16)])
            expected = bounds["restChannels"][joint_index]
            if np.asarray(actual, dtype="<f4").tobytes() != np.asarray(expected, dtype="<f4").tobytes():
                raise PackageError("Evaluated rest channel differs from its exact static measurement "
                                   "for skin %d joint %d." % (skin_index, joint_index))


def _armature_static_manifest(manifest):
    """Require a bounded nonempty complete skin declaration, with no optional guard under an older protocol."""
    skins = manifest.get("skins")
    if _construction_version(manifest) in (14, 15, 16, 17):
        if (not isinstance(skins, list) or not 1 <= len(skins) <= 65_536
                or any(not isinstance(skin, dict) for skin in skins)):
            raise PackageError("Package versions 14 through 17 require one through 65,536 complete guarded skins.")
        if _evaluation_version(manifest) != 4:
            raise PackageError("Package versions 14 through 17 require evaluationVersion 4.")
    root_bits = None
    for skin_index, skin in enumerate(skins or []):
        bounds = _armature_static_bounds(manifest, skin_index, skin)
        if _construction_version(manifest) in (16, 17):
            bits = np.asarray(bounds["evaluatedRoot"], dtype="<f4").tobytes()
            if root_bits is not None and root_bits != bits:
                raise PackageError("Every skin must retain the identical exact evaluated output root.")
            root_bits = bits


def _verify_armature_static_matrix(bounds, joint_index, matrix, helper):
    """Check the complete actual stored static value; these bounds are not sampled animation evidence."""
    prefix = "helper" if helper else "rest"
    minimum, maximum = bounds[prefix + "Minimum"][joint_index], bounds[prefix + "Maximum"][joint_index]
    if len(matrix) != 4 or any(len(row) != 4 for row in matrix):
        raise PackageError("An actual static armature matrix must contain sixteen stored components.")
    storage_maximum = float(np.finfo(np.float32).max)
    for lane in range(16):
        # Package matrices are row-vector/row-major; Blender exposes column-vector rows.
        value = float(matrix[lane % 4][lane // 4])
        if (not math.isfinite(value) or abs(value) > storage_maximum or float(np.float32(value)) != value
                or value < minimum[lane] or value > maximum[lane]):
            raise PackageError("Skin %d joint %d actual %s component %d (%.17g) exceeds its declared static bound [%.17g, %.17g]." %
                               (bounds["skinIndex"], joint_index, prefix, lane, value, minimum[lane], maximum[lane]))
