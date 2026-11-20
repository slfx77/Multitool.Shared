# SPDX-License-Identifier: 0BSD
"""Animation values for the Multitool Blender importer."""

import math
import numpy as np

from .contract import F32, PackageError
from .transforms import _rigid_part


def _animation_integer(value, what, minimum=0):
    """Require an exact nonnegative source index or bounded extent, never a coerced JSON boolean/fraction."""
    if isinstance(value, bool) or not isinstance(value, int) or value < minimum:
        raise PackageError("%s requires an integer at least %d." % (what, minimum))
    return value


def _animation_number(value, what):
    """Read one finite authored scalar without normalization or clamping."""
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PackageError("%s requires a finite number." % what)
    try:
        number = float(value)
    except OverflowError as error:
        raise PackageError("%s requires a finite number." % what) from error
    if not math.isfinite(number):
        raise PackageError("%s requires a finite number." % what)
    return number


def _animation_rest_trs(trs):
    """Validate rest components needed by an animated owner before Blender object creation can mutate the scene."""
    for field, default in (("translation", (0, 0, 0)), ("rotation", (0, 0, 0, 1)), ("scale", (1, 1, 1))):
        value = trs.get(field, default)
        if isinstance(value, dict):
            lowered = {str(key).lower(): component for key, component in value.items()}
            value = [lowered.get(key) for key in ("x", "y", "z", "w")[:len(default)]]
        if not isinstance(value, (list, tuple)) or len(value) != len(default):
            raise PackageError("An animated node has malformed rest %s components." % field)
        numbers = [_animation_number(component, "rest " + field) for component in value]
        if any(abs(component) > np.finfo(np.float32).max for component in numbers):
            raise PackageError("An animated node's rest components exceed Float32 representation.")
        if field == "rotation" and abs(sum(component * component for component in numbers) - 1) > 1e-5:
            raise PackageError("An animated node's rest rotation is not a unit quaternion.")


def _animation_matrix(values, what):
    """Read a finite affine source Float32 matrix without using Blender data or a decomposition fallback."""
    if not isinstance(values, list) or len(values) != 16:
        raise PackageError("%s requires sixteen source matrix values." % what)
    scalars = [_animation_number(value, what) for value in values]
    if any(abs(value) > float(np.finfo(np.float32).max) for value in scalars):
        raise PackageError("%s exceeds Float32 representation." % what)
    matrix = np.asarray(scalars, dtype=F32).astype(np.float64).reshape(4, 4).T
    if not np.array_equal(matrix[3], np.array([0, 0, 0, 1])):
        raise PackageError("%s must be affine." % what)
    return matrix


def _animation_skin_rest(inverse_bind):
    """Choose a useful proper bone rest; singular or unsafe bind inverses use identity without losing the bind."""
    try:
        bind_pose = np.linalg.inv(inverse_bind)
    except np.linalg.LinAlgError:
        return np.eye(4)
    bound = np.finfo(np.float32).max / 16
    if not np.all(np.isfinite(bind_pose)) or np.any(np.abs(bind_pose) > bound):
        return np.eye(4)
    rest = _rigid_part(bind_pose)
    # Leave ample storage headroom for edit-bone rounding and avoid relying on large cancelling products.
    with np.errstate(over="ignore", invalid="ignore"):
        extent = np.abs(inverse_bind) @ np.abs(rest)
    if not np.all(np.isfinite(rest)) or np.any(np.abs(rest) > bound) or np.any(extent > bound):
        return np.eye(4)
    return rest


def _animation_skin_helper(inverse_bind, stored_rest):
    """Form H=IB*R from the actual stored bone rest, so the armature's P*inverse(R) retains J*IB algebraically."""
    helper = inverse_bind @ stored_rest
    if not np.all(np.isfinite(helper)) or np.any(np.abs(helper) > np.finfo(np.float32).max):
        raise PackageError("An animated bind helper exceeds native Float32 matrix storage.")
    return helper
