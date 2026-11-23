// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained actual palette images independently from their unchanged common-reference error evidence.</summary>
public sealed class SceneSkinPaletteRuntimeImageTests
{
    /// <summary>
    ///     Public hierarchy preparation preserves asymmetric palette images containing independently multiplied stored
    ///     matrices.
    /// </summary>
    [Fact]
    public void ActualPaletteImagesSurvivePreparationWithoutRecentering()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(false, token);
        var sourceTightened = false;
        var destinationTightened = false;
        for (var index = 0; index < fixture.Palette.JointCount; index++)
        {
            var joint = fixture.Palette.Joint(index);
            Check(fixture.Source[index], joint.SourceRuntime);
            Check(fixture.Destination[index], joint.DestinationRuntime);
            var sourceHull = SceneHierarchyArithmetic.RuntimeEnvelope(joint.Source);
            var destinationHull = SceneHierarchyArithmetic.RuntimeEnvelope(joint.Destination);
            for (var lane = 0; lane < 16; lane++)
            {
                var actualSource = joint.SourceRuntime.Components[lane];
                var actualDestination = joint.DestinationRuntime.Components[lane];
                var broadSource = sourceHull.Components[lane];
                var broadDestination = destinationHull.Components[lane];
                Assert.InRange(actualSource.Low, broadSource.Low, broadSource.High);
                Assert.InRange(actualSource.High, broadSource.Low, broadSource.High);
                Assert.InRange(actualDestination.Low, broadDestination.Low, broadDestination.High);
                Assert.InRange(actualDestination.High, broadDestination.Low, broadDestination.High);
                sourceTightened |= actualSource.High - actualSource.Low < broadSource.High - broadSource.Low;
                destinationTightened |= actualDestination.High - actualDestination.Low <
                                        broadDestination.High - broadDestination.Low;
            }
        }

