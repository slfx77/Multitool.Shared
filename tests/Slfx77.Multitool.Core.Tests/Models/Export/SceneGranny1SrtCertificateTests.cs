// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks analytic derivatives, runtime storage containment and explicit proof refusal for the full local SRT
///     graph.
/// </summary>
public sealed class SceneGranny1SrtCertificateTests
{
    /// <summary>Independent affine formulas remain inside the value and derivative enclosures for position and scale.</summary>
    [Fact]
    public void LinearPositionAndScaleEncloseIndependentAnalyticDerivatives()
    {
        var token = TestContext.Current.CancellationToken;
        var position = new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 2, -1]);
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 1], [1, 0, 0, 2, 0, 0]),
            new(1, 3, [0, 1], [0, 2, 0, 0, 1, 0]),
            new(1, 3, [0, 1], [0, 0, .5f, 0, 0, 2.5f])
        ];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, position, null, rows, token);
        var interval = SceneGranny1SrtCertificate.Enclose(source, .25f, .75f, token);
        Assert.Equal(16, interval.Components.Count);
        foreach (var seconds in new[] { .25, .375, .5, .625, .75 })
        {
            Contains(interval.Components[0], 1 + seconds, 1, 0);
            Contains(interval.Components[5], 2 - seconds, -1, 0);
            Contains(interval.Components[10], .5 + 2 * seconds, 2, 0);
            Contains(interval.Components[12], seconds, 1, 0);
            Contains(interval.Components[13], 2 * seconds, 2, 0);
            Contains(interval.Components[14], -seconds, -1, 0);
            RuntimeContains(interval, source.Sample(seconds, token));
        }

        Assert.InRange(interval.Components[12].SecondDerivative.Magnitude(), 0, 1e-10);
        Assert.True(interval.Components[12].MaximumRuntimeError > 0);
    }

    /// <summary>The padded quadratic's first active span is exactly five times time squared before runtime spills.</summary>
    [Fact]
    public void QuadraticPositionEnclosesItsSymbolicValueAndBothDerivatives()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(2, 3, [0, 1, 2], [0, 0, 0, 10, 0, 0, 30, 0, 0], 2), null,
            cancellationToken: token);
        var interval = SceneGranny1SrtCertificate.Enclose(source, .25f, .75f, token);
        foreach (var seconds in new[] { .25, .4, .5, .6, .75 })
        {
            Contains(interval.Components[12], 5 * seconds * seconds, 10 * seconds, 10);
            RuntimeContains(interval, source.Sample(seconds, token));
        }
    }

    /// <summary>Raw quaternion amplitude, signed shear and prepared mapping all remain inside the complete runtime enclosure.</summary>
    [Fact]
    public void FullSrtRuntimeAndPointStoresAreContainedWithoutQuaternionProjection()
    {
        var token = TestContext.Current.CancellationToken;
        var source = FullSource();
        var original = source.Rotation!.ControlPoints.ToArray();
        var interval = SceneGranny1SrtCertificate.Enclose(source, .45f, .55f, token);
        for (var sample = 0; sample <= 20; sample++)
        {
            var seconds = .45f + ((double).55f - .45f) * sample / 20;
            RuntimeContains(interval, source.Sample(seconds, token));
        }

        var point = SceneGranny1SrtCertificate.Enclose(source, .375f, .375f, token);
        var actual = Lanes(source.Sample(.375f, token));
        for (var lane = 0; lane < 16; lane++)
        {
            var proof = point.Components[lane];
            Assert.InRange(actual[lane], proof.RuntimeValue.Low, proof.RuntimeValue.High);
            var distance = Math.Max(0, Math.Max(proof.Value.Low - actual[lane], actual[lane] - proof.Value.High));
            Assert.InRange(distance, 0, proof.MaximumRuntimeError);
            Assert.True(double.IsFinite(proof.FirstDerivative.Magnitude()));
            Assert.True(double.IsFinite(proof.SecondDerivative.Magnitude()));
        }

        Assert.Equal(original, source.Rotation.ControlPoints);
        Assert.Equal(-.92f, source.Rotation.ControlPoints[7]);
    }

    /// <summary>Signed and repeated knots produce explicit adjacent bridges, and a crossing is never certified as smooth.</summary>
    [Fact]
    public void BoundariesRetainInclusiveJumpsAndRejectCrossingIntervals()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [-2, -1, -1, 1], [1, 0, 0, 2, 0, 0, 3, 0, 0, 4, 0, 0]), null,
            cancellationToken: token);
        Assert.Equal(new[] { -3, -2, MathF.BitIncrement(-2), -1, MathF.BitIncrement(-1), 1, MathF.BitIncrement(1), 2 },
            SceneGranny1SrtCertificate.Boundaries(source, -3, 2, token));
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificate.Enclose(source, -2, -1, token));
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtCertificate.Enclose(source, -1, MathF.BitIncrement(-1), token));
        RuntimeContains(SceneGranny1SrtCertificate.Enclose(source, MathF.BitIncrement(-2), -1, token),
            source.Sample(-1, token));
        RuntimeContains(SceneGranny1SrtCertificate.Enclose(source, MathF.BitIncrement(-1), 1, token),
            source.Sample(0, token));
        var terminal = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [float.MaxValue], [1, 0, 0]), null, cancellationToken: token);
        Assert.Equal(new[] { MathF.BitDecrement(float.MaxValue), float.MaxValue },
            SceneGranny1SrtCertificate.Boundaries(terminal, MathF.BitDecrement(float.MaxValue), float.MaxValue, token));
    }

    /// <summary>
    ///     Required zero divisors and overflowing stores are explicit proof failures, including degenerate source
    ///     domains.
    /// </summary>
    [Fact]
    public void UndefinedAndNonfiniteNativePathsNeverPublishACertificate()
    {
        var token = TestContext.Current.CancellationToken;
        var repeated = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 0], [1, 2, 3, 4, 5, 6]), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificate.Enclose(repeated, 1, 2, token));
        var collapsedPrefix = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [33554432], [1, 2, 3]), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtCertificate.Enclose(collapsedPrefix, 33554432, 33554432, token));
        var overflow = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(0, 4, [0], [float.MaxValue, 0, 0, 1]), cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificate.Enclose(overflow, 0, 0, token));
    }

    /// <summary>Boundary allocation is capped, while single-interval lookup remains logarithmic in a larger immutable source.</summary>
    [Fact]
    public void BoundaryBudgetDoesNotSilentlyDropAnySourceTransition()
    {
        var token = TestContext.Current.CancellationToken;
        var times = Enumerable.Range(0, 32_769).Select(static index => (float)index).ToArray();
        var controls = new float[times.Length * 3];
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, times, controls), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificate.Boundaries(source, 0, times[^1], token));
        RuntimeContains(SceneGranny1SrtCertificate.Enclose(source, .25f, .75f, token), Matrix4x4.Identity);
    }

    /// <summary>Invalid ranges and cancellation fail before publishing boundaries or per-lane proof data.</summary>
    [Fact]
    public void AdmissionAndCancellationPreserveTheImmutableSource()
    {
        var token = TestContext.Current.CancellationToken;
        var source = FullSource();
        Assert.Throws<ArgumentNullException>(() => SceneGranny1SrtCertificate.Enclose(null!, 0, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtCertificate.Enclose(source, float.NaN, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny1SrtCertificate.Enclose(source, 1, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtCertificate.Boundaries(source, 0, float.PositiveInfinity, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtCertificate.Enclose(source, .25f, .75f, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtCertificate.Boundaries(source, 0, 2, cancellation.Token));
        Assert.Equal(0, source.Translation!.Times[0]);
        Assert.Equal(2, source.Translation.Times[^1]);
    }

    /// <summary>Checks three independently derived continuous quantities against one analytic lane.</summary>
    /// <param name="component">The lane's analytic certificate.</param>
    /// <param name="value">An independently calculated exact-real value.</param>
    /// <param name="first">Its independent first derivative.</param>
    /// <param name="second">Its independent second derivative.</param>
    private static void Contains(SceneGranny1SrtCertificateComponent component, double value, double first,
        double second)
    {
        Assert.InRange(value, component.Value.Low, component.Value.High);
        Assert.InRange(first, component.FirstDerivative.Low, component.FirstDerivative.High);
        Assert.InRange(second, component.SecondDerivative.Low, component.SecondDerivative.High);
    }

    /// <summary>Checks the actual source matrix against every lane's runtime-inclusive enclosure.</summary>
    /// <param name="interval">The complete analytic interval.</param>
    /// <param name="matrix">One actual finite qualified source sample.</param>
    private static void RuntimeContains(SceneGranny1SrtCertificateInterval interval, Matrix4x4 matrix)
    {
        var lanes = Lanes(matrix);
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            var bounds = interval.Components[lane].RuntimeValue;
            Assert.InRange(lanes[lane], bounds.Low, bounds.High);
        }
    }

    /// <summary>
    ///     Provides complete nonunit, signed and sheared inputs with varying quadratic channels and a nontrivial bind
    ///     mapping.
    /// </summary>
    /// <returns>An immutable source independent of certificate arithmetic.</returns>
    private static SceneGranny1SrtCurve FullSource()
    {
        var scale = new Matrix4x4(1.1f, .08f, 0, 0, 0, .9f, -.05f, 0, .03f, 0, 1.2f, 0, 0, 0, 0, 1);
        var bind = new SceneGrannySrt(new Vector3(2, -3, 4), new Quaternion(.05f, .1f, -.15f, .97f), scale);
        SceneGrannyCurve[] rows =
        [
            new(2, 3, [0, 1, 2], [1, .02f, 0, 1.1f, -.03f, .01f, .9f, .04f, -.02f], 2),
            new(2, 3, [0, 1, 2], [0, 1, -.02f, .01f, .95f, .03f, -.01f, 1.2f, .05f], 2),
            new(2, 3, [0, 1, 2], [.01f, 0, 1, -.02f, .03f, 1.1f, .04f, -.03f, .8f], 2)
        ];
        return new SceneGranny1SrtCurve(bind,
            new SceneGrannyCurve(2, 3, [0, 1, 2], [0, 1, -1, 2, -1, .5f, -1, 3, 2], 2),
            new SceneGrannyCurve(2, 4, [0, 1, 2],
                [.08f, -.1f, .15f, .97f, -.12f, .05f, -.2f, -.92f, .2f, -.1f, .08f, .95f], 2),
            rows, TestContext.Current.CancellationToken);
    }

    /// <summary>Lists all output lanes without a decomposition or coordinate conversion.</summary>
    /// <param name="matrix">The complete Shared row-vector matrix.</param>
    /// <returns>Sixteen independently read matrix components.</returns>
    private static double[] Lanes(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24, matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
    }
}
