// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks direct hierarchy comparison through real inverse binds and complete signed skin influence lists.</summary>
public sealed class SceneSkinPaletteComparisonTests
{
    /// <summary>
    ///     Broad common joint motion stays correlated through palette preparation and independently executed skin
    ///     schedules.
    /// </summary>
    /// <param name="convertedNative">Uses native source hierarchy composition and a rotated/scaled linear output root.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PublicPaletteCarriesComparisonWithoutChangingIndependentEvidence(bool convertedNative)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(convertedNative, token);
        var fallbackJoints = new SceneSkinPositionJoint[fixture.Palette.JointCount];
        for (var jointIndex = 0; jointIndex < fallbackJoints.Length; jointIndex++)
        {
            var joint = fixture.Palette.Joint(jointIndex);
            Assert.NotNull(joint.RuntimeComparisonErrors);
            var sourceImage = convertedNative
                ? SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
                    SceneHierarchyArithmetic.Nodes(joint.SourceRuntime),
                    SceneHierarchyArithmetic.Nodes(fixture.Palette.Output!.IdealSourceTransform)))
                : joint.SourceRuntime;
            var lane = convertedNative ? 13 : 12;
            var unrelatedMotion =
                (joint.DestinationRuntime.Components[lane] - sourceImage.Components[lane]).Magnitude();
            Assert.True(joint.RuntimeComparisonErrors[lane] < unrelatedMotion / 100);
            fallbackJoints[jointIndex] = new SceneSkinPositionJoint(joint.Source.ToArray(), joint.Destination.ToArray(),
                joint.SourceRuntime, joint.DestinationRuntime, joint.BindError);
            Assert.Null(fallbackJoints[jointIndex].RuntimeComparisonErrors);
        }

        var fallbackPalette = new SceneSkinPositionPalette(fallbackJoints, fixture.Palette.Output);
        int[] indices = [0, 1, 0, 1, 0, 1];
        float[] sourceWeights = [.5f, -.125f, .25f, 0, .375f, .25f];
        float[] destinationWeights = [.625f, -.0625f, .125f, 0, .3125f, .25f];
        var prepared =
            SceneSkinPositionCertificate.PrepareInfluences(fixture.Palette, indices, sourceWeights, destinationWeights,
                token);
        var fallback =
            SceneSkinPositionCertificate.PrepareInfluences(fallbackPalette, indices, sourceWeights, destinationWeights,
                token);
        var position = new Vector3(.125f, -3.25f, 7.5f);
        var proof = SceneSkinPositionCertificate.Enclose(prepared, position, token);
        var original = SceneSkinPositionCertificate.Enclose(fallback, position, token);
        Assert.Equal(original.Position.ReferencePosition, proof.Position.ReferencePosition);
        Assert.Equal(original.Position.SourceArithmeticErrors, proof.Position.SourceArithmeticErrors);
        Assert.Equal(original.Position.DestinationErrors, proof.Position.DestinationErrors);
        Assert.Equal(original.WeightConversionAxisErrors, proof.WeightConversionAxisErrors);
        Assert.Same(prepared.LinearMap, proof.LinearMap);
        Assert.Equal(original.LinearMap.Reference.Components, proof.LinearMap.Reference.Components);
        Assert.Equal(original.LinearMap.SourceArithmeticErrors, proof.LinearMap.SourceArithmeticErrors);
        Assert.Equal(original.LinearMap.DestinationErrors, proof.LinearMap.DestinationErrors);
        var influences = new SceneSkinInfluences(indices.Length, indices, sourceWeights);
        for (var sample = 0; sample <= 8; sample++)
        {
            var parent = Parent(sample / 8f);
            var sources = new Matrix4x4[2];
            var destinations = new Matrix4x4[2];
            for (var joint = 0; joint < sources.Length; joint++)
            {
                var world = convertedNative
                    ? SceneGrannySrtMath.ComposeWorld(fixture.Locals[joint], parent)
                    : fixture.Locals[joint] * parent;
                sources[joint] = fixture.Binds[joint] * world;
                destinations[joint] = fixture.Binds[joint] * fixture.Changed[joint] * (parent * fixture.Output);
                CheckPalette(sources[joint], destinations[joint], fixture.Output, fixture.Palette.Joint(joint));
            }

            var stored = ScenePositionDeformation.Skin(position, influences, 0, sources, token);
            var source = IdealOutput(stored, fixture.Output);
            CheckPoint(proof.Position, source, WeightedPoints(position, destinations, indices, destinationWeights));
            CheckPoint(proof.Position, source,
                WeightedMatrix(position, destinations, indices, destinationWeights, false));
            CheckPoint(proof.Position, source,
                WeightedMatrix(position, destinations, indices, destinationWeights, true));
        }
    }

    /// <summary>Carried comparison cannot replace original palette-position overflow or cancellation admission.</summary>
    [Fact]
    public void CompleteAdmissionRemainsRequired()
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

    /// <summary>Prepares two actual joint paths under the same moving parent using the public hierarchy and skin APIs.</summary>
    /// <param name="convertedNative">Selects native source composition and the optional linear output root.</param>
    /// <param name="token">Cancellation during preparation.</param>
    /// <returns>Prepared evidence and independent runtime operands.</returns>
    private static (SceneSkinPositionPalette Palette, Matrix4x4[] Locals, Matrix4x4[] Changed, Matrix4x4[] Binds,
        Matrix4x4 Output)
        Fixture(bool convertedNative, CancellationToken token)
    {
        Matrix4x4[] locals =
        [
            Matrix4x4.CreateRotationY(.3f) * Matrix4x4.CreateTranslation(1, 2, 3),
            Matrix4x4.CreateScale(.75f, 1.25f, -.5f) * Matrix4x4.CreateTranslation(-2, 1, .5f)
        ];
        Matrix4x4[] changed =
        [
            locals[0] with { M41 = locals[0].M41 + MathF.ScaleB(1, -13) },
            locals[1] with { M41 = locals[1].M41 - MathF.ScaleB(1, -12) }
        ];
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-1, -2, -3), Matrix4x4.CreateTranslation(2, -1, -.5f)];
        var basis = convertedNative
            ? new Matrix4x4(0, 2, 0, 0, -.5f, 0, 0, 0, 0, 0, 1.25f, 0, 0, 0, 0, 1)
            : Matrix4x4.Identity;
        var basisEnvelope = SceneAffineMatrixEnvelope.FromMatrix(basis);
        var output = convertedNative
            ? new SceneHierarchyOutputTransform(basisEnvelope, basisEnvelope, new double[16])
            : null;
        var first = Parent(0);
        var last = Parent(1);
        var lanes = new B[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = B.FromBounds(Math.Min(first[lane / 4, lane % 4], last[lane / 4, lane % 4]),
                Math.Max(first[lane / 4, lane % 4], last[lane / 4, lane % 4]));
        }

        var parent = new SceneAffineMatrixEnvelope(lanes);
        var nodes = new SceneHierarchyConversionNode[3];
        nodes[0] = new SceneHierarchyConversionNode(null, parent, 0, [parent]);
        for (var joint = 0; joint < locals.Length; joint++)
        {
            var errors = new double[16];
            errors[12] = Math.Abs((double)changed[joint].M41 - locals[joint].M41);
            nodes[joint + 1] = new SceneHierarchyConversionNode(0, SceneAffineMatrixEnvelope.FromMatrix(locals[joint]),
                errors,
                [SceneAffineMatrixEnvelope.FromMatrix(changed[joint])],
                convertedNative ? SceneWorldComposition.Granny1Pc53 : SceneWorldComposition.Standard);
        }

        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        return (SceneSkinPositionCertificate.Prepare([hierarchy[1], hierarchy[2]], binds, output, token), locals,
            changed, binds, basis);
    }

    /// <summary>Evaluates the common affine-in-time parent used by both executions.</summary>
    /// <param name="time">A stored time in zero through one.</param>
    /// <returns>The actual parent matrix.</returns>
    private static Matrix4x4 Parent(float time)
    {
        return Matrix4x4.CreateScale(.75f + time * .5f, 1.25f, .5f) *
               Matrix4x4.CreateTranslation(-32 + 64 * time, -8 + 16 * time, 4 - 8 * time);
    }

    /// <summary>Checks all actual palette matrix components after applying ideal output to the completed source palette.</summary>
    /// <param name="source">Actual source palette.</param>
    /// <param name="target">Actual destination palette.</param>
    /// <param name="output">Ideal linear output.</param>
    /// <param name="joint">The prepared paired comparison.</param>
    private static void CheckPalette(Matrix4x4 source, Matrix4x4 target, Matrix4x4 output, SceneSkinPositionJoint joint)
    {
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            var expected = (double)source[row, 0] * output[0, axis] + (double)source[row, 1] * output[1, axis] +
                           (double)source[row, 2] * output[2, axis];
            Assert.InRange(Math.Abs(target[row, axis] - expected), 0, joint.RuntimeComparisonErrors![row * 4 + axis]);
        }
    }

    /// <summary>Executes all destination weighted-point influences independently of certificate arithmetic.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="palette">Actual destination matrices.</param>
    /// <param name="indices">Complete slots.</param>
    /// <param name="weights">Written weights.</param>
    /// <returns>The stored position.</returns>
    private static Vector3 WeightedPoints(Vector3 point, Matrix4x4[] palette, int[] indices, float[] weights)
    {
        var result = Vector3.Zero;
        for (var slot = 0; slot < indices.Length; slot++)
        {
            result += Vector3.Transform(point, palette[indices[slot]]) * weights[slot];
        }

        return result;
    }

    /// <summary>Executes ordinary or fused destination matrix-weight accumulation before transforming the point.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="palette">Actual matrices.</param>
    /// <param name="indices">Complete slots.</param>
    /// <param name="weights">Written weights.</param>
    /// <param name="fused">Whether weighted additions fuse.</param>
    /// <returns>The stored position.</returns>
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

    /// <summary>Applies ideal output after the independently stored source skin position.</summary>
    /// <param name="point">Stored source point.</param>
    /// <param name="output">Ideal linear output.</param>
    /// <returns>Converted coordinates.</returns>
    private static double[] IdealOutput(Vector3 point, Matrix4x4 output)
    {
        return
        [
            (double)point.X * output.M11 + (double)point.Y * output.M21 + (double)point.Z * output.M31,
            (double)point.X * output.M12 + (double)point.Y * output.M22 + (double)point.Z * output.M32,
            (double)point.X * output.M13 + (double)point.Y * output.M23 + (double)point.Z * output.M33
        ];
    }

    /// <summary>Checks complete actual skin displacement without deriving its oracle from the comparison formula.</summary>
    /// <param name="proof">Completed position evidence.</param>
    /// <param name="source">Source after ideal conversion.</param>
    /// <param name="destination">Independently stored destination point.</param>
    private static void CheckPoint(SceneHierarchyPositionError proof, double[] source, Vector3 destination)
    {
        double squared = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var difference = source[axis] - destination[axis];
            Assert.InRange(Math.Abs(difference), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
    }
}
