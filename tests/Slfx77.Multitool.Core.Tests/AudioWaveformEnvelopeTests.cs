using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies snapshot immutability and bounded metadata validation for presentation or future cache reads.</summary>
public sealed class AudioWaveformEnvelopeTests
{
    /// <summary>Caller mutation cannot change a published envelope, and the last bin reports exact partial coverage.</summary>
    [Fact]
    public void ConstructorCopiesPeaksAndPreservesPartialCoverage()
    {
        var peaks = new[] { new AudioWaveformPeak(-1, 0.5f), new AudioWaveformPeak(0.25f, 0.75f) };
        var envelope = new AudioWaveformEnvelope(1000, 1, null, 3, 2, false, 0, 0, peaks);
        peaks[0] = new AudioWaveformPeak(0, 0);
        Assert.Equal(new AudioWaveformPeak(-1, 0.5f), envelope.GetPeak(0, 0));
        Assert.Equal(2, envelope.GetBinFrameCount(0));
        Assert.Equal(1, envelope.GetBinFrameCount(1));
        Assert.Null(envelope.TotalFrames);
        Assert.Throws<ArgumentOutOfRangeException>(() => envelope.GetPeak(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => envelope.GetPeak(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => envelope.GetBinFrameCount(-1));
    }

    /// <summary>Untrusted snapshot headers cannot request an input-duration-sized allocation or inconsistent amplitude arrays.</summary>
    [Fact]
    public void InvalidCoverageAndSanitizationCountsAreRejectedBeforeCopying()
    {
        Assert.Throws<ArgumentException>(() => new AudioWaveformEnvelope(1000, 1, null, long.MaxValue,
            1, false, 0, 0, []));
        Assert.Throws<ArgumentException>(() => new AudioWaveformEnvelope(1000, 1, null, 3,
            2, false, 0, 0, [new AudioWaveformPeak(0, 0)]));
        Assert.Throws<ArgumentException>(() => new AudioWaveformEnvelope(1000, 1, null, 1,
            1, true, 1, 1, [new AudioWaveformPeak(0, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformEnvelope(1000, 1, -1, 0,
            1, false, 0, 0, []));
    }

    /// <summary>Cache or adapter data cannot introduce unordered, nonfinite or out-of-range peaks.</summary>
    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(0f, float.PositiveInfinity)]
    [InlineData(-2f, 0f)]
    [InlineData(0f, 2f)]
    [InlineData(1f, -1f)]
    public void InvalidPeakValuesAreRejected(float minimum, float maximum)
    {
        Assert.Throws<ArgumentException>(() => new AudioWaveformEnvelope(1000, 1, null, 1,
            1, true, 0, 0, [new AudioWaveformPeak(minimum, maximum)]));
    }
}
