// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the public binary32 rounding contract at exact binades, underflow and overflow boundaries.</summary>
public sealed class Float32RoundingBoundTests
{
    /// <summary>The closed endpoint selects only the reached spacing; crossing it includes the next binade.</summary>
    /// <param name="exponent">A finite binary32 power of two, including minimum-subnormal and minimum-normal values.</param>
    [Theory]
    [InlineData(-149)]
    [InlineData(-126)]
    [InlineData(0)]
    [InlineData(127)]
    public void PowerOfTwoEndpointsAndTheirNeighborsRetainTheCorrectSpacing(int exponent)
    {
        var endpoint = MathF.ScaleB(1, exponent);
        var previous = MathF.BitDecrement(endpoint);
        var next = MathF.BitIncrement(endpoint);
        var lowerRadius = ((double)endpoint - previous) * .5;
        var upperRadius = ((double)next - endpoint) * .5;
        Assert.Equal(lowerRadius, Float32RoundingBound.MaximumRoundoff(-endpoint, endpoint));
        Assert.Equal(lowerRadius, Float32RoundingBound.MaximumRoundoff(previous, Math.BitDecrement((double)endpoint)));
        Assert.Equal(upperRadius, Float32RoundingBound.MaximumRoundoff(previous, Math.BitIncrement((double)endpoint)));
        Assert.Equal(upperRadius, Float32RoundingBound.MaximumRoundoff(-next, -previous));
        var lowerMidpoint = ((double)previous + endpoint) * .5;
        var upperMidpoint = ((double)endpoint + next) * .5;
        Assert.Equal(lowerRadius, Math.Abs((double)(float)lowerMidpoint - lowerMidpoint));
        Assert.Equal(upperRadius, Math.Abs((double)(float)upperMidpoint - upperMidpoint));
        Assert.Equal(Float32RoundingBound.MaximumRoundoff(previous, next),
            SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(previous, next));
    }

    /// <summary>Signed subnormal midpoints retain the nonzero half-minimum spacing, including zero endpoints.</summary>
    [Fact]
    public void SubnormalRoundingRetainsHalfMinimumSpacing()
    {
        var radius = (double)float.Epsilon * .5;
        Assert.Equal(radius, Float32RoundingBound.MaximumRoundoff(-0d, 0d));
        Assert.Equal(radius, Float32RoundingBound.MaximumRoundoff(-float.Epsilon, float.Epsilon));
        foreach (var value in new[] { -radius, Math.BitDecrement(radius), radius, Math.BitIncrement(radius) })
            Assert.InRange(Math.Abs((double)(float)value - value), 0, radius);
    }

    /// <summary>Finite rounded endpoints below the overflow midpoint remain valid; reaching that midpoint is refused.</summary>
    [Fact]
    public void OverflowAdmissionFollowsTheCompleteInputInterval()
    {
        var previous = MathF.BitDecrement(float.MaxValue);
        var radius = ((double)float.MaxValue - previous) * .5;
        var overflow = (double)float.MaxValue + radius;
        var finite = Math.BitDecrement(overflow);
        Assert.Equal(float.MaxValue, (float)finite);
        Assert.Equal(radius, Float32RoundingBound.MaximumRoundoff(previous, finite));
        Assert.Equal(radius, Float32RoundingBound.MaximumRoundoff(-finite, -previous));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(previous, overflow));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(-overflow, -previous));
    }

    /// <summary>Malformed or unbounded public requests never receive finite conversion evidence.</summary>
    [Fact]
    public void InvalidIntervalsRemainUnqualified()
    {
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(1, -1));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(double.NaN, 1));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(0, double.NaN));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(double.NegativeInfinity, 0));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(0, double.PositiveInfinity));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(-double.MaxValue, double.MaxValue));
    }
}
