// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks rigid ancestor contraction while retaining both actual point executions and original admission.</summary>
public sealed class SceneHierarchyPositionContractionTests
{
    private const float Delta = 1f / 1024;
    private static readonly Vector3 Point = new(1024.25f, -511.5f, 127.75f);
    private static readonly Matrix4x4 Child = Matrix4x4.CreateTranslation(-1024, 512, -128);

    /// <summary>
    ///     A shared local point cancels ancestor translation before magnitudes without losing independent point
    ///     arithmetic.
    /// </summary>
    /// <param name="converted">Adds a signed nonunit output permutation after the source point store.</param>
    /// <param name="box">Checks every point in a box rather than only one original stored point.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MovingAncestorContractionContainsIndependentPointSchedules(bool converted, bool box)
    {
        var token = TestContext.Current.CancellationToken;
        var (hierarchy, output, basis) = Prepare(converted, false);
        var minimum = box ? Point - new Vector3(.0625f) : Point;
        var maximum = box ? Point + new Vector3(.0625f) : Point;
        var proof = SceneHierarchyPositionCertificate.EncloseBox(hierarchy, minimum, maximum, output, token);
        var previous =
            SceneHierarchyPositionCertificate.EncloseBox(WithoutContraction(hierarchy), minimum, maximum, output,
                token);
        Assert.True(proof.MaximumEuclideanDisplacement < previous.MaximumEuclideanDisplacement / 4,
            $"Contracted {proof.MaximumEuclideanDisplacement:R}; matrix-only {previous.MaximumEuclideanDisplacement:R}.");
        AssertReportingUnchanged(previous, proof);
        ReadOnlySpan<float> scales = [1, 1.25f, 1.5f, 1.75f, 2];
        foreach (var scale in scales)
        {
            var sourceWorld = Child * Parent(scale);
            var destinationWorld = Child * (Parent(scale + Delta) * basis);
            foreach (var x in new[] { minimum.X, maximum.X })
            foreach (var y in new[] { minimum.Y, maximum.Y })
            foreach (var z in new[] { minimum.Z, maximum.Z })
            {
                var point = new Vector3(x, y, z);
                foreach (var source in PointSchedules(point, sourceWorld))
                foreach (var destination in PointSchedules(point, destinationWorld))
                {
                    Check(proof, IdealOutput(source, basis), destination);
                }
            }
        }
    }

