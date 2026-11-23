// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks native source error against an exactly qualified shared bind/world reference.</summary>
public sealed class SceneGranny2ReferenceErrorTests
{
    private static readonly int[] Slots = [0, 0, 0, 0];
    private static readonly byte[] UnitBytes = [255, 0, 0, 0];
    private static readonly float[] UnitWeights = [1, 0, 0, 0];
    private static readonly Matrix4x4 Bind = Matrix4x4.CreateTranslation(-.5f, 0, 0);
    private static readonly Matrix4x4 DestinationWorld = Matrix4x4.CreateTranslation(.0625f, 0, 0);
    private static readonly Matrix4x4 OutputMatrix = Matrix4x4.CreateScale(.5f, -2, 1.5f);
    private static readonly Vector3 Point = new(.75f, .25f, -.5f);

    /// <summary>
    ///     Shared moving references avoid duplicated interval width while retaining real displacement and native byte
    ///     arithmetic.
    /// </summary>
    /// <param name="precision">The unchanged original source sampling precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NativeReferenceErrorTightensAndEnclosesActualDisplacement(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create(precision, token);
        byte[][] cases = [UnitBytes, [3, 7, 0, 19]];
        foreach (var bytes in cases)
        {
            var weights = bytes.Select(static value =>
                (float)(value * (double)BitConverter.Int32BitsToSingle(0x3b808081))).ToArray();
            var errors = new double[3];
            Assert.True(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(fixture.Source,
                fixture.Destination, Slots, Slots, bytes, weights, Point, errors, token));
            var witness = SceneSkinPositionCertificate
                .Enclose(fixture.Destination, Slots, weights, weights, Point, token).Position;
            var source =
                SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(fixture.Source, Slots, bytes, weights, Point,
                    token);
            var independent = Bound.Exact(0);
            for (var axis = 0; axis < 3; axis++)
            {
                var difference = (source.ReferencePosition[axis] - witness.ReferencePosition[axis]).Magnitude();
                independent += (Bound.Exact(difference) + Bound.Exact(witness.DestinationErrors[axis])).Square();
                Assert.InRange(errors[axis], 0, .00001);
            }

            var paired = new SceneHierarchyPositionError(witness.ReferencePosition.ToArray(), errors,
                witness.DestinationErrors.ToArray()).MaximumEuclideanDisplacement;
            Assert.True(paired < independent.Sqrt().High * .75);

            var evaluator = ScenePoseEvaluator.CreateSourceSpace(fixture.Pose.Document, token);
            var pose = evaluator.CreateWorkspace(0, token);
            var destination = Vector3.Zero;
            foreach (var weight in weights)
            {
                destination += Vector3.Transform(Point, Bind * DestinationWorld * OutputMatrix) * weight;
            }

            var largestObserved = 0d;
            foreach (var time in new[] { 0f, .5f, 1f })
            {
                evaluator.EvaluateClip(pose, 0, time, token);
                var actual =
                    SceneGranny2SkinMath.TransformPosition(Point, Slots, bytes, pose.GetSkinMatrices(0).ToArray(),
                        token);
                var distance = Vector3.Distance(Vector3.Transform(actual, OutputMatrix), destination);
                largestObserved = Math.Max(largestObserved, distance);
                Assert.InRange(distance, 0, paired);
            }

            Assert.True(largestObserved > .003);
            Assert.Contains(errors, static error => error > 0);
        }
    }

    /// <summary>
    ///     Equal numeric boxes cannot substitute for source owners, binds, output ownership or a zero-error authoritative
    ///     world reference.
    /// </summary>
    [Fact]
    public void MismatchedReferenceEvidenceLeavesAllErrorsUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create(SceneGranny2Precision.Pc24, token);
        var clonedOutput = Output();
        var altered = Hierarchy(fixture.Pose, fixture.Output, false, token).ToArray();
        var original = altered[0];
        var carried = new double[16];
        carried[0] = .000001;
        altered[0] = new SceneHierarchyNodeError(original.ReferenceWorld, original.SourceArithmeticErrors.ToArray(),
            original.DestinationErrors.ToArray(), original.SourceDocumentWorld, carried,
            original.SourceDocumentRuntimeWorld, original.DestinationRuntimeWorld);
        var clone = new SceneAffineMatrixEnvelope(original.SourceDocumentWorld.Components);
        var detachedReference = new SceneHierarchyNodeError(original.ReferenceWorld,
            original.SourceArithmeticErrors.ToArray(),
            original.DestinationErrors.ToArray(), clone, new double[16],
            original.SourceDocumentRuntimeWorld, original.DestinationRuntimeWorld);
        var detachedRuntime = new SceneHierarchyNodeError(original.ReferenceWorld,
            original.SourceArithmeticErrors.ToArray(),
            original.DestinationErrors.ToArray(), original.SourceDocumentWorld, new double[16],
            clone, original.DestinationRuntimeWorld);
        SceneSkinPositionPalette[] mismatches =
        [
            SceneSkinPositionCertificate.Prepare([detachedReference], [Bind], fixture.Output, token),
            SceneSkinPositionCertificate.Prepare([detachedRuntime], [Bind], fixture.Output, token),
            SceneSkinPositionCertificate.Prepare(Hierarchy(fixture.Pose, fixture.Output, false, token),
                [Bind with { M41 = -.25f }, Matrix4x4.Identity], fixture.Output, token),
            SceneSkinPositionCertificate.Prepare(Hierarchy(fixture.Pose, clonedOutput, false, token),
                [Bind, Matrix4x4.Identity], clonedOutput, token),
            SceneSkinPositionCertificate.Prepare(altered, [Bind, Matrix4x4.Identity], fixture.Output, token)
        ];
        foreach (var destination in mismatches)
        {
            double[] errors = [91, 92, 93];
            Assert.False(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(fixture.Source,
                destination, Slots, Slots, UnitBytes, UnitWeights, Point, errors, token));
            Assert.Equal(new double[] { 91, 92, 93 }, errors);
        }

        var untyped = SceneSkinPositionCertificate.PrepareSourcePalettes(
            Hierarchy(fixture.Pose, fixture.Output, false, token),
            [Bind, Matrix4x4.Identity], fixture.Pose.SkinMatrices[0], fixture.Output, token);
        double[] unchanged = [91, 92, 93];
        Assert.False(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(untyped, fixture.Destination,
            Slots, Slots, UnitBytes, UnitWeights, Point, unchanged, token));
        Assert.Equal(new double[] { 91, 92, 93 }, unchanged);
    }

    /// <summary>All four joint identities must match, and unused nonnative source slots remain ineligible.</summary>
    [Fact]
    public void ZeroSlotIdentityCannotBorrowTheReference()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create(SceneGranny2Precision.Pc24, token);
        double[] errors = [91, 92, 93];
        int[] unusedOtherJoint = [0, 0, 0, 1];
        Assert.False(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(fixture.Source,
            fixture.Destination, Slots, unusedOtherJoint, UnitBytes, UnitWeights, Point, errors, token));
        Assert.False(SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(fixture.Source,
            fixture.Destination, unusedOtherJoint, unusedOtherJoint, UnitBytes, UnitWeights, Point, errors, token));
        Assert.Equal(new double[] { 91, 92, 93 }, errors);
    }

    /// <summary>
    ///     Original native overflow runs before optional qualification; malformed output and cancellation cannot publish
    ///     partial errors.
    /// </summary>
    [Fact]
    public void AdmissionAndCancellationPreserveAllOutputLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = Create(SceneGranny2Precision.Pc24, token);
        double[] errors = [91, 92, 93];
        // Joint one is both nonnative and zero weighted. Its scale-two point still has to execute first.
        Assert.Throws<ArithmeticException>(() => SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(
            fixture.Source, fixture.Destination, [0, 0, 0, 1], Slots, UnitBytes, UnitWeights,
            new Vector3(float.MaxValue, 0, 0), errors, token));
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() =>
            SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(
                fixture.Source, fixture.Destination, Slots, Slots, UnitBytes, UnitWeights, Point, errors, canceled));
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.TryEncloseGranny2ReferenceErrors(
            fixture.Source, fixture.Destination, Slots, Slots, UnitBytes, UnitWeights, Point, new double[4], token));
        Assert.Equal(new double[] { 91, 92, 93 }, errors);
    }

    /// <summary>Builds one moving native joint with a scale-two ordinary child for unused-slot guards.</summary>
    /// <param name="precision">The original native sampling policy.</param>
    /// <param name="token">Cancels production preparation.</param>
    /// <returns>Matching typed source, generic destination and their exact retained owners.</returns>
    private static (SceneSourcePoseEnclosure Pose, SceneSkinPositionPalette Source, SceneSkinPositionPalette Destination
        ,
        SceneHierarchyOutputTransform Output) Create(SceneGranny2Precision precision, CancellationToken token)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, .125f, 0, 0]), null, null, precision, precision, token);
        var document = new ModelDocument("granny2", "shared native reference", [new SceneDefinition("scene", [0])],
            [new SceneNode("moving", frame, [1]), new SceneNode("ordinary", Matrix4x4.CreateScale(2))], [],
            animations:
            [
                new SceneAnimation("translation", [], matrixTracks: [new SceneMatrixTrack(0, curve)],
                    durationSeconds: 1)
            ],
            skins: [new SceneSkin("skin", [0, 1], [Bind, Matrix4x4.Identity], 0)]);
        var pose = SceneSourcePoseBounds.Enclose(ScenePoseEvaluator.CreateSourceSpace(document, token), 0, 0, 1,
            cancellationToken: token);
        var output = Output();
        var hierarchy = Hierarchy(pose, output, false, token);
        return (pose,
            SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, [Bind, Matrix4x4.Identity], pose, 0, output,
                token),
            SceneSkinPositionCertificate.Prepare(hierarchy, [Bind, Matrix4x4.Identity], output, token), output);
    }

    /// <summary>Prepares destination evidence over either the exact source worlds or deliberately detached numeric clones.</summary>
    /// <param name="pose">Original source owner.</param>
    /// <param name="output">Exact output owner for this preparation.</param>
    /// <param name="clone">Whether to detach source-world ownership.</param>
    /// <param name="token">Cancels preparation.</param>
    /// <returns>Two complete root-node certificates.</returns>
    private static IReadOnlyList<SceneHierarchyNodeError> Hierarchy(SceneSourcePoseEnclosure pose,
        SceneHierarchyOutputTransform output, bool clone, CancellationToken token)
    {
        var worlds = pose.WorldMatrices.Select(world => clone ? new SceneAffineMatrixEnvelope(world.Components) : world)
            .ToArray();
        return SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds,
        [
            new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(DestinationWorld)]),
            new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)])
        ], output, token);
    }

    /// <summary>Creates a fresh nontrivial linear output owner with unchanged exact stored coefficients.</summary>
    /// <returns>The ideal source and executed destination output context.</returns>
    private static SceneHierarchyOutputTransform Output()
    {
        var matrix = SceneAffineMatrixEnvelope.FromMatrix(OutputMatrix);
        return new SceneHierarchyOutputTransform(matrix, matrix, new double[16]);
    }
}
