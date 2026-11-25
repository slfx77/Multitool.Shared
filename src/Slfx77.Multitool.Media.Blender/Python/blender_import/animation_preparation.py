# SPDX-License-Identifier: 0BSD
"""Animation preparation for the Multitool Blender importer."""

import numpy as np

from .animation_keys import (
    _animation_coordinates, _animation_morph_defaults, _animation_polynomial_rotation, _animation_stream,
)
from .animation_sources import _animation_sources_validate
from .animation_targets import (
    _animation_channel_target, _animation_declared_channels, _animation_owner_reserve,
    _animation_presentation_check, _animation_presentation_qualification,
)
from .animation_values import _animation_integer, _animation_matrix, _animation_number, _animation_rest_trs
from .contract import (
    ANIMATION_COLOR_PROPERTIES, ANIMATION_FPS, ANIMATION_MAXIMUM_BYTES, ANIMATION_MAXIMUM_FRAME,
    ANIMATION_MAXIMUM_KEYS, F32, PackageError, _evaluation_version,
)
from .hierarchy import _animation_native_hierarchy, _animation_native_layout, _static_native_hierarchy
from .skin_geometry import _animation_native_geometry, _animation_skin_preflight
from .skin_normal_transport import _animation_normal_preflight


def _animation_time_keys(times):
    """Return integer keys that order Float32 times exactly as their values, without Float32 arithmetic.

    Blender 5.3 runs Python on a thread whose SSE mode flushes subnormal numbers to zero (its TBB
    FlushDenormalsObserver; 5.1.1 has no such observer). A Float32 comparison there sees the smallest
    subnormal time, 1.4e-45 s, as 0: the writer's adjacent-Float32 bridge after a knot at 0 then looks like a
    repeated time. A Float32 bit pattern orders as its value: nonnegative patterns ascend with the value,
    negative ones descend, and both zeros have key 0, so these keys decide order the same way in every mode.
    """
    bits = np.asarray(times, dtype=F32).view(np.uint32).astype(np.int64)
    magnitude = bits & 0x7FFFFFFF
    return np.where((bits >> 31) != 0, -magnitude, magnitude)


def _animation_times_increase(times, duration):
    """Whether unclocked key times start at or after 0, strictly increase and end at or before the Float32 duration."""
    keys = _animation_time_keys(times)
    limit = _animation_time_keys(np.array([duration], dtype=F32))[0]
    return bool(keys[0] >= 0 and keys[-1] <= limit and np.all(keys[1:] > keys[:-1]))


