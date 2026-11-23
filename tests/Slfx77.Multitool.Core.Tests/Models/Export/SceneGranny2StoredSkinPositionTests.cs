// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks stored native source points against independent ordinary destination executions.</summary>
public sealed class SceneGranny2StoredSkinPositionTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly byte[] OneByteWeight = [255, 0, 0, 0];
    private static readonly float[] OneFloatWeight = [1, 0, 0, 0];
    private static readonly Matrix4x4[] Identity = [Matrix4x4.Identity];

    /// <summary>The reference keeps translation-first Float32 losses rather than using generic binary64 skinning.</summary>
    [Fact]
    public void NativeStoredPointIsTheReference()
    {
        var sourceMatrix = new Matrix4x4(16777216, 0, 0, 0, 1, 1, 0, 0,
            -16777216, 0, 1, 0, 1, 0, 0, 1);
        var palette = Prepare([sourceMatrix], Identity);
        var token = TestContext.Current.CancellationToken;
        var proof = SceneSkinPositionCertificate.EncloseGranny2Stored(palette, SameJoint, OneByteWeight,
            OneFloatWeight, Vector3.One, token);
        // ((1 + 2^24) + 1) - 2^24 stores zero. A binary64 dot would store two.
        Assert.Equal(0d, proof.ReferencePosition[0].Low);
        Assert.Equal(0d, proof.ReferencePosition[0].High);
        Assert.Equal(1d, proof.ReferencePosition[1].Low);
        Assert.All(proof.SourceArithmeticErrors, static value => Assert.Equal(0d, value));
        AssertEnclosed(proof, new Vector3(0, 1, 1), Vector3.One);
        Assert.InRange(proof.MaximumEuclideanDisplacement, 1d, 1.001d);
    }

    /// <summary>The source reduction keeps its two rounded pairs, independently of destination grouping.</summary>
    [Fact]
    public void SourcePairsRemainDistinctFromLinearAccumulation()
    {
        Matrix4x4[] originals =
        [
            Matrix4x4.CreateTranslation(16777216, 0, 0),
            Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.CreateTranslation(-16777216, 0, 0),
            Matrix4x4.CreateTranslation(1, 0, 0)
        ];
        Matrix4x4[] targets = [Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity];
        var proof = SceneSkinPositionCertificate.EncloseGranny2Stored(Prepare(originals, targets),
            [0, 1, 2, 3], [255, 255, 255, 255], [1, 1, 1, 1], Vector3.Zero,
            TestContext.Current.CancellationToken);
        Assert.Equal(1d, proof.ReferencePosition[0].Low);
        Assert.Equal(1d, proof.ReferencePosition[0].High);
        AssertEnclosed(proof, Vector3.UnitX, Vector3.Zero);
        Assert.InRange(proof.MaximumEuclideanDisplacement, 1d, 1.001d);
    }

    /// <summary>Raw byte conversion, duplicate slots, zero slots and changed written weights remain separate inputs.</summary>
    [Fact]
    public void Non255BytesAndDuplicateSlotsUseOriginalStoredConversion()
    {
        var palette = Prepare(Identity, Identity);
        var proof = SceneSkinPositionCertificate.EncloseGranny2Stored(palette, SameJoint,
            [3, 7, 0, 0], [.25f, .75f, 0, 0], Vector3.UnitX, TestContext.Current.CancellationToken);
        // Sum of independently rounded 3*0x3b808081 and 7*0x3b808081, then one Float32 addition.
        var native = BitConverter.Int32BitsToSingle(0x3d20a0a2);
        Assert.Equal(native, proof.ReferencePosition[0].Low);
        Assert.Equal(native, proof.ReferencePosition[0].High);
        AssertEnclosed(proof, new Vector3(native, 0, 0), Vector3.UnitX);
        Assert.True(proof.MaximumEuclideanDisplacement > .96);
    }

    /// <summary>Actual sequential and blended-matrix destinations, with stored or fused operations, remain bounded.</summary>
    /// <param name="blendMatrices">Whether the destination blends matrices before applying the point.</param>
    /// <param name="fused">Whether the destination uses fused multiply-add operations.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DestinationSchedulesAndOutputRootAreEnclosed(bool blendMatrices, bool fused)
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] originals =
        [
            new(1.25f, .125f, 0, 0, -.25f, .75f, .0625f, 0,
                0, -.125f, 2, 0, .25f, -3, 2, 1),
            Matrix4x4.CreateScale(.5f, 1.5f, .75f)
        ];
        Matrix4x4[] targets =
        [
            originals[0] with { M11 = 1.2501f, M42 = -2.9999f },
            originals[1] with { M31 = .125f, M41 = -.375f }
        ];
        var root = Matrix4x4.CreateScale(.25f, 2, .5f);
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = new SceneHierarchyOutputTransform(envelope, envelope, new double[16]);
        var palette = Prepare(originals, targets, output);
        int[] indices = [0, 1, 0, 1];
        byte[] raw = [128, 64, 0, 3];
        float[] written = [128f / 195, 64f / 195, 0, 3f / 195];
        Matrix4x4[] destinationPalettes = [targets[0] * root, targets[1] * root];
        Vector3[] points = [Vector3.Zero, new(17.25f, -11.5f, 3.125f), new(-.03125f, .125f, -8)];
        foreach (var point in points)
        {
            var proof = SceneSkinPositionCertificate.EncloseGranny2Stored(palette, indices, raw, written, point, token);
            var storedSource = SceneGranny2SkinMath.TransformPosition(point, indices, raw, originals, token);
            var sourceInOutput = new Vector3(storedSource.X * .25f, storedSource.Y * 2, storedSource.Z * .5f);
            var destination = ObserveDestination(point, destinationPalettes, indices, written, blendMatrices, fused);
            AssertEnclosed(proof, sourceInOutput, destination);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(sourceInOutput[axis], proof.ReferencePosition[axis].Low,
                    proof.ReferencePosition[axis].High);
            }
        }
    }

    /// <summary>Every slot belongs to the admitted domain even when both source and destination weights are zero.</summary>
    [Fact]
    public void InvalidDomainsAndFiniteInputsRefuse()
    {
        var palette = Prepare(Identity, Identity);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(null!,
            SameJoint, OneByteWeight, OneFloatWeight, Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            [0, 0, 0], OneByteWeight, OneFloatWeight, Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            SameJoint, [255, 0, 0], OneFloatWeight, Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            SameJoint, OneByteWeight, [1, 0, 0, 0, 0], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            [0, 0, 0, 1], OneByteWeight, OneFloatWeight, Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            [0, 0, 0, -1], OneByteWeight, OneFloatWeight, Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            SameJoint, OneByteWeight, [1, 0, 0, float.NaN], Vector3.Zero, token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            SameJoint, OneByteWeight, OneFloatWeight, new Vector3(float.PositiveInfinity, 0, 0), token));
    }

    /// <summary>A varying or non-Float32 source palette cannot masquerade as an already stored native snapshot.</summary>
    /// <param name="varying">Whether the source interval varies instead of being an unrepresentable singleton.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyExactStoredSourcePalettesAreAdmitted(bool varying)
    {
        var token = TestContext.Current.CancellationToken;
        var components = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        components[12] = varying ? Bound.FromBounds(0, 1) : Bound.Exact(1 + Math.ScaleB(1d, -30));
        var moving = new SceneAffineMatrixEnvelope(components);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
            [new SceneHierarchyConversionNode(null, moving, 0, [moving])], token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, Identity, cancellationToken: token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            SameJoint, OneByteWeight, OneFloatWeight, Vector3.Zero, token));
    }

    /// <summary>Required source overflow in a zero-byte slot and unbounded destination execution refuse independently.</summary>
    [Fact]
    public void SourceAndDestinationOverflowAreNotHidden()
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] originals = [Matrix4x4.Identity, Matrix4x4.CreateScale(1e30f)];
        Matrix4x4[] targets = [Matrix4x4.Identity, Matrix4x4.Identity];
        var sourceOverflow = Prepare(originals, targets);
        Assert.Throws<ArithmeticException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(sourceOverflow,
            [0, 1, 0, 0], OneByteWeight, OneFloatWeight, new Vector3(1e10f, 0, 0), token));
        var destinationOverflow = Prepare(Identity, [Matrix4x4.CreateScale(2)]);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(
            destinationOverflow,
            SameJoint, OneByteWeight, OneFloatWeight, new Vector3(float.MaxValue, 0, 0), token));
    }

    /// <summary>Pre-cancellation prevents evidence publication and leaves a later ordinary request usable.</summary>
    [Fact]
    public void CancellationDoesNotChangeRetainedPalette()
    {
        var palette = Prepare(Identity, Identity);
        var token = TestContext.Current.CancellationToken;
        var before = SceneSkinPositionCertificate.EncloseGranny2Stored(palette, SameJoint, OneByteWeight,
            OneFloatWeight, Vector3.One, token);
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palette,
            SameJoint, OneByteWeight, OneFloatWeight, Vector3.One, new CancellationToken(true)));
        var after = SceneSkinPositionCertificate.EncloseGranny2Stored(palette, SameJoint, OneByteWeight,
            OneFloatWeight, Vector3.One, token);
        Assert.Equal(before.ReferencePosition, after.ReferencePosition);
        Assert.Equal(before.MaximumAbsoluteAxisErrors, after.MaximumAbsoluteAxisErrors);
    }

    /// <summary>Prepares real stored source matrices against separately supplied destination worlds and identity binds.</summary>
    /// <param name="originals">Exact source palette matrices.</param>
    /// <param name="targets">Destination local matrices.</param>
    /// <param name="output">Optional source post-transform and executed destination root.</param>
    /// <returns>Production palette evidence with unchanged joint ordering.</returns>
    private static SceneSkinPositionPalette Prepare(Matrix4x4[] originals, Matrix4x4[] targets,
        SceneHierarchyOutputTransform? output = null)
    {
        var token = TestContext.Current.CancellationToken;
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(originals,
            targets.Select(static matrix => new SceneHierarchyDestinationNode(null,
                [SceneAffineMatrixEnvelope.FromMatrix(matrix)])).ToArray(), output, token);
        return SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            Enumerable.Repeat(Matrix4x4.Identity, originals.Length).ToArray(), originals, output, token);
    }

    /// <summary>Checks observed displacement against every returned axis and the complete Euclidean allowance.</summary>
    /// <param name="proof">Completed production bound.</param>
    /// <param name="source">Exact source in comparison space.</param>
    /// <param name="destination">Independently executed destination result.</param>
    private static void AssertEnclosed(SceneHierarchyPositionError proof, Vector3 source, Vector3 destination)
    {
        double squared = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var difference = Math.Abs((double)destination[axis] - source[axis]);
            Assert.InRange(difference, 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.True(double.IsFinite(proof.MaximumEuclideanDisplacement));
        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
    }

    /// <summary>Executes alternative ordinary skin schedules without calling any certificate arithmetic helper.</summary>
    /// <param name="point">Stored local point.</param>
    /// <param name="palette">Actual destination matrices.</param>
    /// <param name="indices">Ordered joint slots.</param>
    /// <param name="weights">Actually written weights.</param>
    /// <param name="blendMatrices">Blends matrices first when true; otherwise blends completed transformed points.</param>
    /// <param name="fused">Uses explicit fused operations when true and individual Float32 stores otherwise.</param>
    /// <returns>The actual ordinary destination position.</returns>
    private static Vector3 ObserveDestination(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights,
        bool blendMatrices, bool fused)
    {
        float[] homogeneous = [point.X, point.Y, point.Z, 1];
        var result = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = 0f;
            if (blendMatrices)
            {
                for (var row = 0; row < 4; row++)
                {
                    var coefficient = 0f;
                    for (var slot = 0; slot < indices.Length; slot++)
                    {
                        coefficient = Accumulate(coefficient, weights[slot], Lane(palette[indices[slot]], row, axis),
                            fused);
                    }

                    sum = Accumulate(sum, homogeneous[row], coefficient, fused);
                }
            }
            else
            {
                for (var slot = 0; slot < indices.Length; slot++)
                {
                    var transformed = 0f;
                    for (var row = 0; row < 4; row++)
                    {
                        transformed = Accumulate(transformed, homogeneous[row], Lane(palette[indices[slot]], row, axis),
                            fused);
                    }

                    sum = Accumulate(sum, weights[slot], transformed, fused);
                }
            }

            result[axis] = sum;
        }

        return result;
    }

    /// <summary>Reads one row-vector matrix component for the independent destination observers.</summary>
    /// <param name="matrix">The stored matrix.</param>
    /// <param name="row">Row zero through three.</param>
    /// <param name="axis">Output axis zero through two.</param>
    /// <returns>The selected coefficient.</returns>
    private static float Lane(Matrix4x4 matrix, int row, int axis)
    {
        return (row, axis) switch
        {
            (0, 0) => matrix.M11, (0, 1) => matrix.M12, (0, 2) => matrix.M13,
            (1, 0) => matrix.M21, (1, 1) => matrix.M22, (1, 2) => matrix.M23,
            (2, 0) => matrix.M31, (2, 1) => matrix.M32, (2, 2) => matrix.M33,
            (3, 0) => matrix.M41, (3, 1) => matrix.M42, (3, 2) => matrix.M43,
            _ => throw new ArgumentOutOfRangeException(nameof(row))
        };
    }

    /// <summary>Executes either a fused multiply-add or two separately stored ordinary destination operations.</summary>
    /// <param name="sum">The running stored sum.</param>
    /// <param name="left">First product operand.</param>
    /// <param name="right">Second product operand.</param>
    /// <param name="fused">Whether to contract this operation.</param>
    /// <returns>The stored destination result.</returns>
    private static float Accumulate(float sum, float left, float right, bool fused)
    {
        return fused
            ? MathF.FusedMultiplyAdd(left, right, sum)
            : (float)((double)sum + (float)((double)left * right));
    }
}
