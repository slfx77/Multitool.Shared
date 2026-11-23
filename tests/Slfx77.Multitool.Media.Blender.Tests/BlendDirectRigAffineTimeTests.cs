// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the exact native affine-time branch without treating nearby cubic coefficients as zero.</summary>
public sealed class BlendDirectRigAffineTimeTests
{
    /// <summary>A real emitted Reporter time span admits a narrow native range without changing its clock or controls.</summary>
    [Fact]
    public void ReporterStoredTimeControlsRetainSubwindowCorrelation()
    {
        // Original package translation span 2, in seconds. Values are independent synthetic data.
        const float start = .06414063274860382f;
        const float stop = .12661460041999817f;
        var curve = Curve(start, .0849652886390686f, .10578994452953339f, stop,
            [2, 3, 4], [3, 4, 5], [4, 5, 6], [5, 6, 7]);
        var low = start + (stop - start) * .35f;
        var high = start + (stop - start) * .38f;
        var range = curve.Enclose(low, high, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        Assert.False(range.UsesWholeBezierSegments);
        Assert.False(range.IncludesBezierFailureZero);
        Assert.InRange(range.Components[0].Low, 3.0499, 3.0501);
        Assert.InRange(range.Components[0].High, 3.1399, 3.1401);
        Assert.True(range.Components[0].High - range.Components[0].Low < .091);
        ContainsPoints(curve, range, low, (low + high) / 2, high);
    }

    /// <summary>A proved affine clock preserves curved value controls instead of replacing the curve with a line.</summary>
    [Fact]
    public void AffineTimeStillBoundsNonlinearValueMotion()
    {
        var curve = Curve(0, .25f, .5f, .75f, [2, 3, 4], [4, 5, 6], [4, 5, 6], [2, 3, 4]);
        var range = curve.Enclose(.37f, .38f, TestContext.Current.CancellationToken);
        Assert.False(range.IncludesBezierFailureZero);
        Assert.InRange(range.Components[0].Low, 3.499, 3.5);
        Assert.InRange(range.Components[0].High, 3.5, 3.501);
        ContainsPoints(curve, range, .37f, .375f, .38f);
    }

    /// <summary>Exact first and final keys remain included across a complete proved span, without synthetic failure zero.</summary>
    [Fact]
    public void CompleteAffineWindowRetainsBothKeyOwners()
    {
        var curve = Curve(0, .25f, .5f, .75f, [2, 3, 4], [3, 4, 5], [4, 5, 6], [5, 6, 7]);
        var range = curve.Enclose(0, .75f, TestContext.Current.CancellationToken);
        Assert.False(range.UsesWholeBezierSegments);
        Assert.False(range.IncludesBezierFailureZero);
        Assert.InRange(range.Components[0].Low, 1.9999, 2);
        Assert.InRange(range.Components[0].High, 5, 5.0001);
        ContainsPoints(curve, range, 0, .375f, .75f);
    }

    /// <summary>A one-bit handle edit invalidates exact algebra and retains the conservative general solver path.</summary>
    [Fact]
    public void OneUlpHandleEditKeepsUncertainRootOwnership()
    {
        var curve = Curve(0, MathF.BitIncrement(.25f), .5f, .75f,
            [2, 3, 4], [3, 4, 5], [4, 5, 6], [5, 6, 7]);
        var range = curve.Enclose(.37f, .38f, TestContext.Current.CancellationToken);
        Assert.True(range.IsBounded);
        Assert.True(range.UsesWholeBezierSegments);
        Assert.True(range.IncludesBezierFailureZero);
        Assert.InRange(0d, range.Components[0].Low, range.Components[0].High);
        ContainsPoints(curve, range, .37f, .375f, .38f);
    }

    /// <summary>Rounded cancellation, wide exponent gaps, subnormal arithmetic and overflow cannot authorize this shortcut.</summary>
    [Theory]
    [InlineData(0f, .33333334f, .6666667f, 1f)]
    [InlineData(1e-20f, 1f, 2f, 3f)]
    [InlineData(0f, float.Epsilon, 2 * float.Epsilon, 3 * float.Epsilon)]
    [InlineData(2e38f, 2.4e38f, 2.8e38f, 3.2e38f)]
    public void UnprovedCoefficientArithmeticKeepsGeneralFallback(float a, float b, float c, float d)
    {
        Assert.False(BlendDirectRigAffineTime.TryEnclose(a, b, c, d, a, d, out _));
    }

    private static BlendDirectRigCurveEvaluator Curve(float first, float right, float left, float last,
        float[] firstValues, float[] rightValues, float[] leftValues, float[] lastValues)
    {
        var channel = new BlendDirectRigChannel(0, "location", 3, [first, last], [.. firstValues, .. lastValues],
            ["BEZIER"], [first, left], [right, last], [.. firstValues, .. leftValues], [.. rightValues, .. lastValues]);
        return new(channel, last, TestContext.Current.CancellationToken);
    }

    private static void ContainsPoints(BlendDirectRigCurveEvaluator curve, BlendDirectRigCurveRange range, params float[] times)
    {
        Span<float> point = stackalloc float[3];
        foreach (var time in times)
        {
            curve.Evaluate(time * 32, point);
            for (var component = 0; component < point.Length; component++)
            {
                Assert.InRange(point[component], range.Components[component].Low, range.Components[component].High);
            }
        }
    }
}
