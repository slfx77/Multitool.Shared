# SPDX-License-Identifier: 0BSD
"""Exhaust one bounded Float32 interior clock domain through the actual Blender evaluator.

The receipt belongs to this Blender build and these exact stored X controls. It is not a
sampled whole-clip certificate. Original-curve key ownership and flat-value branches must
remain separate; an absent row leaves the caller's conservative solver fallback intact.
"""

import json
import math
from pathlib import Path
import struct
import sys

MAXIMUM_CLOCKS = 128
MAXIMUM_FRAMES = 1 << 23
MAXIMUM_BYTES = 128 * 1024
CHUNK_SIZE = 32768
READBACK_ALLOWANCE = 2.0 ** -20
_FLOAT = struct.Struct("<f")
_BITS = struct.Struct("<I")
ENDPOINT_TOLERANCE = _FLOAT.unpack(_FLOAT.pack(1e-4))[0]


def _float32(value):
    return _FLOAT.unpack(_FLOAT.pack(value))[0]


def _bits(value):
    return _BITS.unpack(_FLOAT.pack(value))[0]


def _frame(bits):
    return _FLOAT.unpack(_BITS.pack(bits))[0]


def _object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Repeated clock request property.")
        result[key] = value
    return result


def _validate(request):
    """Reject malformed/oversized requests completely before allocating native data."""
    if not isinstance(request, dict) or type(request.get("version")) is not int or request["version"] != 1:
        raise ValueError("Unknown clock request version.")
    clocks = request.get("clocks")
    if not isinstance(clocks, list) or len(clocks) > MAXIMUM_CLOCKS:
        raise ValueError("Clock request exceeds its bounded clock count.")
    plans, identities, total = [], set(), 0
    for clock in clocks:
        if not isinstance(clock, dict):
            raise ValueError("Invalid clock row.")
        identity, frames = clock.get("id"), clock.get("frames")
        first, last = clock.get("firstBits"), clock.get("lastBits")
        if type(identity) is not int or not -(1 << 31) <= identity < (1 << 31) or identity in identities:
            raise ValueError("Clock identities must be distinct signed integers.")
        identities.add(identity)
        if (not isinstance(frames, list) or len(frames) != 4 or
                any(type(value) not in (int, float) for value in frames)):
            raise ValueError("A clock requires four exact Float32 controls.")
        try:
            a, b, c, d = (float(value) for value in frames)
            if not all(math.isfinite(value) and _float32(value) == value for value in (a, b, c, d)):
                raise ValueError("Clock controls are not finite exact Float32 values.")
        except OverflowError as error:
            raise ValueError("Clock control storage overflows.") from error
        if not 0 <= a < b < c < d:
            raise ValueError("Clock controls must be strictly ordered nonnegative frames.")
        if (type(first) is not int or type(last) is not int or
                not 0 <= first <= last <= 0x7f7fffff):
            raise ValueError("Clock bit bounds must be ordered positive finite Float32 storage.")
        total += last - first + 1
        if total > MAXIMUM_FRAMES:
            raise ValueError("Clock request exceeds its aggregate frame allowance.")
        plans.append((identity, (a, b, c, d), first, last))
    return plans


def _interior(frames, first, last):
    """Monotonic subtraction makes endpoint admission sufficient for this entire bit range."""
    a, _b, _c, d = frames
    low, high = _frame(first), _frame(last)
    return (a < low <= high < d and
            _float32(low - a) > ENDPOINT_TOLERANCE and
            _float32(d - high) > ENDPOINT_TOLERANCE)


def _prepare_curve(bpy, owner, action, frames):
    """Use a FLOAT property to clear integer/discrete flags with the native API."""
    if owner.bl_rna.properties["location"].type != "FLOAT":
        raise ValueError("The clock witness needs an ordinary floating property.")
    slot = action.slots.new(id_type="OBJECT", name=owner.name)
    bag = action.layers.new(name="Clock").strips.new(type="KEYFRAME").channelbag(slot, ensure=True)
    curve = bag.fcurves.new(data_path="location", index=0)
    curve.extrapolation = "CONSTANT"
    curve.keyframe_points.add(2)
    first, last = curve.keyframe_points
    a, b, c, d = frames
    for point, xy in ((first, (a, 1.0)), (last, (d, 4.0))):
        point.interpolation = "BEZIER"
        point.handle_left_type = point.handle_right_type = "FREE"
        point.co = xy
        point.handle_left = point.handle_right = xy
    first.handle_right = (b, 2.0)
    last.handle_left = (c, 3.0)
    curve.update_autoflags(owner)
    curve.update()
    if curve.driver is not None or len(curve.modifiers) or len(curve.sampled_points):
        raise ValueError("Unsupported clock witness evaluation state.")
    expected = ((a, 1.0), (b, 2.0), (c, 3.0), (d, 4.0))
    actual = (first.co, first.handle_right, last.handle_left, last.co)
    for stored, wanted in zip(actual, expected):
        if len(stored) != 2 or any(_bits(float(stored[i])) != _bits(wanted[i]) for i in range(2)):
            # In particular, native minimum FREE-handle length must not change the requested
            # clock, nor may tangent clipping destroy the witness polynomial Y = 1 + 3t.
            raise ValueError("Native update changed a clock witness control.")
    if any(point.interpolation != "BEZIER" or point.handle_left_type != "FREE" or
           point.handle_right_type != "FREE" for point in (first, last)):
        raise ValueError("Native update changed the clock witness mode.")
    return curve


