// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Models;

/// <summary>Encloses the real arithmetic used by the quaternion spline conversion certificate.</summary>
/// <remarks>Every arithmetic endpoint is rounded outward. This is deliberately local to the exporter:
/// neither source controls nor their existing playback calculations are changed.</remarks>
internal readonly struct ModelGltfQuaternionInterval
{
    /// <summary>Stores an already enclosed pair of endpoints.</summary>
    private ModelGltfQuaternionInterval(double low, double high) { Low = low; High = high; }

    internal double Low { get; }
    internal double High { get; }

    /// <summary>Represents an exact binary64 constant.</summary>
    internal static ModelGltfQuaternionInterval Exact(double value) => new(value, value);

    /// <summary>Includes the certified extraction error around a returned control.</summary>
    internal static ModelGltfQuaternionInterval Around(double center, double error) =>
        new(Math.BitDecrement(center - error), Math.BitIncrement(center + error));

    /// <summary>Selects a deterministic finite center without asserting that it is the exact source value.</summary>
    internal double Center() => Low + (High - Low) * 0.5;

    /// <summary>Bounds absolute magnitude, including intervals containing zero.</summary>
    internal double Magnitude() => Math.Max(Math.Abs(Low), Math.Abs(High));

    /// <summary>Encloses a sum of arbitrary values from both operands.</summary>
    public static ModelGltfQuaternionInterval operator +(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b) =>
        new(Math.BitDecrement(a.Low + b.Low), Math.BitIncrement(a.High + b.High));

    /// <summary>Encloses a difference of arbitrary values from both operands.</summary>
    public static ModelGltfQuaternionInterval operator -(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b) =>
        new(Math.BitDecrement(a.Low - b.High), Math.BitIncrement(a.High - b.Low));

    /// <summary>Encloses products, including mixed-sign operands.</summary>
    public static ModelGltfQuaternionInterval operator *(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b)
    {
        var p = a.Low * b.Low; var q = a.Low * b.High;
        var r = a.High * b.Low; var s = a.High * b.High;
        return new(Math.BitDecrement(Math.Min(Math.Min(p, q), Math.Min(r, s))),
            Math.BitIncrement(Math.Max(Math.Max(p, q), Math.Max(r, s))));
    }

    /// <summary>Encloses division by an interval proved strictly positive.</summary>
    /// <exception cref="NotSupportedException">The divisor includes zero or nonfinite values.</exception>
    public static ModelGltfQuaternionInterval operator /(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b)
    {
        if (!(b.Low > 0) || !double.IsFinite(b.High))
            throw new NotSupportedException("A quaternion spline bound has no positive finite divisor.");
        return a * new ModelGltfQuaternionInterval(Math.BitDecrement(1 / b.High), Math.BitIncrement(1 / b.Low));
    }

    /// <summary>Squares one value rather than treating its two occurrences as independent operands.</summary>
    internal ModelGltfQuaternionInterval Square()
    {
        var upper = Math.Max(Low * Low, High * High);
        var lower = Low <= 0 && High >= 0 ? 0 : Math.Max(0, Math.BitDecrement(Math.Min(Low * Low, High * High)));
        return new(lower, Math.BitIncrement(upper));
    }

    /// <summary>Encloses the nonnegative square root, clamping only a negative enclosure of exact zero.</summary>
    internal ModelGltfQuaternionInterval Sqrt() => new(
        Math.Max(0, Math.BitDecrement(Math.Sqrt(Math.Max(0, Low)))), Math.BitIncrement(Math.Sqrt(Math.Max(0, High))));
}
