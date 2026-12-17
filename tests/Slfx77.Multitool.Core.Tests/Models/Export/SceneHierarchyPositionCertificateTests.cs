// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks rigid point bounds against independent rounded transforms, coordinate amplification and output
///     ordering.
/// </summary>
public sealed class SceneHierarchyPositionCertificateTests
{
    /// <summary>Qualified native parent arithmetic and a changed destination local both reach the point certificate.</summary>
    [Fact]
    public void NativeHierarchyAndLocalConversionContainIndependentPointTransforms()
    {
        var token = TestContext.Current.CancellationToken;
        var parent = Matrix4x4.CreateRotationY(.3f) * Matrix4x4.CreateTranslation(1200, -3400, 5600);
        var child = Matrix4x4.CreateScale(1.25f, -.75f, 2) * Matrix4x4.CreateRotationZ(.2f);
        var changed = child with { M12 = child.M12 + .000125f };
        var parentEnvelope = SceneAffineMatrixEnvelope.FromMatrix(parent);
        var childEnvelope = SceneAffineMatrixEnvelope.FromMatrix(child);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, parentEnvelope, 0, [parentEnvelope], SceneWorldComposition.Granny1Pc53),
            new(0, childEnvelope, Math.Abs((double)changed.M12 - child.M12),
                [SceneAffineMatrixEnvelope.FromMatrix(changed)], SceneWorldComposition.Granny1Pc53)
        ];
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, token)[1];
        var sourceWorld = SceneGrannySrtMath.ComposeWorld(child, parent);
        var destinationWorld = changed * parent;
        foreach (var position in new[] { Vector3.Zero, new Vector3(1, -2, 3), new Vector3(10000, -2000, 3000) })
        {
            var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy, position, cancellationToken: token);
            var source = Vector3.Transform(position, sourceWorld);
            var destination = Vector3.Transform(position, destinationWorld);
            AssertContained(proof, [source.X, source.Y, source.Z], destination);
        }
    }

    /// <summary>
    ///     Large local coordinates amplify a real matrix-component conversion loss rather than inheriting a matrix-only
    ///     bound.
    /// </summary>
    [Fact]
    public void LargePositionsAmplifyConversionErrorAndPublishImmutableAxisBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var changed = Matrix4x4.Identity with { M11 = 1.000125f };
        var delta = (double)changed.M11 - 1;
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, source, delta, [SceneAffineMatrixEnvelope.FromMatrix(changed)])],
            token));
        var near = SceneHierarchyPositionCertificate.Enclose(hierarchy, Vector3.UnitX, cancellationToken: token);
        var position = new Vector3(100000, -50000, 25000);
        var far = SceneHierarchyPositionCertificate.Enclose(hierarchy, position, cancellationToken: token);
        AssertContained(far, [position.X, position.Y, position.Z], Vector3.Transform(position, changed));
        Assert.True(far.MaximumEuclideanDisplacement > near.MaximumEuclideanDisplacement * 1000);
        Assert.True(far.MaximumAbsoluteAxisErrors[0] >= delta * position.X);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(far.MaximumAbsoluteAxisErrors)[0] = 0);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(far.SourceArithmeticErrors)[0] = 0);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(far.DestinationErrors)[0] = 0);
    }

    /// <summary>
    ///     The source point rounds before ideal output conversion; the destination point uses its already-converted
    ///     world.
    /// </summary>
    [Fact]
    public void SourcePointRoundingPrecedesIdealOutputConversion()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.CreateTranslation(100_000_000, 0, 0);
        var basis = Matrix4x4.CreateScale(.1f, .25f, .5f);
        var worldEnvelope = SceneAffineMatrixEnvelope.FromMatrix(world);
        var basisEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = new SceneHierarchyOutputTransform(basisEnvelope, basisEnvelope, new double[16]);
        var node = new SceneHierarchyConversionNode(null, worldEnvelope, 0, [worldEnvelope],
            SceneWorldComposition.Granny1Pc53);
        var documentHierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([node], token));
        var convertedHierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([node], output, token));
        var position = new Vector3(-99_999_992, 3, -5);
        var documentProof =
            SceneHierarchyPositionCertificate.Enclose(documentHierarchy, position, cancellationToken: token);
        var proof = SceneHierarchyPositionCertificate.Enclose(convertedHierarchy, position, output, token);
        var sourceDocument = Vector3.Transform(position, world);
        Assert.Equal(8f, sourceDocument.X);
        double[] sourceOutput =
        [
            (double)sourceDocument.X * basis.M11,
            (double)sourceDocument.Y * basis.M22, (double)sourceDocument.Z * basis.M33
        ];
        var destination = Vector3.Transform(position, world * basis);
        Assert.True(Math.Abs(sourceOutput[0] - destination.X) > .1);
        AssertContained(proof, sourceOutput, destination);
        // The same document-point uncertainty is amplified by the ideal scale without any new source rounding.
        var amplified = documentProof.SourceArithmeticErrors[0] * basis.M11;
        Assert.InRange(proof.SourceArithmeticErrors[0], amplified, amplified * (1 + 1e-12));
        Assert.Throws<ArgumentException>(() => SceneHierarchyPositionCertificate.Enclose(convertedHierarchy, position,
            cancellationToken: token));
        var wrongBasis = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var wrong = new SceneHierarchyOutputTransform(wrongBasis, wrongBasis, new double[16]);
        Assert.Throws<ArgumentException>(() =>
            SceneHierarchyPositionCertificate.Enclose(convertedHierarchy, position, wrong, token));
    }

    /// <summary>The declared point profile includes optional denormal input and output flushing.</summary>
    [Fact]
    public void SubnormalFlushingRemainsInsideTheDeclaredPointProfile()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = Matrix4x4.Identity with { M12 = 16 * float.Epsilon, M41 = 8 * float.Epsilon };
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(matrix);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, envelope, 0, [envelope])], token));
        var position = new Vector3(32 * float.Epsilon, -16 * float.Epsilon, 1);
        var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy, position, cancellationToken: token);
        var source = Vector3.Transform(position, matrix);
        AssertContained(proof, [source.X, source.Y, source.Z], TransformFlushed(position, matrix));
    }

    /// <summary>Invalid inputs, overflow and cancellation cannot publish a finite-looking displacement certificate.</summary>
    [Fact]
    public void InvalidPositionsOverflowAndCancellationRefuseExplicitly()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, matrix, 0, [matrix])], token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneHierarchyPositionCertificate.Enclose(null!, Vector3.Zero, cancellationToken: token));
        foreach (var value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneHierarchyPositionCertificate.Enclose(hierarchy,
                new Vector3(value, 0, 0), cancellationToken: token));
        }

        Assert.Throws<NotSupportedException>(() => SceneHierarchyPositionCertificate.Enclose(hierarchy,
            new Vector3(float.MaxValue, 0, 0), cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
                SceneHierarchyPositionCertificate.Enclose(hierarchy, Vector3.Zero, cancellationToken: canceled.Token))
            .CancellationToken);
    }

    /// <summary>One closed box contains independent actual transforms at every corner and a grid of interior positions.</summary>
    [Fact]
    public void BoxContainsCornerAndInteriorPointDisplacementsAfterOutputConversion()
    {
        var token = TestContext.Current.CancellationToken;
        var parent = Matrix4x4.CreateRotationY(.3f) * Matrix4x4.CreateTranslation(1200, -3400, 5600);
        var child = Matrix4x4.CreateScale(1.25f, -.75f, 2) * Matrix4x4.CreateRotationZ(.2f);
        var changed = child with { M12 = child.M12 + .000125f };
        var parentEnvelope = SceneAffineMatrixEnvelope.FromMatrix(parent);
        var childEnvelope = SceneAffineMatrixEnvelope.FromMatrix(child);
        SceneHierarchyConversionNode[] nodes =
        [
            new(null, parentEnvelope, 0, [parentEnvelope], SceneWorldComposition.Granny1Pc53),
            new(0, childEnvelope, Math.Abs((double)changed.M12 - child.M12),
                [SceneAffineMatrixEnvelope.FromMatrix(changed)], SceneWorldComposition.Granny1Pc53)
        ];
        var basis = Matrix4x4.CreateScale(.125f, .25f, .5f);
        var basisEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = new SceneHierarchyOutputTransform(basisEnvelope, basisEnvelope, new double[16]);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token)[1];
        var minimum = new Vector3(-15000, -5000, -3000);
        var maximum = new Vector3(20000, 7000, 8000);
        var proof = SceneHierarchyPositionCertificate.EncloseBox(hierarchy, minimum, maximum, output, token);
        var sourceWorld = SceneGrannySrtMath.ComposeWorld(child, parent);
        var destinationWorld = changed * parent * basis;
        foreach (var x in new[] { minimum.X, 0, maximum.X })
        foreach (var y in new[] { minimum.Y, 0, maximum.Y })
        foreach (var z in new[] { minimum.Z, 0, maximum.Z })
        {
            var position = new Vector3(x, y, z);
            var source = Vector3.Transform(position, sourceWorld);
            double[] sourceOutput =
            [
                (double)source.X * basis.M11, (double)source.Y * basis.M22,
                (double)source.Z * basis.M33
            ];
            AssertContained(proof, sourceOutput, Vector3.Transform(position, destinationWorld));
        }
    }

    /// <summary>A singleton box preserves every point reference, axis error and final displacement bit.</summary>
    [Fact]
    public void SingletonBoxMatchesPointCertificateExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var matrix = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateRotationX(.375f));
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, matrix, .0001, [matrix])], token));
        var position = new Vector3(-0f, 12345.625f, -32.125f);
        var point = SceneHierarchyPositionCertificate.Enclose(hierarchy, position, cancellationToken: token);
        var box = SceneHierarchyPositionCertificate.EncloseBox(hierarchy, position, position, cancellationToken: token);
        Assert.Equal(point.ReferencePosition, box.ReferencePosition);
        Assert.Equal(point.SourceArithmeticErrors, box.SourceArithmeticErrors);
        Assert.Equal(point.DestinationErrors, box.DestinationErrors);
        Assert.Equal(point.MaximumAbsoluteAxisErrors, box.MaximumAbsoluteAxisErrors);
        Assert.Equal(point.MaximumAbsoluteAxisError, box.MaximumAbsoluteAxisError);
        Assert.Equal(point.MaximumEuclideanDisplacement, box.MaximumEuclideanDisplacement);
    }

    /// <summary>Each box axis must be finite and ordered, and cancellation publishes no partial bound.</summary>
    [Fact]
    public void ReversedNonfiniteAndCanceledBoxesRefuseExplicitly()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var hierarchy = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, identity, 0, [identity])], token));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneHierarchyPositionCertificate.EncloseBox(hierarchy,
                new Vector3(invalid, 0, 0), Vector3.One, cancellationToken: token));
            Assert.Throws<ArgumentOutOfRangeException>(() => SceneHierarchyPositionCertificate.EncloseBox(hierarchy,
                Vector3.Zero, new Vector3(1, invalid, 1), cancellationToken: token));
        }

        foreach (var maximum in new[] { new Vector3(-1, 1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, -1) })
        {
            Assert.Throws<ArgumentException>(() => SceneHierarchyPositionCertificate.EncloseBox(hierarchy,
                Vector3.Zero, maximum, cancellationToken: token));
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyPositionCertificate.EncloseBox(hierarchy, Vector3.Zero, Vector3.One,
                cancellationToken: canceled.Token)).CancellationToken);
    }

    /// <summary>
    ///     Compares actual source and destination points against both independent reference errors and their Euclidean
    ///     combination.
    /// </summary>
    /// <param name="proof">The completed rigid point evidence.</param>
    /// <param name="source">The actual rounded source point after ideal output conversion.</param>
    /// <param name="destination">The actual Float32 destination point.</param>
    private static void AssertContained(SceneHierarchyPositionError proof, double[] source, Vector3 destination)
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
            var difference = source[axis] - target[axis];
            Assert.InRange(Math.Abs(difference), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
        Assert.True(double.IsFinite(proof.MaximumEuclideanDisplacement));
    }

    /// <summary>Independently executes separate Float32 dot products while flushing every input and intermediate subnormal.</summary>
    /// <param name="position">An original stored local point.</param>
    /// <param name="matrix">An actual stored world matrix.</param>
    /// <returns>A representative execution admitted by the optional FTZ/DAZ profile.</returns>
    private static Vector3 TransformFlushed(Vector3 position, Matrix4x4 matrix)
    {
        var result = new float[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var x = Flush(Flush(position.X) * Flush(matrix[0, axis]));
            var y = Flush(Flush(position.Y) * Flush(matrix[1, axis]));
            var z = Flush(Flush(position.Z) * Flush(matrix[2, axis]));
            result[axis] = Flush(Flush(Flush(x + y) + z) + Flush(matrix[3, axis]));
        }

        return new Vector3(result[0], result[1], result[2]);
    }

    /// <summary>Replaces only subnormal Float32 values with a same-sign zero.</summary>
    /// <param name="value">One independently evaluated input or intermediate.</param>
    /// <returns>The unchanged normal value or flushed zero.</returns>
    private static float Flush(float value)
    {
        return MathF.Abs(value) < BitConverter.Int32BitsToSingle(0x00800000)
            ? MathF.CopySign(0, value)
            : value;
    }
}
