using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies numerical display reduction and exact time coverage independently of XAML rendering.</summary>
public sealed class AudioWaveformColumnsTests
{
    /// <summary>Grouping signed channel extrema never mixes or cancels opposite channel values.</summary>
    [Fact]
    public void ReductionPreservesEverySignedChannelExtreme()
    {
        var envelope = new AudioWaveformEnvelope(100, 2, null, 9, 2, true, 0, 0,
        [
            new AudioWaveformPeak(.1f, .2f), new AudioWaveformPeak(-.2f, -.1f), new AudioWaveformPeak(.3f, .4f),
            new AudioWaveformPeak(-.4f, -.3f),
            new AudioWaveformPeak(.2f, .8f), new AudioWaveformPeak(-.8f, -.2f), new AudioWaveformPeak(.4f, .5f),
            new AudioWaveformPeak(-.5f, -.4f),
            new AudioWaveformPeak(.6f, .7f), new AudioWaveformPeak(-.7f, -.6f)
        ]);
        var columns = new AudioWaveformColumns(envelope, 2);
        Assert.Equal(2, columns.Count);
        Assert.Equal(new AudioWaveformPeak(.1f, .4f), columns.GetPeak(0, 0));
        Assert.Equal(new AudioWaveformPeak(-.4f, -.1f), columns.GetPeak(0, 1));
        Assert.Equal(new AudioWaveformPeak(.2f, .8f), columns.GetPeak(1, 0));
        Assert.Equal(new AudioWaveformPeak(-.8f, -.2f), columns.GetPeak(1, 1));
        Assert.Equal(0, columns.GetStartFrame(0));
        Assert.Equal(4, columns.GetEndFrame(0));
        Assert.Equal(4, columns.GetStartFrame(1));
        Assert.Equal(9, columns.GetEndFrame(1));
    }

    /// <summary>Wider displays do not invent additional bins or lose a partial final interval.</summary>
    [Fact]
    public void ShortEnvelopeDoesNotAllocateToWindowWidth()
    {
        var envelope = new AudioWaveformEnvelope(100, 1, null, 5, 2, false, 0, 0,
            [new AudioWaveformPeak(0, 0), new AudioWaveformPeak(-1, 1), new AudioWaveformPeak(.5f, .5f)]);
        var columns = new AudioWaveformColumns(envelope, AudioWaveformColumns.MaximumColumns);
        Assert.Equal(3, columns.Count);
        Assert.Equal(new AudioWaveformPeak(.5f, .5f), columns.GetPeak(2, 0));
        Assert.Equal(4, columns.GetStartFrame(2));
        Assert.Equal(5, columns.GetEndFrame(2));
    }

    /// <summary>An empty source has no display ranges and never divides by zero.</summary>
    [Fact]
    public void EmptyEnvelopeProducesNoColumns()
    {
        var columns =
            new AudioWaveformColumns(
                new AudioWaveformEnvelope(100, 1, 0, 0, 1, true, 0, 0, ReadOnlySpan<AudioWaveformPeak>.Empty), 32);
        Assert.Equal(0, columns.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => columns.GetPeak(0, 0));
    }

    /// <summary>The final exclusive interval remains valid even when a nominal last-bin end would overflow Int64.</summary>
    [Fact]
    public void ExtremeFrameCountKeepsExactLastBoundary()
    {
        var envelope = new AudioWaveformEnvelope(1, 1, null, long.MaxValue, long.MaxValue / 2 + 1,
            true, 0, 0, [new AudioWaveformPeak(-1, 0), new AudioWaveformPeak(0, 1)]);
        var columns = new AudioWaveformColumns(envelope, 2);
        Assert.Equal(long.MaxValue / 2 + 1, columns.GetStartFrame(1));
        Assert.Equal(long.MaxValue, columns.GetEndFrame(1));
        Assert.Equal(long.MaxValue, new AudioWaveformColumns(envelope, 1).GetEndFrame(0));
    }

    /// <summary>Invalid display bounds are rejected before source-derived storage can be allocated.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2049)]
    [InlineData(int.MaxValue)]
    public void InvalidColumnBudgetIsRejected(int maximum)
    {
        var envelope = new AudioWaveformEnvelope(100, 1, 0, 0, 1, true, 0, 0, ReadOnlySpan<AudioWaveformPeak>.Empty);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AudioWaveformColumns(envelope, maximum));
    }
}
