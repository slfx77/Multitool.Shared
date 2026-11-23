// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks optional skin-dot images against complete source deformation and independent binary32 skin schedules.</summary>
public sealed class SceneSkinDotImageTests
{
    /// <summary>Stored palette operands keep both the exact intermediate and its rounded image before weighting.</summary>
    [Fact]
    public void StoredPaletteDotRetainsRawAndRoundedIntermediateImages()
    {
        Scalar[] point = [Scalar.Constant(.1f), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(1)];
        Scalar[] column = [Scalar.Constant(.1f), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(0)];
        var reference = point[0].Multiply(column[0]);
        Assert.True(SceneHierarchyFloatImages.TryIntermediateError(point, column, reference, true, out var error));
        var proof = new Scalar(reference.Value, reference.First, reference.Second, error);
        var exact = (double).1f * .1f;
        var stored = .1f * .1f;
        Assert.NotEqual(exact, stored);
        AssertEnclosed(exact, proof);
        AssertEnclosed(stored, proof);
        Assert.True(error >= Math.Abs(stored - exact));
    }

    /// <summary>A blended matrix can contain a real fused intermediate between adjacent stored values.</summary>
    [Fact]
    public void BlendedMatrixOperandsAreNotSnappedToTheStoredFloat32Lattice()
    {
        var middle = 1 + Math.ScaleB(1d, -27);
        Scalar[] point = [Scalar.Constant(1), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(1)];
        Scalar[] column = [Scalar.Constant(middle), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(0)];
        var reference = Scalar.Constant(middle);
        Assert.False(SceneHierarchyFloatImages.TryIntermediateError(point, column, reference, true, out _));
        Assert.True(SceneHierarchyFloatImages.TryIntermediateError(point, column, reference, false, out var error));
        var proof = new Scalar(reference.Value, reference.First, reference.Second, error);
        AssertEnclosed(middle, proof);
        AssertEnclosed((float)middle, proof);
        Assert.True(error >= middle - 1);

        var packed = new Scalar[12];
        packed[0] = column[0];
        var integrated = SceneSkinPositionArithmetic.DestinationDot(point, packed, 0, 3);
        AssertEnclosed(middle, integrated);
        AssertEnclosed((float)middle, integrated);
    }

    /// <summary>Dot refinement preserves the common reference while avoiding unrelated full-magnitude reduction charges.</summary>
    /// <param name="stride">Stored palette or potentially unstored blended-matrix addressing.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void NearIdentityDotKeepsItsReferenceAndBothAdmittedImages(int stride)
    {
        var left = MathF.BitIncrement(1);
        var right = MathF.BitDecrement(1);
        Scalar[] point = [Scalar.Constant(left), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(1)];
        var palette = new Scalar[4 * stride];
        palette[0] = Scalar.Constant(right);
        var result = SceneSkinPositionArithmetic.DestinationDot(point, palette, 0, stride);
        var exact = (double)left * right;
        AssertEnclosed(exact, result);
        AssertEnclosed(left * right, result);
        Assert.InRange(exact, result.Value.Low, result.Value.High);
        Assert.InRange(result.Error, 0, 1e-7);
    }

