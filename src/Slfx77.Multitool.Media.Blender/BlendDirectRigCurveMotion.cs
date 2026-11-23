// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using S = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the smooth F-Curve reference and its native value error on one stored segment.</summary>
internal static class BlendDirectRigCurveMotion
{
    internal static bool TryEnclose(BlendDirectRigCurveEvaluator curve, float first, float last, B seconds,
        Span<S> result, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var firstFrame = first * BlendDirectRigCurveEvaluator.FramesPerSecond;
        var lastFrame = last * BlendDirectRigCurveEvaluator.FramesPerSecond;
        var left = curve.Select(firstFrame, out var leftExact);
        var right = curve.Select(lastFrame, out var rightExact);
        if (left == right && leftExact && rightExact)
        {
            for (var lane = 0; lane < curve.Width; lane++)
            {
                result[lane] = S.Constant(curve.Values[left * curve.Width + lane]);
            }
            return true;
        }
        // A fuzzy key and the segment it borders still share one smooth reference. Charge the
        // possible endpoint snap below. A window spanning two different polynomials must split.
        var segment = leftExact ? left : left - 1;
        if (segment != right - 1 || segment < 0 || segment >= curve.Modes.Length)
        {
            return false;
        }
        var following = segment + 1;
        var a = curve.Frames[segment];
        var d = curve.Frames[following];
        var width = (double)d - a;
        if (firstFrame < a || lastFrame > d || float.IsSubnormal(a) || float.IsSubnormal(d) ||
            !((double)(float)width).Equals(width) || width < BlendDirectRigRuntimeArithmetic.MinimumNormal)
        {
            return false;
        }
        // Seconds and frames have the same parameter on both sides. Multiplication by 32 is exact for
        // normal finite Float32 seconds, and the store also retains initial time rounding and flushing.
        var frame = Store(S.Parameter(seconds, 0).Multiply(S.Constant(BlendDirectRigCurveEvaluator.FramesPerSecond)));
        var elapsed = Store(frame.Subtract(S.Constant(a)));
        var inverseWidth = new S(B.Exact(1) / B.Exact(width), default, default, 0);
        var mode = curve.Modes[segment];
        var parameter = Store(elapsed.Multiply(inverseWidth));
        if (mode == "BEZIER" && !BlendDirectRigAffineTime.TryEnclose(a, curve.RightFrames[segment],
                curve.LeftFrames[following], d, firstFrame, lastFrame, out _))
        {
            if (curve.MeasuredClocks is not { } clocks ||
                !clocks.TryEnclose(curve, segment, firstFrame, lastFrame, out _, out var clockError))
            {
                return false;
            }
            var error = B.Exact(parameter.Error) + B.Exact(clockError);
            parameter = new S(parameter.Value, parameter.First, parameter.Second, error.High);
        }
        // Select compares a stored frame difference to 1e-4f. The next binary32 threshold and
        // the frame's own rounding cover the distance of a snapped instant from its exact key.
        var snap = (B.Exact(MathF.BitIncrement(1e-4f)) + B.Exact(frame.Error)) / B.Exact(width);
        for (var lane = 0; lane < curve.Width; lane++)
        {
            var previous = segment * curve.Width + lane;
            var next = following * curve.Width + lane;
            var start = curve.Values[previous];
            var end = curve.Values[next];
            if (float.IsSubnormal(start) || float.IsSubnormal(end))
            {
                return false;
            }
            var endpointChange = B.Exact((B.Exact(end) - B.Exact(start)).Magnitude());
            B snapError;
            if (mode == "CONSTANT")
            {
                result[lane] = S.Constant(start);
                snapError = rightExact ? endpointChange : default;
            }
            else if (mode == "LINEAR")
            {
                // Native linear interpolation multiplies before dividing by the constant width.
                var change = Optional(S.Constant(end).Subtract(S.Constant(start)));
                var numerator = Optional(change.Multiply(elapsed));
                result[lane] = Store(S.Constant(start).Add(Optional(numerator.Multiply(inverseWidth))));
                snapError = snap * endpointChange;
            }
            else if (mode == "BEZIER")
            {
                var rightValue = curve.RightValues[previous];
                var leftValue = curve.LeftValues[next];
                if (float.IsSubnormal(rightValue) || float.IsSubnormal(leftValue))
                {
                    return false;
                }
                var flat = BlendDirectRigCurveRanges.FlatBezier(start, rightValue, leftValue, end);
                if (flat.Certain)
                {
                    result[lane] = S.Constant(start);
                    snapError = rightExact ? endpointChange : default;
                }
                else
                {
                    result[lane] = Cubic(start, rightValue, leftValue, end, parameter);
                    // The derivative of the smooth cubic is the quadratic Bernstein combination
                    // of its three control differences multiplied by three on this unit segment.
                    var firstChange = (B.Exact(rightValue) - B.Exact(start)).Magnitude();
                    var middleChange = (B.Exact(leftValue) - B.Exact(rightValue)).Magnitude();
                    var lastChange = (B.Exact(end) - B.Exact(leftValue)).Magnitude();
                    snapError = snap * B.Exact(3) * B.Exact(Math.Max(firstChange, Math.Max(middleChange, lastChange)));
                    if (flat.Possible)
                    {
                        // At the native flatness threshold, execution can return the first control
                        // instead of the cubic. Its same-time difference is bounded by the convex
                        // hull of the smooth control differences on this whole unit segment.
                        var fromStart = (B.Exact(leftValue) - B.Exact(start)).Magnitude();
                        var flatError = Math.Max(endpointChange.High, Math.Max(firstChange, fromStart));
                        var value = result[lane];
                        result[lane] = new S(value.Value, value.First, value.Second, Math.Max(value.Error, flatError));
                    }
                }
            }
            else
            {
                return false;
            }
            if (leftExact || rightExact)
            {
                var value = result[lane];
                result[lane] = new S(value.Value, value.First, value.Second, Math.Max(value.Error, snapError.High));
            }
        }
        return true;
    }

