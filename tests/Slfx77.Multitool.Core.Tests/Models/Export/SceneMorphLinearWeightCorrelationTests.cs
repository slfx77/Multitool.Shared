// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks shared-fraction contraction against independently executed interpolation schedules.</summary>
public sealed class SceneMorphLinearWeightCorrelationTests
{
    /// <summary>Equal large controls retain only arithmetic uncertainty across the full key interval.</summary>
    /// <param name="weight">An unchanged signed control whose magnitude exposes interval dependency loss.</param>
    [Theory]
    [InlineData(1e20f)]
    [InlineData(-1e20f)]
    [InlineData(1e35f)]
    public void EqualControlsDoNotAcquireWholeControlMagnitudeWidth(float weight)
    {
        var range = SceneMorphArithmeticCertificate.EncloseLinearWeight(weight, weight, 0, 1, 0, 1,
            TestContext.Current.CancellationToken);
        AssertContains(range, weight);
        Assert.InRange(range.High - range.Low, 0, Math.Abs((double)weight) * 0.000002);
        AssertSampledExecutions(range, weight, weight, 0, 1, 0, 1);
    }

    /// <summary>Nearby large same-sign controls preserve their real variation without independent-complement widening.</summary>
    /// <param name="first">The first stored control.</param>
    /// <param name="last">The nearby final control.</param>
    [Theory]
    [InlineData(1e20f, 1.000001e20f)]
    [InlineData(-1e20f, -1.000001e20f)]
    public void NearbyControlsRetainSmallVariation(float first, float last)
    {
        var range = SceneMorphArithmeticCertificate.EncloseLinearWeight(first, last, 0, 1, 0, 1,
            TestContext.Current.CancellationToken);
        AssertContains(range, first);
        AssertContains(range, last);
        Assert.InRange(range.High - range.Low, 0, Math.Abs((double)first) * 0.000004);
        AssertSampledExecutions(range, first, last, 0, 1, 0, 1);
    }

    /// <summary>Separate stores, either fused product, a fused complement and flushing remain enclosed for signed controls.</summary>
    /// <param name="first">The first stored control.</param>
    /// <param name="last">The final stored control.</param>
    [Theory]
    [InlineData(-1e20f, 1e20f)]
    [InlineData(-0.7f, 1.8f)]
    [InlineData(-20f, -1f)]
    [InlineData(float.Epsilon, -float.Epsilon)]
    [InlineData(float.Epsilon, float.Epsilon)]
    public void SignedAndSubnormalExecutionsRemainEnclosed(float first, float last)
    {
        var range = SceneMorphArithmeticCertificate.EncloseLinearWeight(first, last, 0.1f, 3.7f, 0.2f, 3.6f,
            TestContext.Current.CancellationToken);
        AssertSampledExecutions(range, first, last, 0.1f, 3.7f, 0.2f, 3.6f);
    }

    /// <summary>A tiny stored fraction can flush independently without treating it as an ideal nonzero clock.</summary>
    [Fact]
    public void SubnormalAmountKeepsFlushedExecutions()
    {
        var range = SceneMorphArithmeticCertificate.EncloseLinearWeight(1, 1e20f, 0, 1, 1e-39f, 2e-39f,
            TestContext.Current.CancellationToken);
        AssertContains(range, 1);
        AssertSampledExecutions(range, 1, 1e20f, 0, 1, 1e-39f, 2e-39f);
    }

    /// <summary>The contraction cannot bypass either original arithmetic refusal or cancellation and validation.</summary>
    [Fact]
    public void OriginalAdmissionAndCancellationRemainRequired()
    {
        var token = TestContext.Current.CancellationToken;
        // The real constant is finite, but the original independent weighted image cannot establish that domain.
        Assert.Throws<NotSupportedException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(
            float.MaxValue, float.MaxValue, 0, 1, 0, 1, token));
        // The weighted midpoint is finite, but the retained additive alternative overflows its difference.
        Assert.Throws<NotSupportedException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(
            -float.MaxValue, float.MaxValue, 0, 1, 0.5f, 0.5f, token));
        Assert.Throws<NotSupportedException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(
            1, 1, 0, float.Epsilon, 0, float.Epsilon, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(
            float.NaN, 1, 0, 1, 0, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(
            1, 1, 0, 1, -1, 1, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneMorphArithmeticCertificate.EncloseLinearWeight(
            1, 1, 0, 1, 0, 1, cancellation.Token));
    }

    /// <summary>Samples actual scalar binary32 operations independently of the certificate's error algebra.</summary>
    /// <param name="range">The complete production enclosure.</param>
    /// <param name="a">First stored control.</param>
    /// <param name="b">Final stored control.</param>
    /// <param name="firstKey">First key second.</param>
    /// <param name="lastKey">Final key second.</param>
    /// <param name="first">First sampled second.</param>
    /// <param name="last">Final sampled second.</param>
    private static void AssertSampledExecutions(B range, float a, float b, float firstKey, float lastKey,
        float first, float last)
    {
        for (var step = 0; step <= 128; step++)
        {
            var time = Math.Clamp(first + (last - first) * step / 128, first, last);
            for (var profile = 0; profile < 2; profile++)
            {
                var flush = profile != 0;
                var numerator = Store(Store(time, flush) - Store(firstKey, flush), flush);
                var denominator = Store(Store(lastKey, flush) - Store(firstKey, flush), flush);
                var amount = Store(numerator / denominator, flush);
                var left = Store(a, flush);
                var right = Store(b, flush);
                var complement = Store(1 - amount, flush);
                var leftProduct = Store(complement * left, flush);
                var rightProduct = Store(amount * right, flush);
                AssertContains(range, Store(leftProduct + rightProduct, flush));
                AssertContains(range, Store(MathF.FusedMultiplyAdd(complement, left, rightProduct), flush));
                AssertContains(range, Store(MathF.FusedMultiplyAdd(amount, right, leftProduct), flush));
                // Binary64 retains the raw complement and both products before the mandatory Float32 store.
                AssertContains(range, Store((float)((1d - amount) * left + (double)amount * right), flush));
                var difference = Store(right - left, flush);
                AssertContains(range, Store(left + Store(difference * amount, flush), flush));
                AssertContains(range, Store(MathF.FusedMultiplyAdd(difference, amount, left), flush));
            }
        }
    }

    /// <summary>Requires a finite scalar execution to be contained by the published interval.</summary>
    /// <param name="range">The published finite image.</param>
    /// <param name="value">An independently evaluated result.</param>
    private static void AssertContains(B range, float value)
    {
        Assert.True(float.IsFinite(value));
        Assert.InRange(value, range.Low, range.High);
    }

    /// <summary>Applies the selected DAZ/FTZ profile to an already rounded Float32 operation.</summary>
    /// <param name="value">The operation result or next input.</param>
    /// <param name="flush">Whether subnormals become zero.</param>
    /// <returns>The unchanged value or its permitted flushed zero.</returns>
    private static float Store(float value, bool flush)
    {
        return flush && float.IsSubnormal(value) ? 0 : value;
    }
}
