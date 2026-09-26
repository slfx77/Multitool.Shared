// SPDX-License-Identifier: 0BSD
using Xunit;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;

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
            clock: new(0.7f, 0.1f, 0, 2, SceneAnimationCycle.Clamp));
        var clip = new SceneAnimation("fractional clocks", [], transformTracks: [track],
            clock: composed ? new(0.6f, 0.2f, 0, 2, SceneAnimationCycle.Clamp) : null);
        var limitations = new List<string>();

        var rows = ModelGltfClockLowering.Plan(clip, 0, new ModelGltfSplineBudget(), limitations,
            TestContext.Current.CancellationToken, outputFactor: 2).ToArray();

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

    /// <summary>The same local translation perturbation may be admitted or refused after the requested output-unit scale.</summary>
    [Fact]
    public void TranslationClockAllowanceUsesOutputUnits()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation,
            [0, 1], [0, 0, 0, 1, 1, 1]);
        var token = TestContext.Current.CancellationToken;
        var unscaled = ModelGltfClockPrecision.Transform(track, 1, token);
        var enlarged = ModelGltfClockPrecision.Transform(track, 1000, token);
        var smallError = unscaled.Error((0.000001, 100, 0), rotation: false);
        var largeError = enlarged.Error((0.000001, 100, 0), rotation: false);

        Assert.Equal("meters", unscaled.Unit);
        Assert.Equal(0.0005, unscaled.Maximum);
        Assert.InRange(smallError, Math.Sqrt(3) * 0.000001, 0.000001733);
        Assert.InRange(largeError, Math.Sqrt(3) * 0.001, 0.001733);
        Assert.True(unscaled.Admits(smallError));
        Assert.False(enlarged.Admits(largeError));
        Assert.Equal(0, unscaled.PriorError);
    }

    /// <summary>Clock admission consumes only the allowance remaining after the existing spline or engine-rotation certificate.</summary>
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

    /// <summary>Inexact source tangent conversion cannot silently spend the same allowance again for clock error.</summary>
    /// <param name="interpolation">The source-tangent interpolation whose conversion has already reserved the allowance.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public void SourceTangentPoliciesPermitOnlyZeroAdditionalError(SceneInterpolation interpolation)
    {
        var transform = SourceTangentTransform(interpolation);
        var morph = SourceTangentMorph(interpolation);
        var transformPolicy = ModelGltfClockPrecision.Transform(transform, 1, TestContext.Current.CancellationToken);
        var morphPolicy = ModelGltfClockPrecision.Morph(morph, TestContext.Current.CancellationToken);

        Assert.True(transformPolicy.RequireExact);
        Assert.True(morphPolicy.RequireExact);
        Assert.True(transformPolicy.Admits(0));
        Assert.True(morphPolicy.Admits(0));
        Assert.False(transformPolicy.Admits(double.Epsilon));
        Assert.False(morphPolicy.Admits(double.Epsilon));
        Assert.False(transformPolicy.Admits(transformPolicy.Maximum / 2));
        Assert.False(morphPolicy.Admits(morphPolicy.Maximum / 2));
    }

    /// <summary>Exactly representable source tangent conversion preserves the normal clock-value allowance.</summary>
    [Fact]
    public void ExactHermiteConversionRetainsPositiveClockAllowance()
    {
        var transform = SourceTangentTransform(SceneInterpolation.Hermite, stop: 1);
        var morph = SourceTangentMorph(SceneInterpolation.Hermite, stop: 1);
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
            return new(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0],
                SceneInterpolation.GamebryoCounterWarpedNlerp, clock);
        var spline = new SceneBSplineCurve(2, 3, 0.2f, 2.9f,
            [0.125f, -3.25f, 8.0625f, 2.75f, 1.125f, -4.3125f, 6.625f, -2.875f, 3.375f,
             -1.0625f, 4.75f, 0.15625f, 0.875f, 0.3125f, -0.625f]);
        return new(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline, clock, spline: spline);
    }

    /// <summary>Provides valid source-tangent translation keys without invoking the prior converter as a test oracle.</summary>
    /// <param name="interpolation">Hermite triples or TBC values with explicit endpoint tangents.</param>
    /// <param name="stop">The segment duration; three requires rounding the unit tangent's per-second derivative, while one is exact.</param>
    /// <returns>The source transform used solely to select its clock policy.</returns>
    private static SceneTransformTrack SourceTangentTransform(SceneInterpolation interpolation, float stop = 3) =>
        interpolation == SceneInterpolation.Hermite
            ? new(0, SceneTransformProperty.Translation, [0, stop],
                [0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0], interpolation)
            : new(0, SceneTransformProperty.Translation, [0, stop], [0, 0, 0, 1, 0, 0], interpolation,
                tbcParameters: [new(0, 0, 0), new(0, 0, 0)],
                tbcEndpoints: new([1, 0, 0], [1, 0, 0]));

    /// <summary>Provides the equivalent scalar morph policy using complete original source tangents.</summary>
    /// <param name="interpolation">Hermite triples or explicit TBC endpoint behavior.</param>
    /// <param name="stop">The source segment duration controlling derivative representability.</param>
    /// <returns>A one-target source morph channel.</returns>
    private static SceneMorphTrack SourceTangentMorph(SceneInterpolation interpolation, float stop = 3) =>
        interpolation == SceneInterpolation.Hermite
            ? new(0, 1, [0, stop], [0, 0, 1, 1, 1, 0], interpolation)
            : new(0, 1, [0, stop], [0, 1], interpolation,
                tbcParameters: [new(0, 0, 0), new(0, 0, 0)], tbcEndpoints: new([1], [1]));
}
