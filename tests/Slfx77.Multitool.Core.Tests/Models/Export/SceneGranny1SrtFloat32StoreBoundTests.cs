// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks real Float32 cast errors throughout signed input boxes and at their quantizer boundaries.</summary>
public sealed class SceneGranny1SrtFloat32StoreBoundTests
{
    /// <summary>A power-of-two endpoint retains its lower binade while a box crossing it includes the larger gap.</summary>
    /// <param name="exponent">A binary32 exponent, including subnormal, minimum-normal and large finite cases.</param>
    [Theory]
    [InlineData(-149)]
    [InlineData(-126)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(64)]
    [InlineData(127)]
    public void SignedBinadeBoxesEncloseActualRoundingTransitions(int exponent)
    {
        var boundary = MathF.ScaleB(1, exponent);
        var previous = MathF.BitDecrement(boundary);
        var next = MathF.BitIncrement(boundary);
        var below = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(previous, boundary);
        var belowMidpoint = ((double)previous + boundary) * .5;
        Assert.Equal(Math.Abs((float)belowMidpoint - belowMidpoint), below);
        AssertBox(previous, boundary, below);
        AssertBox(-boundary, -previous, below);
        AssertBox(previous, Math.BitDecrement(boundary), below);

        var crossing = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(previous, next);
        var aboveMidpoint = ((double)boundary + next) * .5;
        Assert.Equal(Math.Abs((float)aboveMidpoint - aboveMidpoint), crossing);
        AssertBox(previous, next, crossing);
        AssertBox(-next, -previous, crossing);
        AssertCast(Math.BitDecrement(aboveMidpoint), crossing);
        AssertCast(aboveMidpoint, crossing);
        AssertCast(Math.BitIncrement(aboveMidpoint), crossing);
    }

    /// <summary>Cross-zero input uncertainty includes both zero signs and every minimum-subnormal rounding result.</summary>
    [Fact]
    public void SubnormalInputBoxRetainsHalfMinimumSpacing()
    {
        var bound = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(-3d * float.Epsilon, 3d * float.Epsilon);
        Assert.Equal(float.Epsilon * .5, bound);
        Assert.True(bound > 0);
        AssertBox(-3d * float.Epsilon, 3d * float.Epsilon, bound);
        var midpoint = float.Epsilon * .5;
        AssertCast(Math.BitDecrement(midpoint), bound);
        AssertCast(midpoint, bound);
        AssertCast(Math.BitIncrement(midpoint), bound);
        AssertCast(-midpoint, bound);
        AssertCast(-0d, bound);
    }

    /// <summary>Wide asymmetric runtime boxes are bounded by their largest reached magnitude, not their center.</summary>
    [Fact]
    public void AsymmetricBoxIncludesEveryCastAndTheLargestInteriorMidpoint()
    {
        var low = -MathF.ScaleB(1, -120);
        var high = MathF.BitDecrement(16);
        var bound = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(low, high);
        AssertBox(low, high, bound);
        var midpoint = ((double)high + MathF.BitDecrement(high)) * .5;
        Assert.Equal(Math.Abs((float)midpoint - midpoint), bound);
        AssertCast(midpoint, bound);
        var reflectedLow = -high;
        var reflectedHigh = -low;
        AssertBox(reflectedLow, reflectedHigh, bound);
    }

    /// <summary>The last finite rounding cell uses its virtual successor spacing and rejects its overflow midpoint.</summary>
    [Fact]
    public void FiniteMaximumCellIncludesAboveMaximumInputsWithoutAdmittingOverflow()
    {
        var maximum = float.MaxValue;
        var previous = MathF.BitDecrement(maximum);
        var spacing = (double)maximum - previous;
        var overflowMidpoint = maximum + spacing * .5;
        var finiteHigh = Math.BitDecrement(overflowMidpoint);
        Assert.True(finiteHigh > maximum);
        Assert.Equal(maximum, (float)finiteHigh);
        var bound = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(previous, finiteHigh);
        AssertBox(previous, finiteHigh, bound);
        AssertBox(-finiteHigh, -previous, bound);
        AssertCast(((double)previous + maximum) * .5, bound);
        Assert.True(float.IsPositiveInfinity((float)overflowMidpoint));
        Assert.True(
            double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(previous, overflowMidpoint)));
        Assert.True(
            double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(-overflowMidpoint, -previous)));
    }

    /// <summary>Malformed or nonfinite complete input boxes never receive finite rounding evidence.</summary>
    [Fact]
    public void InvalidAndUnboundedInputBoxesAreExplicitlyUnqualified()
    {
        Assert.True(double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(1, -1)));
        Assert.True(double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(double.NaN, 1)));
        Assert.True(double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(0, double.NaN)));
        Assert.True(
            double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(double.NegativeInfinity, 0)));
        Assert.True(
            double.IsPositiveInfinity(SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(0, double.PositiveInfinity)));
        Assert.True(
            double.IsPositiveInfinity(
                SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(-double.MaxValue, double.MaxValue)));
    }

    /// <summary>Checks endpoints and evenly spaced binary64 values across the complete requested input box.</summary>
    /// <param name="low">Inclusive finite lower input.</param>
    /// <param name="high">Inclusive finite upper input.</param>
    /// <param name="expectedBound">The independent expected radius from a witnessed quantizer boundary.</param>
    private static void AssertBox(double low, double high, double expectedBound)
    {
        var bound = SceneGranny1SrtFloat32StoreBound.MaximumRoundoff(low, high);
        Assert.Equal(expectedBound, bound);
        for (var index = 0; index <= 64; index++)
        {
            var amount = index / 64d;
            var value = (1 - amount) * low + amount * high;
            AssertCast(value, bound);
        }

        AssertCast(low, bound);
        AssertCast(high, bound);
    }

    /// <summary>Compares one actual .NET Float32 storage result with its exact binary64 input.</summary>
    /// <param name="value">A finite input inside the tested runtime box.</param>
    /// <param name="bound">The complete interval's certified radius.</param>
    private static void AssertCast(double value, double bound)
    {
        var stored = (float)value;
        Assert.True(float.IsFinite(stored));
        Assert.InRange(Math.Abs(stored - value), 0, bound);
    }
}
