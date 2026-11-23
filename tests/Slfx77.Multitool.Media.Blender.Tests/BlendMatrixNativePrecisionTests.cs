// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the bounded matrix-clock correction while keeping ordinary native handle admission strict.</summary>
public sealed class BlendMatrixNativePrecisionTests
{
    /// <summary>Only erased ordinates change, preserving other component curvature and bounding the complete polynomial.</summary>
    [Fact]
    public void CollapsedOrdinatesKeepCubicCurvatureWithinTheReportedAggregateBound()
    {
        float[] times = [MathF.BitIncrement(.5f), 1.5f];
        var source = CubicValues(2, 1.5f);
        source[0] = 123;
        source[32] = 1.3623922E-08f;
        source[48] = -2E-08f;
        source[33] = 3;
        source[49] = -3;
        source[80] = -123;
        var output = (float[])source.Clone();
        var precision = Precision(2E-07);
        Assert.Throws<NotSupportedException>(() => Validate(times, source));

        var error = BlendAnimationMatrixNativePrecision.Apply(times, output, SceneInterpolation.CubicSpline,
            null, precision, 3E-07, TestContext.Current.CancellationToken);

        Validate(times, output);
        Assert.Equal(0, output[32]);
        Assert.Equal(0, output[48]);
        Assert.Equal(3, output[33]);
        Assert.Equal(-3, output[49]);
        Assert.Equal(123, output[0]);
        Assert.Equal(-123, output[80]);
        Assert.Equal(1.3623922E-08f, source[32]);
        Assert.Equal(-2E-08f, source[48]);
        var maximumControlChange = Math.Abs(source[48] * ((double)times[1] - times[0]) / 3);
        Assert.InRange(error, 3E-07 + maximumControlChange, 3.07E-07);
        Assert.InRange(precision.Combined(error), 5E-07 + maximumControlChange, 5.07E-07);
        for (var sample = 0; sample <= 64; sample++)
        {
            var u = sample / 64.0;
            for (var component = 0; component < 16; component++)
            {
                Assert.InRange(Math.Abs(Sample(source, times, component, u) - Sample(output, times, component, u)),
                    0, error - 3E-07);
            }
        }
    }

    /// <summary>Prior source and clock charges leave one shared allowance, checked before any derivative changes.</summary>
    [Fact]
    public void ExhaustedAggregateBudgetRefusesBeforeMutation()
    {
        float[] times = [0, 1];
        var values = CubicValues(2, 1);
        values[32] = 3E-08f;
        var original = (float[])values.Clone();
        var precision = Precision(9.8E-07);
        Assert.True(precision.Admits(1.5E-08));

        var error = Assert.Throws<NotSupportedException>(() => BlendAnimationMatrixNativePrecision.Apply(
            times, values, SceneInterpolation.CubicSpline, null, precision, 1.5E-08,
            TestContext.Current.CancellationToken));

        Assert.Contains("aggregate", error.Message, StringComparison.Ordinal);
        Assert.Equal(original, values);
    }

    /// <summary>A collapsed native ordinate is not by itself permission to erase a large absolute control displacement.</summary>
    [Fact]
    public void LargeCollapsedDisplacementMustSatisfyTheDeclaredDomain()
    {
        float[] times = [0, 1];
        var values = CubicValues(2, 100_000_000);
        values[32] = 6;
        var original = (float[])values.Clone();
        Assert.Throws<NotSupportedException>(() => Validate(times, values));

        Assert.Throws<NotSupportedException>(() => BlendAnimationMatrixNativePrecision.Apply(times, values,
            SceneInterpolation.CubicSpline, null, Precision(), 0, TestContext.Current.CancellationToken));

        Assert.Equal(original, values);
    }

    /// <summary>The fixed magnitude factor scales the new error exactly once while prior conversion remains separate.</summary>
    [Fact]
    public void FixedMagnitudeDomainScalesTheMaximumChangedControl()
    {
        float[] times = [0, 1];
        var values = CubicValues(2, 100_000_000);
        values[32] = 6;
        var precision = new SceneClockPrecision(1E-06, "matrix / fixed magnitude", "ratio", 1E-08, false, false, 1E-07);

        var error = BlendAnimationMatrixNativePrecision.Apply(times, values, SceneInterpolation.CubicSpline,
            null, precision, 0, TestContext.Current.CancellationToken);

        Assert.InRange(error, 2E-08, 2.00000000000001E-08);
        Assert.InRange(precision.Combined(error), 1.2E-07, 1.20000000000001E-07);
        Assert.Equal(1E-07, precision.PriorError);
        Validate(times, values);
    }

