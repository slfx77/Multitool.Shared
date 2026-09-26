// SPDX-License-Identifier: 0BSD
using System.Collections;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks continuous raw-component admission against independent polynomial evaluations and adversarial source fields.</summary>
public sealed class SceneQuaternionPolynomialAdmissionTests
{
    /// <summary>Signed seconds and original per-second tangent fields retain nonunit raw amplitudes without conversion error.</summary>
    [Fact]
    public void CubicSplineRetainsRawPolynomialAndSignedTimeDomain()
    {
        float[] times = [-2, 5];
        float[] values = [7, 8, 9, 10, 1, .2f, 0, 2, -.4f, .3f, .1f, -.2f,
            .2f, -.1f, .4f, .1f, -.4f, .8f, .1f, 3, 11, 12, 13, 14];
        var original = values.ToArray();
        var analysis = Analyze(times, values, SceneInterpolation.CubicSpline);
        Assert.Equal(0, analysis.MaximumComponentError);
        Assert.Equal(0, analysis.MaximumAngularErrorDegrees);
        Assert.True(analysis.MinimumNorm > 1);
        foreach (var amount in SampleAmounts)
        {
            var reference = Sample(values, 0, amount, 7, true);
            Assert.InRange(Norm(reference), analysis.MinimumNorm, analysis.MaximumNorm);
        }
        Assert.Equal(original, values);
        Assert.Equal(new float[] { -2, 5 }, times);
    }

    /// <summary>A nonzero antipodal raw path is admitted without sign flips, even when its initial control box contains zero.</summary>
    [Fact]
    public void AntipodalEndpointsCanTravelAroundZeroWithoutHemisphereChanges()
    {
        float[] values = [0, 0, 0, 0, 1, 0, 0, 0, 0, 6, 0, 0,
            0, -6, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0];
        var analysis = Analyze([0, 1], values, SceneInterpolation.Hermite);
        Assert.True(analysis.ProofNodeCount > 1);
        Assert.True(analysis.MinimumNorm > 0);
        var converted = SceneSourceCurveConversion.Lower([0, 1], values, 4, SceneInterpolation.Hermite,
            null, null, TestContext.Current.CancellationToken);
        Assert.Equal(1, converted.Values[4]);
        Assert.Equal(-1, converted.Values[16]);
        Assert.Equal(1.5, Sample(values, 0, .5, 1, false)[1]);
        foreach (var amount in SampleAmounts)
        {
            var reference = Sample(values, 0, amount, 1, false);
            Assert.InRange(Norm(reference), analysis.MinimumNorm, analysis.MaximumNorm);
            Assert.InRange(Distance(reference, Sample(converted.Values, 0, amount, 1, true)),
                0, analysis.MaximumComponentError + 1e-14);
        }
    }

