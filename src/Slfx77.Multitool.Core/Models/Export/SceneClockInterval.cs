// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses the real arithmetic used by the quaternion spline conversion certificate.</summary>
/// <remarks>
///     Every arithmetic endpoint is rounded outward. Source controls and their existing playback calculations remain
///     unchanged.
/// </remarks>
public readonly struct SceneClockInterval
{
    /// <summary>Stores an already enclosed pair of endpoints.</summary>
    private SceneClockInterval(double low, double high)
    {
        Low = low;
        High = high;
    }

    /// <summary>The inclusive lower endpoint.</summary>
    public double Low { get; }

    /// <summary>The inclusive upper endpoint.</summary>
    public double High { get; }

    /// <summary>Represents an exact binary64 constant.</summary>
    public static SceneClockInterval Exact(double value)
    {
        return new SceneClockInterval(value, value);
    }

    /// <summary>Includes the certified extraction error around a returned control.</summary>
    public static SceneClockInterval Around(double center, double error)
    {
        return new SceneClockInterval(Math.BitDecrement(center - error), Math.BitIncrement(center + error));
    }

    /// <summary>Selects a deterministic finite center without asserting that it is the exact source value.</summary>
    public double Center()
    {
        return Low + (High - Low) * 0.5;
    }

    /// <summary>Bounds absolute magnitude, including intervals containing zero.</summary>
    public double Magnitude()
    {
        return Math.Max(Math.Abs(Low), Math.Abs(High));
    }

    /// <summary>Encloses a sum of arbitrary values from both operands.</summary>
    public static SceneClockInterval operator +(SceneClockInterval a, SceneClockInterval b)
    {
        return new SceneClockInterval(Math.BitDecrement(a.Low + b.Low), Math.BitIncrement(a.High + b.High));
    }

    /// <summary>Encloses a difference of arbitrary values from both operands.</summary>
    public static SceneClockInterval operator -(SceneClockInterval a, SceneClockInterval b)
    {
        return new SceneClockInterval(Math.BitDecrement(a.Low - b.High), Math.BitIncrement(a.High - b.Low));
    }

    /// <summary>Encloses products, including mixed-sign operands.</summary>
    public static SceneClockInterval operator *(SceneClockInterval a, SceneClockInterval b)
    {
        var p = a.Low * b.Low;
        var q = a.Low * b.High;
        var r = a.High * b.Low;
        var s = a.High * b.High;
        return new SceneClockInterval(Math.BitDecrement(Math.Min(Math.Min(p, q), Math.Min(r, s))),
            Math.BitIncrement(Math.Max(Math.Max(p, q), Math.Max(r, s))));
    }

    /// <summary>Encloses division by an interval proved strictly positive.</summary>
    /// <exception cref="NotSupportedException">The divisor includes zero or nonfinite values.</exception>
    public static SceneClockInterval operator /(SceneClockInterval a, SceneClockInterval b)
    {
        if (!(b.Low > 0) || !double.IsFinite(b.High))
            throw new NotSupportedException("A quaternion spline bound has no positive finite divisor.");
        return a * new SceneClockInterval(Math.BitDecrement(1 / b.High), Math.BitIncrement(1 / b.Low));
    }

    /// <summary>Squares one value rather than treating its two occurrences as independent operands.</summary>
    public SceneClockInterval Square()
    {
        var upper = Math.Max(Low * Low, High * High);
        var lower = Low <= 0 && High >= 0 ? 0 : Math.Max(0, Math.BitDecrement(Math.Min(Low * Low, High * High)));
        return new SceneClockInterval(lower, Math.BitIncrement(upper));
    }

    /// <summary>Encloses the nonnegative square root, clamping only a negative enclosure of exact zero.</summary>
    public SceneClockInterval Sqrt()
    {
        return new SceneClockInterval(
            Math.Max(0, Math.BitDecrement(Math.Sqrt(Math.Max(0, Low)))),
            Math.BitIncrement(Math.Sqrt(Math.Max(0, High))));
    }
}
