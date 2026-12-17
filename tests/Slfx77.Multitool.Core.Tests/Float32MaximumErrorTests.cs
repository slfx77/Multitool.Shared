// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact binary32 store-error maxima against literal dyadics and an independent finite-lattice oracle.</summary>
public sealed class Float32MaximumErrorTests
{
    /// <summary>Partial cells, singleton ties and crossed binades retain the attained error instead of a complete-cell radius.</summary>
    /// <param name="lowUnits">The lower endpoint's displacement from one in units of 2^-26.</param>
    /// <param name="highUnits">The upper endpoint's displacement in the same exact dyadic units.</param>
    /// <param name="errorUnits">The independently declared maximum error in those units.</param>
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(4, 4, 4)]
    [InlineData(12, 12, 4)]
    [InlineData(1, 3, 3)]
    [InlineData(3, 5, 4)]
    [InlineData(-1, 1, 1)]
    [InlineData(-3, 3, 3)]
    [InlineData(-4, 5, 4)]
    [InlineData(-4, 0, 2)]
    [InlineData(0, 8, 4)]
    [InlineData(6, 7, 2)]
    public void LiteralNormalCellsHaveTheirDeclaredAttainedMaximum(int lowUnits, int highUnits, int errorUnits)
    {
        var unit = Math.ScaleB(1d, -26);
        var low = 1 + lowUnits * unit;
        var high = 1 + highUnits * unit;
        AssertMaximum(low, high, errorUnits * unit);
        var negativeLow = -high;
        var negativeHigh = -low;
        AssertMaximum(negativeLow, negativeHigh, errorUnits * unit);
    }

    /// <summary>Gradual underflow retains partial-cell errors and actual zero-crossing midpoints on the subnormal lattice.</summary>
    /// <param name="lowQuarters">The lower endpoint in quarters of the minimum binary32 subnormal.</param>
    /// <param name="highQuarters">The upper endpoint in the same units.</param>
    /// <param name="errorQuarters">The literal maximum nearest-lattice distance in those units.</param>
    [Theory]
    [InlineData(-1, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(3, 5, 1)]
    [InlineData(1, 3, 2)]
    [InlineData(-4, 4, 2)]
    public void LiteralSubnormalCellsHaveTheirDeclaredAttainedMaximum(int lowQuarters, int highQuarters,
        int errorQuarters)
    {
        var quarter = Math.ScaleB(1d, -151);
        AssertMaximum(lowQuarters * quarter, highQuarters * quarter, errorQuarters * quarter);
        AssertMaximum(-highQuarters * quarter, -lowQuarters * quarter, errorQuarters * quarter);
    }

    /// <summary>Exact representable singletons and both zero signs tighten to zero while the old coarse API stays coarse.</summary>
    [Fact]
    public void ExactSingletonsAndSignedZeroDoNotChangeTheCoarseApi()
    {
        var negativeZero = BitConverter.Int64BitsToDouble(long.MinValue);
        foreach (var value in new[]
                 {
                     negativeZero, 0d, 1d, -1d, Math.ScaleB(1d, -149), -Math.ScaleB(1d, -149),
                     Math.ScaleB(1d, -126), -Math.ScaleB(1d, -126), float.MaxValue, -(double)float.MaxValue
                 })
        {
            AssertMaximum(value, value, 0);
        }

        AssertMaximum(negativeZero, 0, 0);
        Assert.Equal(Math.ScaleB(1d, -150), Float32RoundingBound.MaximumRoundoff(negativeZero, 0));
        Assert.Equal(Math.ScaleB(1d, -25), Float32RoundingBound.MaximumRoundoff(1, 1));
        Assert.Equal(Math.ScaleB(1d, -24), Float32RoundingBound.MaximumRoundoff(1, 1 + Math.ScaleB(1d, -26)));
    }

    /// <summary>The normal/subnormal boundary keeps uniform minimum spacing and can still have a smaller partial-cell maximum.</summary>
    [Fact]
    public void MinimumNormalBoundaryUsesGradualUnderflow()
    {
        var normal = Math.ScaleB(1d, -126);
        var subnormal = Math.ScaleB(1d, -149);
        AssertMaximum(normal - subnormal / 4, normal + subnormal / 4, subnormal / 4);
        AssertMaximum(normal - subnormal, normal + subnormal, subnormal / 2);
        AssertMaximum(-normal - subnormal / 4, -normal + subnormal / 4, subnormal / 4);
        Assert.Equal(subnormal / 2,
            Float32RoundingBound.MaximumRoundoff(normal - subnormal / 4, normal + subnormal / 4));
    }

    /// <summary>
    ///     The finite overflow cell is tight below its excluded tie, and an interior finite midpoint can attain the full
    ///     radius.
    /// </summary>
    [Fact]
    public void FiniteOverflowBoundaryAndItsTieRemainDistinct()
    {
        var maximum = Math.ScaleB(1d, 128) - Math.ScaleB(1d, 104);
        var radius = Math.ScaleB(1d, 103);
        var threshold = Math.ScaleB(1d, 128) - radius;
        var finite = Math.BitDecrement(threshold);
        var partial = radius - Math.ScaleB(1d, 75);

        AssertMaximum(finite, finite, partial);
        AssertMaximum(maximum, finite, partial);
        AssertMaximum(-finite, -maximum, partial);
        AssertMaximum(maximum - Math.ScaleB(1d, 104), finite, radius);
        AssertMaximum(-finite, -maximum + Math.ScaleB(1d, 104), radius);
        Assert.Equal(radius, Float32RoundingBound.MaximumRoundoff(maximum, finite));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumError(maximum, threshold));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumError(-threshold, -maximum));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumError(threshold, threshold));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(maximum, threshold));
    }

    /// <summary>Unordered, nonfinite and finite-but-overflowing endpoints cannot receive a finite store bound.</summary>
    /// <param name="low">The malformed or unqualified lower endpoint.</param>
    /// <param name="high">The malformed or unqualified upper endpoint.</param>
    [Theory]
    [InlineData(1d, -1d)]
    [InlineData(double.NaN, 0d)]
    [InlineData(0d, double.NaN)]
    [InlineData(double.NegativeInfinity, 0d)]
    [InlineData(0d, double.PositiveInfinity)]
    [InlineData(double.MaxValue, double.MaxValue)]
    [InlineData(-double.MaxValue, -double.MaxValue)]
    [InlineData(-double.MaxValue, double.MaxValue)]
    public void InvalidIntervalsReturnPositiveInfinity(double low, double high)
    {
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumError(low, high));
        Assert.Equal(double.PositiveInfinity, Float32RoundingBound.MaximumRoundoff(low, high));
    }

    /// <summary>Every bounded grid interval matches a continuous nearest-lattice maximum across signed exponent boundaries.</summary>
    /// <param name="exponent">The center's exact power of two, including minimum normal and the largest finite binade.</param>
    [Theory]
    [InlineData(-126)]
    [InlineData(0)]
    [InlineData(127)]
    public void DyadicBinadeGridsContainAllSamplesAndAttainTheMaximum(int exponent)
    {
        var center = Math.ScaleB(1d, exponent);
        var quantum = Math.ScaleB(1d, exponent - 26);
        var centerBits = (exponent + 127) << 23;
        foreach (var sign in new[] { -1, 1 })
        {
            var lattice = new double[17];
            for (var index = 0; index < lattice.Length; index++)
            {
                // Consecutive encodings independently enumerate all float values near the center.
                lattice[index] = sign * (double)BitConverter.Int32BitsToSingle(centerBits + index - 8);
            }

            Array.Sort(lattice);
            AssertGridIntervals(sign * center, quantum, lattice);
        }
    }

    /// <summary>Signed subnormal and zero-crossing intervals match an integer-generated nearest-float lattice.</summary>
    [Fact]
    public void DyadicZeroGridContainsAllSamplesAndAttainsTheMaximum()
    {
        var minimum = Math.ScaleB(1d, -149);
        var lattice = new double[17];
        for (var index = 0; index < lattice.Length; index++)
        {
            lattice[index] = (index - 8) * minimum;
        }

        AssertGridIntervals(0, minimum / 4, lattice);
    }

    /// <summary>Both lower-even and upper-even singleton ties have the same literal error for either sign.</summary>
    [Fact]
    public void TieSingletonsRetainTheLiteralHalfSpacing()
    {
        var half = Math.ScaleB(1d, -24);
        foreach (var sign in new[] { -1, 1 })
        {
            var lowerEvenTie = sign * (1 + half);
            var upperEvenTie = sign * (1 + 3 * half);
            Assert.Equal(sign * 1f, (float)lowerEvenTie);
            Assert.Equal(sign * (1f + MathF.ScaleB(1f, -22)), (float)upperEvenTie);
            AssertMaximum(lowerEvenTie, lowerEvenTie, half);
            AssertMaximum(upperEvenTie, upperEvenTie, half);
        }
    }

    /// <summary>Checks an exact declared maximum and its ordering relative to the retained coarse API.</summary>
    /// <param name="low">The inclusive finite lower endpoint.</param>
    /// <param name="high">The inclusive finite upper endpoint.</param>
    /// <param name="expected">The independently derived exact maximum.</param>
    private static void AssertMaximum(double low, double high, double expected)
    {
        var actual = Float32RoundingBound.MaximumError(low, high);
        Assert.Equal(expected, actual);
        Assert.InRange(actual, 0, Float32RoundingBound.MaximumRoundoff(low, high));
    }

    /// <summary>Enumerates all 45 grid intervals and their continuous endpoints/nearest-lattice cusp candidates.</summary>
    /// <param name="center">The exact dyadic grid center.</param>
    /// <param name="quantum">The exact dyadic grid step.</param>
    /// <param name="lattice">Consecutive exact binary32 values extending strictly beyond the tested grid.</param>
    private static void AssertGridIntervals(double center, double quantum, double[] lattice)
    {
        for (var lowIndex = -12; lowIndex <= 12; lowIndex += 3)
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            for (var highIndex = lowIndex; highIndex <= 12; highIndex += 3)
            {
                var low = center + lowIndex * quantum;
                var high = center + highIndex * quantum;
                Assert.True(lattice[0] < low);
                Assert.True(lattice[^1] > high);
                var expected = DistanceToLattice(low, lattice);
                var witness = low;
                var highError = DistanceToLattice(high, lattice);
                if (highError > expected)
                {
                    expected = highError;
                    witness = high;
                }

                // Nearest-lattice distance is piecewise linear. Its only interior maxima are adjacent-value midpoints.
                for (var index = 1; index < lattice.Length; index++)
                {
                    var midpoint = (lattice[index - 1] + lattice[index]) / 2;
                    if (midpoint < low || midpoint > high)
                    {
                        continue;
                    }

                    var error = DistanceToLattice(midpoint, lattice);
                    if (error > expected)
                    {
                        expected = error;
                        witness = midpoint;
                    }
                }

                AssertMaximum(low, high, expected);
                var maximum = Float32RoundingBound.MaximumError(low, high);
                Assert.InRange(witness, low, high);
                Assert.Equal(maximum, Math.Abs((float)witness - witness));
                for (var sampleIndex = lowIndex; sampleIndex <= highIndex; sampleIndex++)
                {
                    var sample = center + sampleIndex * quantum;
                    var error = Math.Abs((float)sample - sample);
                    Assert.Equal(DistanceToLattice(sample, lattice), error);
                    Assert.InRange(error, 0, maximum);
                }
            }
        }
    }

    /// <summary>Finds the exact distance to explicitly enumerated float values without casting or rounding the input.</summary>
    /// <param name="value">An exact dyadic endpoint, midpoint or sample inside the covered lattice range.</param>
    /// <param name="lattice">All consecutive candidate binary32 values over that range, represented exactly in binary64.</param>
    /// <returns>The smallest absolute distance to any candidate, independent of the production spacing formula.</returns>
    private static double DistanceToLattice(double value, double[] lattice)
    {
        var nearest = double.PositiveInfinity;
        foreach (var candidate in lattice)
        {
            nearest = Math.Min(nearest, Math.Abs(value - candidate));
        }

        return nearest;
    }
}