    /// <summary>A node origin can cancel two ancestor translations even though it has no authored rigid vertices.</summary>
    [Fact]
    public void OriginRetainsCancellationAcrossSeveralAncestors()
    {
        var token = TestContext.Current.CancellationToken;
        var (hierarchy, output, basis) = Prepare(true, true);
        var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy, Vector3.Zero, output, token);
        var previous =
            SceneHierarchyPositionCertificate.Enclose(WithoutContraction(hierarchy), Vector3.Zero, output, token);
        Assert.True(proof.MaximumEuclideanDisplacement < previous.MaximumEuclideanDisplacement / 4);
        AssertReportingUnchanged(previous, proof);
        var leaf = Matrix4x4.CreateTranslation(1024, -512, 128);
        ReadOnlySpan<float> scales = [1, 1.5f, 2];
        foreach (var scale in scales)
        {
            var sourceWorld = leaf * (Child * Parent(scale));
            var destinationWorld = leaf * (Child * (Parent(scale + Delta) * basis));
            foreach (var source in PointSchedules(Vector3.Zero, sourceWorld))
            foreach (var destination in PointSchedules(Vector3.Zero, destinationWorld))
            {
                Check(proof, IdealOutput(source, basis), destination);
            }
        }
    }

    /// <summary>
    ///     Even identical world matrices can produce different stored points under independent permitted reduction
    ///     schedules.
    /// </summary>
    [Fact]
    public void ZeroHierarchyDifferenceDoesNotCancelIndependentPointRounding()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity with { M21 = 1, M31 = 1 };
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        var basis = new Matrix4x4(0, .5f, 0, 0, 0, 0, -2, 0, .25f, 0, 0, 0, 0, 0, 0, 1);
        var outputEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = new SceneHierarchyOutputTransform(outputEnvelope, outputEnvelope, new double[16]);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, envelope, 0, [envelope])], output, token));
        Assert.NotNull(hierarchy.PointComparison);
        var point = new Vector3(100_000_000, 1, -100_000_000);
        var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy, point, output, token);
        var previous = SceneHierarchyPositionCertificate.Enclose(WithoutContraction(hierarchy), point, output, token);
        AssertReportingUnchanged(previous, proof);
        var maximumObserved = 0d;
        foreach (var source in PointSchedules(point, matrix))
        foreach (var destination in PointSchedules(point, matrix * basis))
        {
            var converted = IdealOutput(source, basis);
            maximumObserved = Math.Max(maximumObserved, Math.Abs(converted[1] - destination.Y));
            Check(proof, converted, destination);
        }

        Assert.True(maximumObserved >= .5, "The fixture must exercise actual independent reduction loss.");
        Assert.True(proof.MaximumAbsoluteAxisErrors[1] >= maximumObserved);
    }

    /// <summary>An actual destination-root discrepancy survives source-local cancellation and remains a reported loss.</summary>
    [Fact]
    public void RootOutputLossRemainsInTheRigidComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var actual = Matrix4x4.Identity with { M11 = 1 + Delta, M12 = -Delta, M13 = 2 * Delta };
        var rootErrors = new double[16];
        rootErrors[0] = Delta;
        rootErrors[1] = Delta;
        rootErrors[2] = 2 * Delta;
        var output =
            new SceneHierarchyOutputTransform(identity, SceneAffineMatrixEnvelope.FromMatrix(actual), rootErrors);
        var child = Matrix4x4.CreateTranslation(-1024, 0, 0);
        var local = SceneAffineMatrixEnvelope.FromMatrix(child);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, local, 0, [local])], output, token));
        var point = new Vector3(1024.25f, 0, 0);
        var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy, point, output, token);
        var previous = SceneHierarchyPositionCertificate.Enclose(WithoutContraction(hierarchy), point, output, token);
        AssertReportingUnchanged(previous, proof);
        var observed = 0d;
        foreach (var source in PointSchedules(point, child))
        foreach (var destination in PointSchedules(point, child * actual))
        {
            Check(proof, [source.X, source.Y, source.Z], destination);
            observed = Math.Max(observed, Math.Abs((double)source.Z - destination.Z));
        }

        Assert.True(observed > 0);
        Assert.True(proof.MaximumAbsoluteAxisErrors[2] >= observed);
    }

    /// <summary>
    ///     Equivalent numerical output contexts cannot borrow optional phase-identity evidence; the original proof
    ///     remains exact.
    /// </summary>
    [Fact]
    public void MismatchedOptionalContextPreservesTheMatrixOnlyFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var (hierarchy, output, _) = Prepare(true, false);
        var context = Assert.IsType<SceneHierarchyOutputTransform>(output);
        var equivalent = new SceneHierarchyOutputTransform(context.IdealSourceTransform,
            context.ActualDestinationRoot, context.MaximumRootComponentErrors);
        var expected =
            SceneHierarchyPositionCertificate.Enclose(WithoutContraction(hierarchy), Point, equivalent, token);
        var fallback = SceneHierarchyPositionCertificate.Enclose(hierarchy, Point, equivalent, token);
        AssertReportingUnchanged(expected, fallback);
        Assert.Equal(expected.MaximumAbsoluteAxisErrors, fallback.MaximumAbsoluteAxisErrors);
        Assert.Equal(expected.MaximumEuclideanDisplacement, fallback.MaximumEuclideanDisplacement);
    }

    /// <summary>Available hierarchy contraction cannot bypass original Float32 overflow admission or cancellation.</summary>
    [Fact]
    public void OriginalFiniteAdmissionAndCancellationRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, scale, 0, [scale])], token));
        Assert.NotNull(hierarchy.PointComparison);
        Assert.Throws<NotSupportedException>(() => SceneHierarchyPositionCertificate.Enclose(hierarchy,
            new Vector3(float.MaxValue, 0, 0), cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneHierarchyPositionCertificate.Enclose(
            WithoutContraction(hierarchy),
            new Vector3(float.MaxValue, 0, 0), cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
                SceneHierarchyPositionCertificate.Enclose(hierarchy, Vector3.Zero, cancellationToken: canceled.Token))
            .CancellationToken);
    }

    /// <summary>Builds a truthful moving scale with a changed destination lane and source-local translation cancellation.</summary>
    /// <param name="converted">Whether both worlds include the signed comparison-space output.</param>
    /// <param name="origin">Adds an inverse translation so the origin reaches the same cancellation.</param>
    /// <returns>The admitted leaf evidence, its exact output context, and the ideal output matrix.</returns>
    private static (SceneHierarchyNodeError Hierarchy, SceneHierarchyOutputTransform? Output, Matrix4x4 Basis)
        Prepare(bool converted, bool origin)
    {
        var basis = converted
            ? new Matrix4x4(0, .5f, 0, 0, 0, 0, -2, 0, .25f, 0, 0, 0, 7, -11, 13, 1)
            : Matrix4x4.Identity;
        var outputEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = converted
            ? new SceneHierarchyOutputTransform(outputEnvelope, outputEnvelope, new double[16])
            : null;
        var source = ParentRange(1, 2);
        var destination = ParentRange(1 + Delta, 2 + Delta);
        var difference = new double[16];
        difference[0] = Delta;
        var child = SceneAffineMatrixEnvelope.FromMatrix(Child);
        var nodes = new List<SceneHierarchyConversionNode>
        {
            new(null, source, difference, [destination]),
            new(0, child, 0, [child])
        };
        if (origin)
        {
            var leaf = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1024, -512, 128));
            nodes.Add(new SceneHierarchyConversionNode(1, leaf, 0, [leaf]));
        }

        var hierarchy =
            SceneHierarchyArithmeticCertificate.Enclose(nodes, output, TestContext.Current.CancellationToken)[^1];
        Assert.NotNull(hierarchy.PointComparison);
        return (hierarchy, output, basis);
    }

    /// <summary>Retains the actual matrix evidence while withholding only optional ancestor contraction.</summary>
    /// <param name="node">Fully admitted hierarchy evidence.</param>
    /// <returns>A matrix-only comparison control.</returns>
    private static SceneHierarchyNodeError WithoutContraction(SceneHierarchyNodeError node)
    {
        return new SceneHierarchyNodeError(node.ReferenceWorld,
            node.SourceArithmeticErrors.ToArray(), node.DestinationErrors.ToArray(), node.SourceDocumentWorld,
            node.SourceDocumentArithmeticErrors.ToArray(), node.SourceDocumentRuntimeWorld,
            node.DestinationRuntimeWorld,
            node.RuntimeComparisonErrors.ToArray());
    }

    /// <summary>Creates the stored moving parent with a subnormal lane admitted by the original flushing profile.</summary>
    /// <param name="scale">Actual stored X scale.</param>
    /// <returns>The independently executable parent matrix.</returns>
    private static Matrix4x4 Parent(float scale)
    {
        return Matrix4x4.Identity with { M11 = scale, M22 = 32 * float.Epsilon };
    }

    /// <summary>Encloses all retained parent scales without decorrelating the fixed matrix lanes.</summary>
    /// <param name="first">Inclusive minimum scale.</param>
    /// <param name="last">Inclusive maximum scale.</param>
    /// <returns>A finite affine parent envelope.</returns>
    private static SceneAffineMatrixEnvelope ParentRange(double first, double last)
    {
        var values = SceneAffineMatrixEnvelope.FromMatrix(Parent(1)).Components.ToArray();
        values[0] = Bound.FromBounds(first, last);
        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Requires refinement to preserve both independent reference-relative arrays and the common reference.</summary>
    /// <param name="expected">Original matrix-only result.</param>
    /// <param name="actual">Possibly refined result.</param>
    private static void AssertReportingUnchanged(SceneHierarchyPositionError expected,
        SceneHierarchyPositionError actual)
    {
        Assert.Equal(expected.ReferencePosition, actual.ReferencePosition);
        Assert.Equal(expected.SourceArithmeticErrors, actual.SourceArithmeticErrors);
        Assert.Equal(expected.DestinationErrors, actual.DestinationErrors);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(actual.MaximumAbsoluteAxisErrors[axis], 0, expected.MaximumAbsoluteAxisErrors[axis]);
        }
    }

    /// <summary>Executes separate-product, alternative-association, fused and flushed Float32 point schedules.</summary>
    /// <param name="point">One actual stored local point.</param>
    /// <param name="matrix">One actual stored world matrix.</param>
    /// <returns>Four independent stored execution results, without consulting certificate arithmetic.</returns>
    private static Vector3[] PointSchedules(Vector3 point, Matrix4x4 matrix)
    {
        var separate = new float[3];
        var regrouped = new float[3];
        var fused = new float[3];
        var flushed = new float[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var x = point.X * matrix[0, axis];
            var y = point.Y * matrix[1, axis];
            var z = point.Z * matrix[2, axis];
            separate[axis] = x + y + z + matrix[3, axis];
            regrouped[axis] = x + z + y + matrix[3, axis];
            fused[axis] = MathF.FusedMultiplyAdd(point.X, matrix[0, axis], MathF.FusedMultiplyAdd(point.Y,
                matrix[1, axis], MathF.FusedMultiplyAdd(point.Z, matrix[2, axis], matrix[3, axis])));
            x = Flush(Flush(point.X) * Flush(matrix[0, axis]));
            y = Flush(Flush(point.Y) * Flush(matrix[1, axis]));
            z = Flush(Flush(point.Z) * Flush(matrix[2, axis]));
            flushed[axis] = Flush(Flush(Flush(x + y) + z) + Flush(matrix[3, axis]));
        }

        return
        [
            new Vector3(separate[0], separate[1], separate[2]), new Vector3(regrouped[0], regrouped[1], regrouped[2]),
            new Vector3(fused[0], fused[1], fused[2]), new Vector3(flushed[0], flushed[1], flushed[2])
        ];
    }

    /// <summary>Flushes only subnormal operands and results, retaining their sign.</summary>
    /// <param name="value">One stored Float32 operation result.</param>
    /// <returns>The normal value or same-sign zero.</returns>
    private static float Flush(float value)
    {
        return MathF.Abs(value) < BitConverter.Int32BitsToSingle(0x00800000)
            ? MathF.CopySign(0, value)
            : value;
    }

    /// <summary>Applies the ideal affine output after the source point has already rounded and stored.</summary>
    /// <param name="point">Actual source document-space result.</param>
    /// <param name="output">Ideal comparison-space transform.</param>
    /// <returns>Three binary64 comparison-space coordinates without a second Float32 store.</returns>
    private static double[] IdealOutput(Vector3 point, Matrix4x4 output)
    {
        return
        [
            (double)point.X * output.M11 + (double)point.Y * output.M21 + (double)point.Z * output.M31 + output.M41,
            (double)point.X * output.M12 + (double)point.Y * output.M22 + (double)point.Z * output.M32 + output.M42,
            (double)point.X * output.M13 + (double)point.Y * output.M23 + (double)point.Z * output.M33 + output.M43
        ];
    }

    /// <summary>Checks independent reference errors and the complete coordinate and Euclidean displacement bounds.</summary>
    /// <param name="proof">Completed production proof.</param>
    /// <param name="source">Source point after ideal conversion.</param>
    /// <param name="destination">Independently executed and stored destination point.</param>
    private static void Check(SceneHierarchyPositionError proof, double[] source, Vector3 destination)
    {
        var squared = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            var reference = proof.ReferencePosition[axis];
            Assert.InRange(source[axis], Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[axis]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[axis]));
            Assert.InRange(destination[axis], Math.BitDecrement(reference.Low - proof.DestinationErrors[axis]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[axis]));
            var difference = Math.Abs(source[axis] - destination[axis]);
            Assert.InRange(difference, 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
    }
}
