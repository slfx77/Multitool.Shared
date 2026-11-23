// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks continuous rounding-cell evidence without turning ordinary intervals into selector bridges.</summary>
public sealed class SceneGranny1SrtAdjacentTimeConversionTests
{
    /// <summary>Signed adjacent inputs enclose the actual runtime jump at the rounding midpoint and tighten the broad proof.</summary>
    /// <param name="first">The signed left endpoint within one unchanged selector.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void AdjacentSameSelectorCoversContinuousRoundingCells(float first)
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [-2, 2];
        float[] controls = [-2, 0, 0, 2, 0, 0];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, times, controls), null, cancellationToken: token);
        var last = MathF.BitIncrement(first);
        var broad = SceneGranny1SrtCertificate.Enclose(source, first, last, token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, first, last, token);
        var segment = Assert.Single(result.Segments);
        Assert.Equal(2, result.Times.Count);
        Assert.Equal(SceneInterpolation.Linear, segment.Interpolation);
        Assert.False(segment.IsSelectorBridge);
        Assert.Equal(0, segment.MaximumBoundaryShiftSeconds);
        Assert.True(segment.MaximumAbsoluteRuntimeError <
                    broad.Components.Max(static lane => lane.MaximumRuntimeError));
        var midpoint = ((double)first + last) * .5;
        var runtime = source.Sample(midpoint, token).M41;
        Assert.Equal((float)midpoint, runtime);
        Assert.True(Math.Abs(midpoint - runtime) > 0);
        Assert.InRange(Math.Abs(midpoint - runtime), 0, segment.MaximumAbsoluteRuntimeError);
        AssertContinuousSamples(source, result, token);
        Assert.Equal(times, source.Translation!.Times);
        Assert.Equal(controls, source.Translation.ControlPoints);
    }

    /// <summary>Adjacent inputs retain a nonzero analytic curvature allowance alongside their discrete runtime evidence.</summary>
    [Fact]
    public void QuadraticCellPreservesTheContinuousChordBound()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(2, 3, [0, 1, 2], [0, 0, 0, 10, 0, 0, 30, 0, 0], 2), null,
            cancellationToken: token);
        const float first = .5f;
        var last = MathF.BitIncrement(first);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, first, last, token);
        var segment = Assert.Single(result.Segments);
        var width = (double)last - first;
        Assert.True(segment.MaximumAbsoluteApproximationError >= 1.25 * width * width);
        Assert.Equal(SceneInterpolation.Linear, segment.Interpolation);
        Assert.False(segment.IsSelectorBridge);
        AssertContinuousSamples(source, result, token);
    }

    /// <summary>
    ///     A descending repeated-knot transition remains a disclosed STEP loss even at signed or subnormal time
    ///     boundaries.
    /// </summary>
    /// <param name="first">The inclusive selector knot before its first representable successor.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void DescendingSelectorJumpKeepsItsSeparateStepPolicy(float first)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [first, first, first + 1], [4, 0, 0, 99, 0, 0, -3, 0, 0]), null,
            cancellationToken: token);
        var last = MathF.BitIncrement(first);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, first, last, token);
        var segment = Assert.Single(result.Segments);
        Assert.True(segment.IsSelectorBridge);
        Assert.Equal(SceneInterpolation.Step, segment.Interpolation);
        Assert.True(segment.MaximumBoundaryShiftSeconds >= (double)last - first);
        Assert.True(segment.MaximumAbsoluteBridgeError >= 7);
        Assert.Equal(4f, source.Sample(first, token).M41);
        var afterMidpoint = Math.BitIncrement(((double)first + last) * .5);
        Assert.Equal(-3f, source.Sample(afterMidpoint, token).M41);
        Assert.InRange(Math.Abs(result.Values[12] - source.Sample(afterMidpoint, token).M41),
            0, segment.MaximumAbsoluteBridgeError);
        Assert.Equal(99f, source.Translation!.ControlPoints[3]);
    }

    /// <summary>A large same-selector runtime jump cannot evade ordinary precision through an adjacent-time special case.</summary>
    [Fact]
    public void UnavoidableContinuousCellErrorStillRefusesWithoutCreatingBridge()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 2], [-1_000_000, 0, 0, 1_000_000, 0, 0]), null,
            cancellationToken: token);
        const float first = 1;
        var last = MathF.BitIncrement(first);
        var midpoint = ((double)first + last) * .5;
        var left = source.Sample(first, token).M41;
        var right = source.Sample(last, token).M41;
        var runtime = source.Sample(midpoint, token).M41;
        Assert.True(Math.Abs(((double)left + right) * .5 - runtime) > .01);
        var failure = Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, first, last, token));
        Assert.Contains("Float32 time resolution", failure.Message);
        Assert.Contains("runtime absolute=", failure.Message);
        Assert.Contains("approximation absolute=", failure.Message);
        Assert.Equal(2, source.Translation!.ControlPointCount);
    }

    /// <summary>Reversed domains and cancellation publish no adjacent-cell approximation or altered source.</summary>
    [Fact]
    public void ReversedWindowsAndCancellationRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [-2, 2], [-2, 0, 0, 2, 0, 0]), null, cancellationToken: token);
        var last = MathF.BitIncrement(1);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, last, 1, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, 1, last, canceled.Token));
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, 1, last, token);
        AssertContinuousSamples(source, result, token);
        Assert.Equal(2, source.Translation!.ControlPointCount);
    }

    /// <summary>
    ///     Compares independent real-time endpoint interpolation with actual runtime samples throughout both rounding
    ///     cells.
    /// </summary>
    /// <param name="source">The immutable native source, accepting binary64 caller time.</param>
    /// <param name="result">One ordinary adjacent segment and its complete continuous certificate.</param>
    /// <param name="token">Cancels actual source sampling.</param>
    private static void AssertContinuousSamples(SceneGranny1SrtCurve source,
        SceneGranny1SrtComponentConversionResult result, CancellationToken token)
    {
        var segment = Assert.Single(result.Segments);
        var first = (double)result.Times[0];
        var last = (double)result.Times[1];
        var midpoint = (first + last) * .5;
        double[] instants =
        [
            first, first + (last - first) * .25, Math.BitDecrement(midpoint), midpoint,
            Math.BitIncrement(midpoint), first + (last - first) * .75, last
        ];
        foreach (var time in instants)
        {
            var amount = (time - first) / (last - first);
            var emitted = (1 - amount) * result.Values[12] + amount * result.Values[28];
            var actual = source.Sample(time, token).M41;
            Assert.InRange(Math.Abs(emitted - actual), 0, segment.MaximumAbsoluteComponentError);
        }

        Assert.InRange(result.MaximumNormalizedComponentError, 0,
            SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError);
    }
}
