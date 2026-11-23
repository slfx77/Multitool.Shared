// SPDX-License-Identifier: 0BSD

#pragma warning disable S1244 // Exact zero and equal stored Float32 values identify algebraically constant native operations.

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Bounds native scalar LINEAR evaluation using outward real arithmetic, never a sample fit.</summary>
/// <remarks>
///     Blender 5.1.1 uses Float32 differences followed by begin + change * time / duration:
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/intern/easing.cc .
///     Both product-first and quotient-first schedules are covered, including fused operations which remove a rounding.
///     Round-to-nearest, optional subnormal input/output flushing, and finite normal divisors are the admitted domain.
///     No claim is made for arbitrary reassociation, modified F-curves, NLA blending or a native cubic root solver.
/// </remarks>
internal static class BlendGrannySrtDestinationArithmetic
{
    internal const double UnitRoundoff = 1.0 / (1 << 24);
    internal const double MinimumNormal = 1.1754943508222875E-38;
    internal const float KeySearchFrames = 1e-4f;

    /// <summary>Proves that every native frame inside a stored span resolves to a direct key load before easing.</summary>
    /// <param name="durationFrames">Positive difference of the stored Float32 frame coordinates, computed in double.</param>
    /// <returns>Whether the whole span, including subtraction rounding and operand flushing, fits the native lookup tolerance.</returns>
    /// <remarks>
    ///     Blender 5.1.1 fcurve.cc, BKE_fcurve_bezt_binarysearch_index_ex and fcurve_eval_keyframes_interpolate,
    ///     compare each search key against 0.0001 frames and return an exact-match value before interpolation:
    ///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/fcurve.cc .
    ///     For a sorted adjacent interval this search must visit a bracketing key or an earlier tolerance match.
    ///     Its value displacement is charged separately by the certificate's complete key-snap variation bound.
    ///     This is a control-flow proof, not permission to divide by a subnormal or zero easing duration.
    /// </remarks>
    internal static bool UsesOnlyKeyLoads(double durationFrames)
    {
        if (!(durationFrames > 0) || !double.IsFinite(durationFrames))
        {
            return false;
        }

        var extent = Add(durationFrames, Add(2 * MinimumNormal, Math.ScaleB(durationFrames, -52)));
        return Add(extent, Round(extent)) < KeySearchFrames;
    }

    /// <summary>Bounds one rounded Float32 operation, allowing flush-to-zero, and refuses possible overflow.</summary>
    /// <param name="magnitude">An outward absolute bound on the exact operation result.</param>
    /// <returns>An outward absolute rounding bound.</returns>
    internal static double Round(double magnitude)
    {
        if (!double.IsFinite(magnitude) || magnitude > float.MaxValue)
        {
            throw new NotSupportedException("A Blender matrix F-curve operation may overflow Float32.");
        }

        return Add(Multiply(magnitude, UnitRoundoff), MinimumNormal);
    }

    /// <summary>Encloses an addition of nonnegative error or magnitude bounds, preserving exact zero.</summary>
    internal static double Add(double left, double right)
    {
        if (left == 0)
        {
            return right;
        }

        if (right == 0)
        {
            return left;
        }

        return (SceneClockInterval.Exact(left) + SceneClockInterval.Exact(right)).High;
    }

    /// <summary>Encloses a product of nonnegative bounds, preserving exact zero.</summary>
    internal static double Multiply(double left, double right)
    {
        return left == 0 || right == 0 ? 0 : (SceneClockInterval.Exact(left) * SceneClockInterval.Exact(right)).High;
    }

    /// <summary>Encloses division by a strictly positive real lower bound.</summary>
    internal static double Divide(double numerator, double denominator)
    {
        return numerator == 0 ? 0 : (SceneClockInterval.Exact(numerator) / SceneClockInterval.Exact(denominator)).High;
    }

    /// <summary>Measures both native evaluation schedules against the exact real endpoint chord at the same frame.</summary>
    /// <param name="left">Stored left component.</param>
    /// <param name="right">Stored right component.</param>
    /// <param name="durationFrames">Exact positive difference of stored Float32 frame coordinates.</param>
    /// <returns>A component error covering operand flushing, intermediate rounding and final storage.</returns>
    internal static double Linear(float left, float right, double durationFrames)
    {
        // Float32 times promoted to double can have widely separated exponents. Include the double
        // subtraction error as well as possible flushed frame operands before native subtraction.
        var durationError = Add(Round(durationFrames), Add(2 * MinimumNormal, Math.ScaleB(durationFrames, -52)));
        var denominator = Math.BitDecrement(durationFrames - durationError);
        if (!(denominator >= MinimumNormal))
        {
            throw new NotSupportedException("A Blender LINEAR matrix span has no certified normal Float32 divisor.");
        }

        // A native zero change makes these affine structural constants exact in either schedule.
        if (left == right && (left == 0 || Math.Abs((double)left) >= MinimumNormal))
        {
            return 0;
        }

        var difference = (SceneClockInterval.Exact(right) - SceneClockInterval.Exact(left)).Magnitude();
        var inputError = (Math.Abs((double)left) is > 0 and < MinimumNormal ? MinimumNormal : 0) +
                         (Math.Abs((double)right) is > 0 and < MinimumNormal ? MinimumNormal : 0);
        var changeError = Add(inputError, Round(Add(difference, inputError)));
        var changeMagnitude = Add(difference, changeError);
        var timeError = durationError;
        var timeMagnitude = Add(durationFrames, timeError);

        var productMagnitude = Multiply(changeMagnitude, timeMagnitude);
        var productError = Add(Add(Multiply(difference, timeError), Multiply(durationFrames, changeError)),
            Add(Multiply(changeError, timeError), Round(productMagnitude)));
        var quotientMagnitude = Divide(Add(Multiply(difference, durationFrames), productError), denominator);
        var productFirst = Add(Divide(Add(productError, Multiply(difference, durationError)), denominator),
            Round(quotientMagnitude));

        var ratioError = Add(Divide(Add(timeError, durationError), denominator),
            Round(Divide(timeMagnitude, denominator)));
        var quotientFirst = Add(Add(Multiply(difference, ratioError), Multiply(changeError, Add(1, ratioError))),
            Round(Multiply(changeMagnitude, Add(1, ratioError))));
        var error = Add(Math.Max(productFirst, quotientFirst), inputError);
        return Add(error, Round(Add(Math.Max(Math.Abs((double)left), Math.Abs((double)right)), error)));
    }
}
#pragma warning restore S1244
