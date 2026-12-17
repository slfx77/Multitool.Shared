// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete bounded stored-norm images against every retained native polynomial factor.</summary>
public sealed class SceneGranny2StoredNormImageTests
{
    /// <summary>Both branch endpoints and the change in Float32 spacing at one retain every exact native factor.</summary>
    /// <param name="precision">The original precision of each of the six native polynomial operations.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void CompleteSmallNormDomainsRetainExactFactorHull(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var original = new Domain(Bound.FromBounds(.5, 1.5), -60);
        var starts = new[]
        {
            BitConverter.SingleToInt32Bits(.9f),
            BitConverter.SingleToInt32Bits(1f) - 4,
            BitConverter.SingleToInt32Bits(1.1f) - 7
        };
        foreach (var firstBits in starts)
        {
            var storedNorm = StoredNorms(firstBits, 8);
            var factors = NativeFactors(firstBits, 8, precision);

            var actual = SceneGranny2NormalizationImages.Polynomial(original, storedNorm, precision, token);

            AssertExactHull(factors, actual);
            AssertRetainedAdmission(original, actual);
            Assert.True(actual.High - actual.Low < original.High - original.Low);
            if (precision == SceneGranny2Precision.Pc53)
            {
                Assert.Contains(factors, factor => BitConverter.DoubleToInt64Bits(factor) !=
                                                   BitConverter.DoubleToInt64Bits((float)factor));
            }
        }
    }

    /// <summary>The inclusive cap admits all 256 values while 257 values retain the useful analytic refinement.</summary>
    /// <param name="precision">The unchanged native operation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void EnumerationCapRetainsTheAnalyticFallback(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var original = new Domain(Bound.FromBounds(.5, 1.5), -60);
        var firstBits = BitConverter.SingleToInt32Bits(1f);
        var atCap = SceneGranny2NormalizationImages.Polynomial(original, StoredNorms(firstBits, 256), precision, token);
        var cappedFactors = NativeFactors(firstBits, 256, precision);

        AssertExactHull(cappedFactors, atCap);
        AssertRetainedAdmission(original, atCap);

        var beyondCap =
            SceneGranny2NormalizationImages.Polynomial(original, StoredNorms(firstBits, 257), precision, token);
        var completeFactors = NativeFactors(firstBits, 257, precision);
        foreach (var factor in completeFactors)
        {
            Assert.InRange(factor, beyondCap.Low, beyondCap.High);
        }

        AssertRetainedAdmission(original, beyondCap);
        // The established centered polynomial proof still contracts the original; enumeration cannot publish a prefix.
        Assert.True(beyondCap.High - beyondCap.Low < original.High - original.Low);
        Assert.True(beyondCap.Low < completeFactors.Min() || beyondCap.High > completeFactors.Max());
        Assert.InRange(completeFactors[^1], beyondCap.Low, beyondCap.High);
    }

    /// <summary>Cancellation remains observable before either an eligible enumeration or the over-cap fallback.</summary>
    [Fact]
    public void CancellationPrecedesEnumerationAndFallback()
    {
        var original = new Domain(Bound.FromBounds(.5, 1.5), -60);
        var firstBits = BitConverter.SingleToInt32Bits(1f);
        var token = new CancellationToken(true);
        foreach (var count in new[] { 8, 257 })
        {
            var failure = Assert.Throws<OperationCanceledException>(() => SceneGranny2NormalizationImages.Polynomial(
                original, StoredNorms(firstBits, count), SceneGranny2Precision.Pc24, token));
            Assert.Equal(token, failure.CancellationToken);
        }
    }

    /// <summary>Constructs a complete positive Float32 domain by bit adjacency, including exponent transitions.</summary>
    /// <param name="firstBits">The first positive finite stored norm's representation.</param>
    /// <param name="count">The inclusive number of adjacent stored values.</param>
    /// <returns>The admitted stored-value range.</returns>
    private static Domain StoredNorms(int firstBits, int count)
    {
        return Domain.StoredRange(
            BitConverter.Int32BitsToSingle(firstBits), BitConverter.Int32BitsToSingle(firstBits + count - 1));
    }

    /// <summary>Executes the unchanged native factor kernel at every represented norm, retaining its binary64 register result.</summary>
    /// <param name="firstBits">The first positive Float32 norm.</param>
    /// <param name="count">The complete domain size.</param>
    /// <param name="precision">The original arithmetic precision.</param>
    /// <returns>Every actual factor without a Float32 store.</returns>
    private static double[] NativeFactors(int firstBits, int count, SceneGranny2Precision precision)
    {
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        return Enumerable.Range(0, count).Select(offset => SceneGranny2PoseMath.PolynomialNormalizationFactor(
            BitConverter.Int32BitsToSingle(firstBits + offset), arithmetic)).ToArray();
    }

    /// <summary>Requires the complete native image, rather than sampled endpoints or a prematurely stored factor.</summary>
    /// <param name="factors">Every native factor in the complete bounded domain.</param>
    /// <param name="actual">The refined factor image.</param>
    private static void AssertExactHull(double[] factors, Domain actual)
    {
        foreach (var factor in factors)
        {
            Assert.InRange(factor, actual.Low, actual.High);
        }

        Assert.Equal(BitConverter.DoubleToInt64Bits(factors.Min()), BitConverter.DoubleToInt64Bits(actual.Low));
        Assert.Equal(BitConverter.DoubleToInt64Bits(factors.Max()), BitConverter.DoubleToInt64Bits(actual.High));
    }

    /// <summary>Requires a subset of the admitted image with its original discrete-grid metadata.</summary>
    /// <param name="original">The already admitted source factor.</param>
    /// <param name="actual">The optional refinement result.</param>
    private static void AssertRetainedAdmission(Domain original, Domain actual)
    {
        Assert.Equal(original.QuantumExponent, actual.QuantumExponent);
        Assert.InRange(actual.Low, original.Low, original.High);
        Assert.InRange(actual.High, actual.Low, original.High);
    }
}
