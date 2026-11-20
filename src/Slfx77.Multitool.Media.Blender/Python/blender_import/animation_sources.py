# SPDX-License-Identifier: 0BSD
"""Animation sources for the Multitool Blender importer."""

import json
import math

from .animation_values import _animation_integer
from .contract import (
    ANIMATION_SOURCE_MAXIMUM_BYTES, ANIMATION_SOURCE_MAXIMUM_DEPTH,
    ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES, ANIMATION_SOURCE_MAXIMUM_VISITS, PackageError, RawJson,
    _construction_version, _evaluation_version,
)
from .manifest_json import _parse_manifest_text


# ---------------------------------------------------------------------------
# Native numeric animation: strict preflight, scalar FCurves and persistent clips
# ---------------------------------------------------------------------------


def _animation_sources_string_bytes(value, maximum, quoted=True):
    """Count exact persisted UTF-8 text with bounded chunks, rejecting unmatched Unicode before serialization."""
    if not isinstance(value, str) or len(value) > maximum:
        raise PackageError("Animation source text is malformed or exceeds its bounded UTF-8 budget.")
    size = 2 if quoted else 0
    try:
        for first in range(0, len(value), 4096):
            part = value[first:first + 4096]
            if quoted:
                part = json.dumps(part, ensure_ascii=False)[1:-1]
            size += len(part.encode("utf-8", errors="strict"))
            if size > maximum:
                raise PackageError("Animation source text exceeds its bounded UTF-8 budget.")
    except UnicodeError as error:
        raise PackageError("Animation source text contains invalid Unicode.") from error
    return size


def _animation_sources_json_bytes(value, maximum, visits, depth=0):
    """Preflight JSON sizes and finite scalars without materializing a second complete metadata string."""
    original = getattr(value, "_animation_source_json", None) if isinstance(value, dict) else None
    if original is not None:
        size = _animation_sources_string_bytes(original, maximum, quoted=False)
        _animation_sources_json_values(value, visits, depth)
        _animation_sources_original_json(value)
        return size
    visits[0] -= 1
    if visits[0] < 0 or depth > ANIMATION_SOURCE_MAXIMUM_DEPTH:
        raise PackageError("Animation source metadata exceeds its bounded visit or nesting allowance.")
    if isinstance(value, RawJson):
        return _animation_sources_string_bytes(value, maximum, quoted=False)
    if isinstance(value, str):
        return _animation_sources_string_bytes(value, maximum)
    if isinstance(value, (dict, list)):
        if len(value) > visits[0]:
            raise PackageError("Animation source metadata exceeds its bounded visit allowance.")
        size = 2 + max(0, len(value) - 1)
        if isinstance(value, dict):
            for key, item in value.items():
                size += _animation_sources_string_bytes(key, maximum - size) + 1
                size += _animation_sources_json_bytes(item, maximum - size, visits, depth + 1)
        else:
            for item in value:
                size += _animation_sources_json_bytes(item, maximum - size, visits, depth + 1)
    elif value is None or type(value) in (int, float, bool):
        try:
            size = len(json.dumps(value, allow_nan=False))
        except (ValueError, OverflowError) as error:
            raise PackageError("Animation source metadata contains an unsupported numeric value.") from error
    else:
        raise PackageError("Animation source metadata contains a value that JSON cannot preserve.")
    if size > maximum:
        raise PackageError("Animation source metadata exceeds its bounded UTF-8 budget.")
    return size


def _animation_sources_json_values(value, visits, depth):
    """Validate decoded original metadata without charging a different serializer's numeric spelling as input bytes."""
    visits[0] -= 1
    if visits[0] < 0 or depth > ANIMATION_SOURCE_MAXIMUM_DEPTH:
        raise PackageError("Animation source metadata exceeds its bounded visit or nesting allowance.")
    if isinstance(value, (dict, list)):
        if len(value) > visits[0]:
            raise PackageError("Animation source metadata exceeds its bounded visit allowance.")
        if isinstance(value, dict):
            for key, item in value.items():
                _animation_sources_string_bytes(key, ANIMATION_SOURCE_MAXIMUM_BYTES, quoted=False)
                _animation_sources_json_values(item, visits, depth + 1)
        else:
            for item in value:
                _animation_sources_json_values(item, visits, depth + 1)
    elif isinstance(value, str):
        _animation_sources_string_bytes(value, ANIMATION_SOURCE_MAXIMUM_BYTES, quoted=False)
    elif type(value) is float:
        if not math.isfinite(value):
            raise PackageError("Animation source metadata contains an unsupported numeric value.")
    elif value is not None and type(value) not in (int, bool):
        raise PackageError("Animation source metadata contains a value that JSON cannot preserve.")


