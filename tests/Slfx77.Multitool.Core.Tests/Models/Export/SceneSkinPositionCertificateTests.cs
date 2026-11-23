// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete skin bounds against actual source deformation and independent destination schedules.</summary>
public sealed class SceneSkinPositionCertificateTests
{
    /// <summary>Nonidentity binds, native joint ancestry, signed/repeated slots and changed written weights remain enclosed.</summary>
    [Fact]
    public void AllInfluencesAndBothDestinationGroupingsStayWithinOneBoxBound()
    {
        var token = TestContext.Current.CancellationToken;
        var parent = Matrix4x4.CreateRotationY(.2f) * Matrix4x4.CreateTranslation(2, -3, 4);
        var first = Matrix4x4.CreateScale(1.25f, .75f, 1.5f) * Matrix4x4.CreateRotationZ(.3f);
        var second = Matrix4x4.CreateRotationX(-.15f) * Matrix4x4.CreateTranslation(-1, 2, .5f);
        var changed = first with { M12 = first.M12 + .000125f };
        SceneHierarchyConversionNode[] nodes =
            [Node(null, parent), Node(0, first, changed), Node(0, second)];
        var root = Matrix4x4.CreateScale(.5f, .25f, .125f);
        var output = Output(root);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-.25f, .5f, -.75f), Matrix4x4.CreateScale(.8f, 1.2f, 1)];
        var palette = SceneSkinPositionCertificate.Prepare([hierarchy[1], hierarchy[2]], binds, output, token);
        int[] indices = [0, 1, 0, 1, 1, 0];
        float[] original = [.4f, -.125f, .2f, 0, .35f, .125f];
        float[] written = [.45f, 0, .2f, 0, .3f, .05f];
        var influences = new SceneSkinInfluences(indices.Length, indices, original);
        Matrix4x4[] sourcePalette =
        [
            binds[0] * SceneGrannySrtMath.ComposeWorld(first, parent),
            binds[1] * SceneGrannySrtMath.ComposeWorld(second, parent)
        ];
        Matrix4x4[] destinationPalette =
            [binds[0] * changed * parent * root, binds[1] * second * parent * root];
        var minimum = new Vector3(-10, -3, -5);
        var maximum = new Vector3(7, 12, 9);
        var proof = SceneSkinPositionCertificate.EncloseBox(palette, indices, original, written, minimum, maximum,
            token);

        foreach (var x in new[] { minimum.X, 0, maximum.X })
        foreach (var y in new[] { minimum.Y, 0, maximum.Y })
        foreach (var z in new[] { minimum.Z, 0, maximum.Z })
        {
            var point = new Vector3(x, y, z);
            var source = ScenePositionDeformation.Skin(point, influences, 0, sourcePalette, token);
            double[] expected = [(double)source.X * root.M11, (double)source.Y * root.M22, (double)source.Z * root.M33];
            AssertContained(proof, expected, WeightedPoints(point, destinationPalette, indices, written));
            AssertContained(proof, expected, WeightedMatrix(point, destinationPalette, indices, written));
        }

        Assert.Contains(proof.WeightConversionAxisErrors, static value => value > 0);
        var attribution = proof.DestinationAttribution;
        Assert.True(attribution.RefinementRan);
        Assert.Equal(indices.Length, attribution.InfluenceCount);
        Assert.Equal(4, attribution.ActiveCount);
        Assert.False(attribution.HasSingleUnitInfluence);
        Assert.Equal(new SceneSkinSlotIdentity(0, .45f), attribution.Slot0);
        Assert.Equal(new SceneSkinSlotIdentity(1, 0), attribution.Slot1);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(proof.WeightConversionAxisErrors[axis], attribution.WeightConversion[axis]);
            Assert.Equal(Math.Min(attribution.OriginalBound[axis], attribution.RefinedBound[axis]),
                proof.Position.DestinationErrors[axis]);
            Assert.Equal(attribution.RefinedBound[axis] < attribution.OriginalBound[axis],
                attribution.RefinedWins[axis]);
            Assert.InRange(attribution.Inherited[axis], 0, attribution.RefinedBound[axis]);
            Assert.InRange(attribution.PointRounding[axis], 0, attribution.RefinedBound[axis]);
            Assert.InRange(attribution.PointRoundingSource[axis], 0, 1);
            Assert.Equal(-2, attribution.SingleUnitCutDepth[axis]);
        }

        CheckLinearMaps(proof.LinearMap, sourcePalette, destinationPalette, indices, original, written, root);
        Assert.Equal(original, influences.Weights);
        Assert.Equal(indices, influences.JointIndices);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(proof.WeightConversionAxisErrors)[0] = 0);
    }

    /// <summary>A source's nonunit signed sum is preserved, and identical written weights have no conversion charge.</summary>
    [Fact]
    public void NonunitSignedWeightsAreNotNormalizedOrPruned()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.CreateTranslation(2, -3, 4);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([Node(null, world)], token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], cancellationToken: token);
        int[] indices = [0, 0, 0, 0, 0, 0];
        float[] weights = [.25f, -.125f, .5f, 0, .75f, .125f];
        var point = new Vector3(1, 2, 3);
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, weights, weights, point, token);
        var actual =
            ScenePositionDeformation.Skin(point, new SceneSkinInfluences(6, indices, weights), 0, [world], token);

        Assert.NotEqual(Vector3.Transform(point, world), actual);
        AssertContained(proof, [actual.X, actual.Y, actual.Z], WeightedPoints(point, [world], indices, weights));
        Assert.All(proof.WeightConversionAxisErrors, static error => Assert.Equal(0, error));
        var box = SceneSkinPositionCertificate.EncloseBox(palette, indices, weights, weights, point, point, token);
        Assert.Equal(proof.Position.ReferencePosition, box.Position.ReferencePosition);
        Assert.Equal(proof.Position.MaximumAbsoluteAxisErrors, box.Position.MaximumAbsoluteAxisErrors);
        Assert.Equal(proof.MaximumEuclideanDisplacement, box.MaximumEuclideanDisplacement);
    }

    /// <summary>Source storage occurs before ideal output conversion, and a large coordinate amplifies a changed weight.</summary>
    [Fact]
    public void OutputOrderAndWeightDeltaRemainVisibleAtLargeCoordinates()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.CreateTranslation(100_000_000, 0, 0);
        var root = Matrix4x4.CreateScale(.1f, .25f, .5f);
        var output = Output(root);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([Node(null, world)], output, token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], output, token);
        var point = new Vector3(-99_999_992, 3, -5);
        var proof = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], point, token);
        var source = ScenePositionDeformation.Skin(point, new SceneSkinInfluences(1, [0], [1]), 0, [world], token);
        Assert.Equal(8f, source.X);
        double[] expected = [(double)source.X * root.M11, (double)source.Y * root.M22, (double)source.Z * root.M33];
        var destination = WeightedPoints(point, [world * root], [0], [1]);
        Assert.True(Math.Abs(destination.X - expected[0]) > .1);
        AssertContained(proof, expected, destination);
        var far = new Vector3(100000, 200000, -300000);
        var altered = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [.5f], far, token);
        var near = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [.5f], Vector3.Zero, token);
        Assert.True(altered.WeightConversionAxisErrors[2] > near.WeightConversionAxisErrors[2] + 1000);
    }

    /// <summary>The target arithmetic profile includes subnormal position, weight and matrix flushing.</summary>
    [Fact]
    public void TargetDenormalFlushingIsIncluded()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.Identity with { M12 = 16 * float.Epsilon, M41 = 8 * float.Epsilon };
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([Node(null, world)], token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], cancellationToken: token);
        float[] weights = [1, 16 * float.Epsilon];
        int[] indices = [0, 0];
        var point = new Vector3(32 * float.Epsilon, -16 * float.Epsilon, 1);
        var actual =
            ScenePositionDeformation.Skin(point, new SceneSkinInfluences(2, indices, weights), 0, [world], token);
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, weights, weights, point, token);
        AssertContained(proof, [actual.X, actual.Y, actual.Z], WeightedPoints(point, [world], indices, weights, true));
    }

    /// <summary>Preparation rejects mismatched roots, translated roots, invalid bind shapes and partial cancellation.</summary>
    [Fact]
    public void PaletteShapeAndCoordinateContextMustMatch()
    {
        var token = TestContext.Current.CancellationToken;
        var nodes = new[] { Node(null, Matrix4x4.Identity) };
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, token);
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Prepare(hierarchy, [], cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.Identity with { M14 = .125f }], cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.Identity with { M11 = float.NaN }], cancellationToken: token));
        var output = Output(Matrix4x4.CreateScale(.5f));
        var converted = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Prepare(converted, [Matrix4x4.Identity], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], output, token));
        var translated = Output(Matrix4x4.CreateTranslation(1, 0, 0));
        var translatedHierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, translated, token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Prepare(translatedHierarchy,
            [Matrix4x4.Identity], translated, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Prepare(hierarchy,
            [Matrix4x4.Identity], cancellationToken: canceled.Token));
    }

    /// <summary>
    ///     Every slot is validated even at zero weight; nonfinite, reversed and overflowing requests cannot publish
    ///     evidence.
    /// </summary>
    [Fact]
    public void InvalidInfluencesBoxesAndOverflowRefuseExplicitly()
    {
        var token = TestContext.Current.CancellationToken;
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([Node(null, Matrix4x4.CreateScale(2))], token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, [Matrix4x4.Identity], cancellationToken: token);
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [1], [0], [0], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [], [1], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [float.NaN], [1], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [1], [float.PositiveInfinity], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.EncloseBox(palette, [0], [1], [1], Vector3.One, Vector3.Zero, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], new Vector3(float.NaN), token));
        Assert.Throws<NotSupportedException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], new Vector3(float.MaxValue, 0, 0), token));
        Assert.Throws<NotSupportedException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [], [], [], Vector3.Zero, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], Vector3.Zero, canceled.Token));
    }

    /// <summary>Creates a source-bound native hierarchy node with an independently supplied changed destination matrix.</summary>
    private static SceneHierarchyConversionNode Node(int? parent, Matrix4x4 original, Matrix4x4? destination = null)
    {
        var actual = destination ?? original;
        double error = 0;
        for (var lane = 0; lane < 16; lane++)
        {
            error = Math.Max(error, Math.Abs((double)actual[lane / 4, lane % 4] - original[lane / 4, lane % 4]));
        }

        return new SceneHierarchyConversionNode(parent, SceneAffineMatrixEnvelope.FromMatrix(original), error,
            [SceneAffineMatrixEnvelope.FromMatrix(actual)], SceneWorldComposition.Granny1Pc53);
    }

    /// <summary>Retains one exact linear or deliberately invalid translated root without invented local conversion error.</summary>
    private static SceneHierarchyOutputTransform Output(Matrix4x4 root)
    {
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        return new SceneHierarchyOutputTransform(envelope, envelope, new double[16]);
    }

    /// <summary>Independently evaluates all Float32 weighted point terms, optionally flushing every input and intermediate.</summary>
    private static Vector3 WeightedPoints(Vector3 point, ReadOnlySpan<Matrix4x4> palette, ReadOnlySpan<int> indices,
        ReadOnlySpan<float> weights, bool flush = false)
    {
        var result = Vector3.Zero;
        for (var slot = 0; slot < indices.Length; slot++)
        {
            var matrix = palette[indices[slot]];
            for (var axis = 0; axis < 3; axis++)
            {
                var x = Flush(Flush(point.X, flush) * Flush(matrix[0, axis], flush), flush);
                var y = Flush(Flush(point.Y, flush) * Flush(matrix[1, axis], flush), flush);
                var z = Flush(Flush(point.Z, flush) * Flush(matrix[2, axis], flush), flush);
                var value = Flush(Flush(Flush(x + y, flush) + z, flush) + Flush(matrix[3, axis], flush), flush);
                result[axis] = Flush(result[axis] + Flush(Flush(weights[slot], flush) * value, flush), flush);
            }
        }

        return result;
    }

    /// <summary>Independently blends all stored matrices in binary32 before transforming the same point.</summary>
    private static Vector3 WeightedMatrix(Vector3 point, ReadOnlySpan<Matrix4x4> palette,
        ReadOnlySpan<int> indices, ReadOnlySpan<float> weights)
    {
        var matrix = new Matrix4x4();
        for (var slot = 0; slot < indices.Length; slot++)
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            matrix[row, axis] += weights[slot] * palette[indices[slot]][row, axis];
        }

        return Vector3.Transform(point, matrix);
    }

    /// <summary>
    ///     Checks independently accumulated source-double and destination-float linear maps against their separate
    ///     errors.
    /// </summary>
    private static void CheckLinearMaps(SceneSkinLinearMapEvidence proof, ReadOnlySpan<Matrix4x4> source,
        ReadOnlySpan<Matrix4x4> destination, ReadOnlySpan<int> indices, ReadOnlySpan<float> sourceWeights,
        ReadOnlySpan<float> destinationWeights, Matrix4x4 diagonalOutput)
    {
        for (var row = 0; row < 3; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            double original = 0;
            float written = 0;
            for (var slot = 0; slot < indices.Length; slot++)
            {
                original += (double)sourceWeights[slot] * source[indices[slot]][row, axis];
                written += destinationWeights[slot] * destination[indices[slot]][row, axis];
            }

            var index = row * 4 + axis;
            var document = proof.SourceDocumentReference.Components[index];
            Assert.InRange(original, Math.BitDecrement(document.Low - proof.SourceDocumentErrors[index]),
                Math.BitIncrement(document.High + proof.SourceDocumentErrors[index]));
            original *= diagonalOutput[axis, axis];
            var reference = proof.Reference.Components[index];
            Assert.InRange(original, Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[index]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[index]));
            Assert.InRange(written, Math.BitDecrement(reference.Low - proof.DestinationErrors[index]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[index]));
        }
    }

    /// <summary>Preserves normal values or replaces a subnormal with signed zero for an independent FTZ/DAZ execution.</summary>
    private static float Flush(float value, bool enabled)
    {
        return enabled && MathF.Abs(value) < MathF.ScaleB(1, -126)
            ? MathF.CopySign(0, value)
            : value;
    }

    /// <summary>Checks independent actual points against each separate reference error and their combined displacement.</summary>
    private static void AssertContained(SceneSkinPositionError result, double[] source, Vector3 destination)
    {
        var proof = result.Position;
        double squared = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var reference = proof.ReferencePosition[axis];
            Assert.InRange(source[axis], Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[axis]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[axis]));
            Assert.InRange(destination[axis], Math.BitDecrement(reference.Low - proof.DestinationErrors[axis]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[axis]));
            var error = source[axis] - destination[axis];
            Assert.InRange(Math.Abs(error), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += error * error;
        }

        Assert.InRange(Math.Sqrt(squared), 0, result.MaximumEuclideanDisplacement);
    }
}
