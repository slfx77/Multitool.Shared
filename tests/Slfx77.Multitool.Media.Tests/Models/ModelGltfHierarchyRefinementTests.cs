// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks closed hierarchy refinement against the complete ordered Float32 playback-time lattice.</summary>
public sealed class ModelGltfHierarchyRefinementTests
{
    /// <summary>Adjacent finite values become two strictly smaller point domains without losing either endpoint.</summary>
    [Fact]
    public void AdjacentBoundaryPairsRetainBothExactEndpointBits()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var normal = MathF.ScaleB(1, -126);
        (float First, float Last)[] windows =
        [
            (1, MathF.BitIncrement(1)), (-1, MathF.BitIncrement(-1)),
            (float.Epsilon, 2 * float.Epsilon), (-2 * float.Epsilon, -float.Epsilon),
            (0, float.Epsilon), (negativeZero, float.Epsilon),
            (-float.Epsilon, 0), (-float.Epsilon, negativeZero),
            (MathF.BitDecrement(normal), normal), (-normal, MathF.BitIncrement(-normal)),
            (MathF.BitDecrement(float.MaxValue), float.MaxValue),
            (-float.MaxValue, MathF.BitIncrement(-float.MaxValue))
        ];
        foreach (var window in windows)
        {
            Assert.Equal(1, Rank(window.Last) - Rank(window.First));
            Assert.False(ModelGltfHierarchyWindows.TrySplit(window, out _));
            Assert.True(ModelGltfHierarchyWindows.TryRefine(window, out var left, out var right));
            AssertBits(window.First, left.First);
            AssertBits(window.First, left.Last);
            AssertBits(window.Last, right.First);
            AssertBits(window.Last, right.Last);
            AssertCompleteSmallerChildren(window, left, right);
        }
    }

    /// <summary>Domains with an interior stored time retain the existing split boundary and cover every finite stored value.</summary>
    [Fact]
    public void InteriorRefinementPreservesTrySplitAndCompleteLatticeCoverage()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var normal = MathF.ScaleB(1, -126);
        (float First, float Last)[] windows =
        [
            (0, 1), (-1, 0), (-1, 1), (-float.MaxValue, float.MaxValue),
            (normal, 2 * normal), (-3 * float.Epsilon, 3 * float.Epsilon),
            (negativeZero, 2 * float.Epsilon), (-2 * float.Epsilon, negativeZero),
            (MathF.BitDecrement(1), MathF.BitIncrement(1)),
            (MathF.BitDecrement(MathF.BitDecrement(float.MaxValue)), float.MaxValue)
        ];
        foreach (var window in windows)
        {
            Assert.True(ModelGltfHierarchyWindows.TrySplit(window, out var middle));
            Assert.True(ModelGltfHierarchyWindows.TryRefine(window, out var left, out var right));
            AssertBits(middle, left.Last);
            AssertBits(middle, right.First);
            AssertCompleteSmallerChildren(window, left, right);
        }
    }

    /// <summary>A single numeric instant, including either signed zero, and invalid domains remain terminal failures.</summary>
    [Fact]
    public void SingletonSignedZeroAndInvalidDomainsCannotRefine()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        (float First, float Last)[] windows =
        [
            (0, 0), (negativeZero, 0), (0, negativeZero), (negativeZero, negativeZero),
            (float.Epsilon, float.Epsilon), (-1, -1), (float.MaxValue, float.MaxValue),
            (1, 0), (float.Epsilon, -float.Epsilon),
            (float.NaN, 1), (0, float.NaN),
            (float.NegativeInfinity, 0), (0, float.PositiveInfinity),
            (float.NegativeInfinity, float.PositiveInfinity)
        ];
        foreach (var window in windows)
        {
            Assert.False(ModelGltfHierarchyWindows.TryRefine(window, out var left, out var right));
            AssertBits(0, left.First);
            AssertBits(0, left.Last);
            AssertBits(0, right.First);
            AssertBits(0, right.Last);
        }
    }

    /// <summary>Proves coverage by inclusive lattice cardinality while requiring both child domains to make progress.</summary>
    /// <param name="parent">The original finite ordered playback domain.</param>
    /// <param name="left">The earlier returned child.</param>
    /// <param name="right">The later returned child.</param>
    private static void AssertCompleteSmallerChildren((float First, float Last) parent,
        (float First, float Last) left, (float First, float Last) right)
    {
        AssertBits(parent.First, left.First);
        AssertBits(parent.Last, right.Last);
        Assert.True(float.IsFinite(left.Last) && float.IsFinite(right.First));
        Assert.True(left.First <= left.Last && right.First <= right.Last);
        Assert.True(left.Last < parent.Last && right.First > parent.First);
        var parentCount = Rank(parent.Last) - Rank(parent.First) + 1;
        var leftCount = Rank(left.Last) - Rank(left.First) + 1;
        var rightCount = Rank(right.Last) - Rank(right.First) + 1;
        Assert.InRange(leftCount, 1, parentCount - 1);
        Assert.InRange(rightCount, 1, parentCount - 1);
        var overlap = Math.Max(0, Math.Min(Rank(left.Last), Rank(right.Last)) -
            Math.Max(Rank(left.First), Rank(right.First)) + 1);
        Assert.Equal(parentCount, leftCount + rightCount - overlap);
    }

    /// <summary>Maps finite IEEE Float32 numbers to consecutive numeric ranks, treating both zeros as one playback instant.</summary>
    /// <param name="value">A finite stored playback time.</param>
    /// <returns>A signed rank whose difference counts representable steps without enumerating large domains.</returns>
    private static long Rank(float value)
    {
        Assert.True(float.IsFinite(value));
        var bits = BitConverter.SingleToUInt32Bits(value);
        var magnitude = (long)(bits & 0x7fff_ffffU);
        return (bits & 0x8000_0000U) == 0 ? magnitude : -magnitude;
    }

    /// <summary>Requires exact stored endpoint preservation, including the sign of zero.</summary>
    /// <param name="expected">Original endpoint or existing split result.</param>
    /// <param name="actual">Endpoint returned by refinement.</param>
    private static void AssertBits(float expected, float actual)
    {
        Assert.Equal(BitConverter.SingleToUInt32Bits(expected), BitConverter.SingleToUInt32Bits(actual));
    }
}
