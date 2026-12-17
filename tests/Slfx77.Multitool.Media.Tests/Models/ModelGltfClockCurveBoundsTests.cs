// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks continuous clock perturbation bounds against independently evaluated curves and discontinuities.</summary>
public sealed class ModelGltfClockCurveBoundsTests
{
    /// <summary>A narrow linear feature cannot borrow the scale of an unreached distant key.</summary>
    [Fact]
    public void NarrowLinearFeatureKeepsLocalMagnitude()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 0.000001f, 1, 2], [0, 1, 1, 1e20f], 1,
            SceneInterpolation.Linear, false, TestContext.Current.CancellationToken);
        var result = bounds.Error(0.0000004, 0.0000005, 0.0000001, TestContext.Current.CancellationToken);
        Assert.InRange(result.AbsoluteComponentError, 0.099999, 0.100001);
        Assert.Equal(1, result.ControlMagnitude);
        Assert.Equal(0, result.AngularErrorDegrees);
    }

    /// <summary>Perturbations reaching the next interval include its steeper derivative.</summary>
    [Fact]
    public void TimeNeighborhoodIncludesAdjacentSegments()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 1, 2], [0, 0, 100], 1,
            SceneInterpolation.Linear, false, TestContext.Current.CancellationToken);
        var result = bounds.Error(0.99, 0.99, 0.02, TestContext.Current.CancellationToken);
        Assert.InRange(result.AbsoluteComponentError, 2, 2.000001);
    }

    /// <summary>Equal cubic endpoint values do not hide the overshoot produced by their tangents.</summary>
    [Fact]
    public void CubicDerivativeBoundIncludesInteriorOvershoot()
    {
        // The Hermite curve is 4u(1-u), whose endpoints are both zero and whose derivative reaches +/-4.
        var bounds = new ModelGltfClockCurveBounds([0, 1], [0, 0, 4, -4, 0, 0], 1,
            SceneInterpolation.CubicSpline, false, TestContext.Current.CancellationToken);
        var result = bounds.Error(0, 1, 0.01, TestContext.Current.CancellationToken);
        for (var step = 0; step <= 99; step++)
        {
            var first = step / 100d;
            var second = first + 0.01;
            var change = Math.Abs(4 * second * (1 - second) - 4 * first * (1 - first));
            Assert.True(change <= result.AbsoluteComponentError);
        }

        Assert.InRange(result.AbsoluteComponentError, 0.04, 0.040001);
    }

    /// <summary>Normalized linear rotations retain a finite angular bound even at a half turn.</summary>
    [Fact]
    public void HalfTurnLinearRotationHasConservativeAngularBound()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 1], [0, 0, 0, 1, 0, 1, 0, 0], 4,
            SceneInterpolation.Linear, true, TestContext.Current.CancellationToken);
        var result = bounds.Error(0, 1, 0.00001, TestContext.Current.CancellationToken);
        Assert.InRange(result.AngularErrorDegrees, 180 * 0.00001, 0.1);
    }

    /// <summary>Closely spaced keys retain their actual small angular speed instead of inheriting a half-turn bound.</summary>
    [Fact]
    public void FinelyKeyedSlowRotationRetainsUsefulAngularBound()
    {
        const float duration = 0.001f;
        const double perturbation = 1e-7;
        var z = (float)Math.Sin(0.005);
        var w = (float)Math.Cos(0.005);
        var bounds = new ModelGltfClockCurveBounds([0, duration], [0, 0, 0, 1, 0, 0, z, w], 4,
            SceneInterpolation.Linear, true, TestContext.Current.CancellationToken);
        var result = bounds.Error(0.0003, 0.0007, perturbation, TestContext.Current.CancellationToken);

        // Independently recover physical rotation with atan2 from the stored keys' spherical weights.
        // Normalization cancels in atan2, so this also includes the keys' Float32 norm discrepancy.
        var omega = Math.Acos(w);
        var first = 0.4;
        var second = first + perturbation / duration;
        var firstAngle = 2 * Math.Atan2(z * Math.Sin(first * omega),
            Math.Sin((1 - first) * omega) + w * Math.Sin(first * omega));
        var secondAngle = 2 * Math.Atan2(z * Math.Sin(second * omega),
            Math.Sin((1 - second) * omega) + w * Math.Sin(second * omega));
        var observed = Math.Abs(secondAngle - firstAngle) * 180 / Math.PI;

        Assert.InRange(observed, 0.00005, 0.00006);
        Assert.InRange(result.AngularErrorDegrees, observed, 0.001);
    }

    /// <summary>The ratio denominator encloses the reached controls instead of unrelated extreme values.</summary>
    [Fact]
    public void ReachedMagnitudeIsAConservativeNormalizationDenominator()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 1, 2], [10, 20, 1e20f], 1,
            SceneInterpolation.Linear, false, TestContext.Current.CancellationToken);
        var result = bounds.Error(0.25, 0.5, 0.01, TestContext.Current.CancellationToken);
        Assert.InRange(result.ControlMagnitude, 15.099999, 15.100001);
        Assert.InRange(result.AbsoluteComponentError, 0.1, 0.100001);
    }

    /// <summary>Slightly non-unit stored quaternions keep their normalization sensitivity inside the angular bound.</summary>
    [Fact]
    public void NonUnitSphericalKeysRemainWithinAngularBound()
    {
        const float firstLength = 1.000001f;
        const float secondLength = 0.999999f;
        const double delta = 0.0001;
        var bounds = new ModelGltfClockCurveBounds([0, 1], [0, 0, 0, firstLength, 0, secondLength, 0, 0], 4,
            SceneInterpolation.Linear, true, TestContext.Current.CancellationToken);
        var result = bounds.Error(0, 1, delta, TestContext.Current.CancellationToken);
        for (var index = 0; index < 100; index++)
        {
            var time = index / 100d;
            var first = 2 * Math.Atan2(secondLength * Math.Sin(time * Math.PI / 2),
                firstLength * Math.Cos(time * Math.PI / 2));
            var second = 2 * Math.Atan2(secondLength * Math.Sin((time + delta) * Math.PI / 2),
                firstLength * Math.Cos((time + delta) * Math.PI / 2));
            Assert.True(Math.Abs(second - first) * 180 / Math.PI <= result.AngularErrorDegrees);
        }

        Assert.InRange(result.AngularErrorDegrees, 0, 0.1);
    }

    /// <summary>An unresolved cubic normalization zero is refused, while a reached well-conditioned portion is bounded.</summary>
    [Fact]
    public void CubicRotationConditioningUsesReachedInterval()
    {
        // With zero tangents and opposite endpoint signs, the raw cubic passes through zero halfway.
        float[] values =
        [
            0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0
        ];
        var bounds = new ModelGltfClockCurveBounds([0, 1], values, 4, SceneInterpolation.CubicSpline, true,
            TestContext.Current.CancellationToken);
        Assert.True(double.IsPositiveInfinity(bounds.Error(0, 1, 0.00001,
            TestContext.Current.CancellationToken).AngularErrorDegrees));
        var reached = bounds.Error(0, 0.1, 0.00001, TestContext.Current.CancellationToken);
        Assert.InRange(reached.AngularErrorDegrees, 0, 0.1);
    }

    /// <summary>Endpoint holds do not acquire a fictitious slope from an unreached key range.</summary>
    [Fact]
    public void EntirelyOutsideKeysHasNoError()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 1], [0, 1000], 1, SceneInterpolation.Linear, false,
            TestContext.Current.CancellationToken);
        Assert.Equal(0, bounds.Error(10, 11, 0.001, TestContext.Current.CancellationToken).AbsoluteComponentError);
    }

    /// <summary>STEP is delegated to exact transition handling instead of receiving a continuous certificate.</summary>
    [Fact]
    public void StepCannotUseContinuousApproximation()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 1], [0, 1], 1, SceneInterpolation.Step, false,
            TestContext.Current.CancellationToken);
        Assert.True(double.IsPositiveInfinity(bounds.Error(0, 1, 0.001,
            TestContext.Current.CancellationToken).AbsoluteComponentError));
    }

    /// <summary>Cancellation is observed before traversing curve payloads.</summary>
    [Fact]
    public void CancellationStopsCertificate()
    {
        var bounds = new ModelGltfClockCurveBounds([0, 1], [0, 1], 1, SceneInterpolation.Linear, false,
            TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => bounds.Error(0, 1, 0.1, new CancellationToken(true)));
    }
}
