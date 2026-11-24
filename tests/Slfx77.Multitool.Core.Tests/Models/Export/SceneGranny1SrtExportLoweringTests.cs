// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that a writer's Granny 1 lowering keeps the certificate where it is affordable and otherwise places
///     measured keys, never refusing a window the certificate cannot meet.
/// </summary>
public sealed class SceneGranny1SrtExportLoweringTests
{
    /// <summary>A small window the certificate meets keeps exactly the certified keys and their bounds.</summary>
    [Fact]
    public void AffordableWindowKeepsItsCertificate()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [-2, -1], [1, 0, 0, 3, 0, 0]), null, cancellationToken: token);
        var certified = SceneGranny1SrtComponentConversion.LowerWindow(source, -.75f, .25f, token);
        var exported = SceneGranny1SrtComponentConversion.LowerForExport(source, -.75f, .25f, token);
        Assert.True(exported.IsCertified);
        Assert.Null(exported.Sampled);
        Assert.Equal(certified.Times, exported.Times);
        Assert.Equal(certified.Values.Select(BitConverter.SingleToInt32Bits),
            exported.Values.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(certified.MaximumAbsoluteComponentError, exported.MaximumAbsoluteComponentError);
    }

    /// <summary>
    ///     The defect in miniature: a lane moving 5 per second at 6.5 s is charged 5 x 2^-22 = 1.19e-6 for the caller's
    ///     own Float32 time store, above the 1e-6 budget at every width, so the certificate refuses; the export
    ///     lowering writes two keys instead, which are the runtime's own values and its exact chord.
    /// </summary>
    [Fact]
    public void TimeCellTheCertificateRefusesIsSampledNotRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [6, 7], [-2.5f, 0, 0, 2.5f, 0, 0]), null, cancellationToken: token);
        const float start = 6.49f;
        const float stop = 6.51f;
        var refusal = Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtComponentConversion.LowerWindow(source, start, stop, token));
        Assert.Contains("Float32 time resolution", refusal.Message, StringComparison.Ordinal);

        var result = SceneGranny1SrtComponentConversion.LowerForExport(source, start, stop, token);
        Assert.False(result.IsCertified);
        var sampled = Assert.IsType<SceneGranny1SrtSampledEvidence>(result.Sampled);
        Assert.True(sampled.CertificateRefusal.Contains("runtime and storage charges", StringComparison.Ordinal) ||
                    sampled.CertificateRefusal.Contains("Float32 time resolution", StringComparison.Ordinal),
            sampled.CertificateRefusal);
        Assert.Equal([start, stop], result.Times);
        Assert.True(sampled.IsWithinAllowance);
        Assert.InRange(sampled.MaximumDeviation, 0, SceneGranny1SrtSampledLowering.MaximumNormalizedDeviation);
        Assert.Equal(BitConverter.SingleToInt32Bits(source.Sample(start, token).M41),
            BitConverter.SingleToInt32Bits(result.Values[12]));
        Assert.Equal(BitConverter.SingleToInt32Bits(source.Sample(stop, token).M41),
            BitConverter.SingleToInt32Bits(result.Values[16 + 12]));
        Assert.Equal(SceneInterpolation.Linear, Assert.Single(result.Segments).Interpolation);
        Assert.Equal(0, result.MaximumBoundaryShiftSeconds);
        Assert.Throws<InvalidOperationException>(() => result.MaximumAbsoluteComponentError);
        Assert.Throws<InvalidOperationException>(() => result.MaximumNormalizedRuntimeError);
        Assert.Equal(2, source.Translation!.ControlPointCount);
    }

    /// <summary>
    ///     A degree-0 curve jumps at its knot; the sampled lowering writes the knot and its Float32 successor, so a
    ///     LINEAR channel holds each control exactly on both sides of the jump.
    /// </summary>
    [Fact]
    public void JumpAtAKnotBecomesTwoKeysOneFloatStepApart()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [-1, 1, 2], [1, 0, 0, 5, 0, 0, 9, 0, 0]), null, cancellationToken: token);
        var result = SceneGranny1SrtSampledLowering.Lower(source, 0, 2, "test", token);
        var successor = MathF.BitIncrement(1f);
        Assert.Equal([0f, 1f, successor, 2f], result.Times);
        Assert.Equal([5f, 5f, 9f, 9f], Enumerable.Range(0, 4).Select(key => result.Values[key * 16 + 12]));
        Assert.All(result.Segments, static segment => Assert.Equal(SceneInterpolation.Linear, segment.Interpolation));
        var sampled = Assert.IsType<SceneGranny1SrtSampledEvidence>(result.Sampled);
        Assert.Equal(0, sampled.MaximumDeviation);
        Assert.True(sampled.IsWithinAllowance);
        foreach (var seconds in new[] { .25f, .5f, 1f, successor, 1.5f, 2f })
        {
            Assert.Equal(source.Sample(seconds, token).M41, Evaluate(result, seconds, 12));
        }
    }

    /// <summary>An affine span is exact in LINEAR matrix lanes: the knots are the only keys and nothing is cut.</summary>
    [Fact]
    public void AffineSpansNeedOnlyTheirKnots()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1, 3], [0, 0, 0, 2, 0, 0, 2, 4, 0]), null, cancellationToken: token);
        var result = SceneGranny1SrtSampledLowering.Lower(source, 0, 3, "test", token);
        Assert.Equal([0f, 1f, 3f], result.Times);
        var sampled = Assert.IsType<SceneGranny1SrtSampledEvidence>(result.Sampled);
        Assert.InRange(sampled.MaximumDeviation, 0, 1e-7);
        Assert.Equal(0, sampled.ResolutionIntervals);
        for (var sample = 0; sample <= 48; sample++)
        {
            var seconds = sample / 16f;
            var matrix = source.Sample(seconds, token);
            Assert.InRange(Math.Abs(Evaluate(result, seconds, 12) - matrix.M41), 0, 1e-6);
            Assert.InRange(Math.Abs(Evaluate(result, seconds, 13) - matrix.M42), 0, 1e-6);
        }
    }

    /// <summary>
    ///     A quarter turn per second needs more certified keys than the export allowance under the 1e-6 budget (at
    ///     least about 4,200 at its largest curvature, 35 per second squared); the sampled lowering keeps every probe
    ///     within the same 1e-6, measured, with keys on the knots and the shared lattice (1,664 in the binary64 model).
    /// </summary>
    [Fact]
    public void FastRotationIsSampledOnTheSharedLattice()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new SceneGrannyCurve(2, 4, [0, 1, 2],
        [
            0, 0, 0, 1,
            0, 0, MathF.Sin(MathF.PI / 4), MathF.Cos(MathF.PI / 4),
            0, 0, 1, MathF.Cos(MathF.PI / 2)
        ], 2);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, cancellationToken: token);
        var result = SceneGranny1SrtComponentConversion.LowerForExport(source, 0, 2, token);
        Assert.False(result.IsCertified);
        var sampled = Assert.IsType<SceneGranny1SrtSampledEvidence>(result.Sampled);
        // The measured keys (1,664 in the model) exceed the certificate's allowance, so it is not attempted. Were it
        // attempted, it would stop at [1.0000001, 1.03125], where the rotation lanes' runtime charge alone is 9.98e-7.
        Assert.Contains("so the certificate was not attempted", sampled.CertificateRefusal, StringComparison.Ordinal);
        Assert.InRange(result.Times.Count, SceneGranny1SrtComponentConversion.MaximumCertifiedKeys,
            3 + SceneGranny1SrtSampledLowering.LatticeSteps);
        Assert.True(sampled.IsWithinAllowance);
        Assert.InRange(sampled.MaximumDeviation, 0, SceneGranny1SrtSampledLowering.MaximumNormalizedDeviation);
        foreach (var seconds in result.Times)
        {
            var step = (int)Math.Round(seconds / 2d * SceneGranny1SrtSampledLowering.LatticeSteps);
            Assert.Equal((float)(2d * step / SceneGranny1SrtSampledLowering.LatticeSteps), seconds);
        }

        for (var sample = 0; sample <= 256; sample++)
        {
            var seconds = sample / 128f;
            var matrix = Components(source.Sample(seconds, token));
            for (var lane = 0; lane < 16; lane++)
            {
                var deviation = Math.Abs(Evaluate(result, seconds, lane) - matrix[lane]) /
                                Math.Max(1, Math.Abs(matrix[lane]));
                Assert.InRange(deviation, 0, 2 * SceneGranny1SrtSampledLowering.MaximumNormalizedDeviation);
            }
        }
    }

    /// <summary>Malformed input still refuses: a zero knot divisor the runtime cannot evaluate, and invalid windows.</summary>
    [Fact]
    public void MalformedSourceAndWindowStillRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 0], [1, 2, 3, 4, 5, 6]), null, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() =>
            SceneGranny1SrtComponentConversion.LowerForExport(source, 1, 2, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtComponentConversion.LowerForExport(source, 1, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny1SrtSampledLowering.Lower(source, float.NaN, 1, "test", token));
        Assert.Throws<ArgumentException>(() => SceneGranny1SrtSampledLowering.Lower(source, 0, 1, " ", token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGranny1SrtSampledLowering.Lower(source, 0, 1, "test", canceled.Token));
        Assert.Equal(6, source.Translation!.ControlPoints.Count);
    }

    /// <summary>Evaluates published scalar keys with independent double LINEAR or STEP interpolation.</summary>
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

    /// <summary>Reads all sixteen Shared row-major components of a sampled matrix.</summary>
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
