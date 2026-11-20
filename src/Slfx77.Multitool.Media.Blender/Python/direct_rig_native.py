# SPDX-License-Identifier: 0BSD
"""Static native direct-bone operands, shared by preparation and final construction checks."""

import math

import numpy as np


PROFILE = "FULL_LOCAL_UNCONNECTED"


def validate_root(model, expected):
    """Decode an optional measured output root at its declared Float32 precision, preserving zero signs."""
    if expected is None:
        return None
    model._animation_matrix(expected, "native direct output root")
    return np.asarray(expected, dtype=np.float32)


def verify_root(model, evaluated_root, expected):
    """Require the complete static root used by the destination bound, without widening a changed value."""
    decoded = validate_root(model, expected)
    if decoded is None:
        return
    actual = np.asarray(model._matrix_to_row_major(evaluated_root), dtype=np.float32)
    if not np.array_equal(actual.view(np.uint32), decoded.view(np.uint32)):
        raise model.PackageError("Native direct output root differs from the measured action basis.")


def capture(model, bones):
    """Read bone-local storage without reconstructing it from global rests or computing an inverse."""
    matrices, lengths = [], []
    for bone in bones:
        if (bone.inherit_scale != "FULL" or not bone.use_inherit_rotation or not bone.use_local_location
                or bone.use_connect or bone.bbone_segments != 1):
            raise model.PackageError("Direct native parenting requires FULL local unconnected single-segment bones.")
        matrix = bone.matrix.to_4x4()
        matrix.translation = bone.head
        matrices.append(model._matrix_to_row_major(matrix))
        lengths.append(float(bone.length))
    return {"version": 1, "profile": PROFILE, "localMatrices": matrices, "lengths": lengths}


def validate(model, value, count):
    """Decode the declared Float32 transport before checking optional static operands."""
    if value is None:
        return
    if (not isinstance(value, dict) or type(value.get("version")) is not int or value["version"] != 1
            or value.get("profile") != PROFILE):
        raise model.PackageError("Unsupported native direct parenting profile.")
    matrices, lengths = value.get("localMatrices"), value.get("lengths")
    if not isinstance(matrices, list) or not isinstance(lengths, list) or len(matrices) != count or len(lengths) != count:
        raise model.PackageError("Incomplete native direct parenting palette.")
    stored_matrices, stored_lengths = [], []
    for row in matrices:
        matrix = model._animation_matrix(row, "native direct local rest")
        if np.any(np.abs(matrix) > np.finfo(np.float32).max):
            raise model.PackageError("Native direct local rests exceed Float32 storage.")
        # Package G9 decimals round-trip to f32; they need not equal that f32 value in binary64.
        stored_matrices.append([float(np.float32(number)) for number in row])
    for length in lengths:
        number = model._animation_number(length, "native direct bone length")
        if not math.isfinite(number) or number <= 0 or number > np.finfo(np.float32).max or float(np.float32(number)) <= 0:
            raise model.PackageError("Native direct lengths require positive finite Float32 storage.")
        stored_lengths.append(float(np.float32(number)))
    return {"version": 1, "profile": PROFILE, "localMatrices": stored_matrices, "lengths": stored_lengths}


def verify(model, bones, expected):
    """Recheck every captured operand, including flags, on the final armature before saving."""
    if expected is None:
        return
    decoded = validate(model, expected, len(bones))
    actual = capture(model, bones)
    for field in ("localMatrices", "lengths"):
        actual_bits = np.asarray(actual[field], dtype=np.float32).view(np.uint32)
        expected_bits = np.asarray(decoded[field], dtype=np.float32).view(np.uint32)
        if not np.array_equal(actual_bits, expected_bits):
            raise model.PackageError("Native direct parenting differs from the measured action basis.")