    /// <summary>Signed, duplicate, zero and changed slots survive both destination groupings and weight-accumulation fusion.</summary>
    /// <param name="changeWeights">Whether the written buffer differs from the authored, nonunit source weights.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompleteSkinPreservesEverySlotAcrossStoredAndFusedSchedules(bool changeWeights)
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] worlds =
        [
            Matrix4x4.Identity with { M11 = MathF.BitIncrement(1), M12 = .125f, M41 = 2.5f, M42 = -1.25f },
            Matrix4x4.Identity with { M22 = .75f, M23 = -.25f, M41 = -.5f, M43 = 4 }
        ];
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-.25f, .5f, -.75f), Matrix4x4.CreateScale(.5f, 2, 1)];
        var root = Matrix4x4.CreateScale(.125f, -.25f, .5f);
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = new SceneHierarchyOutputTransform(envelope, envelope, new double[16]);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(worlds.Select(static matrix =>
        {
            var local = SceneAffineMatrixEnvelope.FromMatrix(matrix);
            return new SceneHierarchyConversionNode(null, local, 0, [local]);
        }).ToArray(), output, token);
        var palette = SceneSkinPositionCertificate.Prepare(hierarchy, binds, output, token);
        int[] indices = [0, 1, 0, 1, 1, 0];
        float[] original = [.4f, -.125f, .2f, 0, .35f, .125f];
        var written = changeWeights ? [.45f, 0, .2f, 0, .3f, .05f] : original.ToArray();
        var savedIndices = indices.ToArray();
        var savedOriginal = original.ToArray();
        var savedWritten = written.ToArray();
        var influences = new SceneSkinInfluences(indices.Length, indices, original);
        Matrix4x4[] sourcePalette = [binds[0] * worlds[0], binds[1] * worlds[1]];
        Matrix4x4[] destinationPalette = [binds[0] * (worlds[0] * root), binds[1] * (worlds[1] * root)];
        Vector3[] points =
            [new(-127.25f, 63.5f, .03125f), new(.1f, -.2f, .3f), new(32 * float.Epsilon, -16 * float.Epsilon, 1)];
        foreach (var point in points)
        {
            var proof = SceneSkinPositionCertificate.Enclose(palette, indices, original, written, point, token);
            var source = ScenePositionDeformation.Skin(point, influences, 0, sourcePalette, token);
            double[] converted =
                [(double)source.X * root.M11, (double)source.Y * root.M22, (double)source.Z * root.M33];
            for (var profile = 0; profile < 4; profile++)
            {
                foreach (var fused in new[] { false, true })
                {
                    AssertContained(proof, converted,
                        WeightedPoints(point, destinationPalette, indices, written, profile, fused));
                    AssertContained(proof, converted,
                        WeightedMatrix(point, destinationPalette, indices, written, profile, fused));
                }
            }

            if (changeWeights)
            {
                Assert.Contains(proof.WeightConversionAxisErrors, static value => value > 0);
            }
            else
            {
                Assert.All(proof.WeightConversionAxisErrors, static value => Assert.Equal(0, value));
            }
        }

        Assert.Equal(savedIndices, indices);
        Assert.Equal(savedOriginal, original);
        Assert.Equal(savedWritten, written);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Enclose(
            palette, indices, original, written, points[0], canceled.Token));
    }

    /// <summary>Optional image proofs cannot bypass the original overflowing-product or nonfinite-input refusal.</summary>
    [Fact]
    public void OriginalFiniteAdmissionAndOptionalFallbackRemainIntact()
    {
        Scalar[] point =
            [Scalar.Constant(float.MaxValue), Scalar.Constant(-float.MaxValue), Scalar.Constant(0), Scalar.Constant(1)];
        var palette = new Scalar[16];
        palette[0] = palette[4] = Scalar.Constant(2);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionArithmetic.DestinationDot(point, palette, 0));
        Scalar[] column = [Scalar.Constant(double.NaN), Scalar.Constant(0), Scalar.Constant(0), Scalar.Constant(0)];
        Assert.False(SceneHierarchyFloatImages.TryIntermediateError(point, column, Scalar.Constant(0), true, out _));
        Assert.False(SceneHierarchyFloatImages.TryIntermediateError(point, column, Scalar.Constant(0), false, out _));
    }

    /// <summary>Evaluates full Float32 point terms, optionally fusing the weight multiplication with its outer accumulation.</summary>
    private static Vector3 WeightedPoints(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights,
        int profile, bool fused)
    {
        var result = Vector3.Zero;
        for (var slot = 0; slot < indices.Length; slot++)
        for (var axis = 0; axis < 3; axis++)
        {
            var transformed = Dot(point, palette[indices[slot]], axis, profile, fused);
            result[axis] = Accumulate(weights[slot], transformed, result[axis], profile, fused);
        }

        return result;
    }

    /// <summary>
    ///     Evaluates the other admitted grouping, including fused weighted-matrix accumulation before the final point
    ///     dot.
    /// </summary>
    private static Vector3 WeightedMatrix(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights,
        int profile, bool fused)
    {
        var blended = new Matrix4x4();
        for (var slot = 0; slot < indices.Length; slot++)
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            blended[row, axis] = Accumulate(weights[slot], palette[indices[slot]][row, axis], blended[row, axis],
                profile, fused);
        }

        return new Vector3(Dot(point, blended, 0, profile, fused), Dot(point, blended, 1, profile, fused),
            Dot(point, blended, 2, profile, fused));
    }

    /// <summary>Executes a separately rounded or fused dot without borrowing any certificate arithmetic.</summary>
    private static float Dot(Vector3 point, Matrix4x4 matrix, int axis, int profile, bool fused)
    {
        var result = Flush(matrix[3, axis], (profile & 1) != 0);
        for (var row = 2; row >= 0; row--)
        {
            result = Accumulate(point[row], matrix[row, axis], result, profile, fused);
        }

        return result;
    }

    /// <summary>Performs actual binary32 arithmetic with independent DAZ and FTZ policies around the selected instructions.</summary>
    private static float Accumulate(float left, float right, float sum, int profile, bool fused)
    {
        var daz = (profile & 1) != 0;
        var ftz = (profile & 2) != 0;
        left = Flush(left, daz);
        right = Flush(right, daz);
        sum = Flush(sum, daz);
        if (fused)
        {
            return Flush(MathF.FusedMultiplyAdd(left, right, sum), ftz);
        }

        var product = Flush(left * right, ftz);
        return Flush(Flush(product, daz) + sum, ftz);
    }

    /// <summary>Includes signed subnormal flushing without changing process floating-point settings.</summary>
    private static float Flush(float value, bool enabled)
    {
        return enabled && MathF.Abs(value) < MathF.ScaleB(1, -126)
            ? MathF.CopySign(0, value)
            : value;
    }

    /// <summary>Checks a real or stored intermediate against its unchanged reference and independently certified error.</summary>
    private static void AssertEnclosed(double value, Scalar proof)
    {
        Assert.InRange(value, proof.LowInclusive, proof.HighInclusive);
    }

    /// <summary>Checks both executions separately against the common reference and their combined displacement bound.</summary>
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
