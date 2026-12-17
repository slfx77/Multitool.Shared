// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks bounded quaternion conversion with analytic extrema, refusal and cancellation fixtures.</summary>
public sealed class ModelGltfQuaternionSplineTests
{
    private static readonly float[] LinearControls = [0, 0, 0, 2, 0, 0, 1, 1];
    private static readonly float[] SingularControls = [0, 0, 0, 1, 0, 0, 0, -1];
    private static readonly float[] StepControls = [0, 0, 0, 2, 0, 0, 1, 1, 0, 0, 2, 0];
    private static readonly short[] CompactControls = [0, 0, 0, 32767, 0, 0, 12000, 26000];

    /// <summary>A 170-degree source turn retains its normalized component path rather than becoming one endpoint slerp.</summary>
    [Fact]
    public void LargeTurnRespectsItsDeclaredAngularBound()
    {
        var z = (float)Math.Sin(42.5 * Math.PI / 180);
        var w = (float)Math.Cos(42.5 * Math.PI / 180);
        var curve = new SceneBSplineCurve(1, 4, 0, 1, [0, 0, -z, w, 0, 0, z, w]);
        var analysis = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.True(analysis.IsSupported, analysis.Reason);
        var output = ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken);
        Assert.True(output.Times.Length > 2);
        Assert.InRange(analysis.MaximumErrorDegrees, 0, 0.1);
        var key = 0;
        for (var index = 0; index <= 4096; index++)
        {
            var time = index / 4096d;
            while (key + 2 < output.Times.Length && time > output.Times[key + 1])
            {
                key++;
            }

            var first = 2 * Math.Atan2(output.Values[key * 4 + 2], output.Values[key * 4 + 3]);
            var last = 2 * Math.Atan2(output.Values[(key + 1) * 4 + 2], output.Values[(key + 1) * 4 + 3]);
            var amount = (time - output.Times[key]) / ((double)output.Times[key + 1] - output.Times[key]);
            var actual = first + amount * (last - first);
            var expected = 2 * Math.Atan2(-z + 2d * z * time, w);
            Assert.InRange(Math.Abs(actual - expected), 0, analysis.MaximumErrorRadians);
        }
    }

    /// <summary>Every emitted interval encloses the exact stationary errors of a normalized planar source line.</summary>
    /// <remarks>
    ///     This oracle solves all extrema rather than checking only a time grid. With source
    ///     (z,w)=(u,2-u), phi'(u)=2/(2u²-4u+4). Subtracting the emitted slerp's constant angular slope
    ///     therefore gives a quadratic whose real roots, together with interval endpoints, exhaust the extrema.
    /// </remarks>
    [Fact]
    public void CertificateEnclosesAnalyticExtremaIncludingRoundedTimes()
    {
        var curve = new SceneBSplineCurve(1, 4, 0.2f, 2.9f, LinearControls);
        var analysis = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.True(analysis.IsSupported, analysis.Reason);
        Assert.InRange(analysis.MaximumErrorDegrees, 0, 0.1);
        var output = ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Linear, output.Interpolation);
        Assert.Equal(analysis.KeyCount, output.Times.Length);
        Assert.True(output.Times.Length > 2);
        Assert.Equal(curve.StartSeconds, output.Times[0]);
        Assert.Equal(curve.StopSeconds, output.Times[^1]);
        var duration = (double)curve.StopSeconds - curve.StartSeconds;
        var actualMaximum = 0d;
        for (var key = 0; key + 1 < output.Times.Length; key++)
        {
            var a = (output.Times[key] - (double)curve.StartSeconds) / duration;
            var b = (output.Times[key + 1] - (double)curve.StartSeconds) / duration;
            var first = Math.Atan2(output.Values[key * 4 + 2], output.Values[key * 4 + 3]);
            var last = Math.Atan2(output.Values[(key + 1) * 4 + 2], output.Values[(key + 1) * 4 + 3]);
            var slope = (last - first) / (b - a);
            actualMaximum = Math.Max(actualMaximum, Error(a, a, b, first, last));
            actualMaximum = Math.Max(actualMaximum, Error(b, a, b, first, last));
            var discriminant = 16 - 8 * (4 - 2 / slope);
            if (discriminant < 0)
            {
                continue;
            }

            var root = Math.Sqrt(discriminant);
            var lower = (4 - root) / 4;
            var upper = (4 + root) / 4;
            if (lower >= a && lower <= b)
            {
                actualMaximum = Math.Max(actualMaximum, Error(lower, a, b, first, last));
            }

            if (upper >= a && upper <= b)
            {
                actualMaximum = Math.Max(actualMaximum, Error(upper, a, b, first, last));
            }
        }

        Assert.True(actualMaximum > 0);
        Assert.InRange(actualMaximum, 0, analysis.MaximumErrorRadians);
        Assert.Equal(LinearControls, curve.ControlPoints);
    }

    /// <summary>Compact Float32 source decoding is admitted without replacing or expanding its original control buffer.</summary>
    [Fact]
    public void CompactSourceRetainsItsEncoding()
    {
        var curve = new SceneBSplineCurve(1, 4, 0.125f, 3.5f, CompactControls, 0, 1);
        var first = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        var second = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.True(first.IsSupported, first.Reason);
        Assert.Equal(first, second);
        Assert.Equal(first.KeyCount,
            ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken).Times.Length);
        Assert.Equal(CompactControls, curve.QuantizedControlPoints);
        Assert.Empty(curve.ControlPoints);
    }

    /// <summary>Degree-zero jumps retain exact source boundaries and normalized held values, including positive starts.</summary>
    [Fact]
    public void StepRetainsExactJumpsAndEndpointHold()
    {
        var curve = new SceneBSplineCurve(0, 4, 2, 5, StepControls);
        var output = ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken);
        Assert.Equal(SceneInterpolation.Step, output.Interpolation);
        Assert.Equal(4, output.Times.Length);
        for (var key = 0; key < output.Times.Length; key++)
        {
            Assert.Equal(2 + key, output.Times[key]);
        }

        Assert.Equal(1, output.Values[3]);
        Assert.Equal(1, output.Values[10]);
        Assert.Equal(1, output.Values[14]);
    }

    /// <summary>Unsafe curves produce explicit refusal rather than sampled keys or silently shifted jumps.</summary>
    /// <param name="failure">The independent admission condition.</param>
    [Theory]
    [InlineData("zero crossing")]
    [InlineData("rounded jump")]
    [InlineData("collapsed time")]
    public void UnsupportedDomainsRefuseBeforeEmission(string failure)
    {
        var curve = failure switch
        {
            "zero crossing" => new SceneBSplineCurve(1, 4, 0, 1, SingularControls),
            "rounded jump" => new SceneBSplineCurve(0, 4, 0, 1, StepControls),
            _ => new SceneBSplineCurve(1, 4, 1, MathF.BitIncrement(1), LinearControls)
        };
        var analysis = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.False(analysis.IsSupported);
        Assert.False(string.IsNullOrWhiteSpace(analysis.Reason));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     A signed domain converts in its own source time. Only a clocked channel can present one, because
    ///     document validation rejects signed times without a clock, and the clock stage retimes these keys afterwards.
    /// </summary>
    [Fact]
    public void SignedDomainEmitsKeysInItsOwnSourceTime()
    {
        var curve = new SceneBSplineCurve(1, 4, -1, 1, LinearControls);
        var analysis = ModelGltfQuaternionSpline.Analyze(curve, TestContext.Current.CancellationToken);
        Assert.True(analysis.IsSupported, analysis.Reason);
        var output = ModelGltfQuaternionSpline.Emit(curve, TestContext.Current.CancellationToken);
        Assert.Equal(-1f, output.Times[0]);
        Assert.Equal(1f, output.Times[^1]);
        Assert.Equal(analysis.KeyCount, output.Times.Length);
        for (var index = 1; index < output.Times.Length; index++)
        {
            Assert.True(output.Times[index] > output.Times[index - 1]);
        }
    }

    /// <summary>Cancellation is not relabeled as an unsupported source curve.</summary>
    [Fact]
    public void CancellationPropagatesWithoutChangingSource()
    {
        var curve = new SceneBSplineCurve(1, 4, 0, 1, LinearControls);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfQuaternionSpline.Analyze(curve, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfQuaternionSpline.Emit(curve, cancellation.Token));
        Assert.Equal(LinearControls, curve.ControlPoints);
    }

    /// <summary>Evaluates exact planar source-versus-slerp angular error at one analytically selected parameter.</summary>
    private static double Error(double u, double start, double stop, double firstAngle, double lastAngle)
    {
        var source = Math.Atan2(u, 2 - u);
        var output = firstAngle + (lastAngle - firstAngle) * (u - start) / (stop - start);
        return 2 * Math.Abs(source - output);
    }
}
