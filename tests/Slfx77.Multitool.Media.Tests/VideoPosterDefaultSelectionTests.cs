using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks default positioning, source ownership and preservation of the separate first-frame API.</summary>
public sealed class VideoPosterDefaultSelectionTests
{
    /// <summary>Checks that reading waits for the selected seek, forwards the token, and returns independently owned RGBA.</summary>
    [Fact]
    public async Task AwaitedSeekPrecedesReadAndReturnedPixelsSurviveCallerDisposal()
    {
        using var cancellation = new CancellationTokenSource();
        var seekGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new VideoPosterDefaultTestSource { OnSeek = (_, _) => new ValueTask(seekGate.Task) };
        byte[] expected = [1, 2, 3, 4, 5, 6, 7, 8];

        var pending = VideoPoster.ReadDefaultAsync(source, 8, 8, cancellation.Token).AsTask();
        Assert.False(pending.IsCompleted);
        Assert.Equal(1, source.SeekCount);
        Assert.Equal(TimeSpan.FromSeconds(1), source.LastSeekPosition);
        Assert.Equal(0, source.ReadCount);
        seekGate.SetResult(true);
        var poster = Assert.IsType<DecodedImage>(await pending);

        Assert.Equal(new[] { "seek", "read" }, source.Calls);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(cancellation.Token, source.LastSeekToken);
        Assert.Equal(cancellation.Token, source.LastReadToken);
        Assert.Equal(2, poster.Width);
        Assert.Equal(1, poster.Height);
        Assert.Equal(expected, poster.Pixels.ToArray());
        Assert.NotEqual(VideoPoster.RecipeId, VideoPoster.DefaultRecipeId);

        Array.Fill(source.Pixels, (byte)99);
        Assert.Equal(expected, poster.Pixels.ToArray());
        await source.DisposeAsync();
        Assert.All(source.Pixels, value => Assert.Equal((byte)0, value));
        Assert.Equal(expected, poster.Pixels.ToArray());
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>Checks that every positive seekable duration invokes a seek, including targets rounded to zero ticks.</summary>
    /// <param name="durationTicks">A positive source duration.</param>
    /// <param name="expectedPositionTicks">The independently expected seek target.</param>
    [Theory]
    [InlineData(1L, 0L)]
    [InlineData(9L, 0L)]
    [InlineData(25_000_000L, 2_500_000L)]
    public async Task PositiveDurationSeeksEvenWhenPositionRoundsToZero(long durationTicks, long expectedPositionTicks)
    {
        var source = new VideoPosterDefaultTestSource { Duration = TimeSpan.FromTicks(durationTicks) };

        Assert.NotNull(await VideoPoster.ReadDefaultAsync(source, 8, 8));

        Assert.Equal(1, source.SeekCount);
        Assert.Equal(TimeSpan.FromTicks(expectedPositionTicks), source.LastSeekPosition);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(new[] { "seek", "read" }, source.Calls);
    }

    /// <summary>Checks that unknown or zero duration and nonseekable sources read directly without positioning.</summary>
    /// <param name="durationTicks">Known duration ticks, or null.</param>
    /// <param name="canSeek">Whether the source advertises seeking.</param>
    [Theory]
    [InlineData(null, true)]
    [InlineData(null, false)]
    [InlineData(0L, true)]
    [InlineData(0L, false)]
    [InlineData(100_000_000L, false)]
    public async Task FirstFrameFallbackDoesNotSeek(long? durationTicks, bool canSeek)
    {
        var source = new VideoPosterDefaultTestSource
        {
            Duration = durationTicks is { } ticks ? TimeSpan.FromTicks(ticks) : null,
            CanSeek = canSeek
        };

        Assert.NotNull(await VideoPoster.ReadDefaultAsync(source, 8, 8));

        Assert.Equal(new[] { "read" }, source.Calls);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks that the explicit first-frame API retains its no-seek behavior for a known seekable duration.</summary>
    [Fact]
    public async Task ReadFirstRetainsNoSeekBehaviorForKnownSeekableSource()
    {
        var source = new VideoPosterDefaultTestSource();

        var poster = Assert.IsType<DecodedImage>(await VideoPoster.ReadFirstAsync(source, 8, 8));

        Assert.Equal(new[] { "read" }, source.Calls);
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(source.Pixels, poster.Pixels.ToArray());
    }
}
