// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exhaustive stored-product rounding without discarding input or output flushing losses.</summary>
public sealed class SceneHierarchyStoredProductRoundingTests
{
    private const float LeftStep = 1f / 4194304;
    private const float RightStep = 1f / 8388608;
    private const float MinimumNormal = 1.17549435E-38f;

    /// <summary>The cap applies to the full Cartesian product, and every admitted pair remains enclosed.</summary>
    /// <param name="leftCount">Stored values starting at two.</param>
    /// <param name="rightCount">Stored values starting at one.</param>
    /// <param name="admitted">Whether the full pair count fits the fixed cap.</param>
    [Theory]
    [InlineData(1, 64, true)]
    [InlineData(1, 65, false)]
    [InlineData(8, 8, true)]
    [InlineData(5, 13, false)]
    public void PairCapIncludesExactlySixtyFourPairs(int leftCount, int rightCount, bool admitted)
    {
        var left = Bound.FromBounds(2, 2 + (leftCount - 1) * LeftStep);
        var right = Bound.FromBounds(1, 1 + (rightCount - 1) * RightStep);
        Assert.Equal(admitted, SceneHierarchyStoredProductRounding.TryEnclose(left, right, out var error));
        if (!admitted)
        {
            Assert.Equal(0, error);
            return;
        }

        for (var a = 0; a < leftCount; a++)
        for (var b = 0; b < rightCount; b++)
        {
            var x = 2 + a * LeftStep;
            var y = 1 + b * RightStep;
            var residual = Math.Abs(x * y - (double)x * y);
            Assert.InRange(residual, 0, error);
        }

        if (leftCount == 1)
        {
            // Every stored value times two is exact here, although the continuous image spans many cells.
            Assert.Equal(0, error);
            Assert.True(Float32RoundingBound.MaximumRoundoff(2, 2 * right.High) > 0);
        }
        else
        {
            Assert.True(error > 0);
        }
    }

    /// <summary>Range mapping rounds inward, treats negative values symmetrically and never applies DAZ itself.</summary>
    [Fact]
    public void StoredRangeRetainsOnlyContainedUnflushedValues()
    {
        var first = MathF.BitIncrement(1);
        var following = MathF.BitIncrement(first);
        var low = Math.BitIncrement(1d);
        var high = Math.BitDecrement(following);
        Assert.True(SceneHierarchyFloatImages.TryStoredRange(Bound.FromBounds(low, high), out var minimum,
            out var maximum));
        Assert.Equal(first, minimum);
        Assert.Equal(first, maximum);
#pragma warning disable S2234 // Negating an interval reverses its endpoint order.
        Assert.True(SceneHierarchyFloatImages.TryStoredRange(Bound.FromBounds(-high, -low), out minimum, out maximum));
#pragma warning restore S2234
        Assert.Equal(-first, minimum);
        Assert.Equal(-first, maximum);
        Assert.True(SceneHierarchyFloatImages.TryStoredRange(Bound.Exact(float.Epsilon), out minimum, out maximum));
        Assert.Equal(float.Epsilon, minimum);
        Assert.Equal(float.Epsilon, maximum);
        Assert.True(SceneHierarchyStoredProductRounding.TryEnclose(Bound.FromBounds(-float.Epsilon, float.Epsilon),
            Bound.Exact(2), out var zeroCrossing));
        Assert.Equal(0, zeroCrossing);
    }

    /// <summary>Real store residuals survive while separate input and output allowances cover every flush profile.</summary>
    /// <param name="scenario">Positive or negative residual, a subnormal halfway case, DAZ, or output FTZ.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ProductResidualAndIndependentFlushLossesRemainDistinct(int scenario)
    {
        var a = scenario switch { 0 => .1f, 1 => -.1f, 4 => MinimumNormal, _ => float.Epsilon };
        var b = scenario switch { 0 or 1 => .1f, 3 => MathF.ScaleB(1, 126), _ => .5f };
        var product = (double)a * b;
        Assert.True(SceneHierarchyStoredProductRounding.TryEnclose(Bound.Exact(a), Bound.Exact(b), out var error));
        var residual = Math.Abs(a * b - product);
        Assert.InRange(residual, 0, error);
        if (scenario <= 2)
        {
            Assert.True(error > 0);
        }
        else
        {
            Assert.Equal(0, error);
        }

        var inputLoss = (Bound.Exact(MinimumNormal) *
                         (Bound.Exact(Math.Abs((double)a)) + Bound.Exact(Math.Abs((double)b)) +
                          Bound.Exact(MinimumNormal))).High;
        var allowance = (Bound.Exact(inputLoss) + Bound.Exact(error) + Bound.Exact(MinimumNormal)).High;
        for (var profile = 0; profile < 4; profile++)
        {
            var daz = (profile & 1) != 0;
            var ftz = (profile & 2) != 0;
            var actual = Flush(Flush(a, daz) * Flush(b, daz), ftz);
            Assert.InRange(Math.Abs(actual - product), 0, allowance);
        }

        if (scenario == 3)
        {
            Assert.True(product >= MinimumNormal);
            Assert.True(Math.Abs(Flush(a, true) * b - product) > error);
        }
    }

    /// <summary>Empty stored domains and nonfinite inputs decline without publishing a residual.</summary>
    /// <param name="scenario">An empty lattice, NaN, infinity or an out-of-range exact operand.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void UnsupportedOperandDomainsPublishNoError(int scenario)
    {
        var left = scenario switch
        {
            0 => Bound.FromBounds(1 + Math.ScaleB(1d, -27), 1 + Math.ScaleB(1d, -26)),
            1 => Bound.Exact(double.NaN),
            2 => Bound.Exact(double.PositiveInfinity),
            _ => Bound.Exact(double.MaxValue)
        };
        Assert.False(SceneHierarchyFloatImages.TryStoredRange(left, out var first, out var last));
        Assert.Equal(0, first);
        Assert.Equal(0, last);
        Assert.False(SceneHierarchyStoredProductRounding.TryEnclose(left, Bound.Exact(2), out var error));
        Assert.Equal(0, error);
    }

    /// <summary>A later infinite Float32 product discards the positive residual already computed for an earlier pair.</summary>
    [Fact]
    public void ProductOverflowDiscardsThePartialMaximum()
    {
        var first = MathF.BitDecrement(MathF.BitDecrement(float.MaxValue));
        var multiplier = MathF.BitIncrement(1);
        var firstProduct = (double)first * multiplier;
        Assert.True(float.IsFinite((float)firstProduct));
        Assert.True(Math.Abs((float)firstProduct - firstProduct) > 0);
        Assert.True(float.IsPositiveInfinity((float)((double)float.MaxValue * multiplier)));
        Assert.False(SceneHierarchyStoredProductRounding.TryEnclose(Bound.FromBounds(first, float.MaxValue),
            Bound.Exact(multiplier), out var error));
        Assert.Equal(0, error);
    }

    /// <summary>Executes numerical flushing without changing process-wide arithmetic controls.</summary>
    private static float Flush(float value, bool enabled)
    {
        return enabled && float.IsSubnormal(value) ? 0 : value;
    }
}
