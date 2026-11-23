// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses elementary binary32 operations without relying on the managed point evaluator's rounding.</summary>
/// <remarks>Includes nearest-even conversion and optional flushing of subnormal inputs/results. Finite
/// bounds require the intermediate operation to remain representable; overflow is an explicit refusal.</remarks>
internal static class BlendDirectRigRuntimeArithmetic
{
    internal const double MinimumNormal = 1.1754943508222875e-38;

    /// <summary>Allows a subnormal operand to be flushed to signed zero.</summary>
    internal static I Input(I value) => value.Low < MinimumNormal && value.High > -MinimumNormal
        ? I.FromBounds(Math.Min(0, value.Low), Math.Max(0, value.High)) : value;

    /// <summary>Encloses a binary32 result, retaining the exact-real result as well as rounding uncertainty.</summary>
    internal static I Round(I value)
    {
        var error = Float32RoundingBound.MaximumRoundoff(value.Low, value.High);
        if (!double.IsFinite(error))
        {
            throw new ArithmeticException("A native direct-curve intermediate may overflow binary32.");
        }
        return Input(I.Around(0, error) + value);
    }

    internal static I Add(I first, I second) => Round(Input(first) + Input(second));
    internal static I Subtract(I first, I second) => Round(Input(first) - Input(second));
    internal static I Multiply(I first, I second) => Round(Input(first) * Input(second));
    internal static I Divide(I first, I second) => Round(Input(first) / Input(second));

