# SPDX-License-Identifier: 0BSD
"""Values for the Multitool Blender importer."""

import json
import sys
from mathutils import Matrix, Quaternion, Vector

from .animation_sources import _animation_sources_original_json
from .contract import PackageError, RawJson


# ---------------------------------------------------------------------------
# Manifest value helpers
# ---------------------------------------------------------------------------


def _json(value):
    """Compact JSON text for a custom property; RawJson values are embedded verbatim."""
    if getattr(value, "_package_rows", False):
        return value.json_text()
    parts = []
    _json_write(value, parts)
    return "".join(parts)


def _json_write(value, out):
    """Append one value's compact JSON text, preserving dict order."""
    if isinstance(value, RawJson):
        out.append(str(value))
    elif isinstance(value, dict):
        if getattr(value, "_animation_source_json", None) is not None:
            out.append(_animation_sources_original_json(value))
            return
        out.append("{")
        for position, (key, item) in enumerate(value.items()):
            if position:
                out.append(",")
            out.append(json.dumps(str(key), ensure_ascii=False))
            out.append(":")
            _json_write(item, out)
        out.append("}")
    elif isinstance(value, (list, tuple)) or getattr(value, "_package_rows", False):
        out.append("[")
        for position, item in enumerate(value):
            if position:
                out.append(",")
            _json_write(item, out)
        out.append("]")
    else:
        out.append(json.dumps(value, ensure_ascii=False, allow_nan=False))


def _enum(value, allowed, default=None, what="value"):
    """Match an enum spelled by name (any case) against the allowed names."""
    if value is None:
        if default is not None:
            return default
        raise PackageError("A required %s enum is missing." % what)
    text = str(value).replace("_", "").replace("-", "").lower()
    for candidate in allowed:
        if candidate.lower() == text:
            return candidate
    raise PackageError("Unknown %s '%s'; expected one of %s." % (what, value, ", ".join(allowed)))


def _vec(value, count, default=None):
    """Return a tuple of ``count`` floats from a list or an x/y/z/w object."""
    if value is None:
        if default is not None:
            return tuple(float(component) for component in default)
        raise PackageError("A required %d-component vector is missing." % count)
    if isinstance(value, dict):
        lowered = {str(key).lower(): component for key, component in value.items()}
        keys = ("x", "y", "z", "w")[:count]
        missing = [key for key in keys if key not in lowered]
        if missing:
            raise PackageError("Vector object lacks component(s) %s." % ", ".join(missing))
        return tuple(float(lowered[key]) for key in keys)
    values = [float(component) for component in value]
    if len(values) != count:
        raise PackageError("Expected a %d-component vector, found %d values." % (count, len(values)))
    return tuple(values)


def _matrix_from_row_major(values):
    """Transpose 16 System.Numerics row-vector values into a mathutils Matrix.

    Moved from NMT (_flat_matrix): the manifest stores M11..M44 in row-major
    order with translation in M41..M43, so Blender receives translation in
    the final column.
    """
    values = [float(component) for component in (values or [])]
    if len(values) != 16:
        raise PackageError("A matrix requires exactly 16 components; found %d." % len(values))
    return Matrix((
        (values[0], values[4], values[8], values[12]),
        (values[1], values[5], values[9], values[13]),
        (values[2], values[6], values[10], values[14]),
        (values[3], values[7], values[11], values[15]),
    ))


def _matrix_to_row_major(matrix):
    """Inverse of _matrix_from_row_major, for storing exact values as properties."""
    return [float(matrix[row][column]) for column in range(4) for row in range(4)]


def _trs_from_manifest(trs):
    """Return (translation Vector, rotation Quaternion, scale Vector) from a trs object."""
    translation = Vector(_vec(trs.get("translation"), 3, (0.0, 0.0, 0.0)))
    x, y, z, w = _vec(trs.get("rotation"), 4, (0.0, 0.0, 0.0, 1.0))
    rotation = Quaternion((w, x, y, z))
    scale = Vector(_vec(trs.get("scale"), 3, (1.0, 1.0, 1.0)))
    return translation, rotation, scale


def _optional_float(value, default):
    """Read an optional finite number."""
    return default if value is None else float(value)


def _optional_int(value, default=None):
    """Read an optional integer, accepting JSON numbers spelled as floats."""
    if value is None:
        return default
    return int(value)


def _set_prop(owner, name, value):
    """Store a custom property; dictionaries and lists are stored as JSON text, None is skipped."""
    if value is None:
        return
    if getattr(value, "_package_rows", False):
        owner[name] = value.json_text()
    elif isinstance(value, (dict, list, tuple)) and not _is_number_list(value):
        owner[name] = _json(value)
    elif isinstance(value, tuple):
        owner[name] = list(value)
    else:
        owner[name] = value


def _is_number_list(value):
    """Whether a list/tuple holds only numbers (storable as an ID property array)."""
    if isinstance(value, dict) or len(value) == 0:
        return False
    return all(isinstance(item, (int, float)) and not isinstance(item, bool) for item in value)


def _progress(message):
    """Write one progress line to stderr (stdout carries the JSON summary)."""
    sys.stderr.write(message + "\n")
    sys.stderr.flush()
