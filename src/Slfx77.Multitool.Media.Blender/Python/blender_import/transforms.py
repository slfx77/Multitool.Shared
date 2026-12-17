# SPDX-License-Identifier: 0BSD
"""Transforms for the Multitool Blender importer."""

import math
import numpy as np
from mathutils import Matrix, Vector

from .contract import PackageError, RIGID_BIND_TOLERANCE


def _clip_name(text, limit=63):
    """Truncate a datablock or bone name to Blender's byte limit without splitting a character."""
    encoded = text.encode("utf-8")
    if len(encoded) <= limit:
        return text
    return encoded[:limit].decode("utf-8", errors="ignore")


def _row_major_array(values, what):
    """16 row-major manifest values as a float64 numpy 4x4 in column-vector convention."""
    values = [float(component) for component in (values or [])]
    if len(values) != 16:
        raise PackageError("%s needs 16 matrix components; found %d." % (what, len(values)))
    return np.array(values, dtype=np.float64).reshape((4, 4)).T


def _to_matrix(array):
    """A float64 numpy 4x4 as a mathutils Matrix."""
    return Matrix([[float(array[row, column]) for column in range(4)] for row in range(4)])


def _from_matrix(matrix):
    """A mathutils Matrix as a float64 numpy 4x4."""
    return np.array([[matrix[row][column] for column in range(4)] for row in range(4)], dtype=np.float64)


def _is_rigid(array):
    """Mirror of BlendBindAnalysis.IsRigid: an orthonormal linear part (Gram within tolerance), det > 0."""
    linear = array[:3, :3]
    gram = linear.T @ linear
    if np.max(np.abs(gram - np.eye(3))) > RIGID_BIND_TOLERANCE:
        return False
    return float(np.linalg.det(linear)) > 0.0


def _rigid_part(array):
    """The rotation-plus-translation part of an affine matrix by Gram-Schmidt on its axes.

    Follows BlendBindAnalysis.DecompositionDifference (first axis kept,
    second orthogonalized, third their cross product) but always returns a
    proper rotation: a reflection stays in the helper's remainder, because a
    bone rest cannot hold one.
    """
    x = array[:3, 0]
    y = array[:3, 1]
    x_length = float(np.linalg.norm(x))
    if x_length == 0.0:
        return np.eye(4)
    u1 = x / x_length
    y = y - float(u1 @ y) * u1
    y_length = float(np.linalg.norm(y))
    if y_length == 0.0:
        return np.eye(4)
    u2 = y / y_length
    result = np.eye(4)
    result[:3, 0] = u1
    result[:3, 1] = u2
    result[:3, 2] = np.cross(u1, u2)
    result[:3, 3] = array[:3, 3]
    return result


def _is_identity(matrix):
    """Whether a mathutils matrix is exactly the identity."""
    return all(matrix[row][column] == (1.0 if row == column else 0.0) for row in range(4) for column in range(4))


def _has_shear(matrix):
    """Whether two axes of the linear part are not orthogonal (the C# NodeShearParentInverse test)."""
    axes = [Vector((matrix[0][column], matrix[1][column], matrix[2][column])) for column in range(3)]
    for first, second in ((0, 1), (0, 2), (1, 2)):
        scale = math.sqrt(axes[first].length_squared * axes[second].length_squared)
        if scale > 0.0 and abs(axes[first].dot(axes[second])) > 1e-6 * scale:
            return True
    return False
