// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks qualified native point images inside an unchanged generic destination proof.</summary>
public sealed class SceneGranny2DestinationReferenceTests
{
    private static readonly int[] SourceSlots = [0, 0, 0, 0];
    private static readonly int[] DestinationSlots = [0, 1, 2, 3];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly float[] Weights = [1, 0, 0, 0];
    private static readonly Matrix4x4 Bind = Matrix4x4.CreateTranslation(-2, 0, 0);
    private static readonly Vector3 Point = new(3, 1, 1);

    /// <summary>
    ///     A point parallel to the quaternion vector retains cross-row cancellation and still encloses actual native skin
    ///     results.
    /// </summary>
    /// <param name="precision">The original source precision around the SSE world branch.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void QualifiedImageTightensWithoutChangingTheGenericReference(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var (source, joints, output) = Create(precision, token);
        var binds = Enumerable.Repeat(Bind, 4).ToArray();
        var generic = SceneSkinPositionCertificate.Prepare(joints, binds, output, token);
        var qualified =
            SceneSkinPositionCertificate.PrepareGranny2ReferenceDestination(source, SourceSlots, joints, binds, output,
                token);
        var original = SceneSkinPositionCertificate.Enclose(generic, DestinationSlots, Weights, Weights, Point, token)
            .Position;
        var refined = SceneSkinPositionCertificate.Enclose(qualified, DestinationSlots, Weights, Weights, Point, token)
            .Position;
        Assert.Equal(original.ReferencePosition, refined.ReferencePosition);
        Assert.Equal(original.SourceArithmeticErrors, refined.SourceArithmeticErrors);
        Assert.True(refined.DestinationErrors.Sum() < .75 * original.DestinationErrors.Sum());
        for (var slot = 0; slot < 4; slot++)
        {
            Assert.Equal(generic.Joint(slot).Source, qualified.Joint(slot).Source);
            Assert.Equal(generic.Joint(slot).Destination, qualified.Joint(slot).Destination);
            Assert.Equal(generic.Joint(slot).SourceRuntime.Components, qualified.Joint(slot).SourceRuntime.Components);
            Assert.Equal(generic.Joint(slot).DestinationRuntime.Components,
                qualified.Joint(slot).DestinationRuntime.Components);
        }