    /// <summary>Crossings and tangent zeros fail analytic subdivision despite finite nonzero endpoints.</summary>
    [Fact]
    public void InteriorCrossingTangencyAndZeroConstantsRefuse()
    {
        float[] crossing = [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, -3,
            0, 0, 0, -3, 0, 0, 0, -2, 0, 0, 0, 0];
        float[] tangency = [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, -4,
            0, 0, 0, 4, 0, 0, 0, 1, 0, 0, 0, 0];
        Assert.Throws<NotSupportedException>(() => Analyze([0, 1], crossing, SceneInterpolation.CubicSpline));
        Assert.Throws<NotSupportedException>(() => Analyze([0, 1], tangency, SceneInterpolation.Hermite));
        Assert.Throws<NotSupportedException>(() => Analyze([0], new float[12], SceneInterpolation.CubicSpline));
        float[] zeroEndpoint = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1,
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0];
        Assert.Throws<NotSupportedException>(() => Analyze([0, 1], zeroEndpoint, SceneInterpolation.Hermite));
    }

    /// <summary>Hermite derivative storage error is bounded continuously using original normalized-segment tangents.</summary>
    [Fact]
    public void IrregularHermiteDerivativeRoundingHasComponentAndAngularCertificate()
    {
        float[] times = [-3.125f, -.07f, 4.123f];
        float[] values = [4, 3, 2, 1, .2f, -.4f, .1f, 2, 1.234567f, -.41f, .73f, .23f,
            -.37f, .82f, -.61f, .13f, -.6f, .3f, .2f, 2.5f, -.83f, .61f, .27f, -.44f,
            .31f, -.17f, .57f, .29f, .4f, .1f, -.2f, 1.75f, 8, 7, 6, 5];
        var analysis = Analyze(times, values, SceneInterpolation.Hermite);
        var converted = SceneSourceCurveConversion.Lower(times, values, 4, SceneInterpolation.Hermite,
            null, null, TestContext.Current.CancellationToken);
        Assert.True(analysis.MaximumComponentError > 0);
        Assert.InRange(analysis.MaximumAngularErrorDegrees, 0, .1);
        Assert.True(converted.Values[8] != values[8]);
        CheckSamples(times, values, converted.Values, analysis);
    }

    /// <summary>Component TBC's original Float32 normalized tangents and explicit endpoints drive the independent reference.</summary>
    [Fact]
    public void NonuniformTbcUsesOriginalFloat32TangentsAndAuthoredBoundaries()
    {
        float[] times = [-5, -.25f, 1.1f, 9];
        float[] values = [.2f, -.4f, .1f, 2, -.6f, .3f, .2f, 2.5f,
            .4f, .1f, -.2f, 1.75f, .7f, -.2f, .3f, 2.25f];
        SceneTbcParameters[] parameters = [new(.2f, -.1f, .3f), new(-.25f, .17f, -.33f),
            new(.11f, -.29f, .13f), new(-.7f, .8f, -.9f)];
        var endpoints = new SceneTbcEndpointTangents([.37f, -.51f, .27f, .11f], [-.23f, .71f, -.17f, -.19f]);
        var analysis = SceneQuaternionPolynomialAdmission.Analyze(times, values, SceneInterpolation.Tbc,
            parameters, endpoints, TestContext.Current.CancellationToken);
        var converted = SceneSourceCurveConversion.Lower(times, values, 4, SceneInterpolation.Tbc,
            parameters, endpoints, TestContext.Current.CancellationToken);
        var originalTriples = new float[times.Length * 12];
        for (var key = 0; key < times.Length; key++)
            for (var component = 0; component < 4; component++)
            {
                var pair = SceneTbcTangents.GetComponent(times, values, 4, parameters, endpoints, key, component,
                    TestContext.Current.CancellationToken);
                originalTriples[key * 12 + component] = pair.Incoming;
                originalTriples[key * 12 + 4 + component] = values[key * 4 + component];
                originalTriples[key * 12 + 8 + component] = pair.Outgoing;
            }
        Assert.Equal(endpoints.StartOutgoing, originalTriples[8..12]);
        Assert.Equal(endpoints.EndIncoming, originalTriples[36..40]);
        Assert.True(analysis.MaximumComponentError > 0);
        CheckSamples(times, originalTriples, converted.Values, analysis);
    }

    /// <summary>Exactly represented double quotient inputs must not conceal a different exact-real Float32-key duration.</summary>
    [Fact]
    public void KeyDurationSubtractionRoundoffIsIncludedInDerivativeError()
    {
        float[] values = [0, 0, 0, 0, 0, 0, 0, 2, 1, 0, 0, 0,
            1, 0, 0, 0, .2f, 0, 0, 2, 0, 0, 0, 0];
        var analysis = Analyze([float.Epsilon, 1], values, SceneInterpolation.Hermite);
        // Lower stores derivative 1 because the double duration rounds to 1. The exact-real
        // stored derivative times source duration is 1 - float.Epsilon, so its error is not zero.
        Assert.True(analysis.MaximumComponentError >= (double)float.Epsilon / 3);
        Assert.True(analysis.MaximumAngularErrorDegrees > 0);
    }

    /// <summary>Singleton values stay raw while irrelevant finite tangents do not contribute derivative-conversion error.</summary>
    [Fact]
    public void SingletonsRetainRawConstantAndIgnoreUnusedFiniteTangents()
    {
        float[] triples = [float.MaxValue, 2, -3, 4, 0, 0, 0, -3, -float.MaxValue, 5, 6, 7];
        foreach (var interpolation in new[] { SceneInterpolation.CubicSpline, SceneInterpolation.Hermite })
        {
            var analysis = Analyze([-17], triples, interpolation);
            Assert.Equal(0, analysis.MaximumComponentError);
            Assert.Equal(0, analysis.MaximumAngularErrorDegrees);
            Assert.InRange(3, analysis.MinimumNorm, analysis.MaximumNorm);
            Assert.Equal(1, analysis.ProofNodeCount);
        }
        var tbc = SceneQuaternionPolynomialAdmission.Analyze([-17], [0, 0, 0, -3], SceneInterpolation.Tbc,
            [new(0, 0, 0)], null, TestContext.Current.CancellationToken);
        Assert.Equal(0, tbc.MaximumComponentError);
        Assert.InRange(3, tbc.MinimumNorm, tbc.MaximumNorm);
        Assert.Equal(-3, triples[7]);
    }

    /// <summary>Raw finite Float32 extremes are supported without overflowing the double interval proof.</summary>
    [Fact]
    public void ExtremeFiniteAmplitudesAndCubicDerivativeProductsHaveFiniteNormBounds()
    {
        foreach (var amplitude in new[] { float.Epsilon, float.MaxValue, -float.MaxValue })
        {
            float[] values = [0, 0, 0, 0, 0, 0, 0, amplitude, 0, 0, 0, 0];
            var analysis = Analyze([0], values, SceneInterpolation.CubicSpline);
            Assert.True(analysis.MinimumNorm > 0 && double.IsFinite(analysis.MaximumNorm));
            Assert.InRange(Math.Abs((double)amplitude), analysis.MinimumNorm, analysis.MaximumNorm);
        }
        float[] extreme = [0, 0, 0, 0, 0, 0, 0, 2, float.MaxValue, 0, 0, 0,
            -float.MaxValue, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0];
        var cubic = Analyze([-float.MaxValue, float.MaxValue], extreme, SceneInterpolation.CubicSpline);
        Assert.Equal(0, cubic.MaximumComponentError);
        Assert.True(double.IsFinite(cubic.MaximumNorm) && cubic.MaximumNorm > float.MaxValue);
        Assert.True(cubic.MinimumNorm > 1.99);
    }

    /// <summary>Unrepresentable per-second derivatives refuse instead of silently flattening or overflowing raw components.</summary>
    [Fact]
    public void UnrepresentableNormalizedDerivativesRefuse()
    {
        float[] values = [0, 0, 0, 0, 0, 0, 0, 2, 1, 0, 0, 0,
            1, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0];
        Assert.Throws<NotSupportedException>(() => Analyze([0, float.Epsilon], values, SceneInterpolation.Hermite));
        values[8] = float.Epsilon;
        values[12] = float.Epsilon;
        Assert.Throws<NotSupportedException>(() => Analyze([-float.MaxValue, float.MaxValue], values, SceneInterpolation.Hermite));
    }

    /// <summary>Complete source validation rejects malformed shape, declarations, unused tangent fields and invalid time order.</summary>
    [Fact]
    public void MalformedImmediateSourcesRefuse()
    {
        float[] values = [0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0];
        Assert.Throws<ArgumentNullException>(() => Analyze(null!, values, SceneInterpolation.Hermite));
        Assert.Throws<ArgumentNullException>(() => Analyze([0], null!, SceneInterpolation.Hermite));
        Assert.Throws<ArgumentException>(() => Analyze([], [], SceneInterpolation.Hermite));
        Assert.Throws<ArgumentException>(() => Analyze([0], [0, 0, 0, 1], SceneInterpolation.CubicSpline));
        foreach (var interpolation in new[] { SceneInterpolation.Linear, SceneInterpolation.Step,
            SceneInterpolation.BSpline, SceneInterpolation.GamebryoSquad, SceneInterpolation.GamebryoCounterWarpedNlerp })
            Assert.Throws<ArgumentOutOfRangeException>(() => Analyze([0], values, interpolation));
        foreach (var time in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.Throws<ArgumentException>(() => Analyze([time], values, SceneInterpolation.Hermite));
        foreach (var times in new float[][] { [0, 0], [1, 0], [0, float.NaN] })
            Assert.Throws<ArgumentException>(() => Analyze(times, values.Concat(values).ToArray(), SceneInterpolation.Hermite));
        foreach (var field in new[] { 0, 4, 11 })
        {
            var invalid = values.ToArray();
            invalid[field] = float.NaN;
            Assert.Throws<ArgumentException>(() => Analyze([0], invalid, SceneInterpolation.Hermite));
        }
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneQuaternionPolynomialAdmission.Analyze([0], values,
            SceneInterpolation.Hermite, [new(0, 0, 0)], null, token));
        Assert.Throws<ArgumentNullException>(() => SceneQuaternionPolynomialAdmission.Analyze([0], [0, 0, 0, 1],
            SceneInterpolation.Tbc, null, null, token));
        Assert.Throws<ArgumentException>(() => SceneQuaternionPolynomialAdmission.Analyze([0], [0, 0, 0, 1],
            SceneInterpolation.Tbc, [null!], null, token));
        Assert.Throws<ArgumentException>(() => SceneQuaternionPolynomialAdmission.Analyze([0, 1], [0, 0, 0, 1, 0, 0, 0, 2],
            SceneInterpolation.Tbc, [new(0, 0, 0), new(0, 0, 0)], null, token));
        Assert.Throws<ArgumentException>(() => SceneQuaternionPolynomialAdmission.Analyze([0], [0, 0, 0, 1],
            SceneInterpolation.Tbc, [new(0, 0, 0)], new([1], [1]), token));
    }

    /// <summary>Bounded source admission refuses before indexing oversized lists and cancellation never publishes partial results.</summary>
    [Fact]
    public void KeyWorkBudgetAndCancellationRefuseBeforeSourceTraversal()
    {
        Assert.InRange(SceneQuaternionPolynomialAdmission.MaximumKeys, 1, 1_048_576);
        Assert.Throws<NotSupportedException>(() => Analyze(new CountOnlyList(SceneQuaternionPolynomialAdmission.MaximumKeys + 1),
            new CountOnlyList(0), SceneInterpolation.Hermite));
        Assert.Throws<OperationCanceledException>(() => SceneQuaternionPolynomialAdmission.Analyze(new CountOnlyList(1),
            new CountOnlyList(12), SceneInterpolation.Hermite, null, null, new CancellationToken(true)));
    }

    /// <summary>Irregular probe amounts validate the certificate; they do not participate in admission.</summary>
    private static readonly double[] SampleAmounts = [0, .001, .0625, .193, .5, .713, .9375, .999, 1];

    /// <summary>Uses the test cancellation lifetime for ordinary non-TBC admission.</summary>
    private static (double MinimumNorm, double MaximumNorm, double MaximumAngularErrorDegrees,
        double MaximumComponentError, int ProofNodeCount) Analyze(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation) => SceneQuaternionPolynomialAdmission.Analyze(times, values, interpolation,
            null, null, TestContext.Current.CancellationToken);

    /// <summary>Compares independent raw Hermite evaluations to the stored derivative output under the admitted bounds.</summary>
    private static void CheckSamples(float[] times, float[] reference, float[] converted,
        (double MinimumNorm, double MaximumNorm, double MaximumAngularErrorDegrees, double MaximumComponentError,
            int ProofNodeCount) analysis)
    {
        for (var span = 0; span < times.Length - 1; span++)
            foreach (var amount in SampleAmounts)
            {
                var duration = (double)times[span + 1] - times[span];
                var original = Sample(reference, span, amount, duration, false);
                var output = Sample(converted, span, amount, duration, true);
                Assert.InRange(Norm(original), analysis.MinimumNorm, analysis.MaximumNorm);
                Assert.InRange(Distance(original, output), 0, analysis.MaximumComponentError + 1e-14);
                Assert.InRange(AngularDegrees(original, output), 0, analysis.MaximumAngularErrorDegrees + 1e-10);
            }
    }

    /// <summary>Evaluates source triples directly in the Hermite basis without calling a production sampler or converter.</summary>
    private static double[] Sample(float[] triples, int span, double amount, double duration, bool derivatives)
    {
        var squared = amount * amount;
        var cubed = squared * amount;
        var scale = derivatives ? duration : 1;
        var result = new double[4];
        for (var component = 0; component < 4; component++)
            result[component] = (2 * cubed - 3 * squared + 1) * triples[span * 12 + 4 + component] +
                (-2 * cubed + 3 * squared) * triples[(span + 1) * 12 + 4 + component] +
                (cubed - 2 * squared + amount) * scale * triples[span * 12 + 8 + component] +
                (cubed - squared) * scale * triples[(span + 1) * 12 + component];
        return result;
    }

    /// <summary>Computes an independent Euclidean component difference.</summary>
    private static double Distance(double[] first, double[] last)
    {
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            var difference = first[component] - last[component];
            squared += difference * difference;
        }
        return Math.Sqrt(squared);
    }

    /// <summary>Measures small normalized rotation differences stably through the quaternion chord.</summary>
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

    /// <summary>Measures modest independent reference vectors.</summary>
    private static double Norm(double[] values) => Math.Sqrt(values.Sum(value => value * value));

    /// <summary>Detects any accidental source access before the source-count or cancellation gate.</summary>
    private sealed class CountOnlyList(int count) : IReadOnlyList<float>
    {
        public int Count { get; } = count;
        public float this[int index] => throw new InvalidOperationException("A refused source must not be indexed.");
        public IEnumerator<float> GetEnumerator() => throw new InvalidOperationException("A refused source must not be enumerated.");
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
