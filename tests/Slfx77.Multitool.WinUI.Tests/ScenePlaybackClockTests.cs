using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Exercises the exact native playback clock without inventing a second clock or claiming native presentation.</summary>
public sealed class ScenePlaybackClockTests
{
    /// <summary>An advancing nonlooping endpoint remains exact until an actual proposed frame ends it.</summary>
    [Fact]
    public void PlayingEndpointSeekDoesNotReplayZero()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.Seek(.25f);
        clock.Play(1, false, 100);
        clock.SeekPlayback(1, 1, false, true, 500);
        Assert.Equal(1, clock.Position);
        Assert.True(clock.IsPlaying);
        Assert.Equal((1f, true), clock.Propose(500));
        Assert.True(clock.IsPlaying);
        clock.Commit(1, true);
        Assert.Equal(1, clock.Position);
        Assert.False(clock.IsPlaying);
    }

    /// <summary>A looping endpoint is sampled exactly first and wraps only when a new frame is proposed.</summary>
    [Fact]
    public void LoopEndpointSeekPublishesBeforeWrap()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(1, 1, true, true, 500);
        Assert.Equal(1, clock.Position);
        Assert.Equal((0f, false), clock.Propose(500));
        Assert.Equal((.25f, false), clock.Propose(750));
        Assert.Equal(1, clock.Position);
        clock.Commit(.25f, false);
        Assert.True(clock.IsPlaying);
        Assert.Equal(.25f, clock.Position);
    }

    /// <summary>A paused bounded endpoint stays paused and explicit Play still requires the existing caller's zero replay sample.</summary>
    [Fact]
    public void PausedEndpointAndExplicitReplayRemainDistinct()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(1, 1, false, false, 0);
        Assert.False(clock.IsPlaying);
        Assert.Throws<InvalidOperationException>(() => clock.Propose(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Play(1, false, 1));
        Assert.Equal(1, clock.Position);
        clock.Seek(0);
        clock.Play(1, false, 1);
        Assert.Equal((.5f, false), clock.Propose(501));
    }

    /// <summary>A successful seek reanchors absolute time; an uncommitted proposed sample cannot advance the visible position.</summary>
    [Fact]
    public void ReanchorAndFailedSampleRetainLastPublishedPosition()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(.25f, 2, false, true, -500);
        Assert.Equal((.75f, false), clock.Propose(0));
        clock.Pause();
        Assert.Equal(.25f, clock.Position);
        Assert.Equal(2, clock.IntervalEndSeconds);
        Assert.False(clock.Loop);
        clock.SeekPlayback(.5f, 2, true, true, 1000);
        Assert.Equal((1f, false), clock.Propose(1500));
        Assert.Equal(.5f, clock.Position);
    }

    /// <summary>Invalid bounded seek inputs leave position, intent, interval, loop and actual anchor behavior unchanged.</summary>
    /// <param name="seconds">Invalid requested position or a position paired with an invalid duration.</param>
    /// <param name="duration">Requested explicit interval end.</param>
    [Theory]
    [InlineData(-1f, 1f)]
    [InlineData(2f, 1f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(float.PositiveInfinity, 1f)]
    [InlineData(0f, 0f)]
    [InlineData(0f, -1f)]
    [InlineData(0f, float.NaN)]
    [InlineData(0f, float.PositiveInfinity)]
    public void InvalidReanchorHasNoPartialPublication(float seconds, float duration)
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(.25f, 2, true, true, 100);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SeekPlayback(seconds, duration, false, false, 999));
        Assert.Equal(.25f, clock.Position);
        Assert.True(clock.IsPlaying);
        Assert.Equal(2, clock.IntervalEndSeconds);
        Assert.True(clock.Loop);
        Assert.Equal((.75f, false), clock.Propose(600));
    }

    /// <summary>Unrestricted paused Seek clears only the interval observation; subsequent explicit playback configures a new policy.</summary>
    [Fact]
    public void PlainSeekPausesAndClearsObservedInterval()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(.5f, 1, true, true, 0);
        clock.Seek(3);
        Assert.False(clock.IsPlaying);
        Assert.Equal(3, clock.Position);
        Assert.Null(clock.IntervalEndSeconds);
        Assert.Null(clock.Loop);
        clock.Play(4, false, 100);
        Assert.Equal(4, clock.IntervalEndSeconds);
        Assert.False(clock.Loop);
    }

    /// <summary>Large signed timestamp spans still use the actual unsigned difference and never accumulated frame deltas.</summary>
    [Fact]
    public void TimestampSpanAndFractionalLoopRemainAbsolute()
    {
        var clock = new ScenePlaybackClock(long.MaxValue);
        clock.SeekPlayback(.25f, 4, false, true, long.MinValue);
        Assert.Equal((2.25f, false), clock.Propose(long.MaxValue));
        clock.SeekPlayback(0, .5f, true, true, 0);
        Assert.Equal((0f, false), clock.Propose(long.MaxValue));
        Assert.Throws<InvalidOperationException>(() => clock.Propose(-1));
    }
}
