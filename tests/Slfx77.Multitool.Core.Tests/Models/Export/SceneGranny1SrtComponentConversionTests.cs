// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks analytic local-matrix lowering, independent interpolation bounds and explicit selector-loss evidence.</summary>
public sealed class SceneGranny1SrtComponentConversionTests
{
    /// <summary>A signed source window preserves linear extrapolation and needs no sampled fitting or fixed-rate keys.</summary>
    [Fact]
    public void LinearTranslationPreservesSignedWindowAndExtrapolation()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [-2, -1], [1, 0, 0, 3, 0, 0]), null, cancellationToken: token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, -.75f, .25f, token);
        Assert.Equal(-.75f, result.Times[0]);
        Assert.Equal(.25f, result.Times[^1]);
        Assert.Equal(2, result.Times.Count);
        Assert.Equal(SceneInterpolation.Linear, Assert.Single(result.Segments).Interpolation);
        Assert.Equal(0, result.MaximumBoundaryShiftSeconds);
        for (var sample = 0; sample <= 16; sample++)
        {
            var time = -.75 + sample / 16d;
            var expected = 2 * time + 5;
            Assert.InRange(Math.Abs(Evaluate(result, time, 12) - expected), 0,
                result.MaximumAbsoluteStorageError + result.MaximumAbsoluteApproximationError);
            Assert.InRange(Math.Abs(Evaluate(result, time, 12) - source.Sample(time, token).M41), 0,
                result.MaximumAbsoluteComponentError);
        }

        AssertPolicy(result);
    }

    /// <summary>
    ///     The independently known five-times-time-squared source forces adaptive subdivision under its analytic chord
    ///     bound.
    /// </summary>
    [Fact]
    public void QuadraticTranslationUsesSecondDerivativeCertificate()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(2, 3, [0, 1, 2], [0, 0, 0, 10, 0, 0, 30, 0, 0], 2), null,
            cancellationToken: token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);
        Assert.True(result.Times.Count > 2);
        Assert.Equal(0, result.MaximumBoundaryShiftSeconds);
        foreach (var segment in result.Segments)
        {
            var width = (double)segment.StopSeconds - segment.StartSeconds;
            Assert.True(segment.MaximumAbsoluteApproximationError >= 1.25 * width * width);
            var middle = ((double)segment.StartSeconds + segment.StopSeconds) * .5;
            Assert.InRange(Math.Abs(Evaluate(result, middle, 12) - 5 * middle * middle), 0,
                segment.MaximumAbsoluteApproximationError + segment.MaximumAbsoluteStorageError);
            Assert.InRange(Math.Abs(Evaluate(result, middle, 12) - source.Sample(middle, token).M41), 0,
                segment.MaximumAbsoluteComponentError);
        }

        AssertPolicy(result);
    }

    /// <summary>A scalar-only quaternion path preserves asymmetric scale lanes without decomposing the complete matrix.</summary>
    [Fact]
    public void CompleteSrtRetainsRawQuaternionAndOffDiagonalScale()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 2, 0, 0, 0, 1.5f]);
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 1], [1, .125f, 0, 2, .25f, 0]),
            new(1, 3, [0, 1], [0, 1, 0, 0, 1, 0]),
            new(1, 3, [0, 1], [0, 0, -1, 0, 0, -1])
        ];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, rows, token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);
        Assert.Same(source, result.Source);
        Assert.Equal(2f, rotation.ControlPoints[3]);
        Assert.Equal(1.5f, rotation.ControlPoints[7]);
        for (var sample = 0; sample <= 8; sample++)
        {
            var time = .25 + sample / 16d;
            Assert.InRange(Math.Abs(Evaluate(result, time, 0) - (1 + time)), 0, result.MaximumAbsoluteComponentError);
            Assert.InRange(Math.Abs(Evaluate(result, time, 1) - (.125 + .125 * time)), 0,
                result.MaximumAbsoluteComponentError);
            Assert.InRange(Math.Abs(Evaluate(result, time, 10) + 1), 0, result.MaximumAbsoluteComponentError);
        }

        AssertPolicy(result);
    }

    /// <summary>
    ///     A nonzero-vector nonunit rotation retains its geometric effect instead of becoming an ordinary unit
    ///     quaternion.
    /// </summary>
    [Fact]
    public void NonunitQuaternionGeometryMatchesQualifiedSamplerWithinCertificate()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new Quaternion(.015625f, 0, 0, .5f);
        var rotation = new SceneGrannyCurve(0, 4, [0], [raw.X, raw.Y, raw.Z, raw.W]);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, cancellationToken: token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .75f, token);
        var actual = source.Sample(.5, token);
        var unitProjection = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(raw));
        Assert.True(Math.Abs(actual.M23 - unitProjection.M23) > .0001f);
        var lanes = Components(actual);
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            Assert.InRange(Math.Abs(Evaluate(result, .5, lane) - lanes[lane]), 0, result.MaximumAbsoluteComponentError);
        }

        Assert.Equal(raw.X, rotation.ControlPoints[0]);
        Assert.Equal(raw.W, rotation.ControlPoints[3]);
        AssertPolicy(result);
    }

    /// <summary>
    ///     Repeated inclusive knots retain their left key and disclose both the delayed transition and its nonzero value
    ///     loss.
    /// </summary>
    [Fact]
    public void SelectorBridgeKeepsRepeatedKnotOwnershipAndSeparateValueBound()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [-2, -1, -1, 1], [1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0]), null,
            cancellationToken: token);
        var successor = MathF.BitIncrement(-1);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, -1, successor, token);
        var segment = Assert.Single(result.Segments);
        Assert.True(segment.IsSelectorBridge);
        Assert.Equal(SceneInterpolation.Step, segment.Interpolation);
        Assert.Equal(2f, result.Values[12]);
        Assert.Equal(4f, result.Values[16 + 12]);
        Assert.True(segment.MaximumAbsoluteBridgeError >= 2);
        Assert.True(segment.MaximumNormalizedBridgeError >
                    SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError);
        var width = (double)successor + 1;
        Assert.True(segment.MaximumBoundaryShiftSeconds >= width);
        var afterRoundingBoundary = -1d + width * .75;
        Assert.Equal(4f, source.Sample(afterRoundingBoundary, token).M41);
        Assert.Equal(2d, Evaluate(result, afterRoundingBoundary, 12));
        Assert.InRange(
            Math.Abs(Evaluate(result, afterRoundingBoundary, 12) - source.Sample(afterRoundingBoundary, token).M41),
            0, result.MaximumAbsoluteBridgeError);
        AssertPolicy(result);
    }

    /// <summary>A one-point or maximum-finite constant domain remains bounded, and callers cannot mutate published buffers.</summary>
    [Fact]
    public void PointAndMaximumFiniteWindowsKeepImmutableSourceAndResult()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [float.MaxValue], [1, 2, 3]), null, cancellationToken: token);
        var point = SceneGranny1SrtComponentConversion.LowerWindow(source, float.MaxValue, float.MaxValue, token);
        Assert.Single(point.Times);
        Assert.Empty(point.Segments);
        Assert.Equal(16, point.Values.Count);
        Assert.Equal(1f, point.Values[12]);
        Assert.Same(source, point.Source);
        var window =
            SceneGranny1SrtComponentConversion.LowerWindow(source, MathF.BitDecrement(float.MaxValue), float.MaxValue,
                token);
        Assert.False(Assert.Single(window.Segments).IsSelectorBridge);
        Assert.Equal(0, window.MaximumBoundaryShiftSeconds);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(point.Times)[0] = 0);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(point.Values)[12] = 0);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneGranny1SrtComponentSegment>>(window.Segments).Clear());
        Assert.Equal(float.MaxValue, source.Translation!.Times[0]);
        AssertPolicy(point);
        AssertPolicy(window);
    }

    /// <summary>
    ///     Original controls cannot evade admission through a tiny window, and complete transition sets cannot be
    ///     truncated.
    /// </summary>
    [Fact]
    public void SourceAndBoundaryBudgetsRefuseWithoutDroppingControls()
    {
        var token = TestContext.Current.CancellationToken;
        var sourceTimes = Enumerable.Range(0, SceneGranny1SrtComponentConversion.MaximumKeys + 1)
            .Select(static index => (float)index).ToArray();
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, sourceTimes, new float[sourceTimes.Length * 3]), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, .25f, .5f, token));
        Assert.Equal(sourceTimes.Length, source.Translation!.ControlPointCount);
        var boundaries = sourceTimes[..32_769];
        var boundarySource = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, boundaries, new float[boundaries.Length * 3]), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtComponentConversion.Lower(boundarySource, boundaries[^1], token));
    }

    /// <summary>Undefined native arithmetic and invalid windows fail explicitly; cancellation publishes no substituted curve.</summary>
    [Fact]
    public void InvalidNativeDomainsAndCancellationRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 0], [1, 2, 3, 4, 5, 6]), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtComponentConversion.LowerWindow(source, 1, 2, token));
        Assert.Throws<ArgumentNullException>(() => SceneGranny1SrtComponentConversion.Lower(null!, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny1SrtComponentConversion.Lower(source, -1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, 1, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, 0, float.NaN, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtComponentConversion.Lower(source, 1, canceled.Token));
        Assert.Equal(6, source.Translation!.ControlPoints.Count);
    }

    /// <summary>Checks reported maxima and key policies without recalculating the implementation's proof.</summary>
    /// <param name="result">The independently exercised completed conversion.</param>
    private static void AssertPolicy(SceneGranny1SrtComponentConversionResult result)
    {
        Assert.Equal(result.Times.Count * 16, result.Values.Count);
        Assert.Equal(result.Times.Count - 1, result.Segments.Count);
        Assert.InRange(result.MaximumNormalizedComponentError, 0,
            SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError);
        Assert.True(double.IsFinite(result.MaximumAbsoluteComponentError));
        Assert.True(result.MaximumAbsoluteRuntimeError > 0);
        Assert.True(result.Magnitude >= 1);
        for (var index = 0; index < result.Segments.Count; index++)
        {
            var segment = result.Segments[index];
            Assert.Equal(result.Times[index], segment.StartSeconds);
            Assert.Equal(result.Times[index + 1], segment.StopSeconds);
            Assert.True(segment.StopSeconds > segment.StartSeconds);
            Assert.InRange(segment.MaximumNormalizedComponentError, 0,
                SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError);
            Assert.True(result.Magnitude >= segment.ReferenceMagnitude);
        }
    }

    /// <summary>Evaluates published scalar keys with ordinary independent double LINEAR or STEP interpolation.</summary>
    /// <param name="result">The immutable destination keys.</param>
    /// <param name="seconds">An in-window source time.</param>
    /// <param name="lane">The row-major matrix component to evaluate.</param>
    /// <returns>The independently interpolated component; this test arithmetic is not a destination-runtime certificate.</returns>
    private static double Evaluate(SceneGranny1SrtComponentConversionResult result, double seconds, int lane)
    {
        for (var key = 1; key < result.Times.Count; key++)
        {
            if (seconds >= result.Times[key])
            {
                continue;
            }

            var left = (double)result.Values[(key - 1) * 16 + lane];
            if (result.Segments[key - 1].Interpolation == SceneInterpolation.Step)
            {
                return left;
            }

            var amount = (seconds - result.Times[key - 1]) / ((double)result.Times[key] - result.Times[key - 1]);
            return (1 - amount) * left + amount * result.Values[key * 16 + lane];
        }

        return result.Values[(result.Times.Count - 1) * 16 + lane];
    }

    /// <summary>Reads a sampled complete matrix independently of the conversion's scalar output layout code.</summary>
    /// <param name="matrix">The qualified native-arithmetic local matrix.</param>
    /// <returns>All sixteen Shared row-major components.</returns>
    private static float[] Components(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