        var errors = new double[3];
        Assert.True(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(source, qualified,
            SourceSlots, DestinationSlots, Bytes, Weights, Point, errors, token));
        var combined = new SceneHierarchyPositionError(refined.ReferencePosition.ToArray(), errors,
            refined.DestinationErrors.ToArray()).MaximumEuclideanDisplacement;
        var destination =
            Vector3.Transform(Point, Bind * Frame(.5f, precision).ComposeWorld(Matrix4x4.Identity, token));
        foreach (var w in new[] { .49f, .5f, .51f })
        {
            var frame = Frame(w, precision);
            var world = frame.ComposeWorld(Matrix4x4.Identity, token);
            var palette = SceneGranny2TransformMath.ComposeSkinMatrix(Bind, world, frame.Components, precision, token);
            var actual = SceneGranny2SkinMath.TransformPosition(Point, SourceSlots, Bytes, [palette], token);
            Assert.InRange(Vector3.Distance(actual, destination), 0, combined);
        }
    }

    /// <summary>
    ///     A mismatch in the last inactive slot, a detached world or another output owner leaves the complete generic
    ///     destination proof unchanged.
    /// </summary>
    [Fact]
    public void AllFourQualificationFailuresRetainTheGenericFallback()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, originalJoints, output) = Create(SceneGranny2Precision.Pc24, token);
        for (var failure = 0; failure < 4; failure++)
        {
            var joints = originalJoints.ToArray();
            var binds = Enumerable.Repeat(Bind, 4).ToArray();
            var selectedOutput = output;
            var selectedSource = source;
            if (failure == 0)
            {
                binds[3] = Matrix4x4.Identity;
            }

            if (failure == 1)
            {
                var world = new SceneAffineMatrixEnvelope(source.SourcePose!.WorldMatrices[0].Components);
                joints[3] = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([world],
                    [new SceneHierarchyDestinationNode(null, [Destination(SceneGranny2Precision.Pc24, token)])], output,
                    token)[0];
            }

            if (failure == 2)
            {
                selectedOutput = Output();
            }

            if (failure == 3)
            {
                selectedSource = SceneSkinPositionCertificate.PrepareSourcePalettes([originalJoints[0]], [Bind],
                    source.SourcePose!.SkinMatrices[0], output, token);
            }

            var generic = SceneSkinPositionCertificate.Prepare(joints, binds, selectedOutput, token);
            var optional = SceneSkinPositionCertificate.PrepareGranny2ReferenceDestination(selectedSource,
                SourceSlots, joints, binds, selectedOutput, token);
            var expected = SceneSkinPositionCertificate
                .Enclose(generic, DestinationSlots, Weights, Weights, Point, token).Position;
            var actual = SceneSkinPositionCertificate
                .Enclose(optional, DestinationSlots, Weights, Weights, Point, token).Position;
            Assert.Equal(expected.ReferencePosition, actual.ReferencePosition);
            Assert.Equal(expected.DestinationErrors, actual.DestinationErrors);
            Assert.Equal(expected.MaximumEuclideanDisplacement, actual.MaximumEuclideanDisplacement);
        }
    }

    /// <summary>
    ///     Image accounting counts every active source ancestry independently, caps each at 256 and validates even
    ///     inactive slots.
    /// </summary>
    [Fact]
    public void ImageWorkCountsSourceDepthAndValidatesAllSlots()
    {
        var token = TestContext.Current.CancellationToken;
        var (root, joints, output) = Create(SceneGranny2Precision.Pc24, token);
        Assert.Equal(3, SceneSkinPositionCertificate.Granny2ReferenceImageWork(root, SourceSlots, Weights));
        Assert.Equal(12, SceneSkinPositionCertificate.Granny2ReferenceImageWork(root, SourceSlots, [1, -1, 1, 1]));
        Assert.Equal(0, SceneSkinPositionCertificate.Granny2ReferenceImageWork(root, SourceSlots, [0, 0, 0, 0]));
        var untyped = SceneSkinPositionCertificate.PrepareSourcePalettes([joints[0]], [Bind],
            root.SourcePose!.SkinMatrices[0], output, token);
        Assert.Equal(0, SceneSkinPositionCertificate.Granny2ReferenceImageWork(untyped, SourceSlots, Weights));
        var deep = DeepSource(257, token);
        Assert.Equal(768, SceneSkinPositionCertificate.Granny2ReferenceImageWork(deep, SourceSlots, Weights));
        Assert.Equal(3072, SceneSkinPositionCertificate.Granny2ReferenceImageWork(deep, SourceSlots, [1, 1, 1, 1]));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Granny2ReferenceImageWork(root, [0], Weights));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Granny2ReferenceImageWork(root, [0, 0, 0, 1], Weights));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.Granny2ReferenceImageWork(root, SourceSlots, [1, 0, 0, float.NaN]));
    }

    /// <summary>Cancellation and original generic admission still precede optional image publication.</summary>
    [Fact]
    public void CancellationAndGenericAdmissionRemainMandatory()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, joints, output) = Create(SceneGranny2Precision.Pc24, token);
        var binds = Enumerable.Repeat(Bind, 4).ToArray();
        var saved = source.Joint(0).SourceRuntime.Components.ToArray();
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.PrepareGranny2ReferenceDestination(source, SourceSlots, joints, binds, output,
                canceled)).CancellationToken);
        var qualified =
            SceneSkinPositionCertificate.PrepareGranny2ReferenceDestination(source, SourceSlots, joints, binds, output,
                token);
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.Enclose(qualified,
            DestinationSlots, Weights, Weights, Point, canceled));
        binds[3] = Bind with { M11 = float.NaN };
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.PrepareGranny2ReferenceDestination(source,
            SourceSlots, joints, binds, output, token));
        Assert.Equal(saved, source.Joint(0).SourceRuntime.Components);
    }

    /// <summary>Builds a complete raw frame box without assuming a unit quaternion or replacing any native matrix schedule.</summary>
    /// <param name="precision">The original native policy.</param>
    /// <param name="token">Cancels preparation.</param>
    /// <returns>A typed source and four ordered destination entries over the exact same source-world owner.</returns>
    private static (SceneSkinPositionPalette Source, SceneHierarchyNodeError[] Joints, SceneHierarchyOutputTransform
        Output)
        Create(SceneGranny2Precision precision, CancellationToken token)
    {
        var frame = Frame(.5f, precision);
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, token).Lanes.ToArray();
        lanes[6] = Bound.FromBounds(.49f, .51f);
        var bounds = new SceneGranny2FrameBounds(lanes, frame.Components, precision);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var local = SceneGranny2TransformBounds.BuildLocalComposite(bounds, token);
        var world = SceneGranny2TransformBounds.ComposeWorld(bounds, identity, token);
        var skin = SceneGranny2TransformBounds.ComposeSkinMatrix(Bind, world, frame.Components, precision, token);
        var document = new ModelDocument("granny2", "native destination reference", [new SceneDefinition("scene", [0])],
            [new SceneNode("native", frame)], [], skins: [new SceneSkin("skin", [0], [Bind], 0)]);
        var range = new SceneSourcePoseEnclosure(document, null, 0, 1, [local], [world], [[skin]], [bounds],
            new[] { -1 });
        var output = Output();
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(range.WorldMatrices,
            [new SceneHierarchyDestinationNode(null, [Destination(precision, token)])], output, token);
        var source = SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, [Bind], range, 0, output, token);
        return (source, Enumerable.Repeat(hierarchy[0], 4).ToArray(), output);
    }

    /// <summary>Creates a validated deep native copy chain for the estimator's independently capped source traversal.</summary>
    /// <param name="depth">Number of source ancestors including the selected joint.</param>
    /// <param name="token">Cancels preparation.</param>
    /// <returns>The typed original leaf palette.</returns>
    private static SceneSkinPositionPalette DeepSource(int depth, CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var nodes = Enumerable.Range(0, depth).Select(index => new SceneNode("copy", frame,
            index + 1 < depth ? new[] { index + 1 } : [])).ToArray();
        var document = new ModelDocument("granny2", "deep reference work", [new SceneDefinition("scene", [0])], nodes,
            [],
            skins: [new SceneSkin("skin", [depth - 1], [Matrix4x4.Identity], 0)]);
        var range = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(document, token), null, 0, 1,
            cancellationToken: token);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([range.WorldMatrices[^1]],
            [new SceneHierarchyDestinationNode(null, [identity])], null, token);
        return SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, [Matrix4x4.Identity], range, 0, null,
            token);
    }

    /// <summary>Creates one raw quaternion sample using the unchanged native SSE branch.</summary>
    /// <param name="w">Stored scalar quaternion component.</param>
    /// <param name="precision">Original native policy.</param>
    /// <returns>The complete source frame.</returns>
    private static SceneGranny2Frame Frame(float w, SceneGranny2Precision precision)
    {
        return new SceneGranny2Frame(
            new SceneGrannySrt(Vector3.Zero, new Quaternion(.5f, .5f, .5f, w), Matrix4x4.Identity),
            SceneGranny2TransformComponents.Rotation, precision);
    }

    /// <summary>Retains the actual center-pose destination world as a fixed stored matrix.</summary>
    /// <param name="precision">Original native policy.</param>
    /// <param name="token">Cancels evaluation.</param>
    /// <returns>The fixed world.</returns>
    private static SceneAffineMatrixEnvelope Destination(SceneGranny2Precision precision, CancellationToken token)
    {
        return SceneAffineMatrixEnvelope.FromMatrix(Frame(.5f, precision).ComposeWorld(Matrix4x4.Identity, token));
    }

    /// <summary>Creates an explicit output identity whose ownership must remain qualified.</summary>
    /// <returns>A fresh output context with exact stored identity coefficients.</returns>
    private static SceneHierarchyOutputTransform Output()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        return new SceneHierarchyOutputTransform(identity, identity, new double[16]);
    }
}
