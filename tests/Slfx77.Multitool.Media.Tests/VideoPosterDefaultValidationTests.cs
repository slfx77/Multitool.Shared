using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks default-poster admission and seek failures before any forbidden decoder read or disposal.</summary>
public sealed class VideoPosterDefaultValidationTests
{
    /// <summary>Checks explicit rejection of a missing caller-owned source.</summary>
    [Fact]
    public async Task NullSourceIsRejected()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => VideoPoster.ReadDefaultAsync(null!, 1, 1).AsTask());
    }

    /// <summary>Checks both requested dimensions are validated before a known seekable source is touched.</summary>
    /// <param name="width">The requested width, including out-of-range cases.</param>
    /// <param name="height">The requested height, including out-of-range cases.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(2049, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 2049)]
    public async Task InvalidRequestedBoundsPreventSeekAndRead(int width, int height)
    {
        var source = new VideoPosterDefaultTestSource();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            VideoPoster.ReadDefaultAsync(source, width, height).AsTask());

        Assert.Empty(source.Calls);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks negative duration validation before either the seeking or first-frame fallback branch.</summary>
    /// <param name="canSeek">Whether the invalid-duration source advertises seeking.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NegativeDurationPreventsSeekAndReadRegardlessOfCapability(bool canSeek)
    {
        var source = new VideoPosterDefaultTestSource { Duration = TimeSpan.FromTicks(-1), CanSeek = canSeek };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            VideoPoster.ReadDefaultAsync(source, 8, 8).AsTask());

        Assert.Empty(source.Calls);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks that an advertised seek failure propagates without silently reading a different poster frame.</summary>
    [Fact]
    public async Task UnsupportedSeekPropagatesWithoutReadOrDisposal()
    {
        var failure = new NotSupportedException("Synthetic seek refusal.");
        var source = new VideoPosterDefaultTestSource { OnSeek = (_, _) => throw failure };

        var actual =
            await Assert.ThrowsAsync<NotSupportedException>(() => VideoPoster.ReadDefaultAsync(source, 8, 8).AsTask());

        Assert.Same(failure, actual);
        Assert.Equal(new[] { "seek" }, source.Calls);
        Assert.Equal(1, source.SeekCount);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }
}
