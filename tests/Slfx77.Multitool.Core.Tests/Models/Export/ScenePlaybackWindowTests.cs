// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Pins the shared clock window both model writers use, with independently derived expected intervals.</summary>
public sealed class ScenePlaybackWindowTests
{
    /// <summary>A clip clock's window is one of its own periods, whatever the tracks inside it declare.</summary>
    /// <param name="frequency">The clip clock frequency.</param>
    /// <param name="phase">The clip clock phase in seconds.</param>
    /// <param name="stop">The clip clock stop; every start is zero.</param>
    /// <param name="cycle">The clip clock cycle.</param>
    /// <param name="seconds">The expected window, derived by hand from the clock fields.</param>
    /// <param name="repeats">Whether the clock repeats.</param>
    [Theory]
    [InlineData(1f, 0f, 2f, SceneAnimationCycle.Loop, 2d, true)]
    [InlineData(2f, 0f, 1f, SceneAnimationCycle.Loop, .5d, true)]
    [InlineData(1f, .25f, 1.5f, SceneAnimationCycle.Reverse, 3d, true)]
    [InlineData(1f, 0f, 2f, SceneAnimationCycle.Clamp, 2d, false)]
    [InlineData(-1f, 1.75f, 2f, SceneAnimationCycle.Clamp, 1.75d, false)]
    [InlineData(1f, 3f, 2f, SceneAnimationCycle.Clamp, 0d, false)]
    public void ClipClockPeriodIsTheWindow(float frequency, float phase, float stop, SceneAnimationCycle cycle,
        double seconds, bool repeats)
    {
        var clock = new SceneAnimationClock(frequency, phase, 0, stop, cycle);
        // A track key far beyond the clip clock's period must not lengthen the window: the tracks repeat with the clip.
        var clip = new SceneAnimation("clip", [], transformTracks: [Translation([0, 9], null)], clock: clock);
        var window = SceneClockConversion.PlaybackWindow(clip, TestContext.Current.CancellationToken);
        Assert.Equal(seconds, window.Seconds, 12);
        Assert.Equal(repeats, window.Repeats);
        Assert.True(window.Commensurate);
        Assert.Null(SceneClockConversion.PlaybackWindowFailure(window));
    }

    /// <summary>
    ///     Repeating track clocks share their smallest common multiple; a longer unclocked key extends it to the next
    ///     one.
    /// </summary>
    [Fact]
    public void TrackClocksUseTheirCommonMultiple()
    {
        var half = new SceneAnimationClock(1, 0, 0, .5f, SceneAnimationCycle.Loop);
        var threeQuarters = new SceneAnimationClock(1, 0, 0, .75f, SceneAnimationCycle.Loop);
        var clip = new SceneAnimation("tracks", [],
            transformTracks: [Translation([0, .5f], half), Translation([0, .75f], threeQuarters)]);
        var window = SceneClockConversion.PlaybackWindow(clip, TestContext.Current.CancellationToken);
        Assert.Equal((1.5, true, true), window);
        // Control: an unclocked key at 2.5 s needs the first common multiple covering it, 3 s.
        var longer = new SceneAnimation("tracks", [], transformTracks:
            [Translation([0, .5f], half), Translation([0, .75f], threeQuarters), Translation([0, 2.5f], null)]);
        Assert.Equal((3d, true, true),
            SceneClockConversion.PlaybackWindow(longer, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Periods with no common multiple within 64 repetitions keep the longest extent and say so; they are not a
    ///     failure.
    /// </summary>
    [Fact]
    public void IncommensuratePeriodsKeepTheLongestExtent()
    {
        var one = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        var irrational = new SceneAnimationClock(1, 0, 0, .70710677f, SceneAnimationCycle.Loop);
        var clip = new SceneAnimation("tracks", [],
            transformTracks: [Translation([0, 1], one), Translation([0, .5f], irrational)]);
        var window = SceneClockConversion.PlaybackWindow(clip, TestContext.Current.CancellationToken);
        Assert.Equal((1d, true, false), window);
        Assert.Null(SceneClockConversion.PlaybackWindowFailure(window));
    }

    /// <summary>A clamped track clock contributes its extent without repeating, and an unclocked track its last key.</summary>
    [Fact]
    public void ClampedAndUnclockedTracksContributeTheirExtents()
    {
        var clamp = new SceneAnimationClock(.5f, 0, 0, 1, SceneAnimationCycle.Clamp);
        var clip = new SceneAnimation("tracks", [],
            transformTracks: [Translation([0, 1], clamp), Translation([0, 1.25f], null)]);
        Assert.Equal((2d, false, true),
            SceneClockConversion.PlaybackWindow(clip, TestContext.Current.CancellationToken));
        var property = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
            new SceneCurve(1, [0, 3.5f], [1, 0], SceneInterpolation.Step));
        var mixed = new SceneAnimation("tracks", [], transformTracks: [Translation([0, 1], clamp)],
            propertyTracks: [property]);
        Assert.Equal((3.5d, false, true),
            SceneClockConversion.PlaybackWindow(mixed, TestContext.Current.CancellationToken));
    }

    /// <summary>A matrix track's clock takes part like any other keyed track, so a matrix-only clip still has a window.</summary>
    [Fact]
    public void MatrixTrackClocksTakePart()
    {
        var loop = new SceneAnimationClock(1, 0, -1, 2, SceneAnimationCycle.Loop);
        var track = new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)],
            SceneMatrixInterpolation.LinearClamped, clock: loop);
        var clip = new SceneAnimation("matrix", [], matrixTracks: [track]);
        Assert.Equal((3d, true, true),
            SceneClockConversion.PlaybackWindow(clip, TestContext.Current.CancellationToken));
    }

    /// <summary>A window beyond the Float32 range refuses with the GLB writer's own reason; a representable one does not.</summary>
    [Fact]
    public void UnrepresentableWindowRefusesWithTheSharedReason()
    {
        var slow = new SceneAnimationClock(1e-40f, 0, 0, 1, SceneAnimationCycle.Clamp);
        var window = SceneClockConversion.PlaybackWindow(
            new SceneAnimation("slow", [], transformTracks: [Translation([0, 1], null)], clock: slow),
            TestContext.Current.CancellationToken);
        Assert.True(window.Seconds > float.MaxValue);
        Assert.Equal("The clock output window is not a finite Float32 time.",
            SceneClockConversion.PlaybackWindowFailure(window));
        Assert.Equal(SceneClockConversion.UnrepresentableWindowMessage,
            SceneClockConversion.PlaybackWindowFailure(window));
        Assert.Null(SceneClockConversion.PlaybackWindowFailure((float.MaxValue, false, true)));
        Assert.NotNull(SceneClockConversion.PlaybackWindowFailure((double.PositiveInfinity, false, true)));
        Assert.NotNull(SceneClockConversion.PlaybackWindowFailure((double.NaN, false, true)));
    }

    /// <summary>Cancellation is observed before any track is read.</summary>
    [Fact]
    public void CancellationIsObserved()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var clip = new SceneAnimation("tracks", [], transformTracks: [Translation([0, 1], null)]);
        Assert.Throws<OperationCanceledException>(() => SceneClockConversion.PlaybackWindow(clip, cancellation.Token));
    }

    /// <summary>Creates a two-key translation with an optional track clock.</summary>
    private static SceneTransformTrack Translation(float[] times, SceneAnimationClock? clock)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, times, [0, 0, 0, 1, 0, 0], clock: clock);
    }
}
