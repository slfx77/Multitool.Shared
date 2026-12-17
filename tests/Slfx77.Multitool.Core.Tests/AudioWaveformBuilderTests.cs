using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies signed channel peaks against mathematical signals and independent reference reductions.</summary>
public sealed class AudioWaveformBuilderTests
{
    /// <summary>Opposite-phase channels retain independent nonzero amplitudes instead of canceling through a mixdown.</summary>
    [Fact]
    public void OppositePhaseStereoRemainsVisible()
    {
        var builder = new AudioWaveformBuilder(48000, 2, 8, new AudioWaveformOptions(4));
        builder.Append([
            0.75f, -0.75f, 0.75f, -0.75f, 0.75f, -0.75f, 0.75f, -0.75f,
            0.75f, -0.75f, 0.75f, -0.75f, 0.75f, -0.75f, 0.75f, -0.75f
        ], TestContext.Current.CancellationToken);
        var result = builder.Complete();
        Assert.Equal(4, result.BinCount);
        Assert.Equal(2, result.FramesPerBin);
        for (var bin = 0; bin < result.BinCount; bin++)
        {
            Assert.Equal(new AudioWaveformPeak(0.75f, 0.75f), result.GetPeak(bin, 0));
            Assert.Equal(new AudioWaveformPeak(-0.75f, -0.75f), result.GetPeak(bin, 1));
        }
    }

    /// <summary>Quarter-cycle samples preserve positive and negative sine peaks within each two-frame bin.</summary>
    [Fact]
    public void SineWaveBinsPreserveSignedExtrema()
    {
        var builder = new AudioWaveformBuilder(8, 1, 8, new AudioWaveformOptions(4));
        builder.Append(Enumerable.Range(0, 8).Select(frame => (float)Math.Sin(frame * Math.PI / 2)).ToArray(),
            TestContext.Current.CancellationToken);
        var result = builder.Complete();
        for (var bin = 0; bin < 4; bin++)
        {
            var peak = result.GetPeak(bin, 0);
            Assert.InRange(Math.Abs(peak.Minimum - (bin % 2 == 0 ? 0f : -1f)), 0f, 0.000001f);
            Assert.InRange(Math.Abs(peak.Maximum - (bin % 2 == 0 ? 1f : 0f)), 0f, 0.000001f);
        }
    }

    /// <summary>Silence occupies time bins while an empty source has zero bins and zero actual duration.</summary>
    [Fact]
    public void SilenceAndEmptySourcesHaveDistinctCoverage()
    {
        var builder = new AudioWaveformBuilder(1000, 1, 5, new AudioWaveformOptions(4));
        builder.Append(new float[5], TestContext.Current.CancellationToken);
        var result = builder.Complete();
        Assert.Equal(3, result.BinCount);
        Assert.Equal(1, result.GetBinFrameCount(2));
        Assert.Equal(new AudioWaveformPeak(0, 0), result.GetPeak(2, 0));
        var empty = new AudioWaveformBuilder(1000, 1).Complete();
        Assert.Equal(0, empty.BinCount);
        Assert.Equal(0, empty.TotalFrames);
        Assert.True(empty.IsFinal);
    }

    /// <summary>Repeated compaction preserves every channel's extrema, verified against direct source-frame grouping.</summary>
    [Fact]
    public void CompactionMatchesIndependentReferenceBins()
    {
        const int frames = 997;
        const int channels = 3;
        var samples = Enumerable.Range(0, frames * channels)
            .Select(index => (index * 17 % 257 - 128) / 128f).ToArray();
        var builder = new AudioWaveformBuilder(100, channels, options: new AudioWaveformOptions(6));
        for (var offset = 0; offset < samples.Length; offset += 21)
        {
            builder.Append(samples.AsSpan(offset, Math.Min(21, samples.Length - offset)),
                TestContext.Current.CancellationToken);
        }

        var result = builder.Complete();
        Assert.True(builder.Compactions > 1);
        Assert.InRange(result.BinCount, 1, 6);
        for (var bin = 0; bin < result.BinCount; bin++)
        for (var channel = 0; channel < channels; channel++)
        {
            var values = Enumerable.Range((int)(bin * result.FramesPerBin), (int)result.GetBinFrameCount(bin))
                .Select(frame => samples[frame * channels + channel]).ToArray();
            Assert.Equal(new AudioWaveformPeak(values.Min(), values.Max()), result.GetPeak(bin, channel));
        }
    }

