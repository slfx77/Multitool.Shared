// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains shared native blend weights when refining already admitted source value ranges.</summary>
/// <remarks>The original source graph and Float32 stores must be admitted before using this optional contraction.
/// The weights are actual rounded source values, not ideal clock fractions. Only the final weighted sum is
/// rewritten as an exact-real reference; every original complement, product and ordered sum keeps its own
/// arithmetic allowance. No controls, source execution or domain-grid metadata are changed. Each call takes
/// constant time and space and retains the original range when the additional proof is unavailable.</remarks>
internal static class SceneGranny2BlendImages
{
    private const double Binary64Unit = 1d / 9007199254740992;
    private const double Pc24Unit = 1d / 16777216;

    /// <summary>Bounds a two-control native weighted sum while preserving its shared rounded fraction.</summary>
    /// <param name="original">The admitted pre-store source result and its unchanged discrete grid.</param>
    /// <param name="amount">The actual rounded fraction after the original subtraction and division.</param>
    /// <param name="first">The exact first stored control lane.</param>
    /// <param name="last">The exact second stored control lane.</param>
    /// <param name="precision">The qualified source operation precision.</param>
    /// <returns>A no-wider pre-store range with the original grid, or the original on optional proof failure.</returns>
    internal static Domain Linear(Domain original, Domain amount, float first, float last, SceneGranny2Precision precision)
    {
        try
        {
            var weight = ExactImage(amount.Range);
            var inverse = Round(Node.Constant(1).Subtract(weight), precision);
            var left = Round(inverse.Multiply(Node.Constant(first)), precision);
            var right = Round(weight.Multiply(Node.Constant(last)), precision);
            var sum = Round(left.Add(right), precision);
            var reference = Bound.Exact(first) + amount.Range * Difference(last, first);
            return Intersect(original, reference, sum.Error);
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Bounds the ordered three-control blend without losing cancellation between its two shared weights.</summary>
    /// <param name="original">The admitted pre-store source result and its unchanged discrete grid.</param>
    /// <param name="mix">The actual stored source mix, after its original arithmetic and Float32 spill.</param>
    /// <param name="final">The actual retained source final weight, including the original division and product.</param>
    /// <param name="first">The exact first stored control lane.</param>
    /// <param name="middle">The exact second stored control lane.</param>
    /// <param name="last">The exact third stored control lane.</param>
    /// <param name="precision">The qualified source operation precision.</param>
    /// <returns>A no-wider pre-store range with the original grid, or the original on optional proof failure.</returns>
    internal static Domain Quadratic(Domain original, Domain mix, Domain final, float first, float middle, float last,
        SceneGranny2Precision precision)
    {
        try
        {
            var mixedWeight = ExactImage(mix.Range);
            var finalWeight = ExactImage(final.Range);
            var firstWeight = Round(Node.Constant(1).Subtract(mixedWeight), precision);
            var secondWeight = Round(mixedWeight.Subtract(finalWeight), precision);
            var firstProduct = Round(firstWeight.Multiply(Node.Constant(first)), precision);
            var secondProduct = Round(secondWeight.Multiply(Node.Constant(middle)), precision);
            var lastProduct = Round(finalWeight.Multiply(Node.Constant(last)), precision);
            var firstSum = Round(firstProduct.Add(secondProduct), precision);
            var sum = Round(firstSum.Add(lastProduct), precision);
            // (1-m)*A + (m-f)*B + f*C = A + m*(B-A) + f*(C-B).
            // The weight ranges may be independent here; this identity holds at every actual pair.
            var reference = Bound.Exact(first) + mix.Range * Difference(middle, first) +
                final.Range * Difference(last, middle);
            return Intersect(original, reference, sum.Error);
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Seeds the actual rounded weight as the reference input without recharging its preceding source execution.</summary>
    /// <param name="value">An admitted actual weight image.</param>
    /// <returns>A value-only node with no derivatives or prior execution error.</returns>
    private static Node ExactImage(Bound value) => new(value, Bound.Exact(0), Bound.Exact(0), 0);

    /// <summary>Encloses an exact-real difference of retained controls without an intervening Float32 subtraction.</summary>
    /// <param name="first">The exact stored minuend.</param>
    /// <param name="second">The exact stored subtrahend.</param>
    /// <returns>An outward difference, preserving exact zero for identical encodings.</returns>
    private static Bound Difference(float first, float second) =>
        BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(second)
            ? Bound.Exact(0)
            : Bound.Exact(first) - Bound.Exact(second);

    /// <summary>Accounts for binary64 evaluation followed, in PC24, by the separately rounded 24-bit significand.</summary>
    /// <param name="value">The exact-real operation and all preceding carried losses.</param>
    /// <param name="precision">The original native precision policy.</param>
    /// <returns>A finite operation enclosure with both applicable rounding steps included.</returns>
    /// <exception cref="NotSupportedException">The optional arithmetic allowance is not finite.</exception>
    /// <remarks>PC24 retains the binary64 exponent. Its original graph has already rejected nonzero binary64
    /// subnormal intermediates, so the significand-only rounding needs no Float32 underflow allowance.
    /// The binary64 operation still retains its own gradual-underflow allowance in either precision.</remarks>
    private static Node Round(Node value, SceneGranny2Precision precision)
    {
        var result = value.Round(Binary64Unit, double.Epsilon);
        if (precision == SceneGranny2Precision.Pc24) result = result.Round(Pc24Unit, 0);
        result.RequireFinite();
        return result;
    }

    /// <summary>Intersects independently proved images without changing the original discrete source grid or tied endpoint bits.</summary>
    /// <param name="original">The original admitted operation image.</param>
    /// <param name="reference">The equivalent exact-real shared-weight expression.</param>
    /// <param name="error">The complete original weighted-subgraph rounding allowance.</param>
    /// <returns>The tighter finite image, or the original when optional enclosure arithmetic cannot prove an intersection.</returns>
    private static Domain Intersect(Domain original, Bound reference, double error)
    {
        var candidate = reference + Bound.Around(0, error);
        if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High)) return original;
        var low = candidate.Low > original.Low ? candidate.Low : original.Low;
        var high = candidate.High < original.High ? candidate.High : original.High;
        return low <= high ? new Domain(Bound.FromBounds(low, high), original.QuantumExponent) : original;
    }
}