def _animation_prepare(manifest, package):
    """Validate all v4 identities, streams, coordinates and budgets before touching any Blender scene data."""
    _animation_sources_validate(manifest)
    direct_nodes = _animation_native_layout(manifest)
    native_geometry, native_raw_primitives = _animation_native_geometry(manifest)
    _animation_normal_preflight(manifest, package, native_geometry)
    if _evaluation_version(manifest) != 4:
        return []
    entries = manifest.get("animations")
    if not entries and _static_native_hierarchy(manifest):
        entries = []
    elif not isinstance(entries, list) or not entries:
        raise PackageError("Version 4 requires nonempty numeric clips.")
    original_count = _animation_integer(manifest.get("animationCount"), "animationCount")
    if original_count < len(entries):
        raise PackageError("Version 4 has more packaged clips than original animation identities.")
    nodes = manifest.get("nodes") or []
    native_hierarchy = _animation_native_hierarchy(manifest)
    _animation_skin_preflight(manifest, package, native_raw_primitives)
    for node_index, node in enumerate(nodes):
        if node.get("trs") is None or native_hierarchy or node_index in direct_nodes:
            _animation_matrix(node.get("localMatrix"), "native matrix node %d" % node_index)
        if (native_hierarchy or node_index in direct_nodes) and node.get("trs") is not None:
            if not isinstance(node["trs"], dict):
                raise PackageError("A bounded native hierarchy has malformed authored TRS metadata.")
            _animation_rest_trs(node["trs"])
        if node.get("morphWeights") is not None:
            _animation_morph_defaults(manifest, node_index)
    clips, identities = [], set()
    global_owners, point_bytes = _animation_owner_reserve(manifest, entries, native_geometry)
    rotation_modes = {}
    presentation = _animation_presentation_qualification(nodes)
    numeric_bytes = 0
    total_keys = 0
    for entry in entries:
        if not isinstance(entry, dict):
            raise PackageError("An animation clip must be an object.")
        source_index = _animation_integer(entry.get("sourceIndex"), "animation sourceIndex")
        if source_index in identities or source_index >= original_count:
            raise PackageError("Animation source indices must be unique and within the original clip domain.")
        identities.add(source_index)
        duration = _animation_number(entry.get("durationSeconds"), "animation durationSeconds")
        if duration < 0 or duration * ANIMATION_FPS > ANIMATION_MAXIMUM_FRAME:
            raise PackageError("Animation duration exceeds Blender's source-frame domain.")
        declared = _animation_declared_channels(entry, native_geometry)
        channels, targets = [], set()
        transform_properties = {}
        for raw in declared:
            if not isinstance(raw, dict):
                raise PackageError("An animation channel must be an object.")
            node_index, property_target = _animation_channel_target(manifest, raw)
            property_name = raw.get("property")
            if property_name in ("EulerRotation", "Rotation"):
                previous = rotation_modes.setdefault(node_index, property_name)
                if previous != property_name:
                    raise PackageError("An object cannot mix Euler and quaternion rotation modes across native clips.")
            if property_target is None and property_name != "MorphWeights":
                trs = nodes[node_index].get("trs")
                if not isinstance(trs, dict) and property_name != "LocalMatrix":
                    raise PackageError("Animated transform nodes require retained authored TRS; matrix decomposition is not animation lowering.")
                if isinstance(trs, dict):
                    _animation_rest_trs(trs)
                properties = transform_properties.setdefault(node_index, set())
                if properties and (property_name == "LocalMatrix" or "LocalMatrix" in properties):
                    raise PackageError("A clip cannot combine a complete local matrix with other transform channels on one node.")
                properties.add(property_name)
            source_domain = raw.get("sourceDomain")
            if not isinstance(source_domain, str) or not source_domain:
                raise PackageError("An animation channel requires its original source domain.")
            _animation_integer(raw.get("sourceTrack"), "animation sourceTrack")
            width = _animation_integer(raw.get("width"), "animation width", 1)
            offset = _animation_integer(raw.get("componentOffset"), "animation componentOffset")
            fanout = 1
            if property_name in ("Translation", "Scale"):
                valid_shape = width == 3 and offset == 0
            elif property_name == "EulerRotation":
                valid_shape = width == 1 and offset < 3
            elif property_name == "Rotation":
                valid_shape = width == 4 and offset == 0
            elif property_name in ("LocalMatrix", "PostTransform"):
                valid_shape = width == 16 and offset == 0
            elif property_name == "MorphWeights":
                defaults, fanout = global_owners[node_index, True]
                valid_shape = offset + width <= len(defaults) and (width == 1 or offset == 0 and width == len(defaults))
            elif property_target is not None:
                valid_shape = width == (3 if property_name in ANIMATION_COLOR_PROPERTIES else 1) and offset == 0
                if property_name != "NodeVisibility":
                    fanout = global_owners["material", property_target[1]][1]
            else:
                raise PackageError("The numeric animation property %r is unsupported." % property_name)
            if not valid_shape:
                raise PackageError("A numeric channel has an incompatible component domain.")
            interpolation = raw.get("interpolation")
            if interpolation not in ("Step", "Linear", "CubicSpline"):
                raise PackageError("Numeric animation requires derived STEP, LINEAR or CUBICSPLINE keys.")
            rotation_curve = raw.get("rotationCurve")
            if rotation_curve is not None and (property_name != "Rotation" or rotation_curve != "ComponentPolynomial"):
                raise PackageError("Only quaternion channels may declare raw ComponentPolynomial interpolation.")
            if property_name == "Rotation" and interpolation == "CubicSpline" and rotation_curve is None:
                raise PackageError("Native quaternion channels require certified component LINEAR or STEP keys.")
            times_manifest = raw.get("times")
            if not isinstance(times_manifest, dict):
                raise PackageError("An animation channel requires a times stream.")
            count = _animation_integer(times_manifest.get("count"), "animation key count", 1)
            segments = raw.get("segmentInterpolations")
            if segments is not None:
                if (not isinstance(segments, list) or len(segments) != count - 1
                        or any(mode not in ("Step", "Linear", "CubicSpline") for mode in segments)
                        or interpolation != "CubicSpline" and "CubicSpline" in segments):
                    raise PackageError("Animation segment policies must match the key intervals and encoded tangent layout.")
            if property_name == "NodeVisibility" and (interpolation != "Step"
                    or segments is not None and any(mode != "Step" for mode in segments)):
                raise PackageError("Node visibility requires exact binary STEP keys.")
            total_keys += count
            if total_keys > ANIMATION_MAXIMUM_KEYS:
                raise PackageError("The complete animation payload exceeds its bounded key count.")
            value_count = count * width * (3 if interpolation == "CubicSpline" else 1)
            numeric_bytes += (count + value_count + (len(segments) if segments is not None else 0)) * 4
            point_bytes += count * width * fanout * 80
            if numeric_bytes + point_bytes > ANIMATION_MAXIMUM_BYTES:
                raise PackageError("Animation preparation and expanded FCurves exceed 128 MiB.")
            times = _animation_stream(package, times_manifest, count, "animation times")
            values = _animation_stream(package, raw.get("values"), value_count, "animation values")
            if not _animation_times_increase(times, duration):
                raise PackageError("Unclocked animation times must increase within the declared nonnegative clip duration.")
            if property_name == "NodeVisibility" and np.any((values != 0) & (values != 1)):
                raise PackageError("Node visibility values must be exactly zero or one.")
            if property_name == "Rotation" and rotation_curve is None:
                rotations = values.reshape(count, 4).astype(np.float64)
                # Amplitudes are intentional: normalizing each endpoint changes normalized linear interpolation.
                # BlendAnimationQuaternionDomain.RequireOrdinary repeats these two checks in C#; keep them in step.
                norms_squared = np.sum(rotations * rotations, axis=1)
                if np.any(norms_squared < 1 / 64) or np.any(norms_squared > 64):
                    raise PackageError("Native quaternion knots exceed the safe packaged amplitude range [1/8,8].")
                linear = (np.full(count - 1, interpolation == "Linear") if segments is None else
                          np.fromiter((mode == "Linear" for mode in segments), dtype=bool))
                if np.any(linear & (np.sum(rotations[:-1] * rotations[1:], axis=1) < 0)):
                    raise PackageError("Native quaternion LINEAR intervals must retain their certified nonnegative hemisphere.")
            if property_name in ("LocalMatrix", "PostTransform"):
                cubic = interpolation == "CubicSpline"
                matrices = values.reshape(count, 3 if cubic else 1, 16)
                if np.any(matrices[:, 1 if cubic else 0, (3, 7, 11, 15)] != (0, 0, 0, 1)):
                    raise PackageError("Native matrix keys must remain affine in source row-major order.")
                if cubic and (np.any(matrices[:, 0, (3, 7, 11, 15)] != 0)
                              or np.any(matrices[:, 2, (3, 7, 11, 15)] != 0)):
                    raise PackageError("Native matrix derivatives cannot animate perspective components.")
                if property_name == "PostTransform" and (interpolation != "Step"
                        or segments is not None and any(mode != "Step" for mode in segments)
                        or np.any(matrices != matrices[0])):
                    raise PackageError("A source post-transform basis must be a constant STEP matrix.")
            if property_target is None:
                _animation_presentation_check(presentation, nodes, node_index, property_name, values, interpolation)
            channel = {"source": raw, "node": node_index, "property": property_name, "width": width,
                       "offset": offset, "interpolation": interpolation, "segmentInterpolations": segments,
                       "times": times, "values": values, "target": property_target}
            if rotation_curve == "ComponentPolynomial":
                _animation_polynomial_rotation(channel)
            for component in range(width):
                target = (property_target if property_target is not None else (node_index, property_name), offset + component)
                if target in targets:
                    raise PackageError("A clip repeats an exact numeric target component.")
                targets.add(target)
                coordinates = _animation_coordinates(channel, component)
                if property_name == "MorphWeights" and any(
                        array is not None and (np.any(array[:, 1] < -10) or np.any(array[:, 1] > 10))
                        for array in coordinates):
                    raise PackageError("Morph animation control values exceed Blender's [-10,10] shape-key domain.")
            channels.append(channel)
        clips.append({"source": entry, "sourceIndex": source_index, "duration": duration, "channels": channels})
    return clips