    /// <summary>Previous snapshots and appended caller memory cannot change after later appends or compactions.</summary>
    [Fact]
    public void SnapshotsOwnTheirPeaksAndDoNotRetainPcm()
    {
        var samples = new[] { 0.25f, 0.5f };
        var builder = new AudioWaveformBuilder(100, 1, options: new AudioWaveformOptions(2));
        builder.Append(samples, TestContext.Current.CancellationToken);
        var first = builder.Snapshot();
        samples.AsSpan().Fill(-1);
        builder.Append([-0.5f, 0.75f, -0.25f], TestContext.Current.CancellationToken);
        Assert.Equal(2, first.ProcessedFrames);
        Assert.Equal(1, first.FramesPerBin);
        Assert.Equal(new AudioWaveformPeak(0.25f, 0.25f), first.GetPeak(0, 0));
        Assert.Equal(new AudioWaveformPeak(0.5f, 0.5f), first.GetPeak(1, 0));
        Assert.False(first.IsFinal);
        Assert.Equal(5, builder.Complete().ProcessedFrames);
        Assert.Throws<InvalidOperationException>(() => builder.Append([0f], TestContext.Current.CancellationToken));
    }

    /// <summary>Nonfinite values become silence and finite outliers clip consistently with PCM16 conversion.</summary>
    [Fact]
    public void MalformedAmplitudesAreSanitizedAndReported()
    {
        var builder = new AudioWaveformBuilder(1000, 1, 6, new AudioWaveformOptions(6));
        builder.Append([float.NaN, float.PositiveInfinity, float.NegativeInfinity, -2f, 3f, -0.5f],
            TestContext.Current.CancellationToken);
        var result = builder.Complete();
        Assert.Equal(3, result.NonFiniteSamples);
        Assert.Equal(2, result.ClippedSamples);
        Assert.Equal(new AudioWaveformPeak(0, 0), result.GetPeak(0, 0));
        Assert.Equal(new AudioWaveformPeak(-1, -1), result.GetPeak(3, 0));
        Assert.Equal(new AudioWaveformPeak(1, 1), result.GetPeak(4, 0));
        Assert.Equal(new AudioWaveformPeak(-0.5f, -0.5f), result.GetPeak(5, 0));
    }

    /// <summary>Invalid interleaving and precanceled appends cannot alter an already accumulated prefix.</summary>
    [Fact]
    public void IncompleteFrameAndCancellationPreserveThePrefix()
    {
        var builder = new AudioWaveformBuilder(1000, 2);
        builder.Append([0.5f, -0.5f], TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() => builder.Append([1f], TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() => builder.Append([1f, 1f], new CancellationToken(true)));
        Assert.Equal(1, builder.ProcessedFrames);
        Assert.Equal(new AudioWaveformPeak(-0.5f, -0.5f), builder.Snapshot().GetPeak(0, 1));
    }

    /// <summary>Huge declarations affect bin width without allocating storage proportional to duration.</summary>
    [Fact]
    public void HugeAndIncorrectDeclaredLengthsRemainBounded()
    {
        var huge = new AudioWaveformBuilder(1, 1, long.MaxValue, new AudioWaveformOptions(4));
        huge.Append([0.5f], TestContext.Current.CancellationToken);
        Assert.Equal(1, huge.Snapshot().BinCount);
        Assert.Equal(long.MaxValue, huge.Snapshot().TotalFrames);
        var actual = huge.Complete();
        Assert.Equal(1, actual.TotalFrames);
        Assert.True(actual.HasFrameCountMismatch);
        var underestimated = new AudioWaveformBuilder(1000, 1, 1, new AudioWaveformOptions(4));
        underestimated.Append(new float[1000], TestContext.Current.CancellationToken);
        Assert.Null(underestimated.Snapshot().TotalFrames);
        Assert.True(underestimated.Snapshot().HasFrameCountMismatch);
        Assert.InRange(underestimated.Complete().BinCount, 1, 4);
        Assert.True(underestimated.Complete().HasFrameCountMismatch);
    }

    /// <summary>Invalid fixed capacities and source metadata fail before any unbounded allocation.</summary>
    [Fact]
    public void InvalidLimitsAndMetadataAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformOptions(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformOptions(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformOptions(16386));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformOptions(readBufferFrames: 65537));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformOptions(readBufferFrames: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformBuilder(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformBuilder(1000, 33));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformBuilder(1000, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformBuilder(1000, 1, -1));
    }
}
