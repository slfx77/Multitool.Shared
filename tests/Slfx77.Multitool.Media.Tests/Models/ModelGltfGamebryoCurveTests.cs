// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks continuous Gamebryo export certificates against independent planar polynomial extrema.</summary>
public sealed class ModelGltfGamebryoCurveTests
{
    /// <summary>Every emitted interval encloses the extrema of the analytic source-versus-slerp angular error.</summary>
    /// <remarks>
    ///     For planar source keys, the exact half-angle is atan2(z,w). Its derivative is
    ///     D*f'(u)/(z²+w²), where f is the cubic counter-warp and D is the endpoint determinant.
    ///     Subtracting the emitted constant angular slope gives a degree-six polynomial. Its real roots,
    ///     together with each interval's endpoints, exhaust the continuous error extrema; no FPS grid is used.
    /// </remarks>
    /// <param name="fixture">A half-turn, nonuniform reverse turn, or authored negative-dot long arc.</param>
    [Theory]
    [InlineData("half-turn")]
    [InlineData("unequal spans")]
    [InlineData("authored signs")]
    public void CertificateEnclosesIndependentAnalyticExtrema(string fixture)
    {
        float[] times = fixture switch
        {
            "unequal spans" => [0.2f, 2.9f, 3.125f], "authored signs" => [2, 10], _ => [0, 1]
        };
        float[] values = fixture switch
        {
            "unequal spans" => [0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1],
            "authored signs" => [0, 0, 0, 1, 0, 0, 0.8660254f, -0.5f],
            _ => [0, 0, 0, 1, 0, 0, 1, 0]
        };
        var track = Rotation(times, values);
        var curve = new ModelGltfGamebryoCurve(track);
        var analysis = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.True(analysis.IsSupported, analysis.Reason);
        Assert.InRange(analysis.MaximumErrorDegrees, 0, 0.1);
        var output = ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Linear, output.Interpolation);
        Assert.Equal(analysis.KeyCount, output.Times.Length);
        Assert.True(output.Times.Length > track.Times.Count);
        Assert.Equal(times[0], output.Times[0]);
        Assert.Equal(times[^1], output.Times[^1]);
        foreach (var time in times)
        {
            Assert.Contains(time, output.Times);
        }

        var maximum = 0d;
        var span = 0;
        for (var key = 0; key + 1 < output.Times.Length; key++)
        {
            Assert.True(output.Times[key + 1] > output.Times[key]);
            while (span + 2 < times.Length && output.Times[key] >= times[span + 1])
            {
                span++;
            }

            var duration = (double)times[span + 1] - times[span];
            var a = (output.Times[key] - (double)times[span]) / duration;
            var b = (output.Times[key + 1] - (double)times[span]) / duration;
            Assert.InRange(a, 0, 1);
            Assert.InRange(b, 0, 1);
            var first = Math.Atan2(output.Values[key * 4 + 2], output.Values[key * 4 + 3]);
            var last = Math.Atan2(output.Values[(key + 1) * 4 + 2], output.Values[(key + 1) * 4 + 3]);
            var z = (double)values[span * 4 + 2];
            var w = (double)values[span * 4 + 3];
            var dz = values[(span + 1) * 4 + 2] - z;
            var dw = values[(span + 1) * 4 + 3] - w;
            // The literal coefficient is evaluated in Float32, independently of the source helper.
            var dot = values[span * 4 + 3] * values[(span + 1) * 4 + 3] +
                      values[span * 4 + 2] * values[(span + 1) * 4 + 2];
            var attenuation = 1f - 0.8227969f * dot;
            var correction = (double)(0.5854922f * attenuation * attenuation);
            double[] warp = [0, 1 + correction, -3 * correction, 2 * correction];
            var stationary = StationaryPolynomial(z, w, dz, dw, warp, (last - first) / (b - a));
            foreach (var u in Roots(stationary, a, b).Prepend(a).Append(b))
            {
                var amount = Evaluate(warp, u);
                var expected = Math.Atan2(z + dz * amount, w + dw * amount);
                var actual = first + (last - first) * (u - a) / (b - a);
                maximum = Math.Max(maximum, 2 * Math.Abs(expected - actual));
            }
        }

