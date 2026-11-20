# SPDX-License-Identifier: 0BSD
"""Animation keys for the Multitool Blender importer."""

from contextlib import closing
import numpy as np

from .animation_values import _animation_integer, _animation_number
from .contract import (
    ANIMATION_FPS, ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH, ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES,
    F32, PackageError,
)


def _animation_stream(package, declaration, count, what):
    """Read only a prebounded packed scalar stream after checking the zip entry's uncompressed size."""
    if not isinstance(declaration, dict):
        raise PackageError("%s requires a stream manifest." % what)
    for field, expected in (("components", 1), ("count", count), ("byteStride", 4), ("byteLength", count * 4)):
        if _animation_integer(declaration.get(field), what + " " + field) != expected:
            raise PackageError("%s has a mismatched scalar stream extent." % what)
    with closing(package.open_stream(declaration, "Float32", 1, count, what)) as stream:
        payload = stream.read(count * 4)
        if len(payload) != count * 4 or stream.read(1):
            raise PackageError("%s has a mismatched encoded extent." % what)
    result = np.frombuffer(payload, dtype=F32)
    if not np.all(np.isfinite(result)):
        raise PackageError("%s contains nonfinite values." % what)
    return result


def _animation_morph_defaults(manifest, node_index):
    """Resolve exact node overrides or mesh defaults across every primitive of the addressed source node."""
    node = manifest["nodes"][node_index]
    meshes = manifest.get("meshes") or []
    mesh_index = _animation_integer(node.get("mesh"), "animated morph mesh")
    if mesh_index >= len(meshes):
        raise PackageError("An animated morph node references an absent mesh.")
    mesh = meshes[mesh_index]
    primitives = mesh.get("primitives") or []
    counts = [len(primitive.get("morphs") or []) for primitive in primitives]
    if not counts or not counts[0] or any(count != counts[0] for count in counts):
        raise PackageError("An animated morph mesh requires matching targets on every primitive.")
    weights = node.get("morphWeights")
    if weights is None:
        weights = mesh.get("morphWeights")
    if weights is None:
        weights = [0.0] * counts[0]
    if not isinstance(weights, list) or len(weights) != counts[0]:
        raise PackageError("Animated morph rest weights do not match their exact target domain.")
    result = [_animation_number(value, "morph rest weight") for value in weights]
    if any(value < -10 or value > 10 for value in result):
        raise PackageError("Morph rest weights exceed Blender's [-10,10] shape-key domain.")
    return result, len(primitives)


def _animation_coordinates(channel, component):
    """Convert scalar knots to Float32 frame/value coordinates and exact requested free cubic handles."""
    frames = channel["times"].astype(np.float64) * ANIMATION_FPS
    cubic = channel["interpolation"] == "CubicSpline"
    values = channel["values"].reshape((len(frames), 3 if cubic else 1, channel["width"]))
    scalar = values[:, 1 if cubic else 0, component].astype(np.float64)
    points = np.column_stack((frames, scalar)).astype(F32)
    if not np.all(np.isfinite(points)) or not np.array_equal(points[:, 0].astype(np.float64), frames):
        raise PackageError("Animation keys cannot retain their exact power-of-two Float32 frame times.")
    if not cubic:
        return points, None, None
    segments = channel.get("segmentInterpolations")
    active = (np.arange(len(frames) - 1) if segments is None else
              np.flatnonzero(np.fromiter((mode == "CubicSpline" for mode in segments), dtype=bool)))
    if not len(active):
        return points, None, None
    left = points.astype(np.float64)
    right = points.astype(np.float64)
    after = active + 1
    delta = (frames[after] - frames[active]) / 3.0
    left[after, 0] -= delta
    right[active, 0] += delta
    left[after, 1] -= delta * (values[after, 0, component].astype(np.float64) / ANIMATION_FPS)
    right[active, 1] += delta * (values[active, 2, component].astype(np.float64) / ANIMATION_FPS)
    with np.errstate(over="ignore", invalid="ignore"):
        rounded_left, rounded_right = left.astype(F32), right.astype(F32)
    if not np.all(np.isfinite(rounded_left)) or not np.all(np.isfinite(rounded_right)):
        raise PackageError("Cubic animation handles exceed Blender Float32 representation.")
    if (np.any(rounded_right[active, 0] <= points[active, 0]) or np.any(rounded_right[active, 0] >= points[after, 0])
            or np.any(rounded_left[after, 0] <= points[active, 0]) or np.any(rounded_left[after, 0] >= points[after, 0])):
        raise PackageError("Cubic animation handle times collapse at Float32 precision.")
    # The writer (BlendAnimationNativeOrdinates) writes a zero derivative, with a native-ordinates fidelity row, wherever
    # the Float32 handle ordinate rounds onto its key; a package still carrying such a derivative broke that contract and
    # is refused rather than silently approximated. The predicate is the C# validator's own (derivative != 0 and the
    # Float32 handle equals the key), so both sides refuse the identical set. That equality rests on ANIMATION_FPS being a
    # power of two: frames = seconds * 32 and delta * (derivative / 32) then round exactly as C#'s
    # derivative * ((t1 - t0) / 3) does, bit for bit. A frame rate that is not a power of two would desynchronize them.
    if (np.any((values[after, 0, component] != 0) & (rounded_left[after, 1] == points[after, 1]))
            or np.any((values[active, 2, component] != 0) & (rounded_right[active, 1] == points[active, 1]))):
        raise PackageError("A nonzero cubic derivative whose Float32 handle rounds onto its key was not zeroed and "
                           "reported by the writer.")
    return points, rounded_left, rounded_right


