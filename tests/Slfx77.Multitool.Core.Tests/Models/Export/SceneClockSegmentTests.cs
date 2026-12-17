// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks numeric clock retiming of mixed cubic curves and exact Float32 discontinuity bridges.</summary>
public sealed class SceneClockSegmentTests
{
    /// <summary>An interval override controls both sampling and the analytic error bound, ignoring unused cubic tangents.</summary>
    [Fact]
    public void LinearBridgeIgnoresStoredCubicTangents()
    {
        var (times, values, segments) = Source();
        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.CubicSpline, false, segments);
        var interval = (double)times[2] - times[1];
        var middle = times[1] + interval / 2;
        var value = new double[1];
        source.Value(middle, false, value);
        Assert.Equal(5.5, value[0]);
        source.Derivative(middle, false, value);
        Assert.Equal(9 / interval, value[0]);
        source.KeyTangent(1, true, value);
        Assert.Equal(9 / interval, value[0]);
        var bounds = new SceneClockCurveBounds(times, values, 1, SceneInterpolation.CubicSpline,
            false, false, TestContext.Current.CancellationToken, segments);
        var error = bounds.Error(middle, middle, interval / 4, TestContext.Current.CancellationToken);
        Assert.InRange(error.AbsoluteComponentError, 2, 3);
    }

    /// <summary>Identity retiming retains raw values, mixed interval policies and the original immutable buffers.</summary>
    [Fact]
    public void IdentityRetimingRetainsAdjacentBridge()
    {
        var (times, values, segments) = Source();
        var original = values.ToArray();
        var clock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var result = Retime(times, values, segments, clock, null, 2);
        Assert.Equal(times, result.Times);
        Assert.Equal(segments, result.SegmentInterpolations);
        Assert.Equal(original, values);
        var sampler = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false,
            result.SegmentInterpolations);
        foreach (var time in times)
        {
            var expected = new double[1];
            var actual = new double[1];
            new SceneLoweredCurve(times, values, 1, SceneInterpolation.CubicSpline, false, segments).Value(time, false,
                expected);
            sampler.Value(time, false, actual);
            Assert.Equal(expected, actual);
        }

        // Neither the giant unused outgoing nor incoming bridge tangent enters native cubic handles.
        Assert.Equal(0, result.Values[1 * 3 + 2]);
        Assert.Equal(0, result.Values[2 * 3]);
    }

    /// <summary>
    ///     A slow inner clock turns an adjacent-source bridge into exact rounded-source holds rather than smooth
    ///     interpolation.
    /// </summary>
    [Fact]
    public void SlowClockRetainsExactRoundedBridgeTransition()
    {
        var (times, values, segments) = Source();
        var clock = new SceneAnimationClock(MathF.BitIncrement(1) - 1, 1, 0, 2, SceneAnimationCycle.Clamp);
        var result = Retime(times, values, segments, null, clock, 1);
        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.CubicSpline, false, segments);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false,
            result.SegmentInterpolations);
        float[] samples = [0, .25f, MathF.BitDecrement(.5f), .5f, MathF.BitIncrement(.5f), .75f, 1];
        foreach (var time in samples)
        {
            var expected = new double[1];
            var actual = new double[1];
            source.Value(clock.Map(time), false, expected);
            output.Value(time, false, actual);
            Assert.Equal(expected[0], actual[0]);
        }

        Assert.True(result.Times.Length < 16,
            "A two-value source clock must not enumerate millions of upstream Float32 instants.");
        Assert.Equal(1, clock.Map(.5f));
        Assert.Equal(MathF.BitIncrement(1), clock.Map(MathF.BitIncrement(.5f)));
    }

    /// <summary>Reversed and repeating source clocks preserve authored discontinuities and their exact terminal mapped pose.</summary>
    /// <param name="cycle">The clock traversal policy.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Clamp)]
    [InlineData(SceneAnimationCycle.Loop)]
    [InlineData(SceneAnimationCycle.Reverse)]
    public void BackwardClockPreservesSourceSamples(SceneAnimationCycle cycle)
    {
        var (times, values, segments) = Source();
        var clock = new SceneAnimationClock(-1, 2, 0, 2, cycle);
        var result = Retime(times, values, segments, clock, null, 2);
        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.CubicSpline, false, segments);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false,
            result.SegmentInterpolations);
        float[] centers = [0, .25f, .5f, .75f, 1, 1.5f, 2];
        foreach (var center in centers)
        foreach (var time in new[]
                     { Math.Max(0, MathF.BitDecrement(center)), center, Math.Min(2, MathF.BitIncrement(center)) })
        {
            var expected = new double[1];
            var actual = new double[1];
            source.Value(clock.Map(time), false, expected);
            output.Value(time, false, actual);
            Assert.InRange(actual[0], expected[0] - .00001, expected[0] + .00001);
        }

        Assert.NotNull(result.SegmentInterpolations);
        for (var index = 0; index + 1 < result.Times.Length; index++)
        {
            if (MathF.BitIncrement(result.Times[index]).Equals(result.Times[index + 1]))
            {
                Assert.Equal(SceneInterpolation.Linear, result.SegmentInterpolations[index]);
            }
        }
    }

    /// <summary>A merged key replaces its outgoing policy, and distinct colliding values receive a LINEAR bridge.</summary>
    [Fact]
    public void CollectorKeepsPoliciesAlignedThroughMergesAndCollisions()
    {
        var keys = new SceneClockKeyList(1, true, true);
        keys.Push(0, [0], null, [1], false);
        keys.Push(1, [1], [1], [99], false);
        keys.Push(1, [1], null, [1e300], true, SceneInterpolation.Linear);
        keys.Push(2, [3], [1e300], null, false);
        keys.Push(2, [4], null, null, true);
        var output = keys.ToArrays(false, 1e-6, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 0f, 1, MathF.BitDecrement(2), 2 }, output.Times);
        Assert.Equal(new[] { SceneInterpolation.CubicSpline, SceneInterpolation.Linear, SceneInterpolation.Linear },
            keys.SegmentInterpolations(TestContext.Current.CancellationToken));
        Assert.Equal(0, output.Values[1 * 3 + 2]);
        Assert.Equal(0, output.Values[2 * 3]);
    }

    /// <summary>
    ///     The ordinary retiming entry retains its uniform payload, while invalid mixed STEP declarations refuse
    ///     explicitly.
    /// </summary>
    [Fact]
    public void UniformApiRemainsCompatibleAndMixedStepRefuses()
    {
        float[] times = [0, 1, 2];
        float[] values = [0, 0, 1, 1, 1, 1, 1, 2, 0];
        var clock = new SceneAnimationClock(1, .25f, 0, 2, SceneAnimationCycle.Clamp);
        var token = TestContext.Current.CancellationToken;
        var ordinary = SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.CubicSpline,
            false, false, false, clock, null, (1.5, false, true), Precision(), token);
        var segmented = Retime(times, values, null, clock, null, 1.5);
        Assert.Equal(ordinary.Times, segmented.Times);
        Assert.Equal(ordinary.Values, segmented.Values);
        Assert.Null(segmented.SegmentInterpolations);
        Assert.Throws<NotSupportedException>(() => Retime(times, values,
            [SceneInterpolation.Step, SceneInterpolation.CubicSpline], clock, null, 1.5));
        Assert.Throws<ArgumentException>(() => Retime(times, values, [SceneInterpolation.Linear], clock, null, 1.5));
    }

    /// <summary>A source-window predecessor skipped after a Loop wrap uses the next real output sample without colliding.</summary>
    /// <param name="interpolation">The source numeric layout.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public void WrappedPredecessorUsesActualFollowingInstant(SceneInterpolation interpolation)
    {
        var outer = new SceneAnimationClock(1, 0, -.5f, 1.5f, SceneAnimationCycle.Loop);
        var inner = new SceneAnimationClock(-1, .5f, -1, 1.5f, SceneAnimationCycle.Clamp);
        var token = TestContext.Current.CancellationToken;
        var reached = SceneClockSampling.ReachedRange(outer, inner, 2, 128, token);
        float[] times =
        [
            reached.Minimum, MathF.BitDecrement(-.25f), -.25f,
            MathF.BitDecrement(.75f), .75f, MathF.BitDecrement(reached.Maximum), reached.Maximum
        ];
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        var values = new float[times.Length * (cubic ? 3 : 1)];
        for (var key = 0; key < times.Length; key++)
        {
            values[key * (cubic ? 3 : 1) + (cubic ? 1 : 0)] = times[key];
            if (cubic)
            {
                values[key * 3] = 1;
                values[key * 3 + 2] = 1;
            }
        }

        var source = new SceneLoweredCurve(times, values, 1, interpolation, false);
        var result = SceneClockConversion.RetimeSegments(times, values, 1, interpolation, null, false, false, false,
            outer, inner, (2, false, true), Precision(), token);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false,
            result.SegmentInterpolations);
        float[] samples =
        [
            MathF.BitDecrement(1.5f), 1.5f, MathF.BitIncrement(1.5f),
            MathF.BitDecrement(1.75f), 1.75f, MathF.BitIncrement(1.75f), 2
        ];
        foreach (var time in samples)
        {
            var expected = new double[1];
            var actual = new double[1];
            source.Value(inner.Map(outer.Map(time)), false, expected);
            output.Value(time, false, actual);
            Assert.InRange(actual[0], expected[0] - 1e-6, expected[0] + 1e-6);
        }

        Assert.InRange(result.ErrorUlp, 0, SceneClockConversion.MaximumKeyTimeErrorUlp);
        Assert.Contains(MathF.BitIncrement(1.5f), result.Times);
    }

    /// <summary>Constructs an adjacent-source discontinuity with intentionally unusable tangents in the LINEAR interval.</summary>
    private static (float[] Times, float[] Values, SceneInterpolation[] Segments) Source()
    {
        return ([0, 1, MathF.BitIncrement(1), 2], [0, 0, 1, 1, 1, 1e30f, -1e30f, 10, 1, 1, 11, 0],
            [SceneInterpolation.CubicSpline, SceneInterpolation.Linear, SceneInterpolation.CubicSpline]);
    }

    /// <summary>Uses a small absolute component allowance independently of output key placement.</summary>
    private static SceneClockPrecision Precision()
    {
        return new SceneClockPrecision(1e-6, "component", "component", 1, false, false);
    }

    /// <summary>Invokes the common segmented retimer with one scalar, preserving all returned interval policies.</summary>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations) Retime(float[] times, float[] values,
            SceneInterpolation[]? segments,
            SceneAnimationClock? clip, SceneAnimationClock? track, double duration)
    {
        return SceneClockConversion.RetimeSegments(times, values, 1, SceneInterpolation.CubicSpline, segments,
            false, false, false, clip, track, (duration, false, true), Precision(),
            TestContext.Current.CancellationToken);
    }
}