        Assert.True(maximum > 0);
        Assert.InRange(maximum, 0, analysis.MaximumErrorRadians);
        if (fixture == "authored signs")
        {
            Assert.True(output.Values[^1] < 0);
        }

        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
        Assert.Equal(SceneInterpolation.GamebryoCounterWarpedNlerp, track.Interpolation);
    }

    /// <summary>An undefined or ill-conditioned normalized path and collapsed output times require explicit refusal.</summary>
    /// <param name="failure">The independent mathematical or Float32 timeline hazard.</param>
    [Theory]
    [InlineData("antipodal")]
    [InlineData("near antipodal")]
    [InlineData("collapsed time")]
    public void UnsafeCurvesRefuseInsteadOfRepairingSource(string failure)
    {
        float[] times = failure == "collapsed time" ? [1, MathF.BitIncrement(1)] : [0, 1];
        float[] values = failure switch
        {
            "antipodal" => [0, 0, 0, 1, 0, 0, 0, -1],
            "near antipodal" => [0, 0, 0, 1, 1e-13f, 0, 0, -1],
            _ => [0, 0, 0, 1, 0, 0, 1, 0]
        };
        var track = Rotation(times, values);
        var curve = new ModelGltfGamebryoCurve(track);
        var analysis = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.False(analysis.IsSupported);
        Assert.False(string.IsNullOrWhiteSpace(analysis.Reason));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken));
        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
    }

    /// <summary>Canceled certificate and emission operations propagate cancellation without rewriting keys or signs.</summary>
    [Fact]
    public void CancellationPreservesSource()
    {
        float[] times = [0.2f, 2.9f];
        float[] values = [0, 0, 0, 1, 0, 0, 1, 0];
        var track = Rotation(times, values);
        var curve = new ModelGltfGamebryoCurve(track);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfQuaternionSpline.Analyze(curve, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfQuaternionSpline.Emit(curve, cancellation.Token));
        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
    }

    /// <summary>Forms D*f' minus output slope times the squared source norm, in increasing polynomial order.</summary>
    private static double[] StationaryPolynomial(double z, double w, double dz, double dw, double[] warp, double slope)
    {
        var result = new double[7];
        result[0] = -slope * (z * z + w * w);
        var cross = 2 * (z * dz + w * dw);
        var squared = dz * dz + dw * dw;
        var determinant = dz * w - z * dw;
        for (var i = 0; i < warp.Length; i++)
        {
            result[i] -= slope * cross * warp[i];
            if (i > 0)
            {
                result[i - 1] += determinant * i * warp[i];
            }

            for (var j = 0; j < warp.Length; j++)
            {
                result[i + j] -= slope * squared * warp[i] * warp[j];
            }
        }

        return result;
    }

    /// <summary>Isolates polynomial roots between derivative roots, where each open interval is monotone.</summary>
    /// <remarks>
    ///     This independent low-degree oracle uses derivative recursion and bisection, not the exporter's
    ///     Bernstein controls, subdivision decisions, source sampler, or claimed certificate.
    /// </remarks>
    private static IEnumerable<double> Roots(double[] coefficients, double start, double stop)
    {
        var degree = coefficients.Length - 1;
        while (degree > 0 && coefficients[degree] == 0)
        {
            degree--;
        }

        if (degree == 0)
        {
            yield break;
        }

        if (degree == 1)
        {
            var root = -coefficients[0] / coefficients[1];
            if (root > start && root < stop)
            {
                yield return root;
            }

            yield break;
        }

        var derivative = new double[degree];
        for (var i = 1; i <= degree; i++)
        {
            derivative[i - 1] = i * coefficients[i];
        }

        var boundaries = Roots(derivative, start, stop).Prepend(start).Append(stop).ToArray();
        for (var i = 0; i + 1 < boundaries.Length; i++)
        {
            var left = boundaries[i];
            var right = boundaries[i + 1];
            var first = Evaluate(coefficients, left);
            var last = Evaluate(coefficients, right);
            if (first == 0)
            {
                yield return left;
            }

            if (last == 0)
            {
                yield return right;
            }

            if (first == 0 || last == 0 || Math.Sign(first) == Math.Sign(last))
            {
                continue;
            }

            for (var iteration = 0; iteration < 64; iteration++)
            {
                var middle = left + (right - left) / 2;
                var value = Evaluate(coefficients, middle);
                if (value == 0)
                {
                    left = right = middle;
                    break;
                }

                if (Math.Sign(value) == Math.Sign(first))
                {
                    left = middle;
                    first = value;
                }
                else
                {
                    right = middle;
                }
            }

            yield return left + (right - left) / 2;
        }
    }

    /// <summary>Evaluates increasing-order polynomial coefficients with Horner's rule.</summary>
    private static double Evaluate(double[] coefficients, double value)
    {
        var result = 0d;
        for (var i = coefficients.Length - 1; i >= 0; i--)
        {
            result = result * value + coefficients[i];
        }

        return result;
    }

    /// <summary>Retains exact source keys under the explicitly named rotation policy.</summary>
    private static SceneTransformTrack Rotation(float[] times, float[] values)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoCounterWarpedNlerp);
    }
}
