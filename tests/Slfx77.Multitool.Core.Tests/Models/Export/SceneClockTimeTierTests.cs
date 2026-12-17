// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks the visual time tier: inexact clock spans within the tier become one smooth affine retime instead of
///     exact held steps, with their time error and induced value error reported, while perceptible staircases, exact-only
///     policies and channels that bisection certifies within the allowance keep today's behavior.
/// </summary>
/// <remarks>
///     Expected verdicts, piece counts and bounds were first predicted with the read-only Python port of this
///     change (TestOutput/owner-rulings-20260927/clock-partb/validation: citadel_phase.txt and test_cases.txt).
/// </remarks>
public sealed class SceneClockTimeTierTests
{
    /// <summary>
    ///     The largest whole-segment derivative hull of morph target 4, 2.3543 per second (segment [5.93, 7.27]),
    ///     rounded up: every clock-induced value bound of that channel is at most this speed times its time error.
    /// </summary>
    private const double TargetFourHull = 2.36;

    /// <summary>citadelflag01.nif (gate sample 0049), clip Idle, morph target 4: fourteen Hermite key times.</summary>
    private static readonly float[] TargetFourTimes =
    [
        0, .53333336f, 1, 1.5f, 2.6333334f, 3.1666667f, 3.8333335f, 4.5333333f, 5.2333336f, 5.9333334f, 7.266667f,
        7.9333334f, 8.433333f, 9
    ];

    /// <summary>The same target's Hermite incoming, value and outgoing triples, as the dump stores them.</summary>
    private static readonly float[] TargetFourHermite =
    [
        0, 0, .72857153f, -.04857144f, .34f, -.042500004f, -.17586204f, 0, -.18842363f, .06212485f, 0, .14081635f,
        -.5175001f, .45999998f, -.24352932f, -.25555545f, 0, -.31944445f, 0, 0, 0, .32f, 0, .32000017f, 0, .64f, 0,
        -.3039998f, 0, -.5790476f, -.64000005f, .64f, -.32000002f, -.2742857f, 0, -.20571429f, .20571429f, 0, 0, 0, 0, 0
    ];

    /// <summary>citadelflag01.nif morph target 1: eight Hermite key times.</summary>
    private static readonly float[] TargetOneTimes = [0, 1, 1.5f, 2.0333333f, 2.6333334f, 4.5333333f, 5.2333336f, 9];

    /// <summary>Morph target 1's Hermite triples.</summary>
    private static readonly float[] TargetOneHermite =
    [
        0, 0, -.8666667f, .8666667f, 0, .43333334f, .1953125f, .65f, .20833331f, -.3062288f, .341f, -.3445075f,
        -.25916007f,
        0, -.8206732f, .9719229f, 0, .3580771f, .39973703f, .48999998f, 2.1509647f, -3.0761104f, .027427267f,
        -.027222581f
    ];

    /// <summary>The tier is the owner's 2^-11 s, and a policy with it keeps every value field of the policy without it.</summary>
    [Fact]
    public void WithVisualTimeCopiesThePolicyAndValidatesTheTime()
    {
        Assert.Equal(1d / 2048, SceneClockPrecision.ImperceptibleTimeSeconds);
        var policy = new SceneClockPrecision(.5, "domain", "unit", 3, true, false, .25);
        var tiered = policy.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        Assert.Null(policy.VisualTimeSeconds);
        Assert.Equal(SceneClockPrecision.ImperceptibleTimeSeconds, tiered.VisualTimeSeconds);
        Assert.NotSame(policy, tiered);
        Assert.Equal(
            (policy.Maximum, policy.Domain, policy.Unit, policy.Factor, policy.Normalized, policy.RequireExact,
                policy.PriorError),
            (tiered.Maximum, tiered.Domain, tiered.Unit, tiered.Factor, tiered.Normalized, tiered.RequireExact,
                tiered.PriorError));
        Assert.Equal(0, policy.WithVisualTime(0).VisualTimeSeconds);
        foreach (var invalid in new[] { -double.Epsilon, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => policy.WithVisualTime(invalid));
        }
    }