    private static S Cubic(float start, float right, float left, float end, S t)
    {
        // The affine-root certificate requires strictly ordered time controls, so neither handle shortens.
        var a = S.Constant(start);
        var b = S.Constant(right);
        var c = S.Constant(left);
        var d = S.Constant(end);
        var three = S.Constant(3);
        var linear = Optional(three.Multiply(Optional(b.Subtract(a))));
        var secondDifference = Optional(a.Subtract(Optional(S.Constant(2).Multiply(b))));
        var quadratic = Optional(three.Multiply(Optional(secondDifference.Add(c))));
        var handleDifference = Optional(three.Multiply(Optional(b.Subtract(c))));
        var cubic = Optional(Optional(d.Subtract(a)).Add(handleDifference));
        var square = Optional(t.Multiply(t));
        var cube = Optional(square.Multiply(t));
        var value = Optional(a.Add(Optional(t.Multiply(linear))));
        value = Optional(value.Add(Optional(square.Multiply(quadratic))));
        return Store(value.Add(Optional(cube.Multiply(cubic))));
    }

    // Optional stores retain uncontracted and contracted arithmetic against one smooth reference.
    internal static S Optional(S value)
    {
        var stored = Store(value);
        return new S(value.Value, value.First, value.Second, Math.Max(value.Error, stored.Error));
    }

    internal static S Store(S value)
    {
        if (value.Error == 0 && value.Value.Low == 0 && value.Value.High == 0)
        {
            return value;
        }
        var stored = value.StoreFloat32();
        if (stored.LowInclusive < BlendDirectRigRuntimeArithmetic.MinimumNormal &&
            stored.HighInclusive > -BlendDirectRigRuntimeArithmetic.MinimumNormal)
        {
            var error = B.Exact(stored.Error) + B.Exact(BlendDirectRigRuntimeArithmetic.MinimumNormal);
            stored = new S(stored.Value, stored.First, stored.Second, error.High);
        }
        stored.RequireFinite();
        return stored;
    }
}
