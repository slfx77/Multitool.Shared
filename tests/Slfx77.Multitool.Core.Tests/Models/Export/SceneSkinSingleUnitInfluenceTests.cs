// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the exact single-unit skin reduction against independently executed destination groupings.</summary>
public sealed class SceneSkinSingleUnitInfluenceTests
{
    /// <summary>An explicit negative-zero operand exercises both zero signs independently of literal folding.</summary>
    private static readonly float NegativeZero = BitConverter.Int32BitsToSingle(int.MinValue);

    /// <summary>A sole unit influence copies a stored palette without fabricated matrix-blend or unit-product rounding.</summary>
    /// <param name="activeSlot">The original slot holding the sole unit weight; zero slots retain valid distinct identities.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void StoredPaletteCopyAvoidsRedundantNormalRounding(int activeSlot)
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices = [Matrix4x4.CreateTranslation(65536, -32768, 16384), Matrix4x4.CreateScale(2)];
        var palette = Palette(matrices, matrices);
        int[] indices = [1, 1, 1, 1];
        float[] weights = [0, NegativeZero, 0, 0];
        indices[activeSlot] = 0;
        weights[activeSlot] = 1;
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, indices, weights, weights, token);
        var map = prepared.LinearMap;
        var proof = SceneSkinPositionCertificate.Enclose(prepared, Vector3.Zero, token);

        Assert.Equal(4, prepared.InfluenceCount);
        Assert.Same(map, proof.LinearMap);
        Assert.All(proof.WeightConversionAxisErrors, static error => Assert.Equal(0, error));
        Assert.All(proof.Position.DestinationErrors, static error => Assert.InRange(error, 0, .00001));
        var source = ScenePositionDeformation.Skin(Vector3.Zero,
            new SceneSkinInfluences(4, indices, weights), 0, matrices, token);
        Assert.Equal(new Vector3(65536, -32768, 16384), source);
        for (var profile = 0; profile < 4; profile++)
        {
            Check(proof, source, Execute(Vector3.Zero, matrices, indices, weights, false, profile));
            Check(proof, source, Execute(Vector3.Zero, matrices, indices, weights, true, profile));
        }
    }

    /// <summary>Nonunit, changed, signed and multiple active weights retain the generic arithmetic and complete weight effect.</summary>
    [Fact]
    public void OtherWeightsDoNotAcquireTheUnitCopyPremise()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices = [Matrix4x4.CreateTranslation(65536, 0, 0)];
        var palette = Palette(matrices, matrices);
        int[] indices = [0, 0, 0, 0];
        (float[] Source, float[] Written)[] cases =
        [
            ([MathF.BitIncrement(1), 0, 0, 0], [MathF.BitIncrement(1), 0, 0, 0]),
            ([-1, 0, 0, 0], [-1, 0, 0, 0]),
            ([.5f, 0, .5f, 0], [.5f, 0, .5f, 0]),
            ([1, 0, 0, 0], [1.125f, 0, 0, 0]),
            ([0, 0, 0, 0], [1, 0, 0, 0])
        ];
        foreach (var (sourceWeights, writtenWeights) in cases)
        {
            var proof = SceneSkinPositionCertificate.Enclose(palette, indices, sourceWeights, writtenWeights,
                Vector3.Zero, token);
            Assert.True(proof.Position.DestinationErrors[0] > .0001);
            var source = ScenePositionDeformation.Skin(Vector3.Zero,
                new SceneSkinInfluences(4, indices, sourceWeights), 0, matrices, token);
            Check(proof, source, Execute(Vector3.Zero, matrices, indices, writtenWeights, false, 0));
            Check(proof, source, Execute(Vector3.Zero, matrices, indices, writtenWeights, true, 0));
            if (!sourceWeights.SequenceEqual(writtenWeights))
            {
                Assert.True(proof.WeightConversionAxisErrors[0] > 0);
            }
        }

        var zero = SceneSkinPositionCertificate.Enclose(palette, indices, [0, 0, 0, 0], [0, 0, 0, 0],
            Vector3.Zero, token);
        Check(zero, Vector3.Zero, Execute(Vector3.Zero, matrices, indices, [0, 0, 0, 0], false, 0));
    }

    /// <summary>Removing the only source influence is a conversion loss even when every written weight is zero.</summary>
    [Fact]
    public void RemovedUnitInfluenceRetainsTheCompleteWeightChange()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices = [Matrix4x4.CreateTranslation(65536, -32768, 16384)];
        var palette = Palette(matrices, matrices);
        int[] indices = [0, 0, 0, 0];
        float[] sourceWeights = [0, 1, 0, NegativeZero];
        float[] writtenWeights = [0, NegativeZero, 0, 0];
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, sourceWeights, writtenWeights,
            Vector3.Zero, token);
        var source = ScenePositionDeformation.Skin(Vector3.Zero,
            new SceneSkinInfluences(4, indices, sourceWeights), 0, matrices, token);

        Assert.Equal(new Vector3(65536, -32768, 16384), source);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(proof.WeightConversionAxisErrors[axis] >= Math.Abs((double)source[axis]));
        }

        for (var profile = 0; profile < 4; profile++)
        {
            var weightedPoints = Execute(Vector3.Zero, matrices, indices, writtenWeights, false, profile);
            var weightedMatrix = Execute(Vector3.Zero, matrices, indices, writtenWeights, true, profile);
            Assert.Equal(Vector3.Zero, weightedPoints);
            Assert.Equal(Vector3.Zero, weightedMatrix);
            Check(proof, source, weightedPoints);
            Check(proof, source, weightedMatrix);
        }
    }

    /// <summary>Removing redundant normal rounding cannot remove inherited conversion error or the final dot's rounding.</summary>
    [Fact]
    public void InheritedErrorAndIndependentPointSchedulesRemainCovered()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] sourceMatrices = [Matrix4x4.Identity];
        Matrix4x4[] writtenMatrices =
            [new(1.001f, .125f, -.25f, 0, -.3f, .75f, .1f, 0, .2f, -.15f, 1.25f, 0, 3, -2, .5f, 1)];
        var palette = Palette(sourceMatrices, writtenMatrices);
        int[] indices = [0, 0, 0, 0];
        float[] weights = [0, 1, 0, NegativeZero];
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, indices, weights, weights, token);
        Vector3[] points = [new(1000, .125f, -3), new(-127.125f, 3.25f, 17), new(.1f, -.2f, .3f)];
        foreach (var point in points)
        {
            var proof = SceneSkinPositionCertificate.Enclose(prepared, point, token);
            var source = ScenePositionDeformation.Skin(point, new SceneSkinInfluences(4, indices, weights),
                0, sourceMatrices, token);
            Check(proof, source, Execute(point, writtenMatrices, indices, weights, false, 0));
            Check(proof, source, Execute(point, writtenMatrices, indices, weights, true, 0));
            Check(proof, source, new Vector3(
                FusedDot(point, writtenMatrices[0], 0), FusedDot(point, writtenMatrices[0], 1),
                FusedDot(point, writtenMatrices[0], 2)));
            Assert.Contains(proof.Position.DestinationErrors, static error => error > .1);
            Assert.All(proof.WeightConversionAxisErrors, static error => Assert.Equal(0, error));
            Assert.Same(prepared.LinearMap, proof.LinearMap);
        }
    }

    /// <summary>
    ///     Both matrix and point groupings retain subnormal palette/point flushing, even when later scaling makes its
    ///     effect normal.
    /// </summary>
    [Fact]
    public void SubnormalFlushingAndFullSlotAllowanceRemainCovered()
    {
        var token = TestContext.Current.CancellationToken;
        var tiny = 32 * float.Epsilon;
        Matrix4x4[] matrices = [Matrix4x4.Identity with { M11 = tiny, M22 = .5f, M33 = 2, M41 = tiny }];
        var palette = Palette(matrices, matrices);
        int[] indices = [0, 0, 0, 0];
        float[] weights = [0, NegativeZero, 1, 0];
        var point = new Vector3(MathF.ScaleB(1, 100), tiny, tiny);
        var proof = SceneSkinPositionCertificate.Enclose(palette, indices, weights, weights, point, token);
        var source = ScenePositionDeformation.Skin(point, new SceneSkinInfluences(4, indices, weights),
            0, matrices, token);
        Assert.True(source.X > MathF.ScaleB(1, -126));
        for (var profile = 0; profile < 4; profile++)
        {
            Check(proof, source, Execute(point, matrices, indices, weights, false, profile));
            Check(proof, source, Execute(point, matrices, indices, weights, true, profile));
        }

        var minimumNormal = Math.ScaleB(1d, -126);
        var error = SceneSkinPositionArithmetic.SingleUnitInfluenceError(Scalar.Constant(0), 4);
        Assert.True(error >= 14 * minimumNormal);
        Assert.True(error > SceneSkinPositionArithmetic.SingleUnitInfluenceError(Scalar.Constant(0), 1));
        var unrounded = 1 + Math.ScaleB(1d, -24) + Math.ScaleB(1d, -48);
        var retainedDot = new Scalar(SceneClockInterval.Exact(unrounded), default, default,
            Math.Abs((float)unrounded - unrounded));
        Assert.True(SceneSkinPositionArithmetic.SingleUnitInfluenceError(retainedDot, 4) >= retainedDot.Error);
    }

    /// <summary>Unit identity cannot excuse invalid zero slots, nonfinite weights, full-count overflow or cancellation.</summary>
    [Fact]
    public void OriginalAdmissionRemainsMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices = [Matrix4x4.Identity];
        var palette = Palette(matrices, matrices);
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0, 1], [1, 0], [1, 0], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.Enclose(palette,
            [0, 0], [1, 0], [1, float.NaN], Vector3.Zero, token));
        var count = SceneSkinPositionCertificate.MaximumInfluences;
        var indices = new int[count];
        var weights = new float[count];
        weights[0] = 1;
        Matrix4x4[] large = [Matrix4x4.CreateTranslation(float.MaxValue * (1 - 1f / 512), 0, 0)];
        var largePalette = Palette(large, large);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.PrepareInfluences(largePalette,
            indices, weights, weights, token));
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, [0, 0, 0, 0],
            [1, 0, 0, 0], [1, 0, 0, 0], token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Enclose(prepared,
            Vector3.Zero, canceled.Token));
    }

    /// <summary>A zero-weight slot still requires a finite point dot before multiplication can discard its value.</summary>
    [Fact]
    public void InactivePalettePointOverflowStillRefusesCertification()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] matrices = [Matrix4x4.Identity, Matrix4x4.CreateScale(4)];
        var palette = Palette(matrices, matrices);
        int[] indices = [0, 1];
        float[] weights = [1, NegativeZero];
        var point = new Vector3(float.MaxValue / 2, 0, 0);
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(palette, indices, weights, weights, token);

        var activeOnly = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], point, token);
        Check(activeOnly, point, point);
        Assert.Equal(point, Execute(point, matrices, indices, weights, true, 0));
        Assert.True(float.IsNaN(Execute(point, matrices, indices, weights, false, 0).X));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Enclose(prepared, point, token));
    }

    /// <summary>Prepares public hierarchy and identity-bind evidence for independently specified stored joint matrices.</summary>
    /// <param name="source">Exact original root matrices.</param>
    /// <param name="written">Exact destination root matrices.</param>
    /// <returns>A palette whose conversion errors cover every actual changed matrix component.</returns>
    private static SceneSkinPositionPalette Palette(Matrix4x4[] source, Matrix4x4[] written)
    {
        var nodes = new SceneHierarchyConversionNode[source.Length];
        for (var index = 0; index < nodes.Length; index++)
        {
            var errors = new double[16];
            for (var lane = 0; lane < 16; lane++)
            {
                errors[lane] = Math.Abs((double)written[index][lane / 4, lane % 4] - source[index][lane / 4, lane % 4]);
            }

            nodes[index] = new SceneHierarchyConversionNode(null, SceneAffineMatrixEnvelope.FromMatrix(source[index]),
                errors, [SceneAffineMatrixEnvelope.FromMatrix(written[index])]);
        }

        var token = TestContext.Current.CancellationToken;
        return SceneSkinPositionCertificate.Prepare(SceneHierarchyArithmeticCertificate.Enclose(nodes, token),
            Enumerable.Repeat(Matrix4x4.Identity, nodes.Length).ToArray(), cancellationToken: token);
    }

    /// <summary>Executes the two stored Float32 grouping orders with independent input/output flushing flags.</summary>
    /// <param name="point">Stored input position.</param>
    /// <param name="palette">Actual destination palette matrices.</param>
    /// <param name="indices">Every retained identity.</param>
    /// <param name="weights">Every written weight.</param>
    /// <param name="grouped">Whether to blend matrices before applying the point.</param>
    /// <param name="profile">Bit zero enables input flushing and bit one enables output flushing.</param>
    /// <returns>The independently executed stored result.</returns>
    private static Vector3 Execute(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights,
        bool grouped, int profile)
    {
        var result = Vector3.Zero;
        if (grouped)
        {
            var matrix = new Matrix4x4();
            for (var slot = 0; slot < indices.Length; slot++)
            for (var row = 0; row < 4; row++)
            for (var axis = 0; axis < 3; axis++)
            {
                matrix[row, axis] = Add(matrix[row, axis], Multiply(palette[indices[slot]][row, axis],
                    weights[slot], profile), profile);
            }

            for (var axis = 0; axis < 3; axis++)
            {
                result[axis] = Dot(point, matrix, axis, profile);
            }
        }
        else
        {
            for (var slot = 0; slot < indices.Length; slot++)
            for (var axis = 0; axis < 3; axis++)
            {
                result[axis] = Add(result[axis], Multiply(Dot(point, palette[indices[slot]], axis, profile),
                    weights[slot], profile), profile);
            }
        }

        return result;
    }

    /// <summary>Executes one ordinary point dot without certificate arithmetic.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="matrix">Stored palette.</param>
    /// <param name="axis">Output column.</param>
    /// <param name="profile">Independent flushing flags.</param>
    /// <returns>The sequential stored dot.</returns>
    private static float Dot(Vector3 point, Matrix4x4 matrix, int axis, int profile)
    {
        return Add(Add(
            Add(Multiply(point.X, matrix[0, axis], profile), Multiply(point.Y, matrix[1, axis], profile), profile),
            Multiply(point.Z, matrix[2, axis], profile), profile), matrix[3, axis], profile);
    }

    /// <summary>Executes a chained fused point dot independently of the separately stored reference schedule.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="matrix">Stored palette.</param>
    /// <param name="axis">Output column.</param>
    /// <returns>The fused Float32 result.</returns>
    private static float FusedDot(Vector3 point, Matrix4x4 matrix, int axis)
    {
        return MathF.FusedMultiplyAdd(point.X,
            matrix[0, axis], MathF.FusedMultiplyAdd(point.Y, matrix[1, axis],
                MathF.FusedMultiplyAdd(point.Z, matrix[2, axis], matrix[3, axis])));
    }

    /// <summary>Executes a stored multiply with explicit DAZ and FTZ behavior.</summary>
    /// <param name="left">First operand.</param>
    /// <param name="right">Second operand.</param>
    /// <param name="profile">Independent flushing flags.</param>
    /// <returns>The actual stored product.</returns>
    private static float Multiply(float left, float right, int profile)
    {
        return Flush(Flush(left, (profile & 1) != 0) * Flush(right, (profile & 1) != 0), (profile & 2) != 0);
    }

    /// <summary>Executes a stored addition with explicit DAZ and FTZ behavior.</summary>
    /// <param name="left">First operand.</param>
    /// <param name="right">Second operand.</param>
    /// <param name="profile">Independent flushing flags.</param>
    /// <returns>The actual stored sum.</returns>
    private static float Add(float left, float right, int profile)
    {
        return Flush(Flush(left, (profile & 1) != 0) + Flush(right, (profile & 1) != 0), (profile & 2) != 0);
    }

    /// <summary>Flushes only subnormal values under the selected explicit execution policy.</summary>
    /// <param name="value">Finite stored input.</param>
    /// <param name="enabled">Whether flushing is enabled.</param>
    /// <returns>Zero for a flushed subnormal, otherwise the unchanged value.</returns>
    private static float Flush(float value, bool enabled)
    {
        return enabled && float.IsSubnormal(value) ? 0 : value;
    }

    /// <summary>Checks complete per-axis displacement against independently executed source and destination samples.</summary>
    /// <param name="proof">Public complete skin certificate.</param>
    /// <param name="source">Stored source result.</param>
    /// <param name="destination">Independent stored destination result.</param>
    private static void Check(SceneSkinPositionError proof, Vector3 source, Vector3 destination)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(
                Math.Abs((double)source[axis] - destination[axis]) <= proof.Position.MaximumAbsoluteAxisErrors[axis],
                $"Axis {axis}: {source[axis]:R} -> {destination[axis]:R}; bound {proof.Position.MaximumAbsoluteAxisErrors[axis]:R}.");
        }
    }
}
