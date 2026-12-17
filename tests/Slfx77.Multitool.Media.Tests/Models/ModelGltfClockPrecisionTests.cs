// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that composed clock lowering preserves the rounding observable in the source evaluator.</summary>
public sealed class ModelGltfClockPrecisionTests
{
    /// <summary>A large clip-time origin must not hide the Float32 rounding before a track removes that origin.</summary>
    /// <param name="seconds">An output instant away from key and cycle boundaries.</param>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    public void ComposedClockPreservesIntermediateRounding(float seconds)
    {
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var lowered = ModelGltfClockLowering.RetimeKeys([0, 4], [0, 4], 1, SceneInterpolation.Linear,
            false, outer, inner, (4, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        Span<double> actual = stackalloc double[1];
        playback.Value(seconds, false, actual);

        // This source curve is x=t. Nested Map calls are exactly how the pose evaluator composes clocks.
        var expected = inner.Map(outer.Map(seconds));
        Assert.Equal(expected, actual[0], 6);
    }

    /// <summary>
    ///     Where rounding is visible, the held steps match the evaluator at every Float32 instant sampled,
    ///     including the instants on either side of each step boundary.
    /// </summary>
    /// <param name="cycle">The track clock's cycle: Clamp holds its last step, Loop wraps the local time.</param>
    /// <param name="window">The output window and the clip clock's span in seconds.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Clamp, 4f)]
    [InlineData(SceneAnimationCycle.Loop, 16f)]
    public void VisibleRoundingIsReproducedAtEveryFloat32Instant(SceneAnimationCycle cycle, float window)
    {
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777216 + window, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, cycle);
        var lowered = ModelGltfClockLowering.RetimeKeys([0, 4], [0, 4], 1, SceneInterpolation.Linear,
            false, outer, inner, (window, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        Span<double> actual = stackalloc double[1];
        var instants = new List<float>();
        for (var quarter = 0; quarter <= (int)window * 4; quarter++)
        {
            var instant = quarter / 4f;
            instants.Add(instant);
            if (instant > 0)
            {
                instants.Add(MathF.BitDecrement(instant));
            }

            if (instant < window)
            {
                instants.Add(MathF.BitIncrement(instant));
            }
        }

        foreach (var instant in instants)
        {
            playback.Value(instant, false, actual);
            Assert.Equal(inner.Map(outer.Map(instant)), actual[0], 6);
        }

        // Two keys per step at most: the lowering holds values, it does not resample the window densely.
        Assert.InRange(lowered.Times.Length, 2, 2 * ((int)window / 2 + 1) + 1);
    }

    /// <summary>
    ///     Control for the visibility rule: ordinary origins round within the local timeline's own resolution,
    ///     so the composed piece stays affine. A rule that fired here would need millions of held steps and be refused.
    /// </summary>
    [Fact]
    public void RoundingWithinTheLocalResolutionKeepsTheAffinePiece()
    {
        var outer = new SceneAnimationClock(1, 0.25f, 0, 10, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(2, -0.5f, 0, 20, SceneAnimationCycle.Clamp);
        var lowered = ModelGltfClockLowering.RetimeKeys([0, 20], [0, 20], 1, SceneInterpolation.Linear,
            false, outer, inner, (12, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        Span<double> actual = stackalloc double[1];
        Assert.InRange(lowered.Times.Length, 2, 3);
        foreach (var instant in new[] { 0f, 0.1f, 1.3f, 5f, 9.7f, 9.75f, 11f, 12f })
        {
            playback.Value(instant, false, actual);
            Assert.Equal(inner.Map(outer.Map(instant)), actual[0], 5);
        }
    }

    /// <summary>Held steps beyond the key budget are refused with the rounding named, never silently resampled.</summary>
    [Fact]
    public void VisibleRoundingBeyondTheKeyBudgetIsRefused()
    {
        // 2^23 seconds of a clip clock at 2^24 are 2^22 + 1 distinct Float32 values, over the 2^21-key budget.
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 25165824, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Loop);
        var failure = Assert.Throws<NotSupportedException>(() => ModelGltfClockLowering.RetimeKeys([0, 4], [0, 4], 1,
            SceneInterpolation.Linear, false, outer, inner, (8388608, false, true),
            TestContext.Current.CancellationToken));
        Assert.Equal(ModelGltfClockMap.RoundingBudgetMessage, failure.Message);
    }
}
