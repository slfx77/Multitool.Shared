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
        Assert.Equal((1f, true, 1d), clock.Propose(500));
        Assert.True(clock.IsPlaying);
        clock.Commit(1, true, 1);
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
        Assert.Equal((0f, false, 1d), clock.Propose(500));
        Assert.Equal((.25f, false, 1.25d), clock.Propose(750));
        Assert.Equal(1, clock.Position);
        clock.Commit(.25f, false, 1.25);
        Assert.True(clock.IsPlaying);
        Assert.Equal(.25f, clock.Position);
    }

    /// <summary>
    ///     A paused bounded endpoint stays paused and explicit Play still requires the existing caller's zero replay
    ///     sample.
    /// </summary>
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
        Assert.Equal((.5f, false, .5d), clock.Propose(501));
    }

    /// <summary>A successful seek reanchors absolute time; an uncommitted proposed sample cannot advance the visible position.</summary>
    [Fact]
    public void ReanchorAndFailedSampleRetainLastPublishedPosition()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(.25f, 2, false, true, -500);
        Assert.Equal((.75f, false, .75d), clock.Propose(0));
        clock.Pause();
        Assert.Equal(.25f, clock.Position);
        Assert.Equal(2, clock.IntervalEndSeconds);
        Assert.False(clock.Loop);
        clock.SeekPlayback(.5f, 2, true, true, 1000);
        Assert.Equal((1f, false, 1d), clock.Propose(1500));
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
        Assert.Equal((.75f, false, .75d), clock.Propose(600));
    }

    /// <summary>
    ///     Unrestricted paused Seek clears only the interval observation; subsequent explicit playback configures a new
    ///     policy.
    /// </summary>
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
        Assert.Equal((2.25f, false, 2.25d), clock.Propose(long.MaxValue));
        clock.SeekPlayback(0, .5f, true, true, 0);
        Assert.Equal((0f, false, 1d), clock.Propose(long.MaxValue));
        Assert.Throws<InvalidOperationException>(() => clock.Propose(-1));
    }

    /// <summary>Clip wrapping and pause/resume retain one continuous effect phase without another frame timer.</summary>
    [Fact]
    public void PresentationPhaseSurvivesClipWrapAndPause()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.Play(1, true, 0);
        var first = clock.Propose(1100);
        Assert.Equal(.1f, first.Seconds);
        Assert.Equal(1.1, first.PresentationSeconds, 12);
        clock.Commit(first.Seconds, first.Ended, first.PresentationSeconds);
        clock.Pause();
        Assert.Equal(1.1, clock.PresentationTimeSeconds, 12);
        clock.Play(1, true, 5000);
        var resumed = clock.Propose(5250);
        Assert.Equal(.35f, resumed.Seconds);
        Assert.Equal(1.35, resumed.PresentationSeconds, 12);
        clock.Commit(resumed.Seconds, resumed.Ended, resumed.PresentationSeconds);
        var later = clock.Propose(9250);
        Assert.Equal(.35f, later.Seconds);
        Assert.Equal(5.35, later.PresentationSeconds, 12);
        Assert.Equal(1.35, clock.PresentationTimeSeconds, 12);
    }

    /// <summary>Explicit seeking resets both domains, and a fresh source starts with no inherited phase.</summary>
    [Fact]
    public void SeekStopAndNewSourceResetPresentationPhase()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.Play(1, true, 0);
        var proposed = clock.Propose(2400);
        clock.Commit(proposed.Seconds, proposed.Ended, proposed.PresentationSeconds);
        clock.SeekPlayback(.25f, 1, true, true, 3000);
        Assert.Equal(.25, clock.PresentationTimeSeconds);
        Assert.Equal((.5f, false, .5d), clock.Propose(3250));
        clock.Seek(0);
        Assert.Equal(0, clock.PresentationTimeSeconds);
        Assert.False(clock.IsPlaying);
        Assert.Equal(0, new ScenePlaybackClock(1000).PresentationTimeSeconds);
    }

    /// <summary>Failed sampling cannot advance either domain, and nonlooping playback stops effects at the same endpoint.</summary>
    [Fact]
    public void UncommittedFrameAndNonloopEndRetainAlignedTimes()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.Play(1, true, 0);
        var completed = clock.Propose(1250);
        clock.Commit(completed.Seconds, completed.Ended, completed.PresentationSeconds);
        _ = clock.Propose(9000);
        clock.Pause();
        Assert.Equal(.25f, clock.Position);
        Assert.Equal(1.25, clock.PresentationTimeSeconds);
        clock.Play(1, false, 10000);
        Assert.Equal((1f, true, 2d), clock.Propose(19000));
        clock.Commit(1, true, 2);
        Assert.False(clock.IsPlaying);
        Assert.Equal(2, clock.PresentationTimeSeconds);
    }

    /// <summary>Invalid effect times cannot partially publish a proposed clip position or stop playback.</summary>
    /// <param name="presentationSeconds">The invalid presentation timestamp.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1d)]
    public void InvalidPresentationCommitPreservesSuccessfulSample(double presentationSeconds)
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(.25f, 1, true, true, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Commit(.75f, true, presentationSeconds));
        Assert.Equal(.25f, clock.Position);
        Assert.Equal(.25, clock.PresentationTimeSeconds);
        Assert.True(clock.IsPlaying);
    }

    /// <summary>Continuous playback crosses arbitrary clip-length boundaries without introducing a common loop or endpoint.</summary>
    [Fact]
    public void TimelineTimeNeverWrapsOrEndsAtAClipBoundary()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekTimeline(0, false, 0);
        clock.PlayTimeline(0);
        clock.CommitTimeline(clock.ProposeTimeline(1250));
        Assert.Equal(1.25, clock.PresentationTimeSeconds);
        Assert.Equal(6000, clock.ProposeTimeline(6_000_000));
        Assert.Equal(1.25, clock.PresentationTimeSeconds);
        Assert.True(clock.IsPlaying);
        Assert.Equal(0, clock.Position);
        Assert.Null(clock.IntervalEndSeconds);
        Assert.Null(clock.Loop);
    }

    /// <summary>
    ///     Pausing ignores an uncommitted candidate, resuming excludes paused wall time and explicit seeking may move
    ///     backward.
    /// </summary>
    [Fact]
    public void TimelinePauseResumeAndBackwardSeekRetainOnlyCompletedSamples()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekTimeline(2.5, true, 1000);
        clock.CommitTimeline(clock.ProposeTimeline(1500));
        Assert.Equal(6.5, clock.ProposeTimeline(5000));
        clock.Pause();
        Assert.Equal(3, clock.PresentationTimeSeconds);
        clock.PlayTimeline(10000);
        clock.CommitTimeline(clock.ProposeTimeline(10250));
        Assert.Equal(3.25, clock.PresentationTimeSeconds);
        clock.SeekTimeline(.5, true, 20000);
        Assert.Equal(.5, clock.PresentationTimeSeconds);
        clock.CommitTimeline(clock.ProposeTimeline(20500));
        Assert.Equal(1, clock.PresentationTimeSeconds);
        clock.SeekTimeline(0, false, 30000);
        Assert.Equal(0, clock.PresentationTimeSeconds);
        Assert.False(clock.IsPlaying);
        Assert.Throws<InvalidOperationException>(() => clock.ProposeTimeline(31000));
        Assert.Throws<InvalidOperationException>(() => clock.CommitTimeline(1));
    }

    /// <summary>
    ///     Only explicit successful seeks change mode; commands cannot accidentally sample or publish the other time
    ///     domain.
    /// </summary>
    [Fact]
    public void TimelineAndClipModesRequireExplicitSelection()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekPlayback(.25f, 1, true, true, 0);
        Assert.Throws<InvalidOperationException>(() => clock.PlayTimeline(100));
        Assert.Throws<InvalidOperationException>(() => clock.ProposeTimeline(100));
        Assert.Throws<InvalidOperationException>(() => clock.CommitTimeline(1));
        Assert.Equal((.5f, false, .5d), clock.Propose(250));

        clock.SeekTimeline(10, false, 1000);
        Assert.Throws<InvalidOperationException>(() => clock.Play(1, true, 1000));
        Assert.Throws<InvalidOperationException>(() => clock.Propose(1000));
        Assert.Throws<InvalidOperationException>(() => clock.Commit(.5f, true, 10.5));
        Assert.Equal(10, clock.PresentationTimeSeconds);
        clock.PlayTimeline(1000);
        clock.CommitTimeline(clock.ProposeTimeline(1250));
        clock.Seek(.25f);
        clock.Play(1, true, 2000);
        Assert.Equal((.5f, false, .5d), clock.Propose(2250));

        clock.SeekTimeline(20, true, 3000);
        clock.SeekPlayback(.75f, 1, false, false, 4000);
        Assert.Equal(.75f, clock.Position);
        Assert.Equal(.75, clock.PresentationTimeSeconds);
        Assert.Equal(1, clock.IntervalEndSeconds);
        Assert.False(clock.Loop);
        Assert.False(clock.IsPlaying);
        Assert.Throws<InvalidOperationException>(() => clock.PlayTimeline(5000));
    }

    /// <summary>Invalid timeline values cannot alter the successful sample, mode, play intent or timestamp anchor.</summary>
    /// <param name="seconds">A negative or nonfinite timeline seek and commit value.</param>
    [Theory]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidTimelineValuesLeaveThePublishedClockUnchanged(double seconds)
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekTimeline(4, true, 100);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SeekTimeline(seconds, false, 999));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.CommitTimeline(seconds));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Seek(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SeekPlayback(0, 0, false, false, 999));
        Assert.Equal(4, clock.PresentationTimeSeconds);
        Assert.True(clock.IsPlaying);
        Assert.Equal(0, clock.Position);
        Assert.Null(clock.IntervalEndSeconds);
        Assert.Equal(4.5, clock.ProposeTimeline(600));
    }

    /// <summary>A regressing timestamp or commit cannot replace a completed timeline frame with an older sample.</summary>
    [Fact]
    public void TimelineRejectsRegressingFrameTime()
    {
        var clock = new ScenePlaybackClock(1000);
        clock.SeekTimeline(2, true, 1000);
        Assert.Throws<InvalidOperationException>(() => clock.ProposeTimeline(999));
        clock.CommitTimeline(clock.ProposeTimeline(2000));
        Assert.Throws<InvalidOperationException>(() => clock.ProposeTimeline(1500));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.CommitTimeline(2.5));
        Assert.Equal(3, clock.PresentationTimeSeconds);
        Assert.True(clock.IsPlaying);
        Assert.Equal(3.5, clock.ProposeTimeline(2500));
    }

    /// <summary>Continuous time remains double-precision and signed timestamp spans use exact unsigned subtraction.</summary>
    [Fact]
    public void TimelineDoesNotNarrowGlobalTimeToLegacyFloatPosition()
    {
        var clock = new ScenePlaybackClock(long.MaxValue);
        clock.SeekTimeline(.25, true, long.MinValue);
        clock.CommitTimeline(clock.ProposeTimeline(long.MaxValue));
        Assert.Equal(2.25, clock.PresentationTimeSeconds);
        clock.SeekTimeline(1e40, true, 0);
        clock.CommitTimeline(clock.ProposeTimeline(long.MaxValue));
        Assert.Equal(1e40, clock.PresentationTimeSeconds);
        Assert.Equal(0, clock.Position);
        Assert.True(float.IsFinite(clock.Position));
        Assert.Null(clock.IntervalEndSeconds);
        Assert.Null(clock.Loop);
    }
}
