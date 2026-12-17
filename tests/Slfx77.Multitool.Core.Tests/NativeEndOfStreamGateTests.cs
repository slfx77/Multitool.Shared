using Slfx77.Multitool.WinUI.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins the end-of-stream hold that keeps the native pipeline from dropping its queued tail.</summary>
public sealed class NativeEndOfStreamGateTests
{
    private static readonly TimeSpan LastEnd = TimeSpan.FromMilliseconds(1065);

    /// <summary>A track that never published a sample, or a bridge with no clock, ends immediately as before.</summary>
    [Fact]
    public void PublishesImmediatelyWithoutTailOrClock()
    {
        Assert.True(NativeEndOfStreamGate.MayPublish(null, TimeSpan.Zero, true, TimeSpan.Zero, TimeSpan.Zero));
        Assert.True(NativeEndOfStreamGate.MayPublish(LastEnd, null, true, TimeSpan.Zero, TimeSpan.Zero));
    }

    /// <summary>The end waits while a running clock is still inside the published tail.</summary>
    [Fact]
    public void HoldsWhileRunningClockIsBeforeTail()
    {
        var budget = NativeEndOfStreamGate.HoldBudget(LastEnd, TimeSpan.FromMilliseconds(700));
        Assert.False(NativeEndOfStreamGate.MayPublish(LastEnd, TimeSpan.FromMilliseconds(700), true, TimeSpan.Zero,
            budget));
        Assert.False(NativeEndOfStreamGate.MayPublish(LastEnd, TimeSpan.FromMilliseconds(1064), true,
            TimeSpan.FromMilliseconds(360), budget));
    }

    /// <summary>The end is published the moment the clock reaches the last sample's end.</summary>
    [Fact]
    public void PublishesWhenClockReachesTail()
    {
        var budget = NativeEndOfStreamGate.HoldBudget(LastEnd, TimeSpan.FromMilliseconds(700));
        Assert.True(NativeEndOfStreamGate.MayPublish(LastEnd, LastEnd, true, TimeSpan.Zero, budget));
        Assert.True(NativeEndOfStreamGate.MayPublish(LastEnd, TimeSpan.FromMilliseconds(1200), false, TimeSpan.Zero,
            budget));
    }

    /// <summary>A paused clock holds without a time limit; only cancellation retires the request.</summary>
    [Fact]
    public void HoldsWithoutLimitWhilePaused()
    {
        var budget = NativeEndOfStreamGate.HoldBudget(LastEnd, TimeSpan.FromMilliseconds(700));
        Assert.False(NativeEndOfStreamGate.MayPublish(LastEnd, TimeSpan.FromMilliseconds(700), false,
            TimeSpan.FromHours(1), budget));
    }

    /// <summary>A running clock that never reaches the tail is released once its budget is spent.</summary>
    [Fact]
    public void PublishesWhenRunningBudgetIsSpent()
    {
        var budget = NativeEndOfStreamGate.HoldBudget(LastEnd, TimeSpan.FromMilliseconds(700));
        Assert.Equal(TimeSpan.FromMilliseconds(365) + NativeEndOfStreamGate.Slack, budget);
        Assert.False(NativeEndOfStreamGate.MayPublish(LastEnd, TimeSpan.FromMilliseconds(900), true,
            budget - TimeSpan.FromMilliseconds(1), budget));
        Assert.True(NativeEndOfStreamGate.MayPublish(LastEnd, TimeSpan.FromMilliseconds(900), true, budget, budget));
    }

    /// <summary>The budget never exceeds the maximum hold and never goes below the slack.</summary>
    [Theory]
    [InlineData(0, 1065)]
    [InlineData(1065, 1065)]
    [InlineData(2000, 1065)]
    [InlineData(0, 60000)]
    public void BudgetIsRemainingPlusSlackWithinBounds(int clockMs, int lastEndMs)
    {
        var budget =
            NativeEndOfStreamGate.HoldBudget(TimeSpan.FromMilliseconds(lastEndMs), TimeSpan.FromMilliseconds(clockMs));
        var remaining = Math.Max(0, lastEndMs - clockMs);
        var expected = TimeSpan.FromMilliseconds(remaining) + NativeEndOfStreamGate.Slack;
        if (expected > NativeEndOfStreamGate.MaximumHold)
        {
            expected = NativeEndOfStreamGate.MaximumHold;
        }

        Assert.Equal(expected, budget);
        Assert.True(budget >= NativeEndOfStreamGate.Slack);
        Assert.True(budget <= NativeEndOfStreamGate.MaximumHold);
    }
}