    /// <summary>The design's phase 0.1 case: citadelflag01's target 4 under an inexact <c>Loop(1, 0.1, 0, 9)</c>.</summary>
    /// <remarks>
    ///     Part A cannot certify this clock, and on the segments near 5-8 s the derivative hull times one Float32
    ///     spacing exceeds the 1e-6 allowance, so exact reproduction needs millions of held steps and refuses (as it does
    ///     without a tier and with a tier of zero, the control). With the 2^-11 s tier the channel is drawn as affine spans
    ///     only (the port predicts 76 pieces, 50 of them tier spans), every tier span lies in [4, 8) s where one Float32
    ///     spacing is 2^-21 s, and the reported value error is that time error times the hull. The dense comparison
    ///     against the source sampled at the engine's rounded clock must stay within the reported bound plus key placement
    ///     and storage; the same comparison against the clock with its phase dropped must fail, so it can discriminate.
    /// </remarks>
    [Fact]
    public void InexactPhaseLoopIsDrawnAsAffineSpansWithinTheTier()
    {
        var (times, values, precision) = Lowered(TargetFourTimes, TargetFourHermite);
        var clock = new SceneAnimationClock(1, .1f, 0, 9, SceneAnimationCycle.Loop);
        var refused = Assert.Throws<NotSupportedException>(() => Retime(times, values, clock, precision));
        Assert.Equal(SceneClockMap.RoundingBudgetMessage, refused.Message);
        var zero = Assert.Throws<NotSupportedException>(() =>
            Retime(times, values, clock, precision.WithVisualTime(0)));
        Assert.Equal(SceneClockMap.RoundingBudgetMessage, zero.Message);

        var result = Retime(times, values, clock,
            precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds));
        var tier = result.TimeTier;
        Assert.True(tier.Used);
        Assert.InRange(tier.Spans, 1, 200);
        Assert.Equal(SceneClockPrecision.ImperceptibleTimeSeconds, tier.TimeBoundSeconds);
        var spacing = Math.ScaleB(1, -21);
        Assert.InRange(tier.TimeErrorSeconds, spacing, spacing * (1 + 1e-6));
        Assert.False(precision.Admits(tier.ValueError), "the tier is used only where the allowance cannot be met");
        Assert.InRange(tier.ValueError, 0, TargetFourHull * tier.TimeErrorSeconds * precision.Factor);
        Assert.InRange(tier.ValueBound, tier.ValueError, TargetFourHull * tier.TimeBoundSeconds * precision.Factor);
        Assert.True(precision.Admits(result.ValueError));
        Assert.InRange(result.Times.Length, times.Length, 2_000);

        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.CubicSpline, false);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false);
        var reported = Math.Max(result.ValueError, tier.ValueError) / precision.Factor;
        var phaseDropped = new SceneAnimationClock(1, 0, 0, 9, SceneAnimationCycle.Loop);
        var dropped = 0d;
        foreach (var time in Instants(9))
        {
            // Key placement moves an emitted key by its stated output Float32 steps (at least the rounding of its time)
            // along a curve no faster than the hull, reshaping at most 1.25 times that; storage rounds each value once.
            var slack = 1.25 * TargetFourHull * Math.Max(1, result.ErrorUlp) * Ulp(9) + 4 * Ulp(1);
            var actual = Sample(output, time);
            Assert.InRange(Math.Abs(actual - Sample(source, clock.Map(time))), 0, reported + slack);
            dropped = Math.Max(dropped, Math.Abs(actual - Sample(source, phaseDropped.Map(time))) / (reported + slack));
        }

        Assert.True(dropped > 1000, "the comparison must fail for a clock without its phase");
    }

    /// <summary>A channel that bisection certifies within the allowance is never replaced by the coarser tier.</summary>
    /// <remarks>
    ///     Target 1 of the same file under the same inexact clock needs a few narrower spans (the port gives 4) to
    ///     meet the 1e-6 allowance, with a value error of about 9.7e-7. A tier consulted before bisection would admit the
    ///     first wide span instead at about 2.5e-6 and report a time approximation; this pins that it does not: the keys,
    ///     the value error and the empty tier are identical with and without it.
    /// </remarks>
    [Fact]
    public void ChannelCertifiedWithinTheAllowanceIsNotReplacedByTheTier()
    {
        var (times, values, precision) = Lowered(TargetOneTimes, TargetOneHermite);
        var clock = new SceneAnimationClock(1, .1f, 0, 9, SceneAnimationCycle.Loop);
        var plain = Retime(times, values, clock, precision);
        var tiered = Retime(times, values, clock,
            precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds));
        Assert.False(plain.TimeTier.Used);
        Assert.False(tiered.TimeTier.Used);
        Assert.Equal(0, tiered.TimeTier.TimeErrorSeconds);
        Assert.InRange(plain.ValueError, 5e-7, 1e-6);
        Assert.Equal(plain.ValueError, tiered.ValueError);
        Assert.Equal(plain.Times, tiered.Times);
        Assert.Equal(plain.Values, tiered.Values);
    }

    /// <summary>Held steps that fit the key budget are replaced too, and a zero tier reproduces them bit for bit.</summary>
    /// <remarks>
    ///     A LINEAR x = 1000 s ramp under clip <c>Loop(1, 0.1, 0, 1)</c> over 1e-4 s: the clip rounds its output to
    ///     the 2^-27 s spacing of [0.0625, 0.125), which at 1000 per second is 7.45e-6 against a 1e-6 allowance. Without a
    ///     tier (and with a zero tier, the control) every distinct Float32 clip value becomes a held step: about 13,700, well
    ///     inside the budget. The 2^-11 s tier keeps the whole window as one affine span, because it lies in one source-key
    ///     segment and one Float32 spacing, so no narrower span could meet the allowance either.
    /// </remarks>
    [Fact]
    public void HeldStepsThatFitTheBudgetAreReplacedByOneAffineSpan()
    {
        float[] times = [0, 1];
        float[] values = [0, 1000];
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var precision = new SceneClockPrecision(.000001, "clock component", "component", 1, false, false);
        var exact = Ramp(times, values, clock, precision);
        var zero = Ramp(times, values, clock, precision.WithVisualTime(0));
        var tiered = Ramp(times, values, clock, precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds));

        Assert.False(exact.TimeTier.Used);
        Assert.True(exact.Times.Length > 10_000, "the held steps fit the budget without a tier");
        Assert.False(zero.TimeTier.Used);
        Assert.Equal(exact.Times, zero.Times);
        Assert.Equal(exact.Values, zero.Values);

        var tier = tiered.TimeTier;
        Assert.True(tier.Used);
        Assert.Equal(1, tier.Spans);
        Assert.InRange(tiered.Times.Length, 2, 4);
        var spacing = Math.ScaleB(1, -27);
        Assert.InRange(tier.TimeErrorSeconds, spacing, spacing * (1 + 1e-6));
        Assert.InRange(tier.ValueError, 1000 * spacing, 1000 * spacing * (1 + 1e-6));
        Assert.InRange(tier.ValueBound, 1000 * tier.TimeBoundSeconds, 1000 * tier.TimeBoundSeconds * (1 + 1e-6));
        Assert.Equal(0, tiered.ValueError);
        var output = new SceneLoweredCurve(tiered.Times, tiered.Values, 1, tiered.Interpolation, false);
        foreach (var time in new[] { 0f, 2.5e-5f, 5e-5f, 7.5e-5f, 1e-4f })
        {
            Assert.InRange(Math.Abs(Sample(output, time) - 1000d * clock.Map(time)), 0, tier.ValueError + 4 * Ulp(101));
        }
    }

    /// <summary>An exact-only policy never uses the tier: its clock may add no value error at all.</summary>
    [Fact]
    public void ExactOnlyPolicyKeepsItsHeldSteps()
    {
        float[] times = [0, 1];
        float[] values = [0, 1000];
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var precision = new SceneClockPrecision(.000001, "clock component", "component", 1, false, true);
        var plain = Ramp(times, values, clock, precision);
        var tiered = Ramp(times, values, clock, precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds));
        Assert.False(tiered.TimeTier.Used);
        Assert.True(tiered.Times.Length > 10_000);
        Assert.Equal(plain.Times, tiered.Times);
        Assert.Equal(plain.Values, tiered.Values);
    }

    /// <summary>A perceptible staircase keeps its exact held steps; only the tier's time bound keeps it.</summary>
    /// <remarks>
    ///     The foundation's instants (`74dbe96`): clip <c>Clamp(1, 2^24, 2^24, 2^24 + 4)</c> feeding track
    ///     <c>Clamp(1, -2^24, 0, 4)</c> make x = 0 at t = 0.5 and x = 2 at t = 1.5, steps of two seconds whose certified time
    ///     error is about 1 s. With the 2^-11 s tier the keys are the same as without it. Control: a tier of 4 s, far beyond
    ///     perception, would admit the staircase as a smooth line and lose those steps, so it is the time bound that keeps
    ///     them.
    /// </remarks>
    [Fact]
    public void PerceptibleStaircaseKeepsItsExactHeldSteps()
    {
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var precision = new SceneClockPrecision(.000001, "clock component", "ratio", 1, false, false);
        var token = TestContext.Current.CancellationToken;

        // <summary>Retimes the two-key ramp through the captured large-offset outer and inner clocks under the supplied precision policy.</summary>
        // <param name="policy">The exact or time-tier policy to compare on the same staircase fixture.</param>
        // <returns>The retimed keys, interpolation and value/time error evidence.</returns>
        (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
            SceneClockTimeTier TimeTier) Staircase(SceneClockPrecision policy)
        {
            return SceneClockConversion.RetimeKeysWithEvidence([0, 4], [0, 4], 1, SceneInterpolation.Linear, false,
                false, false,
                outer, inner, (4, false, true), policy, token);
        }

        var plain = Staircase(precision);
        var tiered = Staircase(precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds));
        Assert.False(tiered.TimeTier.Used);
        Assert.Equal(plain.Times, tiered.Times);
        Assert.Equal(plain.Values, tiered.Values);
        var output = new SceneLoweredCurve(tiered.Times, tiered.Values, 1, tiered.Interpolation, false);
        Assert.Equal(0, Sample(output, .5f));
        Assert.Equal(2, Sample(output, 1.5f));

        var loose = Staircase(precision.WithVisualTime(4));
        Assert.True(loose.TimeTier.Used);
        Assert.InRange(loose.TimeTier.TimeErrorSeconds, SceneClockPrecision.ImperceptibleTimeSeconds, 4);
        var smooth = new SceneLoweredCurve(loose.Times, loose.Values, 1, loose.Interpolation, false);
        Assert.NotEqual(0, Sample(smooth, .5f));
    }

    /// <summary>A shallow nonconstant curve retains perceptible clock steps even when their value error fits the allowance.</summary>
    /// <remarks>
    ///     The clock near 32768 s rounds to 1/256 s source steps, whose half-step exceeds the 2^-11 s tier. The
    ///     ramp moves only 1e-6 units per source second, so ordinary value-only admission permits a smooth result. That
    ///     untiered result is a discriminating control; a zero tier preserves it while the positive tier preserves the steps.
    /// </remarks>
    [Fact]
    public void AboveThresholdShallowRampRetainsClockSteps()
    {
        float[] times = [32768, 32772];
        float[] values = [0, .000004f];
        var clock = new SceneAnimationClock(1, 32768, 32768, 32772, SceneAnimationCycle.Clamp);
        var precision = new SceneClockPrecision(.000001, "clock component", "component", 1, false, false);
        var token = TestContext.Current.CancellationToken;
        var plain = SceneClockConversion.RetimeKeysWithEvidence(times, values, 1, SceneInterpolation.Linear,
            false, false, false, clock, null, (4, false, true), precision, token, 8192);
        var zero = SceneClockConversion.RetimeKeysWithEvidence(times, values, 1, SceneInterpolation.Linear,
            false, false, false, clock, null, (4, false, true), precision.WithVisualTime(0), token, 8192);
        var tiered = SceneClockConversion.RetimeKeysWithEvidence(times, values, 1, SceneInterpolation.Linear,
            false, false, false, clock, null, (4, false, true),
            precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds), token, 8192);

        Assert.Equal(plain.Times, zero.Times);
        Assert.Equal(plain.Values, zero.Values);
        Assert.True(precision.Admits(plain.ValueError));
        Assert.False(tiered.TimeTier.Used);
        Assert.True(tiered.Times.Length > plain.Times.Length);
        var source = new SceneLoweredCurve(times, values, 1, SceneInterpolation.Linear, false);
        var smooth = new SceneLoweredCurve(plain.Times, plain.Values, 1, plain.Interpolation, false);
        var held = new SceneLoweredCurve(tiered.Times, tiered.Values, 1, tiered.Interpolation, false);
        Assert.True(Math.Abs(Sample(smooth, .001f) - Sample(source, clock.Map(.001f))) > 1e-12);
        foreach (var instant in new[] { .001f, .003f, .005f, .009f, .5001f, 1.001f, 3.999f })
        {
            Assert.InRange(Math.Abs(Sample(held, instant) - Sample(source, clock.Map(instant))), 0, 1e-12);
        }
    }

    /// <summary>Constant values do not consume held-step budgets for clocks above the positive time threshold.</summary>
    /// <param name="interpolation">The constant curve's layout, with zero active tangents for cubic keys.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public void AboveThresholdConstantCurveRemainsCompact(SceneInterpolation interpolation)
    {
        float[] values = interpolation == SceneInterpolation.CubicSpline ? [0, 3, 0, 0, 3, 0] : [3, 3];
        var clock = new SceneAnimationClock(1, 32768, 32768, 32772, SceneAnimationCycle.Clamp);
        var precision = new SceneClockPrecision(.000001, "clock component", "component", 1, false, false)
            .WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        var result = SceneClockConversion.RetimeKeysWithEvidence([32768, 32772], values, 1, interpolation,
            false, false, false, clock, null, (4, false, true), precision, TestContext.Current.CancellationToken,
            4);

        Assert.False(result.TimeTier.Used);
        Assert.InRange(result.Times.Length, 1, 3);
        var output = new SceneLoweredCurve(result.Times, result.Values, 1, result.Interpolation, false);
        foreach (var instant in new[] { 0f, .001f, .5f, 1.001f, 4f })
        {
            Assert.Equal(3, Sample(output, instant));
        }
    }

    /// <summary>A tier cannot bypass key or numeric-byte limits, cancellation, or borrowed-source ownership.</summary>
    [Fact]
    public void TierPreservesBudgetCancellationAndSourceOwnership()
    {
        float[] times = [0, 1];
        float[] values = [0, 1000];
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var precision = new SceneClockPrecision(.000001, "clock component", "component", 1, false, false)
            .WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeysWithEvidence(times, values, 1,
            SceneInterpolation.Linear, false, false, false, clock, null, (1e-4, false, true), precision, token,
            2));
        Assert.Throws<NotSupportedException>(() => SceneClockConversion.RetimeKeysWithEvidence(times, values, 1,
            SceneInterpolation.Linear, false, false, false, clock, null, (1e-4, false, true), precision, token,
            maximumNumericBytes: 8));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneClockConversion.RetimeKeysWithEvidence(times, values, 1,
            SceneInterpolation.Linear, false, false, false, clock, null, (1e-4, false, true), precision,
            canceled.Token));
        Assert.Equal([0f, 1], times);
        Assert.Equal([0f, 1000], values);
    }

    /// <summary>The established tuple arities and map delegate remain source-compatible and include the tier's value error.</summary>
    [Fact]
    public void LegacyTupleSignaturesRetainCompleteValueError()
    {
        float[] times = [0, 1];
        float[] values = [0, 1000];
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var precision = new SceneClockPrecision(.000001, "clock component", "component", 1, false, false)
            .WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        var token = TestContext.Current.CancellationToken;
        var evidence = Ramp(times, values, clock, precision);
        Assert.True(evidence.TimeTier.Used);
        var legacy =
            SceneClockConversion.RetimeKeys(times, values, 1, SceneInterpolation.Linear, false, false, false,
                clock, null, (1e-4, false, true), precision, token);
        var segmented =
            SceneClockConversion.RetimeSegments(times, values, 1, SceneInterpolation.Linear, null, false, false, false,
                clock, null, (1e-4, false, true), precision, token);
        Assert.Equal(evidence.Times, legacy.Times);
        Assert.Equal(evidence.Values, legacy.Values);
        Assert.Equal(Math.Max(evidence.ValueError, evidence.TimeTier.ValueError), legacy.ValueError);
        Assert.Equal(legacy.Times, segmented.Times);
        Assert.Equal(legacy.Values, segmented.Values);
        Assert.Equal(legacy.ValueError, segmented.ValueError);
        Func<SceneAnimationClock?, SceneAnimationClock?, double, int, CancellationToken,
            Func<double, double, double, bool>?, bool, List<SceneClockPiece>> enumerate = SceneClockMap.Enumerate;
        Assert.Single(enumerate(clock, null, 1e-4, 4, token, null, false));
    }

    /// <summary>At the held-step floor the second callback replaces exact held steps with the certified affine span.</summary>
    /// <remarks>
    ///     Clip <c>Loop(1, 0.1, 0, 1)</c> over 1e-4 s with an admission that accepts only zero error: every span
    ///     bisects to the floor. Without the floor callback, and with one that refuses (the control), the window becomes the
    ///     same held steps (the port gives 13,678). With one that accepts, every piece is affine (the port gives 256), each
    ///     came through the floor callback, and every time error it saw is one Float32 spacing of the clip output.
    /// </remarks>
    [Fact]
    public void FloorCallbackReplacesHeldStepsWithTheCertifiedSpan()
    {
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var token = TestContext.Current.CancellationToken;
        const double window = 1e-4;
        Func<double, double, double, bool> exactOnly = (_, _, error) => error <= 0;
        var held = SceneClockMap.Enumerate(clock, null, window, 65_536, token, exactOnly);
        var refused = SceneClockMap.Enumerate(clock, null, window, 65_536, exactOnly, false,
            (_, _, _) => false, token);
        var calls = 0;
        var largest = 0d;
        var affine = SceneClockMap.Enumerate(clock, null, window, 65_536, exactOnly, false, (_, _, error) =>
        {
            calls++;
            largest = Math.Max(largest, error);
            return true;
        }, token);

        Assert.Contains(held, piece => piece.Slope <= 0);
        Assert.True(held.Count > 10_000);
        Assert.Equal(held, refused);
        Assert.DoesNotContain(affine, piece => piece.Slope <= 0);
        Assert.InRange(affine.Count, 2, 1_024);
        Assert.Equal(affine.Count, calls);
        Assert.InRange(largest, Math.ScaleB(1, -27), Math.ScaleB(1, -27) * (1 + 1e-6));
        Assert.Equal(0, affine[0].OutputStart);
        Assert.Equal(window, affine[^1].OutputStop);
        for (var index = 1; index < affine.Count; index++)
        {
            Assert.Equal(affine[index - 1].OutputStop, affine[index].OutputStart);
        }
    }

    /// <summary>
    ///     Lowers raw Hermite keys to per-second cubic tuples with the Blender writer's precision policy: a 1e-6
    ///     ratio over max(1, key magnitude) and the certified tangent conversion as its prior.
    /// </summary>
    private static (float[] Times, float[] Values, SceneClockPrecision Precision) Lowered(float[] times,
        float[] hermite)
    {
        var token = TestContext.Current.CancellationToken;
        var lowered =
            SceneSourceCurveConversion.Lower(times, hermite, 1, SceneInterpolation.Hermite, null, null, token);
        Assert.True(SceneSourceTangentBounds.TryError(times, hermite, 1, SceneInterpolation.Hermite, null, null, false,
            out var error, out _, token));
        // Every key value lies within [-1, 1], so the denominator max(1, |value|) is 1.
        var factor = Math.BitIncrement(1.0);
        var prior = error > 0 ? Math.BitIncrement(error * factor) : 0;
        return (times, lowered.Values,
            new SceneClockPrecision(.000001, "morph weight", "ratio", factor, false, false, prior));
    }

    /// <summary>Retimes one cubic scalar over the 9 s window within a 16,384-key budget, which the held steps exceed.</summary>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneClockTimeTier TimeTier) Retime(float[] times, float[] values, SceneAnimationClock clock,
            SceneClockPrecision precision)
    {
        return SceneClockConversion.RetimeKeysWithEvidence(times, values, 1, SceneInterpolation.CubicSpline, false,
            false, false, clock, null,
            (9, true, true), precision, TestContext.Current.CancellationToken, 16_384);
    }

    /// <summary>Retimes the LINEAR ramp over 1e-4 s under the clip clock.</summary>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneClockTimeTier TimeTier) Ramp(float[] times, float[] values, SceneAnimationClock clock,
            SceneClockPrecision precision)
    {
        return SceneClockConversion.RetimeKeysWithEvidence(times, values, 1, SceneInterpolation.Linear, false, false,
            false, clock, null,
            (1e-4, false, true), precision, TestContext.Current.CancellationToken);
    }

    /// <summary>Every 1/256 s instant of [0, end) with its nonnegative Float32 neighbours.</summary>
    private static IEnumerable<float> Instants(int end)
    {
        for (var step = 0; step < end * 256; step++)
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

    /// <summary>The Float32 spacing above a magnitude.</summary>
    private static double Ulp(double magnitude)
    {
        var value = (float)Math.Abs(magnitude);
        return (double)MathF.BitIncrement(value) - value;
    }

    /// <summary>Evaluates one scalar lowered curve at a source instant.</summary>
    private static double Sample(SceneLoweredCurve curve, double seconds)
    {
        var value = new double[1];
        curve.Value(seconds, false, value);
        return value[0];
    }
}