        Assert.True(sourceTightened);
        Assert.True(destinationTightened);
    }

    /// <summary>
    ///     An exact zero source palette point avoids invented store rounding without removing its inherited reference
    ///     error.
    /// </summary>
    [Fact]
    public void ArithmeticRefinementUsesActualPaletteMagnitudeAndPreservesInheritedError()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(.5f, 0, 0));
        var sourceWorld = Matrix4x4.CreateTranslation(.25f, 0, 0);
        var destinationWorld = Matrix4x4.CreateTranslation(.75f, 0, 0);
        var sourceErrors = new double[16];
        var destinationErrors = new double[16];
        sourceErrors[12] = destinationErrors[12] = .25;
        // These are exact, independently declared error domains: each actual translation is .25 from the common reference.
        var evidence = new SceneHierarchyNodeError(reference, sourceErrors, destinationErrors, reference, sourceErrors,
            SceneAffineMatrixEnvelope.FromMatrix(sourceWorld), SceneAffineMatrixEnvelope.FromMatrix(destinationWorld));
        var inverseBind = Matrix4x4.CreateTranslation(-.25f, 0, 0);
        var palette = SceneSkinPositionCertificate.Prepare([evidence], [inverseBind], cancellationToken: token);
        var broad = BroadenRuntimeImages(palette);
        var savedSource = palette.Joint(0).Source.ToArray();
        var savedDestination = palette.Joint(0).Destination.ToArray();
        var narrowProof = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], Vector3.Zero, token);
        var broadProof = SceneSkinPositionCertificate.Enclose(broad, [0], [1], [1], Vector3.Zero, token);
        Assert.Equal(savedSource, palette.Joint(0).Source);
        Assert.Equal(savedDestination, palette.Joint(0).Destination);
        Assert.Equal(broadProof.Position.ReferencePosition, narrowProof.Position.ReferencePosition);
        Assert.True(narrowProof.Position.SourceArithmeticErrors[0] < broadProof.Position.SourceArithmeticErrors[0]);
        Assert.True(narrowProof.Position.SourceArithmeticErrors[0] >= .25,
            "The actual source still differs from the unchanged reference.");
        CheckLinearMap(broadProof.LinearMap, narrowProof.LinearMap);
        var source = Vector3.Transform(Vector3.Zero, inverseBind * sourceWorld);
        var destination = Vector3.Transform(Vector3.Zero, inverseBind * destinationWorld);
        Assert.Equal(Vector3.Zero, source);
        Assert.Equal(new Vector3(.5f, 0, 0), destination);
        AssertContained(narrowProof, [source.X, source.Y, source.Z], destination);
        AssertContained(broadProof, [source.X, source.Y, source.Z], destination);
    }

    /// <summary>
    ///     Retained images preserve signed, changed, duplicate and zero slots under both destination groupings and output
    ///     spaces.
    /// </summary>
    /// <param name="output">Whether a signed linear output transform is applied after source point storage.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompleteSkinUsesActualImagesWithoutChangingReferenceOrDirectionEvidence(bool output)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Fixture(output, token);
        var broad = BroadenRuntimeImages(fixture.Palette);
        int[] indices = [0, 1, 0, 1, 0, 1];
        float[] original = [.5f, -.125f, .25f, 0, .375f, .25f];
        float[] written = [.625f, -.0625f, .125f, 0, .3125f, .25f];
        var prepared =
            SceneSkinPositionCertificate.PrepareInfluences(fixture.Palette, indices, original, written, token);
        var broadPrepared = SceneSkinPositionCertificate.PrepareInfluences(broad, indices, original, written, token);
        CheckLinearMap(broadPrepared.LinearMap, prepared.LinearMap);
        var influences = new SceneSkinInfluences(indices.Length, indices, original);
        Vector3[] points =
            [Vector3.Zero, new(127.5f, -63.25f, 31.125f), new(-127.25f, 63.5f, .03125f), new(.1f, -.2f, .3f)];
        foreach (var point in points)
        {
            var proof = SceneSkinPositionCertificate.Enclose(prepared, point, token);
            var broadProof = SceneSkinPositionCertificate.Enclose(broadPrepared, point, token);
            Assert.Equal(broadProof.Position.ReferencePosition, proof.Position.ReferencePosition);
            Assert.Equal(broadProof.WeightConversionAxisErrors, proof.WeightConversionAxisErrors);
            Assert.Same(prepared.LinearMap, proof.LinearMap);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(proof.Position.SourceArithmeticErrors[axis], 0,
                    broadProof.Position.SourceArithmeticErrors[axis]);
                Assert.InRange(proof.Position.DestinationErrors[axis], 0, broadProof.Position.DestinationErrors[axis]);
            }

            var source = ScenePositionDeformation.Skin(point, influences, 0, fixture.Source, token);
            double[] expected =
            [
                (double)source.X * fixture.Output.M11, (double)source.Y * fixture.Output.M22,
                (double)source.Z * fixture.Output.M33
            ];
            AssertContained(proof, expected, WeightedPoints(point, fixture.Destination, indices, written));
            AssertContained(proof, expected, WeightedMatrix(point, fixture.Destination, indices, written));
        }
    }

    /// <summary>Copies unchanged scalar evidence while substituting its original symmetric runtime envelopes for comparison.</summary>
    /// <param name="palette">The actual palette whose scalar fields and bind evidence remain untouched.</param>
    /// <returns>A truthful but broader runtime-image owner representing the earlier arithmetic-only input domains.</returns>
    private static SceneSkinPositionPalette BroadenRuntimeImages(SceneSkinPositionPalette palette)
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

    /// <summary>Builds two scaled child joints with independently executed source and destination stored palettes.</summary>
    /// <param name="convertOutput">Whether destination hierarchy execution includes a signed output root.</param>
    /// <param name="token">Cancellation during evidence preparation.</param>
    /// <returns>Prepared evidence, actual palette matrices, and the ideal source output transform.</returns>
    private static (SceneSkinPositionPalette Palette, Matrix4x4[] Source, Matrix4x4[] Destination, Matrix4x4 Output)
        Fixture(bool convertOutput, CancellationToken token)
    {
        var parent = Matrix4x4.CreateScale(.1f, .3f, .7f) * Matrix4x4.CreateTranslation(8.25f, -2.125f, .5f);
        var first = Matrix4x4.CreateScale(1.5f, .75f, 1.25f) * Matrix4x4.CreateTranslation(2, -3, 4);
        var second = Matrix4x4.CreateScale(-.8f, 1.2f, .5f) * Matrix4x4.CreateTranslation(-1, 2, .5f);
        var changedFirst = first with { M11 = first.M11 + MathF.ScaleB(1, -12), M42 = first.M42 + .03125f };
        var changedSecond = second with { M23 = .000125f };
        var root = convertOutput ? Matrix4x4.CreateScale(.5f, -.25f, 2) : Matrix4x4.Identity;
        var envelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = convertOutput ? new SceneHierarchyOutputTransform(envelope, envelope, new double[16]) : null;
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(
            [Node(null, parent, parent), Node(0, first, changedFirst), Node(0, second, changedSecond)], output, token);
        Matrix4x4[] binds =
            [Matrix4x4.CreateTranslation(-127.5f, 63.25f, -31.125f), Matrix4x4.CreateTranslation(.25f, -.5f, .75f)];
        var palette = SceneSkinPositionCertificate.Prepare([hierarchy[1], hierarchy[2]], binds, output, token);
        // Float32 matrix products are not associative: keep the runtime order, world = local * parent first.
        Matrix4x4[] sources = [binds[0] * (first * parent), binds[1] * (second * parent)];
        Matrix4x4[] destinations =
            [binds[0] * (changedFirst * (parent * root)), binds[1] * (changedSecond * (parent * root))];
        return (palette, sources, destinations, root);
    }

    /// <summary>Retains exact stored factors and independent component conversion bounds for one hierarchy edge.</summary>
    /// <param name="parent">The compact parent, or null for a root.</param>
    /// <param name="source">Source local matrix.</param>
    /// <param name="destination">Actual destination local matrix.</param>
    /// <returns>The unchanged affine conversion contract.</returns>
    private static SceneHierarchyConversionNode Node(int? parent, Matrix4x4 source, Matrix4x4 destination)
    {
        var errors = new double[16];
        for (var lane = 0; lane < errors.Length; lane++)
        {
            errors[lane] = Math.Abs((double)destination[lane / 4, lane % 4] - source[lane / 4, lane % 4]);
        }

        return new SceneHierarchyConversionNode(parent, SceneAffineMatrixEnvelope.FromMatrix(source), errors,
            [SceneAffineMatrixEnvelope.FromMatrix(destination)]);
    }

    /// <summary>Checks actual stored matrix products against independently retained runtime envelopes.</summary>
    /// <param name="actual">A matrix produced by actual Float32 multiplication.</param>
    /// <param name="image">Its runtime envelope.</param>
    private static void Check(Matrix4x4 actual, SceneAffineMatrixEnvelope image)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.InRange(actual[lane / 4, lane % 4], image.Components[lane].Low, image.Components[lane].High);
        }
    }

    /// <summary>Requires runtime-image refinement to leave the separately published direction-map contract unchanged.</summary>
    /// <param name="expected">The original scalar-reference map.</param>
    /// <param name="actual">The map with retained runtime images.</param>
    private static void CheckLinearMap(SceneSkinLinearMapEvidence expected, SceneSkinLinearMapEvidence actual)
    {
        Assert.Equal(expected.SourceDocumentReference.Components, actual.SourceDocumentReference.Components);
        Assert.Equal(expected.Reference.Components, actual.Reference.Components);
        Assert.Equal(expected.SourceDocumentErrors, actual.SourceDocumentErrors);
        Assert.Equal(expected.SourceArithmeticErrors, actual.SourceArithmeticErrors);
        Assert.Equal(expected.DestinationErrors, actual.DestinationErrors);
    }

    /// <summary>Independently executes all Float32 weighted-point terms in retained slot order.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="palette">Actual destination palette.</param>
    /// <param name="indices">Complete joint slots.</param>
    /// <param name="weights">Actual written weights.</param>
    /// <returns>The unnormalized destination position.</returns>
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

    /// <summary>Independently blends stored matrices before transforming the same point.</summary>
    /// <param name="point">Stored position.</param>
    /// <param name="palette">Actual destination palette.</param>
    /// <param name="indices">Complete joint slots.</param>
    /// <param name="weights">Actual written weights.</param>
    /// <returns>The destination's matrix-weighted grouping.</returns>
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

    /// <summary>Checks independent actual skin outputs against separate arithmetic errors and total displacement.</summary>
    /// <param name="result">Public point certificate.</param>
    /// <param name="source">Actual source output followed by ideal conversion.</param>
    /// <param name="destination">An independently executed destination grouping.</param>
    private static void AssertContained(SceneSkinPositionError result, double[] source, Vector3 destination)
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
            var difference = source[axis] - destination[axis];
            Assert.InRange(Math.Abs(difference), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += difference * difference;
        }

        Assert.InRange(Math.Sqrt(squared), 0, result.MaximumEuclideanDisplacement);
    }
}
