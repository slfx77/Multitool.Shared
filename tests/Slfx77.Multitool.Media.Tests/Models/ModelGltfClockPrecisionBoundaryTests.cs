// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks observable composed-clock rounding across unused ranges and descending cycle boundaries.</summary>
public sealed class ModelGltfClockPrecisionBoundaryTests
{
    /// <summary>Increasing an unused clock endpoint must not change playback over the same source keys.</summary>
    /// <param name="seconds">An output instant affected by intermediate Float32 rounding.</param>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    public void UnusedClockRangeDoesNotHideIntermediateRounding(float seconds)
    {
        var clip = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var track = new SceneAnimationClock(1, -16777216, 0, 16777216, SceneAnimationCycle.Clamp);
        AssertMatchesSource(clip, track, seconds);
    }

    /// <summary>The isolated start value of a descending Loop must not turn its entire span into a hold.</summary>
    /// <param name="seconds">An output instant strictly inside the descending span.</param>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    public void DescendingLoopWrapDoesNotCollapseTheWholeSpan(float seconds)
    {
        var clip = new SceneAnimationClock(-1, 16777216, 16777216, 16777220, SceneAnimationCycle.Loop);
        var track = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        AssertMatchesSource(clip, track, seconds);
    }

    /// <summary>Compares exported scalar playback with the nested maps used by the source pose evaluator.</summary>
    /// <param name="clip">The outer clock, whose output is rounded before the track maps it.</param>
    /// <param name="track">The inner clock applied to the rounded clip time.</param>
    /// <param name="seconds">An output instant within the four-second export window.</param>
    private static void AssertMatchesSource(SceneAnimationClock clip, SceneAnimationClock track, float seconds)
    {
        var lowered = ModelGltfClockLowering.RetimeKeys([0, 4], [0, 4], 1, SceneInterpolation.Linear,
            false, clip, track, (4, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        Span<double> actual = stackalloc double[1];
        playback.Value(seconds, false, actual);

        // Both fixtures remain within this x=t curve; no endpoint extrapolation is involved.
        var expected = track.Map(clip.Map(seconds));
        Assert.Equal((double)expected, actual[0], 6);
    }
}
