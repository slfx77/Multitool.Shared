// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that numeric spline lowering preserves signed component vectors independently of rotation handling.</summary>
public sealed class ModelNumericBSplineTests
{
    /// <summary>A single cubic span retains its raw endpoints and matches an independent Bernstein polynomial.</summary>
    /// <param name="width">A numeric width outside the existing scalar and transform component cases.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void NumericComponentsMatchIndependentBezierWithoutNormalization(int width)
    {
        var controls = Controls(width);
        var curve = new SceneBSplineCurve(3, width, -2, 2, controls);
        var analysis = ModelGltfBSpline.AnalyzeNumeric(curve, TestContext.Current.CancellationToken);
        var output = ModelGltfBSpline.LowerNumeric(curve, TestContext.Current.CancellationToken);

        Assert.Equal(SceneInterpolation.CubicSpline, output.Interpolation);
        Assert.Equal(2, analysis.KeyCount);
        Assert.Equal(analysis.KeyCount, output.Times.Length);
        Assert.Equal(new float[] { -2, 2 }, output.Times);
        Assert.Equal(6 * width, output.Values.Length);
        Assert.InRange(analysis.Error, 0, 1e-8);
        Assert.True(analysis.Magnitude > 1);
        for (var component = 0; component < width; component++)
        {
            // Endpoint vectors have magnitude above one and a negative dot product.
            // A rotation normalization or hemisphere correction would change these exact values.
            Assert.Equal(controls[component], output.Values[width + component]);
            Assert.Equal(controls[3 * width + component], output.Values[4 * width + component]);
        }

        foreach (var amount in new[] { 0d, 0.125, 0.25, 0.5, 0.75, 0.875, 1 })
        {
            var squaredError = 0d;
            for (var component = 0; component < width; component++)
            {
                var inverse = 1 - amount;
                var expected = inverse * inverse * inverse * controls[component] +
                               3 * inverse * inverse * amount * controls[width + component] +
                               3 * inverse * amount * amount * controls[2 * width + component] +
                               amount * amount * amount * controls[3 * width + component];
                var square = amount * amount;
                var cube = square * amount;
                var actual = (2 * cube - 3 * square + 1) * output.Values[width + component] +
                             (cube - 2 * square + amount) * 4 * output.Values[2 * width + component] +
                             (-2 * cube + 3 * square) * output.Values[4 * width + component] +
                             (cube - square) * 4 * output.Values[3 * width + component];
                squaredError += (actual - expected) * (actual - expected);
            }

            Assert.InRange(Math.Sqrt(squaredError), 0, analysis.Error);
        }

        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>Both numeric operations propagate cancellation while leaving the signed raw source unchanged.</summary>
    [Fact]
    public void CancellationPreservesSourceComponentsAndDomain()
    {
        var controls = Controls(4);
        var curve = new SceneBSplineCurve(3, 4, -2, 2, controls);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => ModelGltfBSpline.AnalyzeNumeric(curve, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfBSpline.LowerNumeric(curve, cancellation.Token));
        Assert.Equal(controls, curve.ControlPoints);
        Assert.Equal(-2f, curve.StartSeconds);
        Assert.Equal(2f, curve.StopSeconds);
    }

    /// <summary>Provides integer controls whose cubic derivatives over four seconds are exactly representable.</summary>
    private static float[] Controls(int width)
    {
        return width == 2
            ? [2, -4, 5, -1, -3, 8, -10, 12]
            : [2, -4, 6, -8, 5, -1, 3, -7, -3, 8, -5, 9, -10, 12, -14, 16];
    }
}
