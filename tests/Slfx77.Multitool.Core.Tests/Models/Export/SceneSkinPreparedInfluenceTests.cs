// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks ownership, reuse, and public compatibility of prepared skin influence evidence.</summary>
public sealed class SceneSkinPreparedInfluenceTests
{
    /// <summary>
    ///     Preparation owns exactly the supplied slices and reuses its linear map while later queries vary the point
    ///     domain.
    /// </summary>
    [Fact]
    public void PreparedOwnsSlotsAndReusesLinearMapAcrossPointAndBoxQueries()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] worlds =
            [Matrix4x4.CreateTranslation(2, -3, 4), Matrix4x4.CreateScale(.5f, 1.25f, -.75f)];
        Matrix4x4[] targets = [worlds[0] with { M12 = .000125f }, worlds[1] with { M41 = .03125f }];
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-.25f, .5f, -.75f), Matrix4x4.CreateTranslation(1, -2, .5f)];
        var palette = Palette(worlds, targets, binds, token);
        int[] callerIndices = [-1, 0, 1, 0, 1, 0, 1, -1];
        float[] callerSource = [float.NaN, .75f, -.125f, .5f, 0, .125f, .25f, float.NaN];
        float[] callerWritten = [float.NaN, .625f, -.0625f, .5625f, 0, .1875f, .25f, float.NaN];
        var indices = callerIndices.AsSpan(1, 6).ToArray();
        var sourceWeights = callerSource.AsSpan(1, 6).ToArray();
        var writtenWeights = callerWritten.AsSpan(1, 6).ToArray();
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, callerIndices.AsSpan(1, 6),
            callerSource.AsSpan(1, 6), callerWritten.AsSpan(1, 6), token);
        Assert.Equal(6, prepared.InfluenceCount);
        var original = SceneSkinPositionCertificate.Enclose(prepared, Vector3.Zero, token);
        Assert.Same(prepared.LinearMap, original.LinearMap);
        Array.Fill(callerIndices, int.MaxValue);
        Array.Fill(callerSource, float.NaN);
        Array.Fill(callerWritten, float.PositiveInfinity);
        AssertEquivalent(original, SceneSkinPositionCertificate.Enclose(prepared, Vector3.Zero, token));

        var influences = new SceneSkinInfluences(indices.Length, indices, sourceWeights);
        Matrix4x4[] sourcePalette = [binds[0] * worlds[0], binds[1] * worlds[1]];
        Matrix4x4[] targetPalette = [binds[0] * targets[0], binds[1] * targets[1]];
        Vector3[] points =
            [Vector3.Zero, new(10, -2, 3), new(-512, 256, .125f), new(16 * float.Epsilon, 0, -32 * float.Epsilon)];
        foreach (var point in points)
        {
            var proof = SceneSkinPositionCertificate.Enclose(prepared, point, token);
            // This checks public overload compatibility, not independent numeric certification: the legacy overload delegates.
            AssertEquivalent(
                SceneSkinPositionCertificate.Enclose(palette, indices, sourceWeights, writtenWeights, point, token),
                proof);
            Assert.Same(prepared.LinearMap, proof.LinearMap);
            var source = ScenePositionDeformation.Skin(point, influences, 0, sourcePalette, token);
            AssertContained(proof, source, WeightedPoints(point, targetPalette, indices, writtenWeights));
            AssertContained(proof, source, WeightedMatrix(point, targetPalette, indices, writtenWeights));
        }

        var minimum = new Vector3(-2, -3, -4);
        var maximum = new Vector3(3, 4, 5);
        var box = SceneSkinPositionCertificate.EncloseBox(prepared, minimum, maximum, token);
        AssertEquivalent(SceneSkinPositionCertificate.EncloseBox(palette, indices, sourceWeights, writtenWeights,
            minimum, maximum, token), box);
        Assert.Same(prepared.LinearMap, box.LinearMap);
        foreach (var x in new[] { minimum.X, maximum.X })
        foreach (var y in new[] { minimum.Y, maximum.Y })
        foreach (var z in new[] { minimum.Z, maximum.Z })
        {
            var point = new Vector3(x, y, z);
            var source = ScenePositionDeformation.Skin(point, influences, 0, sourcePalette, token);
            AssertContained(box, source, WeightedPoints(point, targetPalette, indices, writtenWeights));
            AssertContained(box, source, WeightedMatrix(point, targetPalette, indices, writtenWeights));
        }

        Assert.Contains(box.WeightConversionAxisErrors, static value => value > 0);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(prepared.LinearMap.DestinationErrors)[0] = 0);
    }

    /// <summary>Identical slot vectors prepared for distinct palettes retain their own transforms and comparison evidence.</summary>
    [Fact]
    public void IdenticalSlotsCannotShareEvidenceAcrossPalettes()
    {
        var token = TestContext.Current.CancellationToken;
        var firstSource = Matrix4x4.CreateTranslation(2, 0, 0);
        var firstTarget = Matrix4x4.CreateTranslation(2.125f, 0, 0);
        var secondSource = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(100, 0, 0);
        var secondTarget = Matrix4x4.CreateScale(2.5f) * Matrix4x4.CreateTranslation(100, 0, 0);
        var first = SceneSkinPositionCertificate.PrepareInfluences(
            Palette([firstSource], [firstTarget], [Matrix4x4.Identity], token), [0], [1], [1], token);
        var second = SceneSkinPositionCertificate.PrepareInfluences(
            Palette([secondSource], [secondTarget], [Matrix4x4.Identity], token), [0], [1], [1], token);
        var point = new Vector3(3, 0, 0);
        var before = SceneSkinPositionCertificate.Enclose(first, point, token);
        var other = SceneSkinPositionCertificate.Enclose(second, point, token);
        Assert.NotSame(first.LinearMap, second.LinearMap);
        Assert.NotEqual(before.Position.ReferencePosition[0], other.Position.ReferencePosition[0]);
        AssertContained(before, Vector3.Transform(point, firstSource), Vector3.Transform(point, firstTarget));
        AssertContained(other, Vector3.Transform(point, secondSource), Vector3.Transform(point, secondTarget));
        var after = SceneSkinPositionCertificate.Enclose(first, point, token);
        AssertEquivalent(before, after);
        Assert.Same(first.LinearMap, after.LinearMap);
        Assert.Same(second.LinearMap, other.LinearMap);
    }

    /// <summary>
    ///     Preparation validates every slot, and query cancellation or invalid point domains cannot publish partial
    ///     evidence.
    /// </summary>
    [Fact]
    public void PreparationAndQueriesRejectInvalidInputsAndCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette([Matrix4x4.Identity], [Matrix4x4.Identity], [Matrix4x4.Identity], token);
        Assert.Throws<ArgumentNullException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(null!, [0], [1], [1], token));
        Assert.Throws<NotSupportedException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [], [], [], token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [], [1], token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [], token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0, 1], [1, 0], [1, 0], token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [-1], [0], [0], token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0, 0], [1, float.NaN], [1, 0], token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0, 0], [1, 0], [1, float.PositiveInfinity],
                token));
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], token);
        Assert.Throws<ArgumentNullException>(() => SceneSkinPositionCertificate.Enclose(null!, Vector3.Zero, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSkinPositionCertificate.Enclose(prepared, new Vector3(float.NaN), token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.EncloseBox(prepared, Vector3.One, Vector3.Zero, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.Enclose(prepared, Vector3.Zero, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.EncloseBox(prepared, Vector3.Zero, Vector3.One, canceled.Token));
    }

    /// <summary>The full declared slot budget remains accepted without pruning zero lanes, and the next count is refused.</summary>
    [Fact]
    public void InfluenceCountLimitIncludesAllRetainedSlots()
    {
        var token = TestContext.Current.CancellationToken;
        var palette = Palette([Matrix4x4.Identity], [Matrix4x4.Identity], [Matrix4x4.Identity], token);
        var indices = new int[SceneSkinPositionCertificate.MaximumInfluences + 1];
        var weights = new float[indices.Length];
        weights[0] = 1;
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, indices.AsSpan(0, indices.Length - 1),
            weights.AsSpan(0, weights.Length - 1), weights.AsSpan(0, weights.Length - 1), token);
        Assert.Equal(SceneSkinPositionCertificate.MaximumInfluences, prepared.InfluenceCount);
        Assert.NotNull(prepared.LinearMap);
        Assert.Throws<NotSupportedException>(() =>
            SceneSkinPositionCertificate.PrepareInfluences(palette, indices, weights, weights, token));
    }

    /// <summary>Builds exact affine root evidence and the actual shared inverse binds for each test palette.</summary>
    /// <param name="source">Original stored joint worlds.</param>
    /// <param name="destination">Changed stored joint worlds.</param>
    /// <param name="binds">Unchanged stored inverse binds.</param>
    /// <param name="token">Test cancellation.</param>
    /// <returns>Completed immutable palette evidence.</returns>
    private static SceneSkinPositionPalette Palette(Matrix4x4[] source, Matrix4x4[] destination, Matrix4x4[] binds,
        CancellationToken token)
    {
        var nodes = new SceneHierarchyConversionNode[source.Length];
        for (var joint = 0; joint < nodes.Length; joint++)
        {
            var errors = new double[16];
            for (var lane = 0; lane < errors.Length; lane++)
            {
                errors[lane] =
                    Math.Abs((double)destination[joint][lane / 4, lane % 4] - source[joint][lane / 4, lane % 4]);
            }

            nodes[joint] = new SceneHierarchyConversionNode(null, SceneAffineMatrixEnvelope.FromMatrix(source[joint]),
                errors,
                [SceneAffineMatrixEnvelope.FromMatrix(destination[joint])]);
        }

        return SceneSkinPositionCertificate.Prepare(SceneHierarchyArithmeticCertificate.Enclose(nodes, token), binds,
            cancellationToken: token);
    }

    /// <summary>
    ///     Checks exact numeric compatibility of public overload results without treating shared execution as an
    ///     independent oracle.
    /// </summary>
    /// <param name="expected">Evidence from the compatible request form or an earlier immutable query.</param>
    /// <param name="actual">Evidence from prepared reuse.</param>
    private static void AssertEquivalent(SceneSkinPositionError expected, SceneSkinPositionError actual)
    {
        Assert.Equal(expected.Position.ReferencePosition, actual.Position.ReferencePosition);
        Assert.Equal(expected.Position.SourceArithmeticErrors, actual.Position.SourceArithmeticErrors);
        Assert.Equal(expected.Position.DestinationErrors, actual.Position.DestinationErrors);
        Assert.Equal(expected.Position.MaximumAbsoluteAxisErrors, actual.Position.MaximumAbsoluteAxisErrors);
        Assert.Equal(expected.MaximumEuclideanDisplacement, actual.MaximumEuclideanDisplacement);
        Assert.Equal(expected.WeightConversionAxisErrors, actual.WeightConversionAxisErrors);
        Assert.Equal(expected.LinearMap.Reference.Components, actual.LinearMap.Reference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentReference.Components,
            actual.LinearMap.SourceDocumentReference.Components);
        Assert.Equal(expected.LinearMap.SourceDocumentErrors, actual.LinearMap.SourceDocumentErrors);
        Assert.Equal(expected.LinearMap.SourceArithmeticErrors, actual.LinearMap.SourceArithmeticErrors);
        Assert.Equal(expected.LinearMap.DestinationErrors, actual.LinearMap.DestinationErrors);
    }

    /// <summary>Executes the destination's ordered Float32 weighted-point grouping using the actual palette matrices.</summary>
    /// <param name="point">The stored vertex.</param>
    /// <param name="palette">Actual destination joint palettes.</param>
    /// <param name="indices">Complete retained joint slots.</param>
    /// <param name="weights">Actual written weights.</param>
    /// <returns>The destination position without weight normalization.</returns>
    private static Vector3 WeightedPoints(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights)
    {
        var result = Vector3.Zero;
        for (var slot = 0; slot < indices.Length; slot++)
        for (var axis = 0; axis < 3; axis++)
        {
            var matrix = palette[indices[slot]];
            var x = point.X * matrix[0, axis];
            var y = point.Y * matrix[1, axis];
            var z = point.Z * matrix[2, axis];
            result[axis] += weights[slot] * (x + y + z + matrix[3, axis]);
        }

        return result;
    }

    /// <summary>Executes the destination's alternative Float32 weighted-matrix grouping before transforming the vertex.</summary>
    /// <param name="point">The stored vertex.</param>
    /// <param name="palette">Actual destination joint palettes.</param>
    /// <param name="indices">Complete retained joint slots.</param>
    /// <param name="weights">Actual written weights.</param>
    /// <returns>The independently grouped destination position.</returns>
    private static Vector3 WeightedMatrix(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights)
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

    /// <summary>Checks actual source and destination outputs against separate reference errors and the final displacement.</summary>
    /// <param name="result">Completed public evidence.</param>
    /// <param name="source">Actual source evaluator output.</param>
    /// <param name="destination">An independently executed destination grouping.</param>
    private static void AssertContained(SceneSkinPositionError result, Vector3 source, Vector3 destination)
    {
        var squared = 0d;
        for (var axis = 0; axis < 3; axis++)
        {
            var proof = result.Position;
            var reference = proof.ReferencePosition[axis];
            Assert.InRange(source[axis], Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[axis]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[axis]));
            Assert.InRange(destination[axis], Math.BitDecrement(reference.Low - proof.DestinationErrors[axis]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[axis]));
            var difference = (double)source[axis] - destination[axis];
            Assert.InRange(Math.Abs(difference), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, result.MaximumEuclideanDisplacement);
    }
}