    /// <summary>Mixed linear bridges retain their unused derivatives, and only the adjacent active cubic handles change.</summary>
    [Fact]
    public void MixedPoliciesOnlyChangeActiveCubicControls()
    {
        float[] times = [0, 1, 2];
        SceneInterpolation[] segments = [SceneInterpolation.Linear, SceneInterpolation.CubicSpline];
        var values = CubicValues(3, 1);
        values[32] = values[48] = values[80] = values[96] = 3E-08f;

        var error = BlendAnimationMatrixNativePrecision.Apply(times, values, SceneInterpolation.CubicSpline,
            segments, Precision(), 0, TestContext.Current.CancellationToken);

        Assert.True(error > 0);
        Assert.Equal(3E-08f, values[32]);
        Assert.Equal(3E-08f, values[48]);
        Assert.Equal(0, values[80]);
        Assert.Equal(0, values[96]);
        Validate(times, values, segments);
    }

    /// <summary>Independent time-coordinate collapse is still refused after a bounded ordinate correction.</summary>
    [Fact]
    public void NativeTimeHandleCollapseRemainsUnsupported()
    {
        float[] times = [1, MathF.BitIncrement(1)];
        var values = CubicValues(2, 1);
        values[32] = 1E-05f;

        var error = BlendAnimationMatrixNativePrecision.Apply(times, values, SceneInterpolation.CubicSpline,
            null, Precision(), 0, TestContext.Current.CancellationToken);

        Assert.True(error > 0);
        Assert.Equal(0, values[32]);
        Assert.Throws<NotSupportedException>(() => Validate(times, values));
    }

    /// <summary>Curves without cubic controls keep their existing error and every stored component exactly.</summary>
    [Fact]
    public void LinearOutputHasNoTangentCharge()
    {
        float[] times = [0, 1];
        var values = Enumerable.Repeat(1f, 32).ToArray();
        var original = (float[])values.Clone();

        var error = BlendAnimationMatrixNativePrecision.Apply(times, values, SceneInterpolation.Linear,
            null, Precision(), 2E-07, TestContext.Current.CancellationToken);

        Assert.Equal(2E-07, error);
        Assert.Equal(original, values);
    }

    /// <summary>Cancellation leaves the unpublished buffer unchanged when requested before the certificate pass.</summary>
    [Fact]
    public void CancellationPrecedesChanges()
    {
        float[] times = [0, 1];
        var values = CubicValues(2, 1);
        values[32] = 3E-08f;
        var original = (float[])values.Clone();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => BlendAnimationMatrixNativePrecision.Apply(times, values,
            SceneInterpolation.CubicSpline, null, Precision(), 0, cancellation.Token));

        Assert.Equal(original, values);
    }

    /// <summary>Creates an explicit fixed-domain policy without embedding source conversion in the returned clock charge.</summary>
    private static SceneClockPrecision Precision(double prior = 0)
    {
        return new SceneClockPrecision(1E-06, "local matrix components / fixed magnitude", "ratio", 1, false, false,
            prior);
    }

    /// <summary>Creates key values with zero incoming and outgoing derivatives.</summary>
    private static float[] CubicValues(int count, float value)
    {
        var result = new float[count * 48];
        for (var key = 0; key < count; key++)
        {
            Array.Fill(result, value, key * 48 + 16, 16);
        }

        return result;
    }

    /// <summary>Uses the unchanged native gate for a full matrix binding.</summary>
    private static void Validate(float[] times, float[] values, SceneInterpolation[]? segments = null)
    {
        var curve = new BlendAnimationCurve("matrix-tracks", 0, 0, "LocalMatrix", 0, 16, times, values,
            SceneInterpolation.CubicSpline, SceneAnimationChannelState.Keyed, null, null, null, null);
        BlendAnimationNativeCurve.Validate(curve, times, values, SceneInterpolation.CubicSpline,
            segments, TestContext.Current.CancellationToken);
    }

    /// <summary>Independently samples the raw Hermite polynomial for regression, without using samples for admission.</summary>
    private static double Sample(float[] values, float[] times, int component, double u)
    {
        var h = (double)times[1] - times[0];
        var v = 1 - u;
        return (1 + 2 * u) * v * v * values[16 + component] + u * v * v * h * values[32 + component] +
            u * u * (3 - 2 * u) * values[64 + component] - u * u * v * h * values[48 + component];
    }
}
