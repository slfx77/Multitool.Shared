// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses successful rounded source operations using their monotone endpoint images.</summary>
/// <remarks>
///     These intervals describe the implemented PC24/PC53 operation outputs, not exact-real arithmetic.
///     Each endpoint uses the existing source arithmetic, including its binary64 exponent limits. A successful
///     endpoint calculation does not prove that every interior value avoids the rejected PC24 subnormal domain.
///     No caller may use these ranges alone as proof that an entire source expression is defined.
/// </remarks>
internal readonly struct SceneGranny2BoundArithmetic(SceneGranny2Precision precision)
{
    private readonly SceneGrannyCurveArithmetic _arithmetic = new(precision == SceneGranny2Precision.Pc24);

    /// <summary>Encloses the rounded sums of finite operands; invalid endpoint arithmetic throws.</summary>
    internal Bound Add(Bound first, Bound second)
    {
        return Bound.FromBounds(
            _arithmetic.Add(first.Low, second.Low), _arithmetic.Add(first.High, second.High));
    }

    /// <summary>Encloses rounded differences using opposite extrema of the subtrahend.</summary>
    internal Bound Subtract(Bound first, Bound second)
    {
        return Bound.FromBounds(
            _arithmetic.Subtract(first.Low, second.High), _arithmetic.Subtract(first.High, second.Low));
    }

    /// <summary>Encloses rounded products of signed finite intervals without fusing any later addition.</summary>
    internal Bound Multiply(Bound first, Bound second)
    {
        return Hull(
            _arithmetic.Multiply(first.Low, second.Low), _arithmetic.Multiply(first.Low, second.High),
            _arithmetic.Multiply(first.High, second.Low), _arithmetic.Multiply(first.High, second.High));
    }

    /// <summary>Encloses rounded quotients when the divisor interval excludes zero.</summary>
    /// <exception cref="NotSupportedException">The divisor interval contains zero.</exception>
    internal Bound Divide(Bound numerator, Bound denominator)
    {
        if (denominator.Low <= 0 && denominator.High >= 0)
        {
            throw new NotSupportedException("Granny 2 source enclosure cannot divide by an interval containing zero.");
        }

        return Hull(_arithmetic.Divide(numerator.Low, denominator.Low),
            _arithmetic.Divide(numerator.Low, denominator.High),
            _arithmetic.Divide(numerator.High, denominator.Low),
            _arithmetic.Divide(numerator.High, denominator.High));
    }

    /// <summary>Encloses a rounded self-product without treating its operands as independent values.</summary>
    internal Bound Square(Bound value)
    {
        var first = _arithmetic.Multiply(value.Low, value.Low);
        var last = _arithmetic.Multiply(value.High, value.High);
        return Bound.FromBounds(value.Low <= 0 && value.High >= 0 ? 0 : Math.Min(first, last), Math.Max(first, last));
    }

    /// <summary>Encloses the rounded source square root over a proved nonnegative interval.</summary>
    /// <exception cref="NotSupportedException">The interval includes negative values.</exception>
    internal Bound SquareRoot(Bound value)
    {
        if (value.Low < 0)
        {
            throw new NotSupportedException("Granny 2 source enclosure cannot take a negative square root.");
        }

        return Bound.FromBounds(_arithmetic.SquareRoot(value.Low), _arithmetic.SquareRoot(value.High));
    }

    /// <summary>Reverses finite extrema by exact sign negation, including signed zero.</summary>
    internal static Bound Negate(Bound value)
    {
        return Bound.FromBounds(-value.High, -value.Low);
    }

    /// <summary>Includes both finite branch outputs without selecting an unproved branch.</summary>
    internal static Bound Union(Bound first, Bound second)
    {
        return Bound.FromBounds(
            Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }

    /// <summary>Applies the source's explicit Float32 memory store to both extrema.</summary>
    /// <exception cref="ArithmeticException">An endpoint cannot be stored as a finite Float32 value.</exception>
    internal static Bound Store(Bound value)
    {
        return Bound.FromBounds(
            SceneGrannyCurveArithmetic.Store(value.Low), SceneGrannyCurveArithmetic.Store(value.High));
    }

    /// <summary>Retains the finite extrema of four already rounded results without adding rounding error again.</summary>
    private static Bound Hull(double first, double second, double third, double fourth)
    {
        return Bound.FromBounds(
            Math.Min(Math.Min(first, second), Math.Min(third, fourth)),
            Math.Max(Math.Max(first, second), Math.Max(third, fourth)));
    }
}
