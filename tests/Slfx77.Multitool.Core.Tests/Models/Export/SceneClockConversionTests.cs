// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks destination-independent clock retiming without imposing spherical semantics on raw quaternion components.</summary>
public sealed class SceneClockConversionTests
{
    private static readonly float[] SampleTimes = [0, .125f, .25f, .375f, .5f];
    private static readonly float[] RoundedTimes = [0, .5f, 1, 1.5f, 2.5f, 3.5f, 4];
    private static readonly float[] BoundaryTimes = [0, .125f, .5f, .875f, 1, 1.5f, 2];

    /// <summary>Clipping a raw quaternion curve inserts nonunit values without normalizing components or choosing a short arc.</summary>
    /// <param name="interpolation">The already lowered raw component policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public void RawQuaternionKnotsRetainComponentAmplitude(SceneInterpolation interpolation)
    {
        float[] times = [0, 1];
        float[] values = interpolation == SceneInterpolation.Linear ? [0, 0, 0, 1, .5f, .5f, .5f, -.5f] :
            [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, .5f, .5f, .5f, -.5f, 0, 0, 0, 0];
        var original = values.ToArray();
        var clock = new SceneAnimationClock(1, .25f, 0, 1, SceneAnimationCycle.Clamp);
        var token = TestContext.Current.CancellationToken;
        var result = SceneClockConversion.RetimeKeys(times, values, 4, interpolation, false, true, false,
            clock, null, (.5, false, true), AngularPrecision(), token);
        var source = new SceneCurve(4, times, values, interpolation);
        var output = new SceneCurve(4, result.Times, result.Values, result.Interpolation);
        foreach (var time in SampleTimes)
        {
            var expected = new float[4];
            var actual = new float[4];
            source.Sample(clock.Map(time), expected, token);
            output.Sample(time, actual, token);
            for (var component = 0; component < 4; component++)
                Assert.InRange(actual[component], expected[component] - .000001f, expected[component] + .000001f);
        }
        var first = new float[4];
        output.Sample(0, first, token);
        Assert.True(Math.Abs(new Quaternion(first[0], first[1], first[2], first[3]).Length() - 1) > .1);
        Assert.True(first[0] > 0, "A negative authored dot must not flip the next raw component key.");
        if (interpolation == SceneInterpolation.CubicSpline)
            Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 4, interpolation,
                true, true, true, clock, null, (.5, false, true), AngularPrecision(), token));
        else
        {
            var spherical = SceneClockConversion.RetimeKeys(times, values, 4, interpolation, true, true, true,
                clock, null, (.5, false, true), AngularPrecision(), token);
            Assert.InRange(new Quaternion(spherical.Values[0], spherical.Values[1], spherical.Values[2], spherical.Values[3]).Length(), .99999f, 1.00001f);
            Assert.True(spherical.Values[0] < 0, "The explicit spherical mode must retain its established shortest-path interpolation.");
        }
        Assert.Equal(original, values);
        Assert.Equal([0f, 1], times);
    }

    /// <summary>A composed clock retains the observable intermediate Float32 rounding instead of algebraically flattening its maps.</summary>
    [Fact]
    public void NestedMapsPreserveLargeOriginRounding()
    {
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var result = SceneClockConversion.RetimeKeys([0, 4], [0, 4], 1, SceneInterpolation.Linear, false, false, false,
            outer, inner, (4, false, true), NumericPrecision(), TestContext.Current.CancellationToken);
        var output = new SceneCurve(1, result.Times, result.Values, result.Interpolation);
        foreach (var time in RoundedTimes)
        {
            var actual = new float[1];
            output.Sample(time, actual, TestContext.Current.CancellationToken);
            Assert.Equal(inner.Map(outer.Map(time)), actual[0]);
        }
        Assert.Equal(0, inner.Map(outer.Map(.5f)));
        Assert.Equal(2, inner.Map(outer.Map(1.5f)));
    }

    /// <summary>Descending STEP playback preserves exact source-key transitions, wraps and the terminal held value.</summary>
    /// <param name="cycle">The inner clock's traversal policy.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Loop)]
    [InlineData(SceneAnimationCycle.Reverse)]
    [InlineData(SceneAnimationCycle.Clamp)]
    public void NegativeClockStepBoundariesMatchNestedMapping(SceneAnimationCycle cycle)
    {
        float[] times = [0, .5f, 1];
        float[] values = [0, 3, 7];
        var outer = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(-1, 1, 0, 1, cycle);
        var result = SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.Step, false, false, false,
            outer, inner, (2, false, true), NumericPrecision(), TestContext.Current.CancellationToken);
        var source = new SceneCurve(1, times, values, SceneInterpolation.Step);
        var output = new SceneCurve(1, result.Times, result.Values, result.Interpolation);
        foreach (var time in BoundaryTimes.SelectMany(value => new[] { Math.Max(0, MathF.BitDecrement(value)), value, Math.Min(2, MathF.BitIncrement(value)) }))
        {
            var expected = new float[1];
            var actual = new float[1];
            source.Sample(inner.Map(outer.Map(time)), expected, TestContext.Current.CancellationToken);
            output.Sample(time, actual, TestContext.Current.CancellationToken);
            Assert.Equal(expected, actual);
        }
    }

    /// <summary>Caller-provided key and byte caps refuse a repeating expansion, and cancellation takes precedence over conversion.</summary>
    [Fact]
    public void BudgetAndCancellationRefuseUnpublishedExpansion()
    {
        float[] times = [0, .5f, 1];
        float[] values = [0, 1, 0];
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.Linear,
            false, false, false, clock, null, (4, true, true), NumericPrecision(), TestContext.Current.CancellationToken, maximumKeys: 3));
        Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.Linear,
            false, false, false, clock, null, (4, true, true), NumericPrecision(), TestContext.Current.CancellationToken, maximumNumericBytes: 8));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.Linear,
            false, false, false, clock, null, (4, true, true), NumericPrecision(), cancellation.Token));
        Assert.Equal([0f, .5f, 1], times);
        Assert.Equal([0f, 1, 0], values);
    }

    /// <summary>Reserves the normalized orientation allowance independently from source key normalization.</summary>
    private static SceneClockPrecision AngularPrecision() => new(.1, "clock rotation", "degrees", 1, false, false);

    /// <summary>Uses an absolute component allowance for the scalar reference fixtures.</summary>
    private static SceneClockPrecision NumericPrecision() => new(.000001, "clock component", "ratio", 1, false, false);
}
