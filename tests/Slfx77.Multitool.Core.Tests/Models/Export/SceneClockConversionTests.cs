// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks destination-independent clock retiming without imposing spherical semantics on raw quaternion
///     components.
/// </summary>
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
        float[] values = interpolation == SceneInterpolation.Linear
            ? [0, 0, 0, 1, .5f, .5f, .5f, -.5f]
            : [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, .5f, .5f, .5f, -.5f, 0, 0, 0, 0];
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
            {
                Assert.InRange(actual[component], expected[component] - .000001f, expected[component] + .000001f);
            }
        }

        var first = new float[4];
        output.Sample(0, first, token);
        Assert.True(Math.Abs(new Quaternion(first[0], first[1], first[2], first[3]).Length() - 1) > .1);
        Assert.True(first[0] > 0, "A negative authored dot must not flip the next raw component key.");
        if (interpolation == SceneInterpolation.CubicSpline)
        {
            Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 4, interpolation,
                true, true, true, clock, null, (.5, false, true), AngularPrecision(), token));
        }
        else
        {
            var spherical = SceneClockConversion.RetimeKeys(times, values, 4, interpolation, true, true, true,
                clock, null, (.5, false, true), AngularPrecision(), token);
            Assert.InRange(
                new Quaternion(spherical.Values[0], spherical.Values[1], spherical.Values[2], spherical.Values[3])
                    .Length(), .99999f, 1.00001f);
            Assert.True(spherical.Values[0] < 0,
                "The explicit spherical mode must retain its established shortest-path interpolation.");
        }

        Assert.Equal(original, values);
        Assert.Equal([0f, 1], times);
    }

    /// <summary>
    ///     A composed clock retains the observable intermediate Float32 rounding instead of algebraically flattening its
    ///     maps.
    /// </summary>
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
        foreach (var time in BoundaryTimes.SelectMany(value => new[]
                     { Math.Max(0, MathF.BitDecrement(value)), value, Math.Min(2, MathF.BitIncrement(value)) }))
        {
            var expected = new float[1];
            var actual = new float[1];
            source.Sample(inner.Map(outer.Map(time)), expected, TestContext.Current.CancellationToken);
            output.Sample(time, actual, TestContext.Current.CancellationToken);
            Assert.Equal(expected, actual);
        }
    }

    /// <summary>
    ///     Caller-provided key and byte caps refuse a repeating expansion, and cancellation takes precedence over
    ///     conversion.
    /// </summary>
    [Fact]
    public void BudgetAndCancellationRefuseUnpublishedExpansion()
    {
        float[] times = [0, .5f, 1];
        float[] values = [0, 1, 0];
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 1,
            SceneInterpolation.Linear,
            false, false, false, clock, null, (4, true, true), NumericPrecision(),
            TestContext.Current.CancellationToken, 3));
        Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 1,
            SceneInterpolation.Linear,
            false, false, false, clock, null, (4, true, true), NumericPrecision(),
            TestContext.Current.CancellationToken, maximumNumericBytes: 8));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneClockConversion.RetimeKeys(times, values, 1,
            SceneInterpolation.Linear,
            false, false, false, clock, null, (4, true, true), NumericPrecision(), cancellation.Token));
        Assert.Equal([0f, .5f, 1], times);
        Assert.Equal([0f, 1, 0], values);
    }

    /// <summary>The key budget is charged the keys each piece actually carries, not every authored key per piece.</summary>
    /// <remarks>
    ///     200 LINEAR keys at k/199 s under the exact <c>Loop(1, 0, 0, 1)</c> over a 1.5 s window give two pieces:
    ///     source [0, 1), carrying the 198 keys strictly inside it, and [0, 0.5), carrying 99. With their end keys and the
    ///     final wrap key that is 1 + 200 + 101 = 302 keys, which a 302-key budget admits and a 301-key budget, the control,
    ///     refuses. The previous estimate charged each piece every key plus two, 1 + 2 x 202 = 405, and refused both; it grew
    ///     with pieces times keys, which the imperceptible time tier makes large on densely keyed channels (the census's
    ///     dlcpittarcwelderanimobject.nif block 49: 429,287 estimated against a 65,536-key GLB cap).
    /// </remarks>
    [Fact]
    public void KeyBudgetChargesTheKeysEachPieceCarries()
    {
        var times = Enumerable.Range(0, 200).Select(key => (float)(key / 199.0)).ToArray();
        var values = Enumerable.Range(0, 200).Select(key => (float)key).ToArray();
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        var token = TestContext.Current.CancellationToken;
        var result = SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.Linear, false, false, false,
            null, clock, (1.5, true, true), NumericPrecision(), token, 302);
        Assert.InRange(result.Times.Length, 200, 302);
        Assert.Equal(0, result.ValueError);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false);
        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.Linear, false);
        foreach (var time in new[] { 0f, .25f, .5f, .75f, 1.25f, 1.5f })
        {
            Assert.InRange(Math.Abs(Sample(output, time) - Sample(source, clock.Map(time))), 0, .001);
        }

        var refused = Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 1,
            SceneInterpolation.Linear, false, false, false, null, clock, (1.5, true, true), NumericPrecision(), token,
            301));
        Assert.Equal(SceneClockMap.BudgetMessage, refused.Message);
    }

    /// <summary>The same keys retime exactly under an identity Loop clock, as they already did under an identity Clamp clock.</summary>
    /// <remarks>
    ///     nvlucky38reactor.nif, clip Forward, Euler track 14 X: seven Hermite keys lowered to per-second CUBICSPLINE
    ///     tuples, whose last segment moves at 6.77 per second. Both maps are the identity on [0, 3), but a Loop used to be
    ///     charged one Float32 spacing of source time: 6.77 x 2.4e-7 exceeds the 1e-6 allowance, so that segment could only
    ///     be held step by step, which needs about 700,000 steps and refuses at this budget. The exactness certificate admits
    ///     it as one affine piece with no clock error. Output must equal the source bit for bit at every 1/256 s instant and
    ///     at
    ///     its Float32 neighbours, except on the last authored segment: the Loop moves the key at 3 s back one Float32 step so
    ///     that it can wrap to curve(0) at 3 s, and that step reshapes the segment by at most its largest derivative (the
    ///     incoming tangent at 3 s, 6.770459 per second) times one step. Measured: 1.000 of that product over every instant of
    ///     the segment and 0.998 at the instants sampled here. The bound allows 1.25 of it, so a key moved by two steps
    ///     (twice the product) fails. The oracle is the lowered source curve, which is the retimer's input, so the comparison
    ///     isolates the clock; the authored Hermite form differs from it by the separately certified prior conversion.
    ///     Discriminating control: the same keys under a phase 0.1 Loop are an inexact clock and still refuse on the held
    ///     steps within the same budget, so admission comes from proven exactness, not a looser bound.
    /// </remarks>
    [Fact]
    public void IdentityLoopRetimesTheSameKeysAsIdentityClamp()
    {
        float[] times = [0, 1.1666667f, 1.5f, 2.5f, 2.6666667f, 2.8333335f, 3];
        float[] values =
        [
            0, 0, 0, 0, 0, .17719465f, 0, 0, 0, .68574977f, .8813913f, .6857494f, 0, .94417506f, .534023f,
            -1.9673907f, .84980905f, -2.474972f, -6.770459f, -.03381622f, 0
        ];
        var token = TestContext.Current.CancellationToken;
        var clamp = new SceneAnimationClock(1, 0, 0, 3, SceneAnimationCycle.Clamp);
        var loop = new SceneAnimationClock(1, 0, 0, 3, SceneAnimationCycle.Loop);
        var clamped = SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.CubicSpline, false, false,
            false,
            clamp, null, (3, false, true), NumericPrecision(), token, 16_384);
        var looped = SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.CubicSpline, false, false,
            false,
            loop, null, (3, true, true), NumericPrecision(), token, 16_384);
        Assert.Equal(0, clamped.ValueError);
        Assert.Equal(0, looped.ValueError);
        Assert.InRange(looped.Times.Length, 2, times.Length + 2);
        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.CubicSpline, false);
        var fromClamp = new SceneLoweredCurve(clamped.Times, clamped.Values, 1, clamped.Interpolation, false);
        var fromLoop = new SceneLoweredCurve(looped.Times, looped.Values, 1, looped.Interpolation, false);
        var bridge = 1.25 * 6.770459 * (3 - (double)MathF.BitDecrement(3f));
        foreach (var time in SameKeyInstants())
        {
            Assert.Equal(Sample(source, clamp.Map(time)), Sample(fromClamp, time));
            // The Loop's final key moves one Float32 step back to keep its wrap to curve(0) at 3 s, which reshapes only
            // the last authored segment by that step.
            if (time < times[^2])
            {
                Assert.Equal(Sample(source, loop.Map(time)), Sample(fromLoop, time));
            }
            else
            {
                Assert.InRange(Math.Abs(Sample(fromLoop, time) - Sample(source, loop.Map(time))), 0, bridge);
            }
        }

        Assert.Equal(Sample(source, loop.Map(3)), Sample(fromLoop, 3));
        Assert.Equal(Sample(source, clamp.Map(3)), Sample(fromClamp, 3));
        var phased = new SceneAnimationClock(1, .1f, 0, 3, SceneAnimationCycle.Loop);
        var failure = Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeys(times, values, 1,
            SceneInterpolation.CubicSpline, false, false, false, phased, null, (3, true, true), NumericPrecision(),
            token,
            16_384));
        Assert.Equal(SceneClockMap.RoundingBudgetMessage, failure.Message);
    }

    /// <summary>Returns every 1/256 s instant of [0, 3) with its nonnegative Float32 neighbours.</summary>
    private static IEnumerable<float> SameKeyInstants()
    {
        for (var step = 0; step < 768; step++)
        {
            var time = step / 256f;
            yield return time;
            yield return MathF.BitIncrement(time);
            if (time > 0)
            {
                yield return MathF.BitDecrement(time);
            }
        }
    }

    /// <summary>Evaluates one scalar lowered curve at a source instant.</summary>
    private static double Sample(SceneLoweredCurve curve, double seconds)
    {
        var value = new double[1];
        curve.Value(seconds, false, value);
        return value[0];
    }

    /// <summary>Reserves the normalized orientation allowance independently from source key normalization.</summary>
    private static SceneClockPrecision AngularPrecision()
    {
        return new SceneClockPrecision(.1, "clock rotation", "degrees", 1, false, false);
    }

    /// <summary>Uses an absolute component allowance for the scalar reference fixtures.</summary>
    private static SceneClockPrecision NumericPrecision()
    {
        return new SceneClockPrecision(.000001, "clock component", "ratio", 1, false, false);
    }
}