def _measure_curve(curve, frames, first, last):
    """Keep only a maximum and count; enumerate every bit pattern, never a stride/sample."""
    import numpy as np

    a, _b, _c, d = frames
    maximum, count = 0.0, 0
    for begin in range(first, last + 1, CHUNK_SIZE):
        end = min(last + 1, begin + CHUNK_SIZE)
        ticks = np.arange(begin, end, dtype=np.uint32).view(np.float32)
        values = np.fromiter((curve.evaluate(float(tick)) for tick in ticks), dtype=np.float64, count=end - begin)
        # findzero failure returns zero; successful non-flat witness output is near [1,4].
        # The larger guard also refuses unexpected flags/evaluation behavior, without treating
        # a missing or nonfinite frame as a successfully visited portion of the requested range.
        if (not np.all(np.isfinite(values)) or np.any(values < 1.0 - 3 * READBACK_ALLOWANCE) or
                np.any(values > 1.0 + 3 * float(_float32(1.000001)) + 3 * READBACK_ALLOWANCE)):
            return None
        decoded = (values - 1.0) / 3.0
        normalized = (ticks.astype(np.float64) - a) / (d - a)
        maximum = max(maximum, float(np.max(np.abs(decoded - normalized))))
        count += end - begin
    if count != last - first + 1:
        return None
    # Stored Y constants give exact power coefficients (1,3,0,0), avoiding the flat shortcut.
    # For native t in [-1e-10f,1.000001f], separate Float32 multiply/add stores contribute
    # at most (2^-23 + 2^-22)/3 = 2^-23 to decoded t. FMA is no worse. 2^-20 also covers
    # optional subnormal flushing and binary64 subtraction/division/max bookkeeping by a
    # wide margin. Round the final sum upward rather than publishing the observed residual.
    return count, math.nextafter(maximum + READBACK_ALLOWANCE, math.inf)


def measure(request, bpy):
    """Return successes only; unsupported witnesses never reduce the caller's fallback."""
    plans = _validate(request)
    build_hash = bpy.app.build_hash
    if isinstance(build_hash, bytes):
        build_hash = build_hash.decode("ascii", errors="strict")
    if not isinstance(build_hash, str) or not build_hash:
        raise ValueError("Native clock measurement requires a build identity.")
    response = {"version": 1, "buildHash": build_hash, "clocks": []}
    if tuple(bpy.app.version) != (5, 1, 1):
        return response
    for identity, frames, first, last in plans:
        if not _interior(frames, first, last):
            continue
        owner = action = None
        result = None
        try:
            owner = bpy.data.objects.new("MultitoolClockWitness", None)
            action = bpy.data.actions.new("MultitoolClockWitness")
            curve = _prepare_curve(bpy, owner, action, frames)
            result = _measure_curve(curve, frames, first, last)
        except (ValueError, RuntimeError, AttributeError, OverflowError):
            # Native API incompatibility, unsupported handles or failed evaluation gives no
            # certificate. Memory exhaustion/cancellation/process failure must abort outright.
            result = None
        finally:
            if action is not None:
                bpy.data.actions.remove(action)
            if owner is not None:
                bpy.data.objects.remove(owner)
        if result is not None:
            count, error = result
            response["clocks"].append({"id": identity, "firstBits": first, "lastBits": last,
                                       "count": count, "maxParameterError": error})
    return response


def main():
    """Blender --background --python this_file -- request.json response.json; no scene save."""
    import bpy

    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arguments) != 2:
        raise ValueError("Clock measurement requires request and response paths.")
    with open(arguments[0], "rb") as stream:
        raw = stream.read(MAXIMUM_BYTES + 1)
    if len(raw) > MAXIMUM_BYTES:
        raise ValueError("Clock request exceeds its byte allowance.")
    request = json.loads(raw, object_pairs_hook=_object)
    response = measure(request, bpy)
    Path(arguments[1]).write_text(json.dumps(response, separators=(",", ":"), allow_nan=False), encoding="utf-8")


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
