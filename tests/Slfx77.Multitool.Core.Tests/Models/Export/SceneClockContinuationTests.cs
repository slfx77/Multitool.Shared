// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks that clock certification boundaries do not create spurious keys beside authored curve corners.</summary>
public sealed class SceneClockContinuationTests
{
    /// <summary>Continuous affine clock pieces retain the ramp corners and loop jump without sub-frame subdivision keys.</summary>
    /// <param name="cubic">Use per-second cubic handles describing the same piecewise linear ramp.</param>
    /// <param name="segmented">Exercise the interval-policy API used by the Blender writer.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CertifiedContinuationsKeepCornersWithoutTinyIntervals(bool cubic, bool segmented)
    {
        float[] times = [0, .5f, .501f, 1];
        var slope = 1f / (times[2] - times[1]);
        float[] values = cubic ? [0, 0, 0, 0, 0, slope, slope, 1, 0, 0, 1, 0] : [0, 0, 1, 1];
        var interpolation = cubic ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear;
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var precision = new SceneClockPrecision(.000001, "clock component", "ratio", 1, false, false)
            .WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        var token = TestContext.Current.CancellationToken;
        var result = segmented
            ? SceneClockConversion.RetimeSegmentsWithEvidence(times, values, 1, interpolation, null, false, false,
                false,
                null, clock, (1, true, true), precision, token)
            : AsSegments(SceneClockConversion.RetimeKeysWithEvidence(times, values, 1, interpolation, false, false,
                false,
                null, clock, (1, true, true), precision, token));
        Assert.True(result.TimeTier.Used);
        Assert.InRange(result.TimeTier.TimeErrorSeconds, 0, Math.ScaleB(1, -24) * (1 + 1e-6));
        var narrow = Enumerable.Range(0, result.Times.Length - 1)
            .Where(index => ((double)result.Times[index + 1] - result.Times[index]) * 32 < 1e-4).ToArray();
        Assert.InRange(narrow.Length, 1, 2);
        foreach (var index in narrow)
        {
            Assert.True(result.Times[index] > .89f, "Only the real Loop wrap needs adjacent keys.");
            Assert.Equal(MathF.BitIncrement(result.Times[index]), result.Times[index + 1]);
        }

        var source = new SceneLoweredCurve(times, values, 1, interpolation, false);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false,
            result.SegmentInterpolations);
        var expected = new double[1];
        var actual = new double[1];
        // Independent key placement and Float32 value storage are separate from the clock's reported curve error.
        var storageAndPlacement = slope * Math.ScaleB(1, -23) * Math.Max(1, result.ErrorUlp) + Math.ScaleB(1, -21);
        var allowance = Math.Max(result.ValueError, result.TimeTier.ValueError) + storageAndPlacement;
        for (var sample = 0; sample <= 1024; sample++)
        {
            var instant = .399f + .003f * sample / 1024;
            source.Value(clock.Map(instant), false, expected);
            output.Value(instant, false, actual);
            Assert.InRange(Math.Abs(expected[0] - actual[0]), 0, allowance);
        }

        source.Value(clock.Map(.95f), false, expected);
        output.Value(.95f, false, actual);
        Assert.Equal(expected[0], actual[0]);
    }

    /// <summary>Adds the absent segment-policy slot to the ordinary API's result for shared behavioral assertions.</summary>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations, SceneClockTimeTier TimeTier) AsSegments(
            (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
                SceneClockTimeTier TimeTier) result)
    {
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation, result.ValueError, null,
            result.TimeTier);
    }
}