    /// <summary>Unites two already enclosed finite ranges.</summary>
    internal static I Union(I first, I second) => I.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));

    /// <summary>Bounds native tangent shortening; uncertain branch ownership retains the unmodified handle too.</summary>
    internal static I ClipHandle(float keyFrame, float otherFrame, float handleFrame, float keyValue, float handleValue)
    {
        var width = Subtract(I.Exact(Math.Max(keyFrame, otherFrame)), I.Exact(Math.Min(keyFrame, otherFrame)));
        var distance = Subtract(I.Exact(Math.Max(keyFrame, handleFrame)), I.Exact(Math.Min(keyFrame, handleFrame)));
        var original = I.Exact(handleValue);
        if (distance.High <= width.Low)
        {
            return original;
        }
        if (!(distance.Low > 0))
        {
            throw new ArithmeticException("A native free-handle shortening divisor is not proved positive.");
        }
        var fraction = Divide(width, distance);
        var corrected = Add(I.Exact(keyValue), Multiply(fraction, Subtract(original, I.Exact(keyValue))));
        return distance.Low > width.High ? corrected : Union(original, corrected);
    }

    /// <summary>Encloses the value polynomial for every parameter accepted by native evaluation, without solving its time equation.</summary>
    internal static I Bezier(I a, I b, I c, I d) =>
        Union(I.Exact(0), BezierAtParameters(a, b, c, d, I.FromBounds(-1e-10f, 1.000001f)));

    /// <summary>Encloses the stored value polynomial on an already proved native parameter range; does not add solver-failure zero.</summary>
    internal static I BezierAtParameters(I a, I b, I c, I d, I parameter)
    {
        // These are algebraic Bernstein-to-power coefficients, not an implementation of a native
        // root solver. Interval operations cover each binary32 coefficient's arithmetic uncertainty.
        var p0 = Input(a);
        var p1 = Multiply(I.Exact(3), Subtract(b, a));
        var p2 = Multiply(I.Exact(3), Add(Subtract(a, Multiply(I.Exact(2), b)), c));
        var p3 = Add(Subtract(d, a), Multiply(I.Exact(3), Subtract(b, c)));
        var exact0 = a;
        var exact1 = I.Exact(3) * (b - a);
        var exact2 = I.Exact(3) * (a - I.Exact(2) * b + c);
        var exact3 = d - a + I.Exact(3) * (b - c);
        var low = I.Exact(parameter.Low);
        var high = I.Exact(parameter.High);
        var magnitude = I.Exact(parameter.Magnitude());
        var square = magnitude * magnitude;
        var cube = square * magnitude;
        var coefficientError = I.Exact((p0 - exact0).Magnitude()) + magnitude * I.Exact((p1 - exact1).Magnitude()) +
            square * I.Exact((p2 - exact2).Magnitude()) + cube * I.Exact((p3 - exact3).Magnitude());
        var absoluteSum = I.Exact(p0.Magnitude()) + magnitude * I.Exact(p1.Magnitude()) +
            square * I.Exact(p2.Magnitude()) + cube * I.Exact(p3.Magnitude());
        // Sixteen elementary operations exceed every path through a cubic power evaluation.
        // The allowance also covers fused operations and optional subnormal flushing; coefficient
        // construction is enclosed separately above. Reject before any possible finite-range overflow.
        var gamma = I.Exact(16d / 16_777_216) / (I.Exact(1) - I.Exact(16d / 16_777_216));
        var arithmeticError = gamma * absoluteSum + I.Exact(64 * MinimumNormal);
        _ = Round(absoluteSum + arithmeticError);
        var hull = Union(Union(Blossom(a, b, c, d, low, low, low), Blossom(a, b, c, d, low, low, high)),
            Union(Blossom(a, b, c, d, low, high, high), Blossom(a, b, c, d, high, high, high)));
        var error = (coefficientError + arithmeticError).High;
        var broad = hull + I.Around(0, error);
        var stored = NativePower(a, b, c, d, parameter);
        // Both paths independently enclose the complete domain. The Bernstein image is useful
        // on broad windows; the native expression avoids a large generic error floor on narrow
        // windows. Keep the original overflow checks above before either image can be admitted.
        return I.FromBounds(Math.Max(broad.Low, stored.Low), Math.Min(broad.High, stored.High));
    }

    /// <summary>Encloses the source-ordered native power expression with every permitted removed Float32 store.</summary>
    /// <remarks>Blender 5.1.1 fcurve.cc berekeny forms Float32 coefficients then evaluates the left-associated
    /// cubic power sum. Each intermediate includes both its real image and its nearest-even Float32 image:
    /// removing one or several stores through contraction therefore cannot escape this graph. Inputs and
    /// outputs retain optional DAZ/FTZ. The final returned value has a mandatory Float32 store. This retains
    /// the existing no-arbitrary-reassociation profile; it does not infer a schedule from point samples.</remarks>
    private static I NativePower(I a, I b, I c, I d, I parameter)
    {
        var t = Input(parameter);
        var first = Input(a);
        var linear = NativeMultiply(I.Exact(3), NativeSubtract(b, a));
        var quadratic = NativeMultiply(I.Exact(3), NativeAdd(NativeSubtract(a, NativeMultiply(I.Exact(2), b)), c));
        var cubic = NativeAdd(NativeSubtract(d, a), NativeMultiply(I.Exact(3), NativeSubtract(b, c)));
        var square = NativeMultiply(t, t);
        var cube = NativeMultiply(square, t);
        var value = NativeAdd(NativeAdd(NativeAdd(first, NativeMultiply(t, linear)),
            NativeMultiply(square, quadratic)), NativeMultiply(cube, cubic));
        return Store(value);
    }

    private static I NativeAdd(I first, I second) => OptionalStore(Input(first) + Input(second));
    private static I NativeSubtract(I first, I second) => OptionalStore(Input(first) - Input(second));
    private static I NativeMultiply(I first, I second) => OptionalStore(Input(first) * Input(second));

    /// <summary>Retains a real intermediate and its stored image, including possible contraction and flushing.</summary>
    private static I OptionalStore(I value) => Union(value, Store(value));

    /// <summary>Uses monotone nearest-even endpoint stores instead of adding an absolute roundoff to every lane.</summary>
    private static I Store(I value)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
            value.Low < -float.MaxValue || value.High > float.MaxValue)
        {
            throw new ArithmeticException("A native direct-curve intermediate may overflow binary32.");
        }
        var low = (float)value.Low;
        var high = (float)value.High;
        // Flushing may happen before rounding: even a value rounding to the minimum normal
        // can instead become zero. Keep that branch based on the unrounded interval.
        if (value.Low < MinimumNormal && value.High > -MinimumNormal)
        {
            low = Math.Min(low, 0);
            high = Math.Max(high, 0);
        }
        return I.FromBounds(low, high);
    }

    /// <summary>Changes the Bernstein domain by ordinary affine interpolation, retaining outward endpoints.</summary>
    private static I Blossom(I a, I b, I c, I d, I first, I second, I third)
    {
        var ab = Lerp(a, b, first);
        var bc = Lerp(b, c, first);
        var cd = Lerp(c, d, first);
        return Lerp(Lerp(ab, bc, second), Lerp(bc, cd, second), third);
    }

    private static I Lerp(I first, I second, I parameter) => (I.Exact(1) - parameter) * first + parameter * second;
}
