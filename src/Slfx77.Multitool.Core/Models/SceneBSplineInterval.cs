// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Encloses bounded spline arithmetic with directed outward rounding at every operation.</summary>
/// <remarks>
///     Inputs are exact widened Float32 controls and small integer knots. Their bounded polynomial
///     operations cannot overflow double. Outward rounding also encloses subnormal results and exact zero.
/// </remarks>
internal readonly struct SceneBSplineInterval
{
    private readonly double _lower;
    private readonly double _upper;

    /// <summary>Retains already outward-rounded interval endpoints.</summary>
    /// <param name="lower">The conservative lower endpoint.</param>
    /// <param name="upper">The conservative upper endpoint.</param>
    private SceneBSplineInterval(double lower, double upper)
    {
        _lower = lower;
        _upper = upper;
    }

    /// <summary>Represents an exact widened Float32 value or small integer without widening its interval.</summary>
    /// <param name="value">The exact real value represented by the supplied double.</param>
    /// <returns>A singleton interval.</returns>
    internal static SceneBSplineInterval Exact(double value)
    {
        return new SceneBSplineInterval(value, value);
    }

    /// <summary>Encloses addition of every pair of values from the two source intervals.</summary>
    /// <param name="left">The first enclosed operand.</param>
    /// <param name="right">The second enclosed operand.</param>
    /// <returns>The outward-rounded sum interval.</returns>
    public static SceneBSplineInterval operator +(SceneBSplineInterval left, SceneBSplineInterval right)
    {
        return new SceneBSplineInterval(Math.BitDecrement(left._lower + right._lower),
            Math.BitIncrement(left._upper + right._upper));
    }

    /// <summary>Encloses subtraction of every pair of values from the two source intervals.</summary>
    /// <param name="left">The enclosed minuend.</param>
    /// <param name="right">The enclosed subtrahend.</param>
    /// <returns>The outward-rounded difference interval.</returns>
    public static SceneBSplineInterval operator -(SceneBSplineInterval left, SceneBSplineInterval right)
    {
        return new SceneBSplineInterval(Math.BitDecrement(left._lower - right._upper),
            Math.BitIncrement(left._upper - right._lower));
    }

    /// <summary>Encloses multiplication, allowing either operand to cross zero.</summary>
    /// <param name="left">The first enclosed factor.</param>
    /// <param name="right">The second enclosed factor.</param>
    /// <returns>The outward-rounded product interval.</returns>
    public static SceneBSplineInterval operator *(SceneBSplineInterval left, SceneBSplineInterval right)
    {
        var first = left._lower * right._lower;
        var second = left._lower * right._upper;
        var third = left._upper * right._lower;
        var fourth = left._upper * right._upper;
        return new SceneBSplineInterval(Math.BitDecrement(Math.Min(Math.Min(first, second), Math.Min(third, fourth))),
            Math.BitIncrement(Math.Max(Math.Max(first, second), Math.Max(third, fourth))));
    }

    /// <summary>Encloses division by a known positive exact knot distance or degree-elevation constant.</summary>
    /// <param name="value">The enclosed numerator.</param>
    /// <param name="divisor">The strictly positive exact integer divisor.</param>
    /// <returns>The outward-rounded quotient interval.</returns>
    public static SceneBSplineInterval operator /(SceneBSplineInterval value, double divisor)
    {
        return new SceneBSplineInterval(Math.BitDecrement(value._lower / divisor),
            Math.BitIncrement(value._upper / divisor));
    }

    /// <summary>Bounds the absolute error of a returned center relative to every exact value in this interval.</summary>
    /// <param name="center">The independently computed finite double center.</param>
    /// <returns>An outward-rounded nonnegative bound, including rounding in the final endpoint differences.</returns>
    internal double AbsoluteError(double center)
    {
        return Math.BitIncrement(Math.Max(Math.Abs(center - _lower), Math.Abs(_upper - center)));
    }
}
