// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks clock-value fidelity reporting and independent aggregate conversion budgets.</summary>
public sealed class ModelGltfClockPolicyTests
{
    /// <summary>Ordinary fractional clocks retain an admitted value approximation independently of output-key time error.</summary>
    /// <param name="composed">Whether a fractional clip clock runs before the track clock.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FractionalClocksReportSeparateValueAndKeyTimeBounds(bool composed)
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation,
            [0, 2], [0, 0, 0, 0.1f, 0, 0],
            clock: new SceneAnimationClock(0.7f, 0.1f, 0, 2, SceneAnimationCycle.Clamp));
        var clip = new SceneAnimation("fractional clocks", [], transformTracks: [track],
            clock: composed ? new SceneAnimationClock(0.6f, 0.2f, 0, 2, SceneAnimationCycle.Clamp) : null);
        var limitations = new List<string>();

        var rows = ModelGltfClockLowering.Plan(clip, 0, new ModelGltfSplineBudget(), limitations,
            TestContext.Current.CancellationToken, 2).ToArray();

        Assert.Empty(limitations);
        Assert.DoesNotContain(rows, row => row.Outcome == ModelFidelityOutcome.Degraded);
        var value = Assert.Single(rows, row => row.FeatureId == "animation/transform-tracks/0/clock/value");
        Assert.Equal(ModelFidelityOutcome.Approximated, value.Outcome);
        Assert.Equal("animation.clock-value-bounded", value.ReasonCode);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), value.Target);
        var valueBounds = Assert.IsType<ModelFidelityBounds>(value.Bounds);
        Assert.Equal("meters", valueBounds.Unit);
        Assert.True(valueBounds.IsWithinLimit);
        Assert.InRange(valueBounds.MaximumError, double.Epsilon, 0.0005);
        Assert.InRange(Assert.IsType<double>(valueBounds.ObservedError), double.Epsilon, valueBounds.MaximumError);

        var keyTime = Assert.Single(rows, row => row.FeatureId == "animation/transform-tracks/0/clock");
        var timeBounds = Assert.IsType<ModelFidelityBounds>(keyTime.Bounds);
        Assert.Equal("ulp", timeBounds.Unit);
        Assert.InRange(timeBounds.MaximumError, double.Epsilon, 2);
        Assert.InRange(Assert.IsType<double>(timeBounds.ObservedError), 0, timeBounds.MaximumError);
        Assert.True(timeBounds.IsWithinLimit);
        Assert.Same(track, Assert.Single(clip.TransformTracks));
        Assert.Equal([0f, 2f], track.Times);
        Assert.Equal([0f, 0f, 0f, 0.1f, 0f, 0f], track.Values);
    }

    /// <summary>
    ///     An inexact clock whose certified time error is within the imperceptible time tier is written as affine
    ///     spans and reported by a time row and by the value it induces; an exact clock has no time row.
    /// </summary>
    /// <param name="phase">The track Loop's phase: 0 is exact (Part A), 0.1 rounds the clock's output.</param>
    /// <remarks>
    ///     A LINEAR translation from 0 to 10 units over one second under <c>Loop(1, phase, 0, 1)</c>, written at an
    ///     output factor of 1000 m per unit, so one Float32 spacing of source time near 1 s moves the node by about 2 mm
    ///     against the 0.5 mm allowance. Before the ruling this refused on the held-step budget (the Part B port gives the
    ///     same refusal, and 56 affine pieces with the tier). With the tier the value row is Approximated above the
    ///     allowance, bounded by the derivative hull times the tier, and the time row states the certified time error, one
    ///     Float32 spacing of [0.5, 1) or 1 s, within 2^-11 s. Control: phase 0 is exact, so there is no time row and the
    ///     value row is Exact.
    /// </remarks>
    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f)]
    public void ImperceptibleClockTimeIsReportedWithItsInducedValue(float phase)
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 10, 0, 0],
            clock: new SceneAnimationClock(1, phase, 0, 1, SceneAnimationCycle.Loop));
        var clip = new SceneAnimation("imperceptible clock", [], transformTracks: [track]);
        var limitations = new List<string>();

        var rows = ModelGltfClockLowering.Plan(clip, 0, new ModelGltfSplineBudget(), limitations,
            TestContext.Current.CancellationToken, 1000).ToArray();

        Assert.Empty(limitations);
        Assert.DoesNotContain(rows, row => row.Outcome == ModelFidelityOutcome.Degraded);
        var value = Assert.Single(rows, row => row.FeatureId == "animation/transform-tracks/0/clock/value");
        var valueBounds = Assert.IsType<ModelFidelityBounds>(value.Bounds);
        Assert.Equal("meters", valueBounds.Unit);
        Assert.True(valueBounds.IsWithinLimit);
        var time = rows.SingleOrDefault(row => row.FeatureId == "animation/transform-tracks/0/clock/time");
        if (phase <= 0)
        {
            Assert.Null(time);
            Assert.Equal(ModelFidelityOutcome.Exact, value.Outcome);
            Assert.Equal(0.0005, valueBounds.MaximumError);
            return;
        }

        Assert.NotNull(time);
        Assert.Equal(ModelFidelityOutcome.Approximated, time.Outcome);
        Assert.Equal("animation.clock-time-approximated", time.ReasonCode);
        var timeBounds = Assert.IsType<ModelFidelityBounds>(time.Bounds);
        Assert.Equal("seconds", timeBounds.Unit);
        Assert.Equal(SceneClockPrecision.ImperceptibleTimeSeconds, timeBounds.MaximumError);
        Assert.InRange(Assert.IsType<double>(timeBounds.ObservedError), Math.ScaleB(1, -24),
            Math.ScaleB(1, -23) * (1 + 1e-6));
        Assert.True(timeBounds.IsWithinLimit);
        Assert.Equal(ModelFidelityOutcome.Approximated, value.Outcome);
        Assert.Equal("animation.clock-value-bounded", value.ReasonCode);
        // Ten units per second at a thousand meters per unit, through the conservative sqrt(3) vector factor.
        var speed = 10 * 1000 * Math.Sqrt(3);
        Assert.InRange(Assert.IsType<double>(valueBounds.ObservedError), 0.0005,
            speed * Math.ScaleB(1, -23) * (1 + 1e-6));
        Assert.InRange(valueBounds.MaximumError, speed * SceneClockPrecision.ImperceptibleTimeSeconds * (1 - 1e-6),
            speed * SceneClockPrecision.ImperceptibleTimeSeconds * (1 + 1e-6));
        Assert.Contains("imperceptible time tier", value.Description, StringComparison.Ordinal);
    }

    /// <summary>The same local translation perturbation may be admitted or refused after the requested output-unit scale.</summary>
    [Fact]
    public void TranslationClockAllowanceUsesOutputUnits()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation,
            [0, 1], [0, 0, 0, 1, 1, 1]);
        var token = TestContext.Current.CancellationToken;
        var unscaled = ModelGltfClockPrecision.Transform(track, 1, token);
        var enlarged = ModelGltfClockPrecision.Transform(track, 1000, token);
        var smallError = unscaled.Error((0.000001, 100, 0), false);
        var largeError = enlarged.Error((0.000001, 100, 0), false);

        Assert.Equal("meters", unscaled.Unit);
        Assert.Equal(0.0005, unscaled.Maximum);
        Assert.InRange(smallError, Math.Sqrt(3) * 0.000001, 0.000001733);
        Assert.InRange(largeError, Math.Sqrt(3) * 0.001, 0.001733);
        Assert.True(unscaled.Admits(smallError));
        Assert.False(enlarged.Admits(largeError));
        Assert.Equal(0, unscaled.PriorError);
    }

    /// <summary>
    ///     Clock admission consumes only the allowance remaining after the existing spline or engine-rotation
    ///     certificate.
    /// </summary>
    /// <param name="gamebryo">Whether the prior conversion is Gamebryo rotation rather than translation B-spline lowering.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PriorConversionErrorIsReusedAndNotSpentTwice(bool gamebryo)
    {
        var source = PriorTrack(gamebryo);
        var clockFree = ModelGltfClockLowering.WithoutClock(source);
        var token = TestContext.Current.CancellationToken;
        var limitations = new List<string>();
        const double outputFactor = 2;
        var previous = gamebryo
            ? ModelGltfGamebryoRotation.Plan(clockFree, 0, 0, new ModelGltfSplineBudget(), limitations, token)
            : ModelGltfBSpline.Plan(clockFree, 0, 0, outputFactor, new ModelGltfSplineBudget(), limitations, token);
        Assert.Empty(limitations);
        var previousBounds = Assert.IsType<ModelFidelityBounds>(previous.Bounds);
        Assert.True(previousBounds.IsWithinLimit);
        var observed = Assert.IsType<double>(previousBounds.ObservedError);

        var policy = ModelGltfClockPrecision.Transform(source, outputFactor, token);

        Assert.Equal(observed, policy.PriorError);
        Assert.Equal(previousBounds.Unit, policy.Unit);
        Assert.Equal(previousBounds.MaximumError, policy.Maximum);
        Assert.InRange(policy.PriorError, double.Epsilon, Math.BitDecrement(policy.Maximum));
        Assert.False(policy.RequireExact);
        Assert.Equal(policy.PriorError, policy.Combined(0));
        Assert.True(policy.Admits(0));
        var remaining = policy.Maximum - policy.PriorError;
        var smallAdditionalError = remaining / 2;
        Assert.True(policy.Admits(smallAdditionalError));
        Assert.InRange(policy.Combined(smallAdditionalError),
            policy.PriorError + smallAdditionalError, policy.Maximum);
        Assert.False(policy.Admits(Math.BitIncrement(remaining)));
        Assert.False(policy.Admits(policy.Maximum));
        Assert.NotNull(source.Clock);
    }

    /// <summary>
    ///     Inexact but representable source tangents reserve their certified error and retain the remaining clock
    ///     allowance.
    /// </summary>
    /// <param name="interpolation">The source-tangent interpolation, with a one-third derivative that rounds in Float32.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public void SourceTangentPoliciesReserveCertifiedError(SceneInterpolation interpolation)
    {
        var transform = SourceTangentTransform(interpolation);
        var morph = SourceTangentMorph(interpolation);
        var transformPolicy = ModelGltfClockPrecision.Transform(transform, 1, TestContext.Current.CancellationToken);
        var morphPolicy = ModelGltfClockPrecision.Morph(morph, TestContext.Current.CancellationToken);

        Assert.False(transformPolicy.RequireExact);
        Assert.False(morphPolicy.RequireExact);
        Assert.InRange(transformPolicy.PriorError, double.Epsilon, Math.BitDecrement(transformPolicy.Maximum));
        Assert.InRange(morphPolicy.PriorError, double.Epsilon, Math.BitDecrement(morphPolicy.Maximum));
        Assert.True(transformPolicy.Admits(0));
        Assert.True(morphPolicy.Admits(0));
        Assert.True(transformPolicy.Admits((transformPolicy.Maximum - transformPolicy.PriorError) / 2));
        Assert.True(morphPolicy.Admits((morphPolicy.Maximum - morphPolicy.PriorError) / 2));
        Assert.False(transformPolicy.Admits(transformPolicy.Maximum));
        Assert.False(morphPolicy.Admits(morphPolicy.Maximum));

        var lowered = ModelGltfSourceCurves.Lower(morph.Times, morph.Weights, 1, interpolation,
            morph.TbcParameters, morph.TbcEndpoints, TestContext.Current.CancellationToken);
        var observed = 0d;
        for (var sample = 1; sample < 256; sample++)
        {
            var u = sample / 256d;
            // Original unit endpoint tangents and values 0->1 give the independent exact polynomial u.
            var actual = Hermite(0, 1, 3d * lowered.Values[2], 3d * lowered.Values[3], u);
            observed = Math.Max(observed, Math.Abs(actual - u));
        }

        Assert.InRange(observed, double.Epsilon, morphPolicy.PriorError);
        Assert.True(observed <= transformPolicy.PriorError);
    }

    /// <summary>Exactly representable source tangent conversion preserves the normal clock-value allowance.</summary>
    [Fact]
    public void ExactHermiteConversionRetainsPositiveClockAllowance()
    {
        var transform = SourceTangentTransform(SceneInterpolation.Hermite, 1);
        var morph = SourceTangentMorph(SceneInterpolation.Hermite, 1);
        var token = TestContext.Current.CancellationToken;
        var transformPolicy = ModelGltfClockPrecision.Transform(transform, 1, token);
        var morphPolicy = ModelGltfClockPrecision.Morph(morph, token);

        Assert.False(transformPolicy.RequireExact);
        Assert.False(morphPolicy.RequireExact);
        Assert.Equal(0, transformPolicy.PriorError);
        Assert.Equal(0, morphPolicy.PriorError);
        Assert.True(transformPolicy.Admits(transformPolicy.Maximum / 2));
        Assert.True(morphPolicy.Admits(morphPolicy.Maximum / 2));
    }

    /// <summary>
    ///     Quaternion tangent conversion includes normalization conditioning instead of treating raw component error as
    ///     degrees.
    /// </summary>
    [Fact]
    public void QuaternionTangentPriorBoundsIndependentAngularOracle()
    {
        var source = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 3],
        [
            0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0,
            1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0
        ], SceneInterpolation.Hermite);
        var token = TestContext.Current.CancellationToken;
        var policy = ModelGltfClockPrecision.Transform(source, 1, token);
        var lowered = ModelGltfSourceCurves.Lower(source.Times, source.Values, 4,
            source.Interpolation, null, null, token);
        var observedDegrees = 0d;
        for (var sample = 1; sample < 256; sample++)
        {
            var u = sample / 256d;
            var originalX = Hermite(0, 0, 1, 1, u);
            var loweredX = Hermite(0, 0, 3d * lowered.Values[8], 3d * lowered.Values[12], u);
            // Both raw quaternions are (x,0,0,1); their exact rotation angles are 2*atan(x).
            var difference = 2 * Math.Abs(Math.Atan(originalX) - Math.Atan(loweredX)) * 180 / Math.PI;
            observedDegrees = Math.Max(observedDegrees, difference);
        }

        Assert.False(policy.RequireExact);
        Assert.Equal("degrees", policy.Unit);
        Assert.InRange(observedDegrees, double.Epsilon, policy.PriorError);
        Assert.InRange(policy.PriorError, double.Epsilon, 0.001);
        Assert.True(policy.Admits((policy.Maximum - policy.PriorError) / 2));
        Assert.False(policy.Admits(policy.Maximum));
    }

    /// <summary>
    ///     An inconclusive normalization hull does not authorize new clock approximation or throw a silently skipped
    ///     policy failure.
    /// </summary>
    [Fact]
    public void InconclusiveQuaternionConditioningRetainsExactClockFallback()
    {
        var source = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 3],
        [
            0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0,
            1, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0
        ], SceneInterpolation.Hermite);

        var policy = ModelGltfClockPrecision.Transform(source, 1, TestContext.Current.CancellationToken);

        Assert.True(policy.RequireExact);
        Assert.False(policy.Admits(double.Epsilon));
    }

    /// <summary>A prior tangent error beyond the allowance cannot be hidden by an exactly held source clock.</summary>
    [Fact]
    public void HeldClockCannotBypassExcessivePriorTangentError()
    {
        var source = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 3],
            [0, 0, 0, 0, 0, 0, 1e20f, 0, 0, 1e20f, 0, 0, 1, 0, 0, 0, 0, 0],
            SceneInterpolation.Hermite, new SceneAnimationClock(0, 0.5f, 0, 3, SceneAnimationCycle.Clamp));
        var token = TestContext.Current.CancellationToken;
        var precision = ModelGltfClockPrecision.Transform(source, 1, token);
        Assert.True(precision.PriorError > precision.Maximum);
        Assert.False(precision.Admits(0));
        var clip = new SceneAnimation("held inaccurate tangent", [], transformTracks: [source]);
        var limitations = new List<string>();

        var rows = ModelGltfClockLowering.Plan(clip, 0, new ModelGltfSplineBudget(), limitations, token).ToArray();

        Assert.NotEmpty(limitations);
        Assert.Contains(rows, row => row.FeatureId == "animation/transform-tracks/0/clock" &&
                                     row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.DoesNotContain(rows, row => row.ReasonCode == "animation.clock-value-bounded");
        Assert.DoesNotContain(rows, row => row.FeatureId.EndsWith("/clock", StringComparison.Ordinal) &&
                                           row.Outcome is ModelFidelityOutcome.Exact or ModelFidelityOutcome.Converted
                                               or ModelFidelityOutcome.Approximated);
    }

    /// <summary>Prior conversion cancellation remains cancellation rather than becoming an unsupported or admitted clock.</summary>
    /// <param name="gamebryo">Selects the prior conversion path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PriorConversionRespectsCancellation(bool gamebryo)
    {
        var source = PriorTrack(gamebryo);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelGltfClockPrecision.Transform(source, 2, canceled.Token));

        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Constructs real source curves whose existing conversion certificates have nonzero bounded error.</summary>
    /// <param name="gamebryo">Selects a counter-warped half turn instead of a nonuniformly timed quadratic translation.</param>
    /// <returns>A clocked track retaining its exact source representation.</returns>
    private static SceneTransformTrack PriorTrack(bool gamebryo)
    {
        var clock = new SceneAnimationClock(0.7f, 0.1f, 0, 3, SceneAnimationCycle.Clamp);
        if (gamebryo)
        {
            return new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0],
                SceneInterpolation.GamebryoCounterWarpedNlerp, clock);
        }

        var spline = new SceneBSplineCurve(2, 3, 0.2f, 2.9f,
        [
            0.125f, -3.25f, 8.0625f, 2.75f, 1.125f, -4.3125f, 6.625f, -2.875f, 3.375f,
            -1.0625f, 4.75f, 0.15625f, 0.875f, 0.3125f, -0.625f
        ]);
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline, clock,
            spline: spline);
    }

    /// <summary>Provides valid source-tangent translation keys without invoking the prior converter as a test oracle.</summary>
    /// <param name="interpolation">Hermite triples or TBC values with explicit endpoint tangents.</param>
    /// <param name="stop">
    ///     The segment duration; three requires rounding the unit tangent's per-second derivative, while one is
    ///     exact.
    /// </param>
    /// <returns>The source transform used solely to select its clock policy.</returns>
    private static SceneTransformTrack SourceTangentTransform(SceneInterpolation interpolation, float stop = 3)
    {
        return interpolation == SceneInterpolation.Hermite
            ? new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, stop],
                [0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0], interpolation)
            : new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, stop], [0, 0, 0, 1, 0, 0],
                interpolation,
                tbcParameters: [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0, 0, 0)],
                tbcEndpoints: new SceneTbcEndpointTangents([1, 0, 0], [1, 0, 0]));
    }

    /// <summary>Provides the equivalent scalar morph policy using complete original source tangents.</summary>
    /// <param name="interpolation">Hermite triples or explicit TBC endpoint behavior.</param>
    /// <param name="stop">The source segment duration controlling derivative representability.</param>
    /// <returns>A one-target source morph channel.</returns>
    private static SceneMorphTrack SourceTangentMorph(SceneInterpolation interpolation, float stop = 3)
    {
        return interpolation == SceneInterpolation.Hermite
            ? new SceneMorphTrack(0, 1, [0, stop], [0, 0, 1, 1, 1, 0], interpolation)
            : new SceneMorphTrack(0, 1, [0, stop], [0, 1], interpolation,
                tbcParameters: [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0, 0, 0)],
                tbcEndpoints: new SceneTbcEndpointTangents([1], [1]));
    }

    /// <summary>Evaluates the independent scalar Hermite polynomial using normalized source tangents.</summary>
    /// <param name="first">The starting value.</param>
    /// <param name="last">The ending value.</param>
    /// <param name="outgoing">The normalized first tangent.</param>
    /// <param name="incoming">The normalized last tangent.</param>
    /// <param name="u">The unit-interval position.</param>
    /// <returns>The exact-form polynomial evaluated in double precision.</returns>
    private static double Hermite(double first, double last, double outgoing, double incoming, double u)
    {
        var squared = u * u;
        var cubed = squared * u;
        return (2 * cubed - 3 * squared + 1) * first + (cubed - 2 * squared + u) * outgoing +
               (-2 * cubed + 3 * squared) * last + (cubed - squared) * incoming;
    }
}
