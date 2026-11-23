// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks analytic admission of normalized raw spline components, including source amplitudes and hidden zeros.</summary>
public sealed class SceneQuaternionBSplineAdmissionTests
{
    /// <summary>Independent held orientations retain nonunit amplitudes and antipodal jumps without joining their components.</summary>
    [Fact]
    public void DegreeZeroRetainsAntipodalAndNonunitControls()
    {
        float[] controls = [0, 0, 0, 2, 0, 0, 0, -3, 1, 0, 0, 0];
        var curve = new SceneBSplineCurve(0, 4, -3, 3, controls);
        var numeric = SceneBSplineComponentConversion.Analyze(curve, TestContext.Current.CancellationToken);
        var analysis = Analyze(curve, numeric.Error);
        var result = SceneBSplineComponentConversion.Lower(curve, TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Step, result.Interpolation);
        Assert.Equal(0, analysis.MaximumAngularErrorDegrees);
        Assert.InRange(analysis.MinimumNorm, 0.999999999999, 1);
        Assert.InRange(analysis.MaximumNorm, 3, 3.000000000001);
        Assert.Equal(3, analysis.ProofNodeCount);
        Assert.Equal(controls, result.Values[..12]);
        Assert.Equal(new float[] { 1, 0, 0, 0 }, result.Values[^4..]);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>
    ///     The full raw cubic polynomial retains varying amplitude while its normalized output meets the angular
    ///     certificate.
    /// </summary>
    [Fact]
    public void CubicNonunitComponentsHaveContinuousAngularAdmission()
    {
        float[] controls =
        [
            -1, .2f, 0, 2, 1.5f, -.7f, .4f, 3,
            -.2f, 1.2f, -.6f, 1.5f, .8f, -.3f, .2f, 2.5f
        ];
        var curve = new SceneBSplineCurve(3, 4, 0, 1, controls);
        var numeric = SceneBSplineComponentConversion.Analyze(curve, TestContext.Current.CancellationToken);
        var analysis = Analyze(curve, numeric.Error);
        var result = SceneBSplineComponentConversion.Lower(curve, TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.CubicSpline, result.Interpolation);
        Assert.InRange(analysis.MinimumNorm, 1.49, 2);
        Assert.InRange(analysis.MaximumAngularErrorDegrees, 0,
            SceneQuaternionBSplineAdmission.MaximumAngularErrorDegrees);
        Assert.Equal(new[] { -1, .2f, 0, 2 }, result.Values[4..8]);
        Assert.Equal(controls, curve.ControlPoints);
        foreach (var amount in new[] { 0d, .001, .0625, .193, .5, .713, .9375, .999, 1 })
        {
            var reference = Bezier(controls, amount);
            var converted = Sample(result, amount);
            Assert.InRange(AngularDegrees(reference, converted), 0, analysis.MaximumAngularErrorDegrees + 1e-10);
            var norm = Norm(reference);
            Assert.InRange(norm, analysis.MinimumNorm, analysis.MaximumNorm);
        }
    }

    /// <summary>
    ///     An origin-containing control box is not a zero test; analytic subdivision admits a curve going around the
    ///     origin.
    /// </summary>
    [Fact]
    public void SubdivisionProvesNonzeroLoopWithoutChangingItsSigns()
    {
        float[] controls = [1, 0, 0, 0, -1, 2, 0, 0, -1, -2, 0, 0, 1, 0, 0, 0];
        var curve = new SceneBSplineCurve(3, 4, 0, 1, controls);
        var numeric = SceneBSplineComponentConversion.Analyze(curve, TestContext.Current.CancellationToken);
        var analysis = Analyze(curve, numeric.Error);
        Assert.True(analysis.ProofNodeCount > 1);
        Assert.InRange(analysis.MinimumNorm, 0.001, .5);
        Assert.InRange(analysis.MaximumNorm, 1, 3);
        Assert.InRange(analysis.MaximumAngularErrorDegrees, 0, 0.1);
        var result = SceneBSplineComponentConversion.Lower(curve, TestContext.Current.CancellationToken);
        Assert.Equal(1, Sample(result, 0)[0]);
        Assert.InRange(Sample(result, .5)[0], -.5000001, -.4999999);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>
    ///     Signed-short minimum and negative quantization retain the original Float32 decoder rather than normalized
    ///     controls.
    /// </summary>
    [Fact]
    public void CompactControlsPreserveDecoderAndAmplitude()
    {
        short[] controls = [short.MinValue, -500, 0, 16000, short.MaxValue, 500, -200, 10000];
        var curve = new SceneBSplineCurve(1, 4, 7, 1031, controls, 2, -.25f);
        var numeric = SceneBSplineComponentConversion.Analyze(curve, TestContext.Current.CancellationToken);
        var analysis = Analyze(curve, numeric.Error);
        var result = SceneBSplineComponentConversion.Lower(curve, TestContext.Current.CancellationToken);
        Assert.True(analysis.MinimumNorm > 3);
        Assert.True(analysis.MaximumNorm < 5);
        for (var index = 0; index < controls.Length; index++)
        {
            Assert.Equal(2 + controls[index] / 32767f * -.25f, result.Values[index]);
        }

        Assert.True(result.Values[0] > 2.25f); // -32768 is decoded without saturating to -32767.
        Assert.Equal(controls, curve.QuantizedControlPoints);
    }

    /// <summary>
    ///     Zero crossings between ordinary observation times and a tangent zero both refuse without optimistic
    ///     sample-grid admission.
    /// </summary>
    [Fact]
    public void InteriorCrossingAndTangencyRefuseEvenWhenEndpointsAreNonzero()
    {
        var crossing = new SceneBSplineCurve(1, 4, 0, 1, [0, 0, 0, 1, 0, 0, 0, -2]);
        var tangency = new SceneBSplineCurve(2, 4, 0, 1, [0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0, 1]);
        Assert.Throws<NotSupportedException>(() => Analyze(crossing, 0)); // Exact zero at 1/3.
        Assert.Throws<NotSupportedException>(() => Analyze(tangency, 0)); // Exact zero at 1/2.
        var zeroEndpoint = new SceneBSplineCurve(1, 4, 0, 1, [0, 0, 0, 0, 0, 0, 0, 1]);
        Assert.Throws<NotSupportedException>(() => Analyze(zeroEndpoint, 0));
        var zeroStep = new SceneBSplineCurve(0, 4, 0, 2, [0, 0, 0, 1, 0, 0, 0, 0]);
        Assert.Throws<NotSupportedException>(() => Analyze(zeroStep, 0));
    }

    /// <summary>A finite nonzero source still refuses when its supplied component error cannot prove the angular allowance.</summary>
    [Fact]
    public void InsufficientRelativePrecisionRefuses()
    {
        var curve = new SceneBSplineCurve(1, 4, 0, 1, [0, 0, 0, 1e-8f, 0, 0, 0, 1e-8f]);
        Assert.Throws<NotSupportedException>(() => Analyze(curve, 1e-9));
        var admitted = Analyze(curve, 1e-13);
        Assert.InRange(admitted.MaximumAngularErrorDegrees, 0, 0.01);
        var ordinary = new SceneBSplineCurve(0, 4, 0, 1, [0, 0, 0, 1]);
        var numericOnly = Analyze(ordinary, 1e-7);
        var withAdditionalStorage = Analyze(ordinary, 3e-7);
        Assert.True(withAdditionalStorage.MaximumAngularErrorDegrees > numericOnly.MaximumAngularErrorDegrees);
    }

    /// <summary>
    ///     Norm proofs cover the finite Float32 magnitude domain without imposing an application-specific unit-amplitude
    ///     rule.
    /// </summary>
    [Fact]
    public void ExtremeFiniteHeldAmplitudesRemainRaw()
    {
        foreach (var amplitude in new[] { float.Epsilon, float.MaxValue, -float.MaxValue })
        {
            var curve = new SceneBSplineCurve(0, 4, 0, 1, [0, 0, 0, amplitude]);
            var analysis = Analyze(curve, 0);
            Assert.True(double.IsFinite(analysis.MinimumNorm) && analysis.MinimumNorm > 0);
            Assert.True(double.IsFinite(analysis.MaximumNorm));
            Assert.InRange(Math.Abs((double)amplitude), analysis.MinimumNorm, analysis.MaximumNorm);
            Assert.Equal(0, analysis.MaximumAngularErrorDegrees);
        }
    }

    /// <summary>Invalid inputs and cancellation fail before a partial analysis is observable.</summary>
    [Fact]
    public void InvalidInputsAndCancellationRefuse()
    {
        var curve = new SceneBSplineCurve(0, 4, 0, 1, [0, 0, 0, 1]);
        Assert.Throws<ArgumentNullException>(() => Analyze(null!, 0));
        foreach (var error in new[] { -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Analyze(curve, error));
        }

        Assert.Throws<NotSupportedException>(() => Analyze(new SceneBSplineCurve(1, 3, 0, 1, [0, 0, 1, 0, 1, 0]), 0));
        Assert.Throws<OperationCanceledException>(() =>
            SceneQuaternionBSplineAdmission.Analyze(curve, 0, new CancellationToken(true)));
    }

    /// <summary>Uses the test's cancellation lifetime for normal admission.</summary>
    private static (double MinimumNorm, double MaximumNorm, double MaximumAngularErrorDegrees, int ProofNodeCount)
        Analyze(SceneBSplineCurve curve, double error)
    {
        return SceneQuaternionBSplineAdmission.Analyze(curve, error,
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Evaluates the original four-control cubic directly in Bernstein form, without the conversion's tangent
    ///     derivation.
    /// </summary>
    private static double[] Bezier(float[] controls, double amount)
    {
        var remaining = 1 - amount;
        double[] basis =
        [
            remaining * remaining * remaining, 3 * remaining * remaining * amount,
            3 * remaining * amount * amount, amount * amount * amount
        ];
        var result = new double[4];
        for (var point = 0; point < 4; point++)
        for (var component = 0; component < 4; component++)
        {
            result[component] += basis[point] * controls[point * 4 + component];
        }

        return result;
    }

    /// <summary>Evaluates the returned raw component polynomial with independent double Hermite arithmetic.</summary>
    private static double[] Sample((float[] Times, float[] Values, SceneInterpolation Interpolation) curve,
        double seconds)
    {
        var upper = Array.FindIndex(curve.Times, time => time > seconds);
        var lower = upper < 0 ? curve.Times.Length - 1 : Math.Max(0, upper - 1);
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 12 : 4;
        var result = new double[4];
        for (var component = 0; component < 4; component++)
        {
            result[component] = curve.Values[lower * stride + (cubic ? 4 : 0) + component];
        }

        if (upper <= 0 || curve.Interpolation == SceneInterpolation.Step)
        {
            return result;
        }

        var width = (double)curve.Times[upper] - curve.Times[lower];
        var amount = (seconds - curve.Times[lower]) / width;
        for (var component = 0; component < 4; component++)
        {
            var first = result[component];
            var last = curve.Values[upper * stride + (cubic ? 4 : 0) + component];
            if (!cubic)
            {
                result[component] = first + (last - first) * amount;
            }
            else
            {
                var squared = amount * amount;
                var cubed = squared * amount;
                result[component] = (2 * cubed - 3 * squared + 1) * first + (-2 * cubed + 3 * squared) * last +
                                    (cubed - 2 * squared + amount) * width *
                                    curve.Values[lower * stride + 8 + component] +
                                    (cubed - squared) * width * curve.Values[upper * stride + component];
            }
        }

        return result;
    }

    /// <summary>Computes small SO(3) angular differences stably through the normalized quaternion chord.</summary>
    private static double AngularDegrees(double[] first, double[] last)
    {
        var firstNorm = Norm(first);
        var lastNorm = Norm(last);
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            var difference = first[component] / firstNorm - last[component] / lastNorm;
            squared += difference * difference;
        }

        return 4 * Math.Asin(Math.Min(1, Math.Sqrt(squared) / 2)) * 180 / Math.PI;
    }

    /// <summary>Measures a test vector whose modest magnitude does not require scaled norm arithmetic.</summary>
    private static double Norm(double[] values)
    {
        return Math.Sqrt(values.Sum(value => value * value));
    }
}