def _animation_polynomial_rotation(channel):
    """Check destination conditioning from rounded native controls; source/angular admission belongs to the package writer.

    BlendAnimationQuaternionDomain.RequirePolynomial repeats this proof operation for operation in C#; keep them in step
    (BlendQuaternionSignContinuityTests reads this file's budget, depth and messages).
    """
    coordinates = [_animation_coordinates(channel, component) for component in range(4)]
    points = np.column_stack([item[0][:, 1] for item in coordinates]).astype(np.float64)
    squared = np.sum(points * points, axis=1)
    if np.any(squared < 1 / 64) or np.any(squared > 64):
        raise PackageError("Polynomial quaternion knots exceed the native amplitude domain [1/8,8].")
    segments = channel.get("segmentInterpolations")
    work = 0
    for key in range(len(points) - 1):
        mode = segments[key] if segments is not None else channel["interpolation"]
        if mode == "Step":
            continue
        if mode == "CubicSpline":
            controls = np.stack((points[key], [item[2][key, 1] for item in coordinates],
                                 [item[1][key + 1, 1] for item in coordinates], points[key + 1]))
        else:
            controls = np.stack((points[key], points[key + 1]))
        pending = [(controls, controls, 0)]
        while pending:
            lower, upper, depth = pending.pop()
            work += 1
            if work > ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES:
                raise PackageError("Polynomial quaternion conditioning exceeds its bounded proof work.")
            minimum, maximum = lower.min(axis=0), upper.max(axis=0)
            nearest = np.where(minimum > 0, minimum, np.where(maximum < 0, -maximum, 0))
            farthest = np.maximum(np.abs(minimum), np.abs(maximum))
            low_squared, high_squared = 0.0, 0.0
            for low, high in zip(nearest, farthest, strict=True):
                low_squared = np.nextafter(low_squared + np.nextafter(low * low, -np.inf), -np.inf)
                high_squared = np.nextafter(high_squared + np.nextafter(high * high, np.inf), np.inf)
            if low_squared >= 1 / 64 and high_squared <= 64:
                continue
            if depth >= ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH:
                raise PackageError("Polynomial quaternion conditioning cannot retain the native amplitude domain.")
            count = len(lower)
            left_lower, left_upper = np.empty_like(lower), np.empty_like(upper)
            right_lower, right_upper = np.empty_like(lower), np.empty_like(upper)
            lo, hi = lower.copy(), upper.copy()
            left_lower[0], left_upper[0] = lo[0], hi[0]
            right_lower[-1], right_upper[-1] = lo[-1], hi[-1]
            for level in range(1, count):
                lo = np.nextafter(np.nextafter(lo[:-1] + lo[1:], -np.inf) / 2, -np.inf)
                hi = np.nextafter(np.nextafter(hi[:-1] + hi[1:], np.inf) / 2, np.inf)
                left_lower[level], left_upper[level] = lo[0], hi[0]
                right_lower[-1 - level], right_upper[-1 - level] = lo[-1], hi[-1]
            pending.append((right_lower, right_upper, depth + 1))
            pending.append((left_lower, left_upper, depth + 1))
