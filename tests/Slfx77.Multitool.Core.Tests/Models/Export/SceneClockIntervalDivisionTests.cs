// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Protects finite quotient and displacement enclosures at the binary64 exponent limits.</summary>
public sealed class SceneClockIntervalDivisionTests
{
    /// <summary>Ratios of subnormals retain the exact rational extrema without forming an overflowing reciprocal.</summary>
    /// <param name="first">The numerator's lower bound in minimum-subnormal units.</param>
    /// <param name="last">Its upper bound in the same units.</param>
    /// <param name="minimum">The independently known minimum rational quotient.</param>
    /// <param name="maximum">The independently known maximum rational quotient.</param>
    [Theory]
    [InlineData(1d, 1d, .25d, .5d)]
    [InlineData(-1d, -1d, -.5d, -.25d)]
    [InlineData(-2d, 3d, -1d, 1.5d)]
    [InlineData(0d, 0d, 0d, 0d)]
    public void SubnormalRatiosEncloseBothSigns(double first, double last, double minimum, double maximum)
    {
        var numerator = SceneClockInterval.FromBounds(first * double.Epsilon, last * double.Epsilon);
        var denominator = SceneClockInterval.FromBounds(2 * double.Epsilon, 4 * double.Epsilon);
        var result = numerator / denominator;
        Assert.InRange(result.Low, Math.BitDecrement(minimum), minimum);
        Assert.InRange(result.High, maximum, Math.BitIncrement(maximum));
    }

    /// <summary>
    ///     Very large divisors retain tiny finite quotients without first rounding a reciprocal into a broad subnormal
    ///     interval.
    /// </summary>
    [Fact]
    public void LargeDivisorRetainsFiniteSmallQuotient()
    {
        var quotient = SceneClockInterval.Exact(1) / SceneClockInterval.Exact(Math.ScaleB(1, 1023));
        var expected = Math.ScaleB(1, -1023);
        Assert.InRange(quotient.Low, Math.BitDecrement(expected), expected);
        Assert.InRange(quotient.High, expected, Math.BitIncrement(expected));
    }

    /// <summary>Zero-containing and nonfinite divisors remain explicitly unsupported.</summary>
    [Fact]
    public void InvalidDivisorsRemainRejected()
    {
        Assert.Throws<NotSupportedException>(() => SceneClockInterval.Exact(1) / SceneClockInterval.FromBounds(0, 1));
        Assert.Throws<NotSupportedException>(() =>
            SceneClockInterval.Exact(1) / SceneClockInterval.Exact(double.PositiveInfinity));
    }

    /// <summary>A truly overflowing quotient remains nonfinite instead of being silently clamped into an admissible bound.</summary>
    [Fact]
    public void TrueQuotientOverflowRemainsVisible()
    {
        var quotient = SceneClockInterval.Exact(double.MaxValue) / SceneClockInterval.Exact(double.Epsilon);
        Assert.True(double.IsPositiveInfinity(quotient.High));
    }

    /// <summary>A representable near-zero error vector still produces a finite nonzero displacement bound.</summary>
    [Fact]
    public void TinyPositionErrorsDoNotBecomeInfiniteDuringNormalization()
    {
        double[] errors = [8 * double.Epsilon, 4 * double.Epsilon, 2 * double.Epsilon];
        var result = new SceneHierarchyPositionError(new SceneClockInterval[3], errors, new double[3]);
        // sqrt(8^2 + 4^2 + 2^2) lies strictly between 9 and 10 in subnormal units.
        Assert.InRange(result.MaximumEuclideanDisplacement, 10 * double.Epsilon, 12 * double.Epsilon);
    }
}
