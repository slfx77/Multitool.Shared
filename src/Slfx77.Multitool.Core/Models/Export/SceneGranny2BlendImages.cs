// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains shared native blend weights when refining already admitted source value ranges.</summary>
/// <remarks>The original source graph and Float32 stores must be admitted before using this optional contraction.
/// The weights are actual rounded source values, not ideal clock fractions. Only the final weighted sum is
/// rewritten as an exact-real reference; every original complement, product and ordered sum keeps its own
/// arithmetic allowance. No controls, source execution or domain-grid metadata are changed. Each call takes
/// constant time and space and retains the original range when the additional proof is unavailable.</remarks>
internal static class SceneGranny2BlendImages
{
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

    /// <summary>Encloses an exact-real difference of retained controls without an intervening Float32 subtraction.</summary>
    /// <param name="first">The exact stored minuend.</param>
    /// <param name="second">The exact stored subtrahend.</param>
    /// <returns>An outward difference, preserving exact zero for identical encodings.</returns>
    private static Bound Difference(float first, float second) =>
        BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(second)
            ? Bound.Exact(0)
            : Bound.Exact(first) - Bound.Exact(second);
}
