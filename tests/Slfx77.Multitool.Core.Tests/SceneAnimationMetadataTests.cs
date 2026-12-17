// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks unknown timing declarations and lossless opaque event metadata independently of sampling.</summary>
public sealed class SceneAnimationMetadataTests
{
    /// <summary>Absent rates stay absent and supplied rates, units and evidence retain their exact independent values.</summary>
    [Fact]
    public void TimingNeverInfersAnUnstatedRateOrRewritesEvidence()
    {
        var unknown = new SceneAnimationTiming();
        Assert.Null(unknown.FramesPerSecond);
        Assert.Null(unknown.RawRate);
        Assert.Null(unknown.RawRateUnit);
        Assert.Null(unknown.Evidence);
        Assert.Equal(SceneValueProvenance.Unknown, unknown.Provenance);
        var rawOnly = new SceneAnimationTiming(rawRate: 1.0 / 123, rawRateUnit: " ticks/second ",
            provenance: SceneValueProvenance.Authored, evidence: " declaration\r\n ");
        Assert.Null(rawOnly.FramesPerSecond);
        Assert.Equal(BitConverter.DoubleToInt64Bits(1.0 / 123), BitConverter.DoubleToInt64Bits(rawOnly.RawRate!.Value));
        Assert.Equal(" ticks/second ", rawOnly.RawRateUnit);
        Assert.Equal(" declaration\r\n ", rawOnly.Evidence);
        Assert.Equal(SceneValueProvenance.Authored, rawOnly.Provenance);
        var extremes = new SceneAnimationTiming(double.Epsilon, double.MaxValue, evidence: "");
        Assert.Equal(double.Epsilon, extremes.FramesPerSecond);
        Assert.Equal(double.MaxValue, extremes.RawRate);
        Assert.Null(extremes.RawRateUnit);
        Assert.Equal("", extremes.Evidence);
        Assert.Null(new SceneAnimationTiming(rawRateUnit: "unknown source unit").RawRate);
    }

    /// <summary>Invalid explicit rates, blank supplied units and undefined provenance cannot masquerade as unknown timing.</summary>
    [Fact]
    public void InvalidTimingDeclarationsAreRejected()
    {
        foreach (var rate in new[] { 0d, -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationTiming(rate));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationTiming(rawRate: rate));
        }

        Assert.Throws<ArgumentException>(() => new SceneAnimationTiming(rawRateUnit: ""));
        Assert.Throws<ArgumentException>(() => new SceneAnimationTiming(rawRateUnit: "\t\r\n "));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAnimationTiming(provenance: (SceneValueProvenance)999));
    }

    /// <summary>Event strings retain exact source code units and signed times, including malformed UTF-16 and empty strings.</summary>
    [Fact]
    public void EventTextAndSignedSourceTimeRemainOpaque()
    {
        foreach (var text in new[] { "", " \t", "sound: one\r\n", "Sound: first\r\nSound: second", "\ud800end\udc00" })
        {
            var item = new SceneAnimationEvent(-3.25f, text);
            Assert.Equal(-3.25f, item.TimeSeconds);
            Assert.Same(text, item.Text);
            Assert.Equal(text.ToCharArray(), item.Text.ToCharArray());
        }

        Assert.Equal(BitConverter.SingleToInt32Bits(-0.0f),
            BitConverter.SingleToInt32Bits(new SceneAnimationEvent(-0.0f, "event").TimeSeconds));
        Assert.Throws<ArgumentNullException>(() => new SceneAnimationEvent(0, null!));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationEvent(invalid, "event"));
        }
    }
}
