using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks default poster positions using exact duration ticks, independent of decoder execution.</summary>
public sealed class VideoPosterPositionTests
{
    /// <summary>Checks unknown and nonseekable fallbacks, tenth-duration floor rounding, and the one-second cap.</summary>
    /// <param name="durationTicks">Known duration ticks, or null for unknown duration.</param>
    /// <param name="canSeek">Whether the source permits positioning.</param>
    /// <param name="expectedTicks">The independently expected poster position in ticks.</param>
    [Theory]
    [InlineData(null, true, 0L)]
    [InlineData(null, false, 0L)]
    [InlineData(0L, true, 0L)]
    [InlineData(0L, false, 0L)]
    [InlineData(1L, true, 0L)]
    [InlineData(9L, true, 0L)]
    [InlineData(10L, true, 1L)]
    [InlineData(19L, true, 1L)]
    [InlineData(20L, true, 2L)]
    [InlineData(25_000_000L, true, 2_500_000L)]
    [InlineData(99_999_999L, true, 9_999_999L)]
    [InlineData(100_000_000L, true, 10_000_000L)]
    [InlineData(100_000_001L, true, 10_000_000L)]
    [InlineData(100_000_010L, true, 10_000_000L)]
    [InlineData(long.MaxValue, true, 10_000_000L)]
    [InlineData(1L, false, 0L)]
    [InlineData(long.MaxValue, false, 0L)]
    public void PositionUsesExactTicksAndCapability(long? durationTicks, bool canSeek, long expectedTicks)
    {
        TimeSpan? duration = durationTicks is { } ticks ? TimeSpan.FromTicks(ticks) : null;

        Assert.Equal(TimeSpan.FromTicks(expectedTicks), VideoPosterPosition.GetDefaultPosition(duration, canSeek));
    }

    /// <summary>Checks that invalid negative durations are rejected even when the source cannot seek.</summary>
    /// <param name="ticks">A negative duration, including the smallest representable value.</param>
    /// <param name="canSeek">The independently configured seeking capability.</param>
    [Theory]
    [InlineData(-1L, true)]
    [InlineData(-1L, false)]
    [InlineData(long.MinValue, true)]
    [InlineData(long.MinValue, false)]
    public void NegativeDurationIsRejectedRegardlessOfCapability(long ticks, bool canSeek)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            VideoPosterPosition.GetDefaultPosition(TimeSpan.FromTicks(ticks), canSeek));
    }
}
