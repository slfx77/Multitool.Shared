// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks rigid position comparisons using retained runtime images and the original comparison-space reference.</summary>
public sealed class SceneHierarchyPositionImageTests
{
    /// <summary>
    ///     Same-side actual translations retain their independent reference errors but avoid adding opposite, impossible
    ///     errors.
    /// </summary>
    [Fact]
    public void AsymmetricImagesTightenComparisonWithoutRecenteringReference()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Matrix4x4.CreateTranslation(.25f, 0, 0);
        var destination = Matrix4x4.CreateTranslation(.3125f, 0, 0);
        var evidence = TranslationEvidence(source, destination);
        var sourceErrors = evidence.SourceArithmeticErrors.ToArray();
        var destinationErrors = evidence.DestinationErrors.ToArray();
        var result = SceneHierarchyPositionCertificate.Enclose(evidence, Vector3.Zero, cancellationToken: token);
        var triangle = new SceneHierarchyPositionError(result.ReferencePosition.ToArray(),
            result.SourceArithmeticErrors.ToArray(), result.DestinationErrors.ToArray());
        var originalReference = SceneHierarchyArithmetic.ExactProduct(SceneHierarchyArithmetic.Identity(),
            SceneHierarchyArithmetic.Nodes(evidence.ReferenceWorld));
        Assert.Equal(originalReference[12].Value, result.ReferencePosition[0]);
        // The ideal origin is zero, but outward interval additions need not retain singleton endpoints.
        // Compare with the original reference evaluation and exclude either actual translated position.
        Assert.InRange(0d, result.ReferencePosition[0].Low, result.ReferencePosition[0].High);
        Assert.True(result.ReferencePosition[0].High < source.M41);
        Assert.True(result.SourceArithmeticErrors[0] >= .25);
        Assert.True(result.DestinationErrors[0] >= .3125);
        Assert.Equal(triangle.SourceArithmeticErrors, result.SourceArithmeticErrors);
        Assert.Equal(triangle.DestinationErrors, result.DestinationErrors);
        Assert.True(result.MaximumAbsoluteAxisErrors[0] < triangle.MaximumAbsoluteAxisErrors[0] / 4);
        Assert.True(result.MaximumAbsoluteAxisErrors[0] >= .0625);
        Check(result, [.25, 0, 0], new Vector3(.3125f, 0, 0));
        Assert.Equal(sourceErrors, evidence.SourceArithmeticErrors);
        Assert.Equal(destinationErrors, evidence.DestinationErrors);
    }

    /// <summary>
    ///     Actual stored point schedules respect ideal source conversion after rounding, including rotated axes and
    ///     translation.
    /// </summary>
    [Fact]
    public void OutputConversionFollowsStoredSourcePointAcrossIndependentSchedules()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.CreateTranslation(100_000_000, .3f, -.7f);
        var basis = new Matrix4x4(0, .1f, 0, 0, -.5f, 0, 0, 0, 0, 0, 1.25f, 0, 7, -11, 13, 1);
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(world);
        var outputEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = new SceneHierarchyOutputTransform(outputEnvelope, outputEnvelope, new double[16]);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, envelope, 0, [envelope])], output, token));
        var position = new Vector3(-99_999_992, 3, -5);
        var result = SceneHierarchyPositionCertificate.Enclose(hierarchy, position, output, token);
        var sourceSchedules = PointSchedules(position, world);
        var destinationSchedules = PointSchedules(position, world * basis);
        foreach (var source in sourceSchedules)
        {
            var converted = IdealOutput(source, basis);
            foreach (var destination in destinationSchedules)
            {
                Check(result, converted, destination);
            }
        }

        Assert.True(Math.Abs(IdealOutput(sourceSchedules[0], basis)[1] - destinationSchedules[0].Y) > .1);
        Assert.Throws<ArgumentException>(() => SceneHierarchyPositionCertificate.Enclose(hierarchy, position,
            cancellationToken: token));
    }

    /// <summary>Contradictory optional images fall back while original finite admission and cancellation remain mandatory.</summary>
    [Fact]
    public void DisjointImagesCannotBypassFallbackOverflowOrCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var actual = Matrix4x4.CreateTranslation(.25f, 0, 0);
        var original = TranslationEvidence(actual, actual);
        var broadSource = SceneHierarchyArithmetic.RuntimeEnvelope(SceneHierarchyArithmetic.Nodes(
            original.SourceDocumentWorld, original.SourceDocumentArithmeticErrors));
        var broadTarget = SceneHierarchyArithmetic.RuntimeEnvelope(SceneHierarchyArithmetic.Nodes(
            original.ReferenceWorld, original.DestinationErrors));
        var unrelated = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(100, 0, 0));
        var broad = CopyWithImages(original, broadSource, broadTarget);
        var disjoint = CopyWithImages(original, unrelated, unrelated);
        var expected = SceneHierarchyPositionCertificate.Enclose(broad, Vector3.One, cancellationToken: token);
        var fallback = SceneHierarchyPositionCertificate.Enclose(disjoint, Vector3.One, cancellationToken: token);
        Assert.Equal(expected.ReferencePosition, fallback.ReferencePosition);
        Assert.Equal(expected.SourceArithmeticErrors, fallback.SourceArithmeticErrors);
        Assert.Equal(expected.DestinationErrors, fallback.DestinationErrors);
        Assert.Equal(expected.MaximumAbsoluteAxisErrors, fallback.MaximumAbsoluteAxisErrors);
        Check(fallback, [1.25, 1, 1], new Vector3(1.25f, 1, 1));
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var overflow = new SceneHierarchyNodeError(scale, new double[16], new double[16], scale,
            new double[16], identity, identity);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyPositionCertificate.Enclose(overflow,
            new Vector3(float.MaxValue, 0, 0), cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneHierarchyPositionCertificate.Enclose(original,
            new Vector3(float.NaN, 0, 0), cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyPositionCertificate.Enclose(original, Vector3.Zero,
                cancellationToken: canceled.Token)).CancellationToken);
    }

    /// <summary>Optional comparison axes cannot accept invalid arrays or conceal overflow of the original Euclidean proof.</summary>
    [Fact]
    public void ComparisonArgumentsPreserveOriginalFiniteAdmission()
    {
        SceneClockInterval[] reference =
            [SceneClockInterval.Exact(0), SceneClockInterval.Exact(0), SceneClockInterval.Exact(0)];
        double[][] invalid =
            [[], [0, 0], [0, 0, 0, 0], [-1, 0, 0], [0, double.NaN, 0], [0, 0, double.PositiveInfinity]];
        foreach (var comparison in invalid)
        {
            Assert.ThrowsAny<ArgumentException>(() =>
                new SceneHierarchyPositionError(reference, [0, 0, 0], [0, 0, 0], comparison));
        }

        double[] large = [double.MaxValue * .75, double.MaxValue * .75, double.MaxValue * .75];
        Assert.Throws<NotSupportedException>(() => new SceneHierarchyPositionError(reference, large, [0, 0, 0]));
        Assert.Throws<NotSupportedException>(() =>
            new SceneHierarchyPositionError(reference, large, [0, 0, 0], [0, 0, 0]));
    }

    /// <summary>Declares truthful asymmetric translation evidence around the unchanged identity reference.</summary>
    /// <param name="source">Actual source translation.</param>
    /// <param name="destination">Actual destination translation.</param>
    /// <returns>Independent source and destination errors with their retained actual images.</returns>
    private static SceneHierarchyNodeError TranslationEvidence(Matrix4x4 source, Matrix4x4 destination)
    {
        var reference = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var sourceErrors = new double[16];
        var targetErrors = new double[16];
        sourceErrors[12] = Math.Abs((double)source.M41);
        targetErrors[12] = Math.Abs((double)destination.M41);
        return new SceneHierarchyNodeError(reference, sourceErrors, targetErrors, reference, sourceErrors,
            SceneAffineMatrixEnvelope.FromMatrix(source), SceneAffineMatrixEnvelope.FromMatrix(destination));
    }

    /// <summary>Substitutes optional runtime images without changing any reference or independent error evidence.</summary>
    /// <param name="original">Evidence whose reference and errors remain unchanged.</param>
    /// <param name="source">Optional source image.</param>
    /// <param name="destination">Optional destination image.</param>
    /// <returns>An independent evidence owner with the specified images.</returns>
    private static SceneHierarchyNodeError CopyWithImages(SceneHierarchyNodeError original,
        SceneAffineMatrixEnvelope source, SceneAffineMatrixEnvelope destination)
    {
        return new SceneHierarchyNodeError(original.ReferenceWorld,
            original.SourceArithmeticErrors.ToArray(), original.DestinationErrors.ToArray(),
            original.SourceDocumentWorld,
            original.SourceDocumentArithmeticErrors.ToArray(), source, destination);
    }

    /// <summary>Executes native, separate-product and explicitly fused point schedules independently of interval arithmetic.</summary>
    /// <param name="point">The original stored local position.</param>
    /// <param name="matrix">The actual stored world matrix.</param>
    /// <returns>Three independently executed Float32 world positions.</returns>
    private static Vector3[] PointSchedules(Vector3 point, Matrix4x4 matrix)
    {
        var scalar = new float[3];
        var fused = new float[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var x = point.X * matrix[0, axis];
            var y = point.Y * matrix[1, axis];
            var z = point.Z * matrix[2, axis];
            scalar[axis] = x + y + z + matrix[3, axis];
            fused[axis] = MathF.FusedMultiplyAdd(point.X, matrix[0, axis],
                MathF.FusedMultiplyAdd(point.Y, matrix[1, axis],
                    MathF.FusedMultiplyAdd(point.Z, matrix[2, axis], matrix[3, axis])));
        }

        return
        [
            Vector3.Transform(point, matrix), new Vector3(scalar[0], scalar[1], scalar[2]),
            new Vector3(fused[0], fused[1], fused[2])
        ];
    }

    /// <summary>Applies the fixture's ideal affine output in binary64 after the source point has already been stored.</summary>
    /// <param name="point">The rounded document-world position.</param>
    /// <param name="output">The ideal affine transform.</param>
    /// <returns>Three comparison-space coordinates without another Float32 store.</returns>
    private static double[] IdealOutput(Vector3 point, Matrix4x4 output)
    {
        return
        [
            (double)point.X * output.M11 + (double)point.Y * output.M21 + (double)point.Z * output.M31 + output.M41,
            (double)point.X * output.M12 + (double)point.Y * output.M22 + (double)point.Z * output.M32 + output.M42,
            (double)point.X * output.M13 + (double)point.Y * output.M23 + (double)point.Z * output.M33 + output.M43
        ];
    }

    /// <summary>Checks independent reference errors as well as the tighter actual coordinate and Euclidean comparisons.</summary>
    /// <param name="proof">Completed point evidence.</param>
    /// <param name="source">Source coordinates after ideal conversion.</param>
    /// <param name="destination">The independently stored destination position.</param>
    private static void Check(SceneHierarchyPositionError proof, double[] source, Vector3 destination)
    {
        double[] target = [destination.X, destination.Y, destination.Z];
        double squared = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var reference = proof.ReferencePosition[axis];
            Assert.InRange(source[axis], Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[axis]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[axis]));
            Assert.InRange(target[axis], Math.BitDecrement(reference.Low - proof.DestinationErrors[axis]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[axis]));
            var distance = Math.Abs(source[axis] - target[axis]);
            Assert.InRange(distance, 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += distance * distance;
        }

        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
    }
}
