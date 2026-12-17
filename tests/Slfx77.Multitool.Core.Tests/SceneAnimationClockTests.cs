// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-domain clock composition, signed cycles and representable endpoint behavior.</summary>
public sealed class SceneAnimationClockTests
{
    /// <summary>Frequency and phase act before clamping, and a track clock consumes the already mapped sequence time.</summary>
    [Fact]
    public void SignedClampAndComposedClocksPreserveSourceOrigins()
    {
        var sequence = new SceneAnimationClock(2, -3, -4, 4, SceneAnimationCycle.Clamp);
        var controller = new SceneAnimationClock(-.5f, 1, -2, 2, SceneAnimationCycle.Clamp);
        Assert.Equal(-4, sequence.Map(-1));
        Assert.Equal(-3, sequence.Map(0));
        Assert.Equal(0, sequence.Map(1.5f));
        Assert.Equal(4, sequence.Map(4));
        Assert.Equal(1, controller.Map(sequence.Map(1.5f)));
        Assert.Equal(-1, controller.Map(sequence.Map(4)));
        Assert.Equal(-.5f, controller.Frequency);
        Assert.Equal(-3, sequence.PhaseSeconds);
        Assert.Equal(-4, sequence.StartSeconds);
        Assert.Equal(4, sequence.StopSeconds);
    }

    /// <summary>Loop modulo is positive for negative source times and exact multiples select the included start.</summary>
    [Fact]
    public void LoopUsesPositiveModuloWithSignedInputsAndFrequency()
    {
        var clock = new SceneAnimationClock(1, 0, -2, 2, SceneAnimationCycle.Loop);
        float[] inputs = [-6, -3, -2, 0, 1, 2, 6];
        float[] expected = [-2, 1, -2, 0, 1, -2, -2];
        Assert.Equal(expected, inputs.Select(clock.Map).ToArray());
        var backward = new SceneAnimationClock(-2, .5f, -1, 1, SceneAnimationCycle.Loop);
        Assert.Equal(.5f, backward.Map(1));
        Assert.Equal(-1, backward.Map(.75f));
        Assert.Equal(-2, backward.Frequency);
    }

    /// <summary>Reverse traverses both endpoints exactly and backward seeking never accumulates prior mapped times.</summary>
    [Fact]
    public void ReverseIsAnInclusiveRepeatableTriangle()
    {
        var clock = new SceneAnimationClock(1, 0, -2, 2, SceneAnimationCycle.Reverse);
        float[] inputs = [-6, -4, -2, 0, 2, 4, 6, 8];
        float[] expected = [2, 0, -2, 0, 2, 0, -2, 0];
        Assert.Equal(expected, inputs.Select(clock.Map).ToArray());
        Assert.Equal(expected.Reverse(), inputs.Reverse().Select(clock.Map));
        Assert.Equal(expected, inputs.Select(clock.Map).ToArray());
    }

    /// <summary>Float32 rounding cannot publish a loop's excluded endpoint, including an interval only one float wide.</summary>
    [Fact]
    public void LoopRoundingRemainsHalfOpen()
    {
        var almostEnd = new SceneAnimationClock(1, -MathF.ScaleB(1, -25), 0, 1, SceneAnimationCycle.Loop);
        Assert.Equal(MathF.BitDecrement(1), almostEnd.Map(1));
        Assert.Equal(0, new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop).Map(1));
        var stop = MathF.BitIncrement(1);
        var adjacent = new SceneAnimationClock(.75f, 1, 1, stop, SceneAnimationCycle.Loop);
        Assert.Equal(1, adjacent.Map(stop - 1));
    }

    /// <summary>
    ///     Zero frequency and zero-length windows remain authored holds, rather than substituted speed or invented
    ///     intervals.
    /// </summary>
    [Fact]
    public void ZeroFrequencyAndDegenerateIntervalsHoldExactValues()
    {
        var paused = new SceneAnimationClock(-0.0f, 1.25f, -2, 2, SceneAnimationCycle.Clamp);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0.0f), BitConverter.SingleToInt32Bits(paused.Frequency));
        Assert.Equal(1.25f, paused.Map(float.MinValue));
        Assert.Equal(1.25f, paused.Map(float.MaxValue));
        foreach (var cycle in Enum.GetValues<SceneAnimationCycle>())
        {
            var instant = new SceneAnimationClock(float.MaxValue, float.MaxValue, -3, -3, cycle);
            Assert.Equal(-3, instant.Map(float.MinValue));
            Assert.Equal(-3, instant.Map(float.MaxValue));
            Assert.Throws<ArgumentOutOfRangeException>(() => instant.Map(float.NaN));
        }
    }

    /// <summary>Finite Float32 inputs cannot overflow clock products or intervals before cycle mapping.</summary>
    [Fact]
    public void ExtremeFiniteProductsAndTinyIntervalsRemainFinite()
    {
        foreach (var cycle in Enum.GetValues<SceneAnimationCycle>())
        {
            var clock = new SceneAnimationClock(float.MaxValue, float.MaxValue, float.MinValue, float.MaxValue, cycle);
            foreach (var time in new[] { float.MinValue, 0f, float.MaxValue })
            {
                var mapped = clock.Map(time);
                Assert.True(float.IsFinite(mapped));
                Assert.InRange(mapped, float.MinValue, float.MaxValue);
                if (cycle == SceneAnimationCycle.Loop)
                {
                    Assert.True(mapped < float.MaxValue);
                }
            }
        }

        var clamped = new SceneAnimationClock(float.MaxValue, float.MaxValue, -1, 1, SceneAnimationCycle.Clamp);
        Assert.Equal(1, clamped.Map(float.MaxValue));
        Assert.Equal(-1, clamped.Map(float.MinValue));
        var smallest = new SceneAnimationClock(1, 0, 0, float.Epsilon, SceneAnimationCycle.Loop);
        Assert.Equal(0, smallest.Map(float.MaxValue));
        Assert.Equal(0, smallest.Map(-float.Epsilon));
    }

    /// <summary>Malformed clocks and native reversed sentinel pairs are rejected without a substituted interval or frequency.</summary>
    [Fact]
    public void NonfiniteUndefinedAndReversedClockInputsAreRejected()
    {
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneAnimationClock(invalid, 0, 0, 1, SceneAnimationCycle.Clamp));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneAnimationClock(1, invalid, 0, 1, SceneAnimationCycle.Clamp));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneAnimationClock(1, 0, invalid, 1, SceneAnimationCycle.Clamp));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneAnimationClock(1, 0, 0, invalid, SceneAnimationCycle.Clamp));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp).Map(invalid));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAnimationClock(1, 0, float.MaxValue, float.MinValue, SceneAnimationCycle.Clamp));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationClock(1, 0, 2, 1, SceneAnimationCycle.Loop));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationClock(1, 0, 0, 1, (SceneAnimationCycle)999));
    }
}
