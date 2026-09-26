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

    /// <summary>Both loop directions retain wrap neighborhoods, including the binary64-rounded descending prefix.</summary>
    /// <param name="frequency">The direction through the clip interval.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void LoopBoundaryNeighborhoodsMatchNestedMaps(float frequency)
    {
        var clip = new SceneAnimationClock(frequency, 16777216, 16777216, 16777220, SceneAnimationCycle.Loop);
        var track = new SceneAnimationClock(1, -16777216, 0, 16777216, SceneAnimationCycle.Clamp);
        foreach (var instant in new[] { 0f, float.Epsilon, 1e-12f, 1e-9f, 1e-6f, 0.5f, 1.5f, 2.5f, 3.5f, MathF.BitDecrement(4), 4f })
            AssertMatchesSource(clip, track, instant);
    }

    /// <summary>A narrow authored feature cannot disappear behind a broad clock range or an ordinary origin.</summary>
    [Fact]
    public void NarrowFeatureUsesCurveSensitivePrecision()
    {
        float[] times = [0, 1e-7f, 2e-7f, 4];
        float[] values = [0, 1, 0, 0];
        var clip = new SceneAnimationClock(1, 0.25f, 0, 4.25f, SceneAnimationCycle.Clamp);
        var track = new SceneAnimationClock(2, -0.5f, 0, 16777216, SceneAnimationCycle.Clamp);
        var lowered = ModelGltfClockLowering.RetimeKeys(times, values, 1, SceneInterpolation.Linear,
            false, clip, track, (4, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        var source = new ModelGltfLoweredCurve(times, values, 1, SceneInterpolation.Linear, false);
        Span<double> actual = stackalloc double[1];
        Span<double> expected = stackalloc double[1];
        foreach (var instant in new[] { 0f, 1e-9f, 1e-8f, 4e-8f, 5e-8f, 7e-8f, 1e-7f, 2e-7f, 1f, 4f })
        {
            playback.Value(instant, false, actual);
            source.Value(track.Map(clip.Map(instant)), false, expected);
            Assert.InRange(Math.Abs(actual[0] - expected[0]), 0, 1e-6);
        }
        Assert.InRange(lowered.Times.Length, 2, 256);
    }

    /// <summary>Exact STEP key transitions need only authored changes, even under finely spaced ordinary clocks.</summary>
    /// <param name="frequency">Forward or backward source traversal.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void StepTransitionsUseActualRoundedSourceTime(float frequency)
    {
        float[] times = [0, 0.3f, 0.30000004f, 0.7f, 1];
        float[] values = [0, 3, 6, 9, 12];
        var clip = new SceneAnimationClock(frequency, frequency > 0 ? 0.25f : 1.25f, 0, 2, SceneAnimationCycle.Clamp);
        var track = new SceneAnimationClock(1, -0.25f, 0, 1, SceneAnimationCycle.Clamp);
        var lowered = ModelGltfClockLowering.RetimeKeys(times, values, 1, SceneInterpolation.Step,
            false, clip, track, (1, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        var source = new ModelGltfLoweredCurve(times, values, 1, SceneInterpolation.Step, false);
        Span<double> actual = stackalloc double[1];
        Span<double> expected = stackalloc double[1];
        foreach (var key in times)
        {
            var middle = frequency > 0 ? key : 1 - key;
            foreach (var instant in new[] { MathF.Max(0, MathF.BitDecrement(middle)), middle, MathF.Min(1, MathF.BitIncrement(middle)) })
            {
                playback.Value(instant, false, actual);
                source.Value(track.Map(clip.Map(instant)), false, expected);
                Assert.Equal(expected[0], actual[0]);
            }
        }
        Assert.InRange(lowered.Times.Length, 1, times.Length + 1);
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
