// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks one caller-time store through coupled source channels and the complete native local matrix.</summary>
public sealed class SceneGranny1SrtMatrixCallerTimeTests
{
    /// <summary>Coupled position, nonunit quaternion and shear channels retain their scalar reference and actual output.</summary>
    /// <param name="degree">The unchanged raw numeric degree.</param>
    /// <param name="signedWindow">Whether the domain uses negative source seconds instead of an adjacent positive pair.</param>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CompleteFramePreservesTaylorAndScalarSemanticsAcrossContinuousCallerTimes(int degree, bool signedWindow)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(degree);
        var first = signedWindow ? -.625f : .5f;
        var last = signedWindow ? -.375f : MathF.BitIncrement(first);
        var originalControls = source.Rotation!.ControlPoints.ToArray();
        Span<Scalar> scalar = stackalloc Scalar[16];
        Span<Scalar> refined = stackalloc Scalar[16];
        Span<Scalar> scalarAfter = stackalloc Scalar[16];
        SceneGranny1SrtCertificateMath.EncloseScalar(source, first, last, scalar, token);
        SceneGranny1SrtCertificateMath.Enclose(source, first, last, refined, token);
        SceneGranny1SrtCertificateMath.EncloseScalar(source, first, last, scalarAfter, token);
        var tighter = false;
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.True(refined[lane].IsFinite);
            Assert.Equal(scalar[lane].Value, refined[lane].Value);
            Assert.Equal(scalar[lane].First, refined[lane].First);
            Assert.Equal(scalar[lane].Second, refined[lane].Second);
            Assert.InRange(refined[lane].Error, 0, scalar[lane].Error);
            Assert.Equal(scalar[lane].Value, scalarAfter[lane].Value);
            Assert.Equal(scalar[lane].First, scalarAfter[lane].First);
            Assert.Equal(scalar[lane].Second, scalarAfter[lane].Second);
            Assert.Equal(scalar[lane].Error, scalarAfter[lane].Error);
            tighter |= refined[lane].Error < scalar[lane].Error;
        }
        Assert.True(tighter);
        CheckActualSamples(source, first, last, refined);
        Assert.Equal(originalControls, source.Rotation.ControlPoints);
    }

    /// <summary>An unused time store cannot invent an improvement for a complete constant frame.</summary>
    [Fact]
    public void ConstantFrameKeepsTheSameFinitePointAndIntervalEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(0);
        Span<Scalar> point = stackalloc Scalar[16];
        Span<Scalar> interval = stackalloc Scalar[16];
        SceneGranny1SrtCertificateMath.Enclose(source, .5f, .5f, point, token);
        SceneGranny1SrtCertificateMath.Enclose(source, .25f, .75f, interval, token);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(point[lane].Value, interval[lane].Value);
            Assert.Equal(point[lane].First, interval[lane].First);
            Assert.Equal(point[lane].Second, interval[lane].Second);
            Assert.Equal(point[lane].Error, interval[lane].Error);
        }
        CheckActualSamples(source, .25f, .75f, interval);
    }

    /// <summary>Any channel's selector change remains a refusal, and cancellation preserves all source controls.</summary>
    [Fact]
    public void SeparateChannelBoundariesAndCancellationRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var original = Source(2);
        var rotation = new SceneGrannyCurve(0, 4, [-1, .5f, .5f, 1],
            [0, 0, 0, 1, .125f, 0, 0, .875f, -.125f, 0, 0, .75f, 0, .125f, 0, .875f]);
        var source = new SceneGranny1SrtCurve(original.BindFrame, original.Translation, rotation,
            original.ScaleRows, token);
        var controls = rotation.ControlPoints.ToArray();
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificate.Enclose(source,
            .5f, MathF.BitIncrement(.5f), token));
        var oneSide = SceneGranny1SrtCertificate.Enclose(source, .25f, .5f, token);
        var actual = Lanes(source.Sample(.5, token));
        for (var lane = 0; lane < 16; lane++)
            Assert.InRange(actual[lane], oneSide.Components[lane].RuntimeValue.Low, oneSide.Components[lane].RuntimeValue.High);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGranny1SrtCertificate.Enclose(source, .25f, .5f, canceled.Token));
        Assert.Equal(controls, rotation.ControlPoints);
    }

    /// <summary>The alternative pass cannot replace a required nonfinite native store with a finite ideal polynomial.</summary>
    [Fact]
    public void NonfiniteNativeFrameStillRefusesInsteadOfUsingOnlyTheDerivative()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null,
            new SceneGrannyCurve(1, 4, [-1, 0, 1],
                [float.MaxValue, 0, 0, 1, float.MaxValue, 0, 0, 1, float.MaxValue, 0, 0, 1]),
            cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneGranny1SrtCertificate.Enclose(source, .25f, .75f, token));
    }

    /// <summary>Retains independently varying position, raw quaternion and all three signed scale/shear rows.</summary>
    /// <param name="degree">The raw native policy shared by the authored channels.</param>
    /// <returns>The complete immutable source with a nontrivial prepared bind mapping.</returns>
    private static SceneGranny1SrtCurve Source(int degree)
    {
        var bind = new SceneGrannySrt(new Vector3(2, -3, .5f), new Quaternion(.0625f, -.125f, .03125f, .9375f),
            new Matrix4x4(1.125f, .0625f, 0, 0, 0, .875f, -.03125f, 0, .015625f, 0, 1.25f, 0, 0, 0, 0, 1));
        SceneGrannyCurve[] rows =
        [
            Curve(degree, 3, [1, .125f, 0, 1.25f, -.0625f, .03125f, .875f, .0625f, -.015625f]),
            Curve(degree, 3, [.03125f, 1, -.0625f, -.015625f, .875f, .125f, .0625f, 1.125f, -.03125f]),
            Curve(degree, 3, [.0625f, -.03125f, 1.25f, -.125f, .0625f, 1, .03125f, -.0625f, .75f])
        ];
        return new SceneGranny1SrtCurve(bind,
            Curve(degree, 3, [1, 2, -1, -.5f, 1, -2, .75f, -.25f, 1.25f]),
            Curve(degree, 4, [.125f, -.25f, .0625f, .75f, .25f, -.125f, .125f, .875f, .125f, .25f, -.25f, .75f]),
            rows, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates one raw channel on the shared signed knot domain without normalizing its controls.</summary>
    /// <param name="degree">The original numeric degree.</param><param name="width">Three or four components.</param>
    /// <param name="controls">The original flattened samples.</param>
    /// <returns>The retained numeric source.</returns>
    private static SceneGrannyCurve Curve(int degree, int width, float[] controls) =>
        new(degree, width, [-1, 0, 1], controls, degree == 2 ? 2 : 0);

    /// <summary>Checks every actual matrix lane at continuous times, including rounding midpoints.</summary>
    /// <param name="source">The unchanged full native source.</param><param name="first">The closed domain start.</param>
    /// <param name="last">The domain end on the same selectors.</param><param name="proof">The analytic matrix bounds.</param>
    private static void CheckActualSamples(SceneGranny1SrtCurve source, float first, float last, ReadOnlySpan<Scalar> proof)
    {
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = first + ((double)last - first) * sample / 32;
            var actual = Lanes(source.Sample(seconds, TestContext.Current.CancellationToken));
            for (var lane = 0; lane < 16; lane++)
                Assert.InRange(actual[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
        }
    }

    /// <summary>Reads the actual full affine matrix without decomposing or normalizing it.</summary>
    /// <param name="matrix">The stored native geometry matrix.</param><returns>Sixteen row-major lanes.</returns>
    private static double[] Lanes(Matrix4x4 matrix) =>
        [matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44];
}
