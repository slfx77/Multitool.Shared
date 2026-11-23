// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks paired skin displacement while preserving source references, weights and independent direction
///     evidence.
/// </summary>
public sealed class SceneSkinPositionComparisonTests
{
    /// <summary>
    ///     Shared position coefficients cancel across a broad box without dropping changed, signed, duplicate or zero
    ///     influences.
    /// </summary>
    /// <param name="mixedOutput">
    ///     Uses six mixed influences and a rotated/scaled output instead of one unchanged unit
    ///     influence.
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AsymmetricPalettesRetainSharedPointCorrelation(bool mixedOutput)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(mixedOutput, token);
        int[] indices = mixedOutput ? [0, 1, 0, 1, 0, 1] : [0];
        float[] sourceWeights = mixedOutput ? [.5f, -.125f, .25f, 0, .375f, .25f] : [1];
        float[] targetWeights = mixedOutput ? [.625f, -.0625f, .125f, 0, .3125f, .25f] : [1];
        var prepared =
            SceneSkinPositionCertificate.PrepareInfluences(fixture.Palette, indices, sourceWeights, targetWeights,
                token);
        var broad = SceneSkinPositionCertificate.PrepareInfluences(Broaden(fixture.Palette), indices, sourceWeights,
            targetWeights, token);
        var minimum = new Vector3(-64, -32, -16);
        var maximum = new Vector3(64, 32, 16);
        var proof = SceneSkinPositionCertificate.EncloseBox(prepared, minimum, maximum, token);
        var broadProof = SceneSkinPositionCertificate.EncloseBox(broad, minimum, maximum, token);
        var triangle = new SceneHierarchyPositionError(proof.Position.ReferencePosition.ToArray(),
            proof.Position.SourceArithmeticErrors.ToArray(), proof.Position.DestinationErrors.ToArray());
        var axis = mixedOutput ? 1 : 0;
        Assert.True(proof.Position.MaximumAbsoluteAxisErrors[axis] < triangle.MaximumAbsoluteAxisErrors[axis] / 4);
        Assert.Equal(broadProof.Position.ReferencePosition, proof.Position.ReferencePosition);
        Assert.Equal(broadProof.WeightConversionAxisErrors, proof.WeightConversionAxisErrors);
        Assert.Same(prepared.LinearMap, proof.LinearMap);
        Assert.Equal(broad.LinearMap.Reference.Components, proof.LinearMap.Reference.Components);
        Assert.Equal(broad.LinearMap.SourceArithmeticErrors, proof.LinearMap.SourceArithmeticErrors);
        Assert.Equal(broad.LinearMap.DestinationErrors, proof.LinearMap.DestinationErrors);
        Assert.Equal(triangle.SourceArithmeticErrors, proof.Position.SourceArithmeticErrors);
        Assert.Equal(triangle.DestinationErrors, proof.Position.DestinationErrors);
        var influences = new SceneSkinInfluences(indices.Length, indices, sourceWeights);
        Vector3[] points = [minimum, maximum, Vector3.Zero, new(.125f, -3.25f, 7.5f), new(64, -32, 16)];
        foreach (var point in points)
        {
            var stored = ScenePositionDeformation.Skin(point, influences, 0, fixture.Source, token);
            var source = IdealOutput(stored, fixture.Output);
            Check(proof.Position, source, WeightedPoints(point, fixture.Destination, indices, targetWeights));
            Check(proof.Position, source, WeightedMatrix(point, fixture.Destination, indices, targetWeights, false));
            Check(proof.Position, source, WeightedMatrix(point, fixture.Destination, indices, targetWeights, true));
        }
    }

    /// <summary>Paired evidence remains optional and cannot bypass original weighted overflow or requested cancellation.</summary>
    [Fact]
    public void OriginalOverflowAndCancellationStillRefuse()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(false, token);
        var prepared = SceneSkinPositionCertificate.PrepareInfluences(fixture.Palette, [0], [2], [2], token);
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.Enclose(prepared,
            new Vector3(float.MaxValue, 0, 0), token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.Enclose(prepared, Vector3.Zero, canceled.Token)).CancellationToken);
    }

    /// <summary>Builds truthful same-side palette translations around identical unchanged source references.</summary>
    /// <param name="convertOutput">Whether destination matrices include a rotated and scaled linear output root.</param>
    /// <param name="token">Cancellation during public palette preparation.</param>
    /// <returns>Owned evidence and actual source/destination palette matrices for independent execution.</returns>
    private static (SceneSkinPositionPalette Palette, Matrix4x4[] Source, Matrix4x4[] Destination, Matrix4x4 Output)
        Fixture(bool convertOutput, CancellationToken token)
    {
        var basis = convertOutput
            ? new Matrix4x4(0, 2, 0, 0, -.5f, 0, 0, 0, 0, 0, 1.25f, 0, 0, 0, 0, 1)
            : Matrix4x4.Identity;
        var basisEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = convertOutput
            ? new SceneHierarchyOutputTransform(basisEnvelope, basisEnvelope, new double[16])
            : null;
        Matrix4x4[] source = [Matrix4x4.CreateTranslation(.25f, 0, 0), Matrix4x4.CreateTranslation(.5f, 0, 0)];
        Matrix4x4[] destination =
        [
            Matrix4x4.CreateTranslation(.3125f, 0, 0) * basis,
            Matrix4x4.CreateTranslation(.5625f, 0, 0) * basis
        ];
        var original = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var comparison = output is null
            ? original
            : SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
                SceneHierarchyArithmetic.Nodes(original), SceneHierarchyArithmetic.Nodes(basisEnvelope)));
        var nodes = new SceneHierarchyNodeError[2];
        for (var joint = 0; joint < nodes.Length; joint++)
        {
            var documentErrors = new double[16];
            var sourceErrors = new double[16];
            var targetErrors = new double[16];
            documentErrors[12] = source[joint].M41;
            for (var axis = 0; axis < 3; axis++)
            {
                sourceErrors[12 + axis] = source[joint].M41 * Math.Abs((double)basis[0, axis]);
                targetErrors[12 + axis] = Math.Abs((double)destination[joint][3, axis]);
            }

            nodes[joint] = new SceneHierarchyNodeError(comparison, sourceErrors, targetErrors, original, documentErrors,
                SceneAffineMatrixEnvelope.FromMatrix(source[joint]),
                SceneAffineMatrixEnvelope.FromMatrix(destination[joint]));
        }

        return (SceneSkinPositionCertificate.Prepare(nodes, [Matrix4x4.Identity, Matrix4x4.Identity], output, token),
            source, destination, basis);
    }

    /// <summary>Broadens only actual runtime images while keeping all palette references, errors and bind evidence unchanged.</summary>
    /// <param name="palette">The retained narrow palette.</param>
    /// <returns>A truthful symmetric-image comparison palette.</returns>
    private static SceneSkinPositionPalette Broaden(SceneSkinPositionPalette palette)
    {
        var joints = new SceneSkinPositionJoint[palette.JointCount];
        for (var index = 0; index < joints.Length; index++)
        {
            var joint = palette.Joint(index);
            joints[index] = new SceneSkinPositionJoint(joint.Source.ToArray(), joint.Destination.ToArray(),
                SceneHierarchyArithmetic.RuntimeEnvelope(joint.Source),
                SceneHierarchyArithmetic.RuntimeEnvelope(joint.Destination), joint.BindError);
        }

        return new SceneSkinPositionPalette(joints, palette.Output);
    }

    /// <summary>Executes destination point-first skinning with every stored influence in original order.</summary>
    /// <param name="point">Original stored point.</param>
    /// <param name="palette">Actual destination matrices.</param>
    /// <param name="indices">Complete ordered joint identities.</param>
    /// <param name="weights">Written weights.</param>
    /// <returns>The independently stored weighted-point sum.</returns>
    private static Vector3 WeightedPoints(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights)
    {
        var result = Vector3.Zero;
        for (var slot = 0; slot < indices.Length; slot++)
        {
            result += Vector3.Transform(point, palette[indices[slot]]) * weights[slot];
        }

        return result;
    }

    /// <summary>Executes matrix-first skinning with ordinary or explicitly fused weight accumulation.</summary>
    /// <param name="point">Original stored point.</param>
    /// <param name="palette">Actual destination matrices.</param>
    /// <param name="indices">Complete ordered joint identities.</param>
    /// <param name="weights">Written weights.</param>
    /// <param name="fused">Whether matrix-weight products use fused accumulation.</param>
    /// <returns>The stored transformed position.</returns>
    private static Vector3 WeightedMatrix(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights,
        bool fused)
    {
        var matrix = new Matrix4x4();
        for (var slot = 0; slot < indices.Length; slot++)
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            matrix[row, axis] = fused
                ? MathF.FusedMultiplyAdd(weights[slot], palette[indices[slot]][row, axis], matrix[row, axis])
                : matrix[row, axis] + weights[slot] * palette[indices[slot]][row, axis];
        }

        return Vector3.Transform(point, matrix);
    }

    /// <summary>Applies the ideal linear output only after the source skin position has been stored.</summary>
    /// <param name="point">The rounded source document position.</param>
    /// <param name="output">The ideal linear transform.</param>
    /// <returns>Comparison-space coordinates without another Float32 store.</returns>
    private static double[] IdealOutput(Vector3 point, Matrix4x4 output)
    {
        return
        [
            (double)point.X * output.M11 + (double)point.Y * output.M21 + (double)point.Z * output.M31,
            (double)point.X * output.M12 + (double)point.Y * output.M22 + (double)point.Z * output.M32,
            (double)point.X * output.M13 + (double)point.Y * output.M23 + (double)point.Z * output.M33
        ];
    }

    /// <summary>Checks actual paired displacement and the separately retained reference-relative error domains.</summary>
    /// <param name="proof">Completed point evidence.</param>
    /// <param name="source">Source coordinates after ideal conversion.</param>
    /// <param name="destination">The independently stored destination position.</param>
    private static void Check(SceneHierarchyPositionError proof, double[] source, Vector3 destination)
    {
        double squared = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var reference = proof.ReferencePosition[axis];
            Assert.InRange(source[axis], Math.BitDecrement(reference.Low - proof.SourceArithmeticErrors[axis]),
                Math.BitIncrement(reference.High + proof.SourceArithmeticErrors[axis]));
            Assert.InRange(destination[axis], Math.BitDecrement(reference.Low - proof.DestinationErrors[axis]),
                Math.BitIncrement(reference.High + proof.DestinationErrors[axis]));
            var difference = source[axis] - destination[axis];
            Assert.InRange(Math.Abs(difference), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
    }
}
