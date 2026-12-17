// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds one product store by exhaustively visiting a small pair of stored Float32 operand domains.</summary>
/// <remarks>
///     Two finite Float32 values multiply exactly in binary64: their product needs at most 48 significand
///     bits and cannot overflow or underflow binary64. The bound covers only nearest Float32 product rounding.
///     DAZ makes a product zero, whose store error is zero; callers must retain their separate input-flushing loss
///     and output FTZ allowance. Raw fused products may contribute zero rounding. Original finite admission,
///     inherited errors and all subsequent additions remain caller responsibilities. At most 64 pairs are visited,
///     with fixed scalar scratch and no allocation. Exceeding the cap discards this optional proof.
/// </remarks>
internal static class SceneHierarchyStoredProductRounding
{
    private const int MaximumPairs = 64;

    /// <summary>Encloses rounding for every pair in the complete unflushed stored operand domains.</summary>
    /// <param name="left">The complete left operand interval, already known to contain stored Float32 values.</param>
    /// <param name="right">The corresponding right operand interval.</param>
    /// <param name="error">The completed maximum product-store residual, or zero when the optional proof fails.</param>
    /// <returns>False for an empty or nonfinite lattice, more than 64 pairs, or a product that rounds to infinity.</returns>
    /// <remarks>
    ///     No partial maximum is published. This is exhaustive evaluation of an admitted stored domain,
    ///     not sampling of scene time or an assumption that independently executing stores share their result.
    /// </remarks>
    internal static bool TryEnclose(Bound left, Bound right, out double error)
    {
        return TryEnclose(left, right, out error, out _);
    }

    /// <summary>Retains the signed store residual and its existing magnitude in the same capped pair traversal.</summary>
    /// <param name="left">Complete unflushed stored left domain.</param>
    /// <param name="right">Matching right domain.</param>
    /// <param name="error">The unchanged maximum absolute product-store error, or zero on failure.</param>
    /// <param name="residual">Complete signed product-store residual, including zero for raw fusion, or zero on failure.</param>
    /// <returns>Whether all pairs were exhausted within the same 64-pair cap and every store stayed finite.</returns>
    /// <remarks>
    ///     The residual is relative to each pair's exact unflushed product. Input DAZ and output FTZ remain
    ///     separate caller-owned allowances; no partial signed or unsigned result is published.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exact equality of the real product and stored value proves zero store error; no tolerance is admissible.")]
    internal static bool TryEnclose(Bound left, Bound right, out double error, out Bound residual)
    {
        error = 0;
        residual = default;
        if (!SceneHierarchyFloatImages.TryStoredRange(left, out var firstLeft, out var lastLeft) ||
            !SceneHierarchyFloatImages.TryStoredRange(right, out var firstRight, out var lastRight) ||
            !TryCount(firstLeft, lastLeft, out var leftCount) ||
            !TryCount(firstRight, lastRight, out var rightCount) || leftCount > MaximumPairs / rightCount)
        {
            return false;
        }

        var maximum = 0d;
        var low = 0d;
        var high = 0d;
        var a = firstLeft;
        for (var leftIndex = 0; leftIndex < leftCount; leftIndex++)
        {
            var b = firstRight;
            for (var rightIndex = 0; rightIndex < rightCount; rightIndex++)
            {
                var product = (double)a * b;
                var rounded = (float)product;
                if (!float.IsFinite(rounded))
                {
                    return false;
                }

                if (!product.Equals(rounded))
                {
                    var difference = Bound.Exact(rounded) - Bound.Exact(product);
                    maximum = Math.Max(maximum, difference.Magnitude());
                    low = Math.Min(low, difference.Low);
                    high = Math.Max(high, difference.High);
                }

                b = MathF.BitIncrement(b);
            }

            a = MathF.BitIncrement(a);
        }

        error = maximum;
        residual = Bound.FromBounds(low, high);
        return true;
    }

    /// <summary>Counts a finite stored domain without traversing more than the fixed pair cap.</summary>
    /// <param name="first">The least contained finite Float32 value.</param>
    /// <param name="last">The greatest.</param>
    /// <param name="count">The complete numeric value count, or zero when it exceeds the cap.</param>
    /// <returns>Whether the entire domain has at most 64 values; signed zeros are counted once.</returns>
    private static bool TryCount(float first, float last, out int count)
    {
        count = 0;
        var current = first;
        var total = 1;
        while (current < last)
        {
            if (total == MaximumPairs)
            {
                return false;
            }

            current = MathF.BitIncrement(current);
            total++;
        }

        count = total;
        return true;
    }
}
