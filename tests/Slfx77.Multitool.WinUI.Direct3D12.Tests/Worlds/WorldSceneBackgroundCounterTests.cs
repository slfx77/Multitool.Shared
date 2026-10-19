// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Worlds;

/// <summary>Pins when the world presenter's screen background counter starts, runs, stops and never resets.</summary>
/// <remarks>
///     The presenter owns the timer; this suite runs its portable decisions headless. The counter mirrors a game frame
///     counter that is never reset (RG.EXE's sky_frame): a new presentation, a display recomposition or another source
///     continues it.
/// </remarks>
public sealed class WorldSceneBackgroundCounterTests
{
    /// <summary>The first shown source starts the counter at its first frame; it runs only once the scene presented.</summary>
    [Fact]
    public void CounterStartsAtTheFirstFrameAndRunsOnceReady()
    {
        var counter = new WorldSceneBackgroundCounter();
        Assert.Null(counter.Frame);
        Assert.Equal(1L, counter.Present(new ScreenBackgroundTestSource(12, 1)));
        Assert.False(counter.IsRunning);
        Assert.Null(counter.Advance());
        counter.MarkReady();
        Assert.True(counter.IsRunning);
        Assert.Equal(TimeSpan.FromSeconds(1 / 12d), counter.Interval);
        Assert.Equal(2L, counter.Advance());
        Assert.Equal(3L, counter.Advance());
        Assert.Equal(3L, counter.ShownFrame);
    }

    /// <summary>A new presentation and another source continue the counter; their first frame is ignored once counting.</summary>
    [Fact]
    public void CounterIsNeverReset()
    {
        var counter = new WorldSceneBackgroundCounter();
        counter.Present(new ScreenBackgroundTestSource(12, 1));
        counter.MarkReady();
        counter.Advance();
        counter.Clear();
        Assert.Null(counter.ShownFrame);
        Assert.Equal(2L, counter.Frame);
        Assert.Equal(2L, counter.Present(new ScreenBackgroundTestSource(18.2, 0)));
        Assert.Equal(2L, counter.Present(new ScreenBackgroundTestSource(12, 1)));
        counter.MarkReady();
        Assert.Equal(3L, counter.Advance());
    }

    /// <summary>A hidden pane, a cleared scene and a static source stop the counter; reactivation resumes it.</summary>
    [Fact]
    public void CounterRunsOnlyWhileShownAndAnimated()
    {
        var counter = new WorldSceneBackgroundCounter();
        counter.Present(new ScreenBackgroundTestSource(12, 5));
        counter.MarkReady();
        counter.SetActive(false);
        Assert.False(counter.IsRunning);
        Assert.Null(counter.Advance());
        counter.SetActive(true);
        Assert.Equal(6L, counter.Advance());

        counter.Present(new ScreenBackgroundTestSource(0, 9));
        counter.MarkReady();
        Assert.False(counter.IsRunning);
        Assert.Throws<InvalidOperationException>(() => counter.Interval);
        Assert.Equal(6L, counter.ShownFrame);

        counter.Present(null);
        counter.MarkReady();
        Assert.False(counter.IsRunning);
        Assert.Null(counter.ShownFrame);
        Assert.Equal(6L, counter.Frame);
    }

    /// <summary>An invalid clock is refused before anything changes; the largest counter stops instead of wrapping.</summary>
    [Fact]
    public void InvalidClocksAreRefusedAndTheCounterNeverWraps()
    {
        var counter = new WorldSceneBackgroundCounter();
        Assert.Throws<ArgumentException>(() => counter.Present(new ScreenBackgroundTestSource(-1, 0)));
        Assert.Throws<ArgumentException>(() => counter.Present(new ScreenBackgroundTestSource(12, -1)));
        Assert.Null(counter.Frame);
        Assert.Null(counter.Source);

        counter.Present(new ScreenBackgroundTestSource(1000, long.MaxValue - 1));
        counter.MarkReady();
        Assert.Equal(long.MaxValue, counter.Advance());
        Assert.Null(counter.Advance());
        Assert.Equal(long.MaxValue, counter.Frame);
    }
}
