// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks that packaged quaternion keys stay sign-continuous across adjacent-Float32 LINEAR bridges and nowhere else,
///     and that admission repeats the importer's amplitude and hemisphere checks on the packaged keys.
/// </summary>
public sealed class BlendQuaternionSignContinuityTests
{
    /// <summary>The Idle clip clock stop of vehicles/vertibirdrrevac01.nif: one rotor turn per Loop cycle.</summary>
    private const float Period = .26666668f;

    /// <summary>
    ///     A rotor turning one full circle per Loop cycle ends at -q. Retiming keeps both sides of the wrap as keys one
    ///     Float32 step apart and the span between them is packaged LINEAR, so component interpolation from -q to q passes
    ///     through a zero-length quaternion. Real Blender 5.1 refused vertibirdrrevac01.nif with "Polynomial quaternion
    ///     conditioning cannot retain the native amplitude domain." (the Gamebryo rotor below uses its exact keys), and the
    ///     ordinary hemisphere rule refuses the same wrap on a LINEAR rotation. The packaged key after the bridge and every
    ///     later key are negated, so the importer's checks pass, and every packaged orientation still matches the source
    ///     pose. Control: the unflipped bridged buffers are refused by those same checks, with the importer's messages.
    /// </summary>
    /// <param name="rotor">The source interpolation: the measured Gamebryo counter-warp, a raw cubic, or ordinary LINEAR.</param>
    [Theory]
    [InlineData("gamebryo")]
    [InlineData("cubic")]
    [InlineData("linear")]
    public async Task LoopWrapBridgeKeepsKeySignsContinuous(string rotor)
    {
        var token = TestContext.Current.CancellationToken;
        var track = Rotor(rotor);
        var valuesBefore = track.Values.ToArray();
        var clip = new SceneAnimation("Idle", [], transformTracks: [track],
            clock: new SceneAnimationClock(1, 0, 0, Period, SceneAnimationCycle.Loop));
        var source = Document(clip);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        var bridged = BlendAnimationCurves.LowerBridged(curve, token);
        var (stride, offset) = Layout(bridged.Interpolation);

        // The reproduction: exactly one adjacent-Float32 LINEAR span, the Loop wrap at the window end, between -q and q.
        var wrap = Assert.Single(Enumerable.Range(1, bridged.Times.Count - 1), key =>
            Policy(bridged.Interpolation, bridged.SegmentInterpolations, key - 1) == SceneInterpolation.Linear &&
            BlendAnimationQuaternionSigns.Adjacent(bridged.Times[key - 1], bridged.Times[key]));
        Assert.Equal(bridged.Times.Count - 1, wrap);
        Assert.Equal(Period, bridged.Times[wrap]);
        Assert.Equal(MathF.BitDecrement(Period), bridged.Times[wrap - 1]);
        Assert.True(BlendAnimationQuaternionSigns.Dot(bridged.Values, (wrap - 1) * stride + offset,
            wrap * stride + offset) < -.99);
        var midpoint = Enumerable.Range(0, 4).Select(component =>
            ((double)bridged.Values[(wrap - 1) * stride + offset + component] +
             bridged.Values[wrap * stride + offset + component]) / 2);
        Assert.True(Math.Sqrt(midpoint.Sum(value => value * value)) < .001,
            "The unflipped bridge must pass next to a zero-length quaternion.");
        var refusal = Assert.Throws<NotSupportedException>(() => BlendAnimationQuaternionDomain.Require(curve,
            bridged.Times,
            bridged.Values, bridged.Interpolation, bridged.SegmentInterpolations, token));
        Assert.Equal(rotor == "linear"
            ? BlendAnimationQuaternionDomain.OrdinaryHemisphereMessage
            : BlendAnimationQuaternionDomain.PolynomialConditioningMessage, refusal.Message);

        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var row = BlendFidelityRows.ByReason(plan, BlendFidelityRows.Animation(),
            BlendReasonCodes.AnimationQuaternionSignContinuity);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Converted);
        Assert.Equal("animation/transform-tracks/0/0/sign-continuity", row.FeatureId);
        Assert.StartsWith("1 adjacent-Float32 LINEAR bridge", row.Description, StringComparison.Ordinal);
        Assert.Null(row.Bounds);

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal(rotor != "linear", channel.TryGetProperty("rotationCurve", out var declared) &&
                                        declared.ValueKind == JsonValueKind.String &&
                                        declared.GetString() == "ComponentPolynomial");
        Assert.Equal(bridged.Interpolation.ToString(), channel.GetProperty("interpolation").GetString());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal(bridged.Times.ToArray(), times);
        Assert.Equal(bridged.Values.Count, values.Length);
        // Keys before the wrap are byte-identical; the wrap key and every later key are exactly negated, tangents included
        // (then flattened as the writer flattens every Float32-erased ordinate, which negation does not change).
        var expected = Flattened(curve, bridged.Times,
            bridged.Values.Select((value, index) => index < wrap * stride ? value : -value).ToArray(),
            bridged.Interpolation, bridged.SegmentInterpolations, token);
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(Bits(expected[index]), Bits(values[index]));
        }

        Assert.True(BlendAnimationQuaternionSigns.Dot(values, (wrap - 1) * stride + offset, wrap * stride + offset) >
                    .99);
        BlendAnimationQuaternionDomain.Require(curve, times, values, bridged.Interpolation,
            bridged.SegmentInterpolations, token);

        // Every packaged orientation matches the source pose, including both keys of the wrap.
        AssertOrientationsMatchSource(source, times, values, bridged.Interpolation, bridged.SegmentInterpolations,
            Period, 64, token);
        Assert.Equal(valuesBefore, track.Values);
    }

    /// <summary>
    ///     With an authored duration of four clock periods the rotor wraps at the end of every period, so the bridged
    ///     lowering holds four negative-dot adjacent-Float32 LINEAR spans, the last at the window end. Each one toggles the
    ///     running sign, which the continuity step decides on the unflipped values: the second and fourth cycles are negated,
    ///     the third cycle and the final key keep their input bits, every bridge then has a positive dot, the package passes
    ///     the importer's checks, and every orientation still matches the source pose. Control: the same buffer with the sign
    ///     latched at the first wrap (every later key negated) leaves the second wrap between q and -q, and the importer's
    ///     rule refuses it, so a latching implementation fails both the bit check and the importer.
    /// </summary>
    /// <param name="rotor">The source interpolation: the measured Gamebryo counter-warp, a raw cubic, or ordinary LINEAR.</param>
    [Theory]
    [InlineData("gamebryo")]
    [InlineData("cubic")]
    [InlineData("linear")]
    public async Task EveryLoopWrapTogglesTheSign(string rotor)
    {
        var token = TestContext.Current.CancellationToken;
        var window = 4 * Period;
        var clip = new SceneAnimation("Idle", [], transformTracks: [Rotor(rotor)], durationSeconds: window,
            clock: new SceneAnimationClock(1, 0, 0, Period, SceneAnimationCycle.Loop));
        var source = Document(clip);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        var bridged = BlendAnimationCurves.LowerBridged(curve, token);
        var (stride, offset) = Layout(bridged.Interpolation);
        var wraps = Enumerable.Range(1, bridged.Times.Count - 1).Where(key =>
                Policy(bridged.Interpolation, bridged.SegmentInterpolations, key - 1) == SceneInterpolation.Linear &&
                BlendAnimationQuaternionSigns.Adjacent(bridged.Times[key - 1], bridged.Times[key]) &&
                BlendAnimationQuaternionSigns.Dot(bridged.Values, (key - 1) * stride + offset, key * stride + offset) <
                0)
            .ToArray();
        Assert.Equal(4, wraps.Length);
        Assert.Equal(bridged.Times.Count - 1, wraps[^1]);
        Assert.Equal(window, bridged.Times[wraps[^1]]);
        Assert.Equal(4, BlendAnimationQuaternionSigns.Count(bridged.Times, bridged.Values, bridged.Interpolation,
            bridged.SegmentInterpolations, token));

        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var row = BlendFidelityRows.ByReason(plan, BlendFidelityRows.Animation(),
            BlendReasonCodes.AnimationQuaternionSignContinuity);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Converted);
        Assert.StartsWith("4 adjacent-Float32 LINEAR bridge", row.Description, StringComparison.Ordinal);

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal(bridged.Times.ToArray(), times);
        Assert.Equal(bridged.Values.Count, values.Length);
        // A key is negated when an odd number of wraps end at or before it (then flattened as the writer does).
        var signed = bridged.Values
            .Select((value, index) => wraps.Count(wrap => wrap <= index / stride) % 2 == 1 ? -value : value).ToArray();
        var expected = Flattened(curve, bridged.Times, signed, bridged.Interpolation, bridged.SegmentInterpolations,
            token);
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(Bits(expected[index]), Bits(values[index]));
        }

        // The third cycle, between the second and third wraps, is byte-identical to the (flattened) bridged input.
        Assert.True(wraps[2] - wraps[1] >= 2, "The third cycle must hold keys of its own.");
        var unsigned = Flattened(curve, bridged.Times, bridged.Values, bridged.Interpolation,
            bridged.SegmentInterpolations, token);
        for (var index = wraps[1] * stride; index < wraps[2] * stride; index++)
        {
            Assert.Equal(Bits(unsigned[index]), Bits(values[index]));
        }

        foreach (var wrap in wraps)
        {
            Assert.True(
                BlendAnimationQuaternionSigns.Dot(values, (wrap - 1) * stride + offset, wrap * stride + offset) > .99);
        }

        BlendAnimationQuaternionDomain.Require(curve, times, values, bridged.Interpolation,
            bridged.SegmentInterpolations, token);

        var latched = bridged.Values.Select((value, index) => index >= wraps[0] * stride ? -value : value).ToArray();
        var refusal = Assert.Throws<NotSupportedException>(() => BlendAnimationQuaternionDomain.Require(curve, times,
            latched,
            bridged.Interpolation, bridged.SegmentInterpolations, token));
        Assert.Equal(rotor == "linear"
            ? BlendAnimationQuaternionDomain.OrdinaryHemisphereMessage
            : BlendAnimationQuaternionDomain.PolynomialConditioningMessage, refusal.Message);

        AssertOrientationsMatchSource(source, times, values, bridged.Interpolation, bridged.SegmentInterpolations,
            window, 256, token);
    }

    /// <summary>
    ///     Control: the same rotors under a Clamp clock reach -q without wrapping, so no span is an adjacent-Float32 bridge
    ///     with a negative dot product. The continuity step returns the bridged buffer itself, the package holds exactly its
    ///     bytes, and no sign-continuity row is emitted.
    /// </summary>
    /// <param name="rotor">The source interpolation.</param>
    [Theory]
    [InlineData("gamebryo")]
    [InlineData("cubic")]
    [InlineData("linear")]
    public async Task UnwrappedRotorIsByteIdentical(string rotor)
    {
        var token = TestContext.Current.CancellationToken;
        var clip = new SceneAnimation("Idle", [], transformTracks: [Rotor(rotor)],
            clock: new SceneAnimationClock(1, 0, 0, Period, SceneAnimationCycle.Clamp));
        var source = Document(clip);
        var curve = Assert.Single(BlendAnimationCurves.Enumerate(clip));
        var bridged = BlendAnimationCurves.LowerBridged(curve, token);
        Assert.Equal(0, BlendAnimationQuaternionSigns.Count(bridged.Times, bridged.Values, bridged.Interpolation,
            bridged.SegmentInterpolations, token));
        Assert.Same(bridged.Values, BlendAnimationQuaternionSigns.Continue(bridged.Times, bridged.Values,
            bridged.Interpolation,
            bridged.SegmentInterpolations, token));
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.ReasonCode == BlendReasonCodes.AnimationQuaternionSignContinuity);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal(bridged.Times.ToArray(), Read(package, channel, "times"));
        Assert.Equal(
            Flattened(curve, bridged.Times, bridged.Values, bridged.Interpolation, bridged.SegmentInterpolations, token)
                .Select(Bits),
            Read(package, channel, "values").Select(Bits));
    }

    /// <summary>
    ///     The package value stream for an expected buffer before ordinate flattening: the writer flattens every
    ///     Float32-erased cubic ordinate after sign continuity (<see cref="BlendAnimationCurves.LowerNative" />).
    /// </summary>
    /// <param name="curve">The channel, for its width.</param>
    /// <param name="times">The native key times.</param>
    /// <param name="values">The expected values before flattening.</param>
    /// <param name="interpolation">The native policy.</param>
    /// <param name="segments">The native per-span policies.</param>
    /// <param name="token">Cancels the flattening.</param>
    /// <returns>The flattened values.</returns>
    private static float[] Flattened(BlendAnimationCurve curve, IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        return BlendAnimationNativeOrdinates.Flatten(times, values, curve.Width, interpolation, segments, token).Values
            .ToArray();
    }

    /// <summary>
    ///     Only a LINEAR span with no Float32 frame inside it and a negative dot product changes the running sign. The same
    ///     negative dot on a wider LINEAR span (authored raw content Blender does evaluate) or on a STEP span (never
    ///     interpolated), and a positive dot on an adjacent span, leave the buffer untouched and return it as is.
    /// </summary>
    /// <param name="span">The second span's shape.</param>
    /// <param name="changes">Whether the keys from the third on are negated.</param>
    [Theory]
    [InlineData("negative adjacent linear", true)]
    [InlineData("negative wide linear", false)]
    [InlineData("negative adjacent step", false)]
    [InlineData("positive adjacent linear", false)]
    public void OnlyNegativeDotAdjacentLinearSpansChangeSign(string span, bool changes)
    {
        var token = TestContext.Current.CancellationToken;
        var adjacent = span.Contains("adjacent", StringComparison.Ordinal);
        var sign = span.StartsWith("negative", StringComparison.Ordinal) ? -1f : 1f;
        var interpolation = span.EndsWith("step", StringComparison.Ordinal)
            ? SceneInterpolation.Step
            : SceneInterpolation.Linear;
        float[] times = [0, .5f, adjacent ? MathF.BitIncrement(.5f) : .75f, 1];
        float[] values = [0, 0, 0, 1, 0, 0, .6f, .8f, 0, 0, .6f * sign, .8f * sign, 0, 0, .8f * sign, .6f * sign];
        var before = values.ToArray();
        Assert.Equal(adjacent, BlendAnimationQuaternionSigns.Adjacent(times[1], times[2]));
        var result = BlendAnimationQuaternionSigns.Continue(times, values, interpolation, null, token);
        Assert.Equal(changes ? 1 : 0, BlendAnimationQuaternionSigns.Count(times, values, interpolation, null, token));
        if (!changes)
        {
            Assert.Same(values, result);
            return;
        }

        Assert.NotSame(values, result);
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(Bits(index < 8 ? values[index] : -values[index]), Bits(result[index]));
        }

        Assert.Equal(before, values);
    }

    /// <summary>
    ///     In a cubic buffer the bridge is the LINEAR segment policy: the key after it is negated with both tangents, and so
    ///     is every later key. A cubic span after it whose keys have a negative dot product is authored raw content, so it
    ///     does not change the sign again and keeps its sign relation.
    /// </summary>
    [Fact]
    public void CubicBufferNegatesValuesAndBothTangentsAfterTheBridge()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, .5f, MathF.BitIncrement(.5f), 1];
        SceneInterpolation[] segments =
            [SceneInterpolation.CubicSpline, SceneInterpolation.Linear, SceneInterpolation.CubicSpline];
        float[] values =
        [
            0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, -.5f,
            0, 0, 1, -.5f, 0, 0, .6f, .8f, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, -.6f, -.8f, .25f, -.5f, 1, 2,
            .5f, .25f, -1, 3, 0, 0, .8f, .6f, 0, 0, 0, 0
        ];
        var result =
            BlendAnimationQuaternionSigns.Continue(times, values, SceneInterpolation.CubicSpline, segments, token);
        Assert.Equal(1,
            BlendAnimationQuaternionSigns.Count(times, values, SceneInterpolation.CubicSpline, segments, token));
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(Bits(index < 24 ? values[index] : -values[index]), Bits(result[index]));
        }

        Assert.True(BlendAnimationQuaternionSigns.Dot(result, 16, 28) > 0);
        Assert.True(BlendAnimationQuaternionSigns.Dot(result, 28, 40) < 0);
        Assert.Equal(BlendAnimationQuaternionSigns.Dot(values, 28, 40),
            BlendAnimationQuaternionSigns.Dot(result, 28, 40));
    }

    /// <summary>
    ///     Each bridge toggles the running sign: keys 1 and 2, and keys 3 and 4, are the same orientations with opposite signs
    ///     across adjacent-Float32 LINEAR spans, so exactly keys 2 and 3 are negated (both tangents too in the cubic buffer)
    ///     and keys 4 and 5 return to their input bits. Both bridges then have positive dots and the importer's rule accepts
    ///     the result: the ordinary hemisphere rule for the LINEAR buffer, the ComponentPolynomial proof for the cubic buffer
    ///     with LINEAR bridge segments. Controls: the unflipped input (first bridge) and the same buffer with the sign latched
    ///     at the first bridge instead of toggled (second bridge) are both refused with the importer's message.
    /// </summary>
    /// <param name="cubic">Whether the buffer is CUBICSPLINE with LINEAR bridge segments rather than uniform LINEAR.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SuccessiveBridgesToggleTheRunningSign(bool cubic)
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, .5f, MathF.BitIncrement(.5f), .75f, MathF.BitIncrement(.75f), 1];
        float[][] keys =
        [
            [0, 0, 0, 1], [0, 0, .6f, .8f], [0, 0, -.6f, -.8f], [0, 0, -.8f, -.6f], [0, 0, .8f, .6f], [0, 0, .6f, .8f]
        ];
        float[][] incoming =
        [
            [0, 0, 0, 0], [0, .125f, .25f, 0], [0, 0, 0, 0], [-.125f, 0, -.25f, .25f], [0, 0, 0, 0],
            [0, -.125f, -.25f, 0]
        ];
        float[][] outgoing =
        [
            [.125f, 0, .25f, -.125f], [0, 0, 0, 0], [.125f, -.125f, -.25f, .125f], [0, 0, 0, 0],
            [.125f, .125f, -.25f, .25f], [0, 0, 0, 0]
        ];
        var interpolation = cubic ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear;
        var segments = cubic
            ? new[]
            {
                SceneInterpolation.CubicSpline, SceneInterpolation.Linear, SceneInterpolation.CubicSpline,
                SceneInterpolation.Linear,
                SceneInterpolation.CubicSpline
            }
            : null;
        var values = Enumerable.Range(0, times.Length)
            .SelectMany(key => cubic ? incoming[key].Concat(keys[key]).Concat(outgoing[key]) : keys[key]).ToArray();
        var (stride, offset) = Layout(interpolation);
        var before = values.ToArray();
        Assert.True(BlendAnimationQuaternionSigns.Adjacent(times[1], times[2]) &&
                    BlendAnimationQuaternionSigns.Adjacent(times[3], times[4]));

        var result = BlendAnimationQuaternionSigns.Continue(times, values, interpolation, segments, token);

        Assert.Equal(2, BlendAnimationQuaternionSigns.Count(times, values, interpolation, segments, token));
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(Bits(index / stride is 2 or 3 ? -values[index] : values[index]), Bits(result[index]));
        }

        Assert.Equal(before, values);
        Assert.True(BlendAnimationQuaternionSigns.Dot(result, stride + offset, 2 * stride + offset) > 0);
        Assert.True(BlendAnimationQuaternionSigns.Dot(result, 3 * stride + offset, 4 * stride + offset) > 0);
        RequireImporterRule(cubic, times, result, interpolation, segments, token);

        var latched = values.Select((value, index) => index >= 2 * stride ? -value : value).ToArray();
        var message = cubic
            ? BlendAnimationQuaternionDomain.PolynomialConditioningMessage
            : BlendAnimationQuaternionDomain.OrdinaryHemisphereMessage;
        Assert.Equal(message, Assert.Throws<NotSupportedException>(() =>
            RequireImporterRule(cubic, times, values, interpolation, segments, token)).Message);
        Assert.Equal(message, Assert.Throws<NotSupportedException>(() =>
            RequireImporterRule(cubic, times, latched, interpolation, segments, token)).Message);
    }

    /// <summary>
    ///     Sign continuity and its fidelity row cover exactly the channels
    ///     <see cref="BlendAnimationQuaternionSigns.Applies" />
    ///     selects, one predicate for both: every keyed quaternion rotation whatever its source interpolation (a STEP source
    ///     simply never counts a bridge), except Gamebryo Squad, whose native premise already proves a positive dot on every
    ///     LINEAR interval and whose certificate the row would otherwise re-run. Controls: a constant rotation and a keyed
    ///     translation are not selected.
    /// </summary>
    /// <param name="channel">The source track.</param>
    /// <param name="applies">Whether the channel is continued and reported.</param>
    [Theory]
    [InlineData("linear", true)]
    [InlineData("cubic", true)]
    [InlineData("gamebryo", true)]
    [InlineData("step", true)]
    [InlineData("squad", false)]
    [InlineData("constant", false)]
    [InlineData("translation", false)]
    public void ContinuityCoversEveryKeyedRotationExceptSquad(string channel, bool applies)
    {
        var track = channel switch
        {
            "step" => new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 0, -1],
                SceneInterpolation.Step),
            "squad" => BlendGamebryoSquadAdmissionTests.ReceiptTrack(1),
            "constant" => new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
                state: SceneAnimationChannelState.Constant, staticValue: [0, 0, 0, 1]),
            "translation" => new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3]),
            _ => Rotor(channel)
        };
        var curve = Assert.Single(
            BlendAnimationCurves.Enumerate(new SceneAnimation("clip", [], transformTracks: [track])));
        Assert.Equal(channel == "squad", BlendAnimationGamebryoSquadCurves.IsSquad(curve));
        Assert.Equal(applies, BlendAnimationQuaternionSigns.Applies(curve));
    }

    /// <summary>
    ///     Admission reaches the importer's verdicts on the importer's own fixtures (<c>test_numeric_animation.py</c>): raw
    ///     STEP, LINEAR and cubic polynomials with opposing signs are accepted, and a zero crossing, a cubic overshoot above
    ///     eight and knots outside [1/8,8] are refused with the importer's messages. The ordinary rule refuses the same
    ///     negative-dot LINEAR pair the ComponentPolynomial proof accepts, and accepts it once the second key is negated.
    /// </summary>
    /// <param name="fixture">The importer fixture.</param>
    /// <param name="polynomial">Whether the channel declares ComponentPolynomial.</param>
    /// <param name="expected">The importer's refusal message, or null when it imports the channel.</param>
    [Theory]
    [InlineData("step", true, null)]
    [InlineData("linear", true, null)]
    [InlineData("cubic", true, null)]
    [InlineData("zero", true, BlendAnimationQuaternionDomain.PolynomialConditioningMessage)]
    [InlineData("overshoot", true, BlendAnimationQuaternionDomain.PolynomialConditioningMessage)]
    [InlineData("small", true, BlendAnimationQuaternionDomain.PolynomialKnotMessage)]
    [InlineData("large", true, BlendAnimationQuaternionDomain.PolynomialKnotMessage)]
    [InlineData("linear", false, BlendAnimationQuaternionDomain.OrdinaryHemisphereMessage)]
    [InlineData("linear continued", false, null)]
    [InlineData("cubic", false, BlendAnimationQuaternionDomain.OrdinaryCubicMessage)]
    [InlineData("small", false, BlendAnimationQuaternionDomain.OrdinaryKnotMessage)]
    public void AdmissionMatchesTheImporterOnItsFixtures(string fixture, bool polynomial, string? expected)
    {
        var token = TestContext.Current.CancellationToken;
        var (interpolation, times, values) = Fixture(fixture);
        var curve = polynomial
            ? new BlendAnimationCurve("transform-tracks", 0, 0, "Rotation", 0, 4, times, values,
                SceneInterpolation.CubicSpline, SceneAnimationChannelState.Keyed, null, null, null, null)
            : new BlendAnimationCurve("transform-tracks", 0, 0, "Rotation", 0, 4, times, values,
                SceneInterpolation.Linear, SceneAnimationChannelState.Keyed, null, null, null, null);
        Assert.Equal(polynomial, BlendAnimationQuaternionCurves.IsComponentPolynomial(curve));
        if (expected is null)
        {
            BlendAnimationQuaternionDomain.Require(curve, times, values, interpolation, null, token);
            return;
        }

        var error = Assert.Throws<NotSupportedException>(() =>
            BlendAnimationQuaternionDomain.Require(curve, times, values, interpolation, null, token));
        Assert.Equal(expected, error.Message);
    }

    /// <summary>
    ///     The C# mirror's proof budget, depth limit and six refusal messages are the importer's own: each constant equals
    ///     the value <c>import_model.py</c> assigns, and each message appears there as a complete <c>PackageError</c> string
    ///     literal, so an importer change fails here instead of drifting silently. Control: each message cut short by its
    ///     final character is not such a literal, so the match is anchored at both ends rather than accepting a prefix.
    /// </summary>
    [Fact]
    public void DomainMirrorUsesTheImportersConstantsAndMessages()
    {
        var scripts = BlendTestPaths.ImporterSources();
        Assert.SkipWhen(scripts.Count == 0,
            "import_model.py is neither in the build output nor in the sources.");
        var text = string.Join(Environment.NewLine, scripts.Select(File.ReadAllText));
        Assert.Equal(BlendAnimationQuaternionDomain.MaximumProofNodes,
            PythonInteger(text, "ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES"));
        Assert.Equal(BlendAnimationQuaternionDomain.MaximumProofDepth,
            PythonInteger(text, "ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH"));
        string[] messages =
        [
            BlendAnimationQuaternionDomain.PolynomialKnotMessage, BlendAnimationQuaternionDomain.PolynomialWorkMessage,
            BlendAnimationQuaternionDomain.PolynomialConditioningMessage,
            BlendAnimationQuaternionDomain.OrdinaryCubicMessage,
            BlendAnimationQuaternionDomain.OrdinaryKnotMessage, BlendAnimationQuaternionDomain.OrdinaryHemisphereMessage
        ];
        Assert.Equal(messages.Length, messages.Distinct(StringComparer.Ordinal).Count());
        foreach (var message in messages)
        {
            Assert.Contains("PackageError(\"" + message + "\")", text, StringComparison.Ordinal);
            Assert.DoesNotContain("PackageError(\"" + message[..^1] + "\")", text, StringComparison.Ordinal);
        }
    }

    /// <summary>Returns one of the importer's own quaternion fixtures from <c>test_numeric_animation.py</c>, key times (0, 1).</summary>
    /// <param name="fixture">The fixture name.</param>
    /// <returns>The packaged interpolation, times and values.</returns>
    private static (SceneInterpolation Interpolation, float[] Times, float[] Values) Fixture(string fixture)
    {
        switch (fixture)
        {
            case "step":
                return (SceneInterpolation.Step, new float[] { 0, 1 }, new float[] { 2, 0, 0, 0, -1, 0, 0, 0 });
            case "linear":
                return (SceneInterpolation.Linear, new float[] { 0, 1 }, new[] { 1, 0, 0, 1, -1, 0, 0, .5f });
            case "linear continued":
                return (SceneInterpolation.Linear, new float[] { 0, 1 }, new[] { 1, 0, 0, 1, 1, 0, 0, -.5f });
            case "cubic":
                return (SceneInterpolation.CubicSpline, new float[] { 0, 1 },
                    new[] { 0, 0, 0, 0, 1, 0, 0, 1, 0, 6, 0, -4.5f, 0, -6, 0, 4.5f, -1, 0, 0, 1, 0, 0, 0, 0 });
            case "zero":
                return (SceneInterpolation.CubicSpline, new float[] { 0, 1 },
                    new float[] { 0, 0, 0, 0, 1, 0, 0, 0, -2, 0, 0, 0, -2, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0 });
            case "overshoot":
                return (SceneInterpolation.CubicSpline, new float[] { 0, 1 },
                    new float[] { 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 36, 0, 0, 0, -36, 0, 0, 0, 1, 0, 0, 0, 0 });
            case "small":
                return (SceneInterpolation.Step, new float[] { 0 }, new[] { 0, 0, 0, .0625f });
            case "large":
                return (SceneInterpolation.Step, new float[] { 0 }, new float[] { 0, 0, 0, 9 });
            default:
                throw new ArgumentOutOfRangeException(nameof(fixture));
        }
    }

    /// <summary>Builds a rotor turning one full circle about +Z per <see cref="Period" />, ending at -q.</summary>
    /// <param name="rotor">
    ///     gamebryo: the exact vertibirdrrevac01.nif LeftProp keys; cubic: the same orientations with exact
    ///     circle tangents; linear: the same orientations under ordinary shortest-path LINEAR interpolation.
    /// </param>
    private static SceneTransformTrack Rotor(string rotor)
    {
        float[] times = [0, .06666667f, .13333334f, .2f, Period];
        if (rotor == "gamebryo")
        {
            return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times,
                [
                    0, 0, 8.742278e-08f, 1, 0, 0, .7071068f, .7071067f, 0, 0, 1, -8.42937e-08f, 0, 0, .7071067f,
                    -.7071068f,
                    0, 0, -8.42937e-08f, -1
                ],
                SceneInterpolation.GamebryoCounterWarpedNlerp);
        }

        var keys = Enumerable.Range(0, times.Length)
            .Select(key => Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, key * MathF.PI / 2)))
            .ToArray();
        if (rotor == "linear")
        {
            return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times,
                keys.SelectMany(key => new[] { key.X, key.Y, key.Z, key.W }));
        }

        // d/dt (0, 0, sin(theta/2), cos(theta/2)) with theta = 2 pi t / Period.
        var rate = MathF.PI / Period;
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, keys.SelectMany(key =>
        {
            var tangent = new[] { 0f, 0f, rate * key.W, -rate * key.Z };
            return tangent.Concat(new[] { key.X, key.Y, key.Z, key.W }).Concat(tangent);
        }), SceneInterpolation.CubicSpline);
    }

    /// <summary>
    ///     Runs the importer rule the package declares: the ComponentPolynomial proof for a cubic buffer, the ordinary
    ///     rule for a LINEAR one.
    /// </summary>
    private static void RequireImporterRule(bool polynomial, float[] times, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        if (polynomial)
        {
            BlendAnimationQuaternionDomain.RequirePolynomial(times, values, interpolation, segments, token);
        }
        else
        {
            BlendAnimationQuaternionDomain.RequireOrdinary(times, values, interpolation, segments, token);
        }
    }

    /// <summary>Reads one module-level integer assignment from the importer, requiring exactly one definition.</summary>
    private static int PythonInteger(string text, string name)
    {
        var digits = Assert.Single(Regex
            .Matches(text, "^" + name + @" = ([0-9_]+)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant)
            .Select(match => match.Groups[1].Value));
        return int.Parse(digits.Replace("_", "", StringComparison.Ordinal), NumberStyles.None,
            CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Checks every packaged orientation against the source pose at an even grid over the window and at each key
    ///     time and its Float32 neighbors, both keys of every wrap included.
    /// </summary>
    private static void AssertOrientationsMatchSource(ModelDocument source, float[] times, float[] values,
        SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segments, float window, int divisions,
        CancellationToken token)
    {
        var output = new SceneLoweredCurve(times, values, 4, interpolation, false, segments);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = Enumerable.Range(0, divisions + 1).Select(index => window * index / divisions)
            .Concat(times.SelectMany(time => new[] { MathF.BitDecrement(time), time, MathF.BitIncrement(time) }))
            .Where(time => time >= 0 && time <= window);
        var sampled = new double[4];
        foreach (var time in samples)
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            Assert.True(Matrix4x4.Decompose(pose.LocalMatrices.Span[0], out _, out var expected, out _));
            output.Value(time, false, sampled);
            Assert.InRange(BlendQuaternionPolynomialTests.AngleDegrees(expected,
                new Quaternion((float)sampled[0], (float)sampled[1], (float)sampled[2], (float)sampled[3])), 0, .1);
        }
    }

    /// <summary>Uses identity rest TRS so the pose evaluator's local rotation is the animated orientation itself.</summary>
    private static ModelDocument Document(SceneAnimation clip)
    {
        return BlendTestDocuments.Single(animations: [clip],
            nodes: [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Returns the per-key component count and the value slot's offset for a lowered layout.</summary>
    private static (int Stride, int Offset) Layout(SceneInterpolation interpolation)
    {
        return interpolation == SceneInterpolation.CubicSpline ? (12, 4) : (4, 0);
    }

    /// <summary>Returns one interval's lowered policy.</summary>
    private static SceneInterpolation Policy(SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, int key)
    {
        return segments is null ? interpolation : segments[key];
    }

    /// <summary>Compares Float32 values by their exact encoding, so a negated zero is distinguished from zero.</summary>
    private static int Bits(float value)
    {
        return BitConverter.SingleToInt32Bits(value);
    }

    /// <summary>Reads a serialized Float32 stream independently of the writer.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }
}