def _animation_sources_original_json(value):
    """Reject stale retained spelling after decoded mutation, using one temporary bounded original object at a time."""
    original = value._animation_source_json
    if not _animation_sources_equal(dict(value), _parse_manifest_text(original)):
        raise PackageError("Decoded animation metadata no longer matches its retained original JSON.")
    return original


def _animation_sources_equal(left, right):
    """Compare already bounded JSON trees without equating booleans, number types or opposite signed zeros."""
    if type(left) is not type(right):
        return False
    if isinstance(left, dict):
        return left.keys() == right.keys() and all(_animation_sources_equal(item, right[key])
                                                 for key, item in left.items())
    if isinstance(left, list):
        return len(left) == len(right) and all(_animation_sources_equal(a, b) for a, b in zip(left, right))
    if isinstance(left, float) and left == 0 and right == 0:
        return math.copysign(1, left) == math.copysign(1, right)
    return left == right


def _animation_sources_validate(manifest):
    """Admit every v12Ã¢â‚¬â€œv15 original identity and its exact playable correspondence before scene mutation."""
    if _construction_version(manifest) not in (12, 13, 14, 15, 16, 17):
        if "animationSources" in manifest:
            raise PackageError("All-original-animation metadata requires package version 12 through 17.")
        return
    _evaluation_version(manifest)
    if _construction_version(manifest) in (13, 14, 15, 16, 17) and manifest.get("animationCount") == 0:
        if type(manifest.get("animationCount")) is not int or "animationSources" in manifest or manifest.get("animations"):
            raise PackageError("A static version 13 through 17 hierarchy has no animation source carrier or executable clips.")
        return
    count = _animation_integer(manifest.get("animationCount"), "animationCount", minimum=1)
    sources = manifest.get("animationSources")
    outputs = manifest.get("animations")
    if outputs is None:
        outputs = []
    if (count > ANIMATION_SOURCE_MAXIMUM_VISITS or not isinstance(sources, list) or len(sources) != count
            or not isinstance(outputs, list) or len(outputs) > count):
        raise PackageError("Versions 12 through 17 require one ordered source record per original animation within its bounded domain.")
    visits = [ANIMATION_SOURCE_MAXIMUM_VISITS - count]
    total_bytes = 0
    seen_outputs = set()
    for source_index, source in enumerate(sources):
        if not isinstance(source, dict) or type(source.get("sourceIndex")) is not int or source["sourceIndex"] != source_index:
            raise PackageError("Animation source identities must be exactly ordered from zero through animationCount minus one.")
        if any(key not in ("sourceIndex", "name", "outputAnimationIndex", "metadata", "extras") for key in source):
            raise PackageError("An animation source record contains an unknown unbounded field.")
        metadata = source.get("metadata")
        extras = source.get("extras")
        if not isinstance(metadata, dict):
            raise PackageError("Every animation source requires an object-shaped metadata record.")
        if extras is not None and not isinstance(extras, dict) and not (isinstance(extras, RawJson)
                and extras.lstrip().startswith("{") and extras.rstrip().endswith("}")):
            raise PackageError("Animation source extras must be an object or null.")
        remaining = ANIMATION_SOURCE_MAXIMUM_BYTES - total_bytes
        size = _animation_sources_string_bytes(source.get("name"), remaining, quoted=False)
        size += _animation_sources_json_bytes(metadata, min(remaining - size,
                                                          ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES), visits)
        if extras is not None:
            size += _animation_sources_json_bytes(extras, remaining - size, visits)
        output_index = source.get("outputAnimationIndex")
        if output_index is not None:
            if type(output_index) is not int or not 0 <= output_index < len(outputs) or output_index in seen_outputs:
                raise PackageError("Animation source output indices must identify unique executable clips.")
            output = outputs[output_index]
            if (not isinstance(output, dict) or type(output.get("sourceIndex")) is not int
                    or output["sourceIndex"] != source_index or source.get("name") != output.get("name")
                    or not _animation_sources_equal(metadata, output.get("metadata"))
                    or not _animation_sources_equal(extras, output.get("extras"))):
                raise PackageError("An executable animation does not match its retained original source record.")
            seen_outputs.add(output_index)
            size *= 2  # Both source metadata and executable metadata are serialized in the package.
        total_bytes += size
        if total_bytes > ANIMATION_SOURCE_MAXIMUM_BYTES:
            raise PackageError("Aggregate animation source text exceeds its 128 MiB UTF-8 budget.")
    if len(seen_outputs) != len(outputs):
        raise PackageError("Every executable animation requires its exact retained source mapping.")
