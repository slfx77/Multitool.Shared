// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks coherent position/normal publication while auxiliary source geometry remains uninterpreted.</summary>
public sealed class SceneSourceGeometrySampleTests
{
    /// <summary>Rest and animated pairs match ordinary geometry without rewriting topology, attributes or source materials.</summary>
    /// <param name="sourceCoordinates">Whether original units and basis require explicit numerical admission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceGeometrySamplesMatchIndependentOrdinaryGeometry(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true, sourceCoordinates);
        var primitive = source.Meshes[0].Primitives[0];
        var stream = primitive.Attributes[0];
        var bytes = stream.CopyContent();
        Assert.Throws<InvalidDataException>(() =>
            SceneSampleEvaluator.CreateRetainingSourceMaterials(source, cancellationToken: token));
        if (sourceCoordinates)
        {
            Assert.Throws<InvalidDataException>(() =>
                SceneSampleEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: token));
        }

        var evaluator = SceneSampleEvaluator.CreateRetainingSourceGeometry(source, sourceCoordinates,
            .125, token);
        var sample = evaluator.CreateWorkspace(0, token);
        var baseline = SceneSampleEvaluator.CreateRetainingSourceMaterials(Fixture(false),
            .125, token);
        var reference = baseline.CreateWorkspace(0, token);
        Assert.False(sample.HasSample);
        evaluator.EvaluateRest(sample, token);
        baseline.EvaluateRest(reference, token);
        AssertPair(reference, sample);
        Assert.Equal(new Vector3(2, 0, 0), sample.Pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(1, sample.Revision);
        evaluator.EvaluateClip(sample, 0, 1, token);
        baseline.EvaluateClip(reference, 0, 1, token);
        AssertPair(reference, sample);
        Assert.Equal(new Vector3(4, 0, 0), sample.Pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(new Vector3(0, 3, 0), sample.Pose.GetWorldPositions(0).Span[2]);
        Assert.Equal(2, sample.Revision);
        Assert.Equal(.125, evaluator.MinimumReciprocalCondition);
        Assert.Same(source, evaluator.Document);
        Assert.Same(source, sample.Document);
        Assert.Same(source, sample.Normals.Document);
        Assert.Same(primitive, sample.Document.Meshes[0].Primitives[0]);
        Assert.Same(primitive.Faces, sample.Document.Meshes[0].Primitives[0].Faces);
        Assert.Same(primitive.PointIndices, sample.Document.Meshes[0].Primitives[0].PointIndices);
        Assert.Same(stream, sample.Document.Meshes[0].Primitives[0].Attributes[0]);
        Assert.Equal(bytes, stream.CopyContent());
        Assert.Same(source.Materials[0].Source, sample.Document.Materials[0].Source);
        Assert.Same(source.Units, sample.Document.Units);
        Assert.Same(source.SourceBasis, sample.Document.SourceBasis);
        Assert.Throws<NotSupportedException>(() => SceneValidation.RequirePreparedMaterials(source, token));
    }

    /// <summary>Failed deformation never publishes positions without their matching normal result and preserves recovery.</summary>
    [Fact]
    public void FailedSamplePreservesTheCompleteActivePair()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = SceneSampleEvaluator.CreateRetainingSourceGeometry(Fixture(true), cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        var pose = sample.Pose;
        var normals = sample.Normals;
        var positions = pose.GetWorldPositions(0).ToArray();
        var directions = normals.GetWorldNormals(0).ToArray();
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(sample, 1, 1, token));
        Assert.Equal(1, sample.Revision);
        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(positions, sample.Pose.GetWorldPositions(0).ToArray());
        Assert.Equal(directions, sample.Normals.GetWorldNormals(0).ToArray());
        Assert.Equal(pose.Version, normals.PoseVersion);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(2, sample.Revision);
        Assert.NotSame(pose, sample.Pose);
        Assert.NotSame(normals, sample.Normals);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldNormals(0).Span[0]);
    }

    /// <summary>Explicit retention keeps cancellation, complete paired budgets and normal-policy admission intact.</summary>
    [Fact]
    public void CancellationAndCombinedBudgetsRemainEnforced()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<ArgumentNullException>(() =>
            SceneSampleEvaluator.CreateRetainingSourceGeometry(null!, cancellationToken: token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneSampleEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: canceled.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneSampleEvaluator.CreateRetainingSourceGeometry(source,
            minimumReciprocalCondition: double.NaN, cancellationToken: token));
        var evaluator = SceneSampleEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: token);
        Assert.Throws<InvalidOperationException>(() => evaluator.CreateWorkspace(0, 0, token));
        var sample = evaluator.CreateWorkspace(0, token);
        Assert.Throws<InvalidOperationException>(() => evaluator.CreateWorkspace(0, sample.BufferByteCount - 1, token));
        Assert.Equal(sample.BufferByteCount,
            evaluator.CreateWorkspace(0, sample.BufferByteCount, token).BufferByteCount);
        evaluator.EvaluateRest(sample, token);
        var pose = sample.Pose;
        var normals = sample.Normals;
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(sample, 0, 1, canceled.Token));
        Assert.Equal(1, sample.Revision);
        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(pose.Version, normals.PoseVersion);
    }

    /// <summary>Compares both complete components with an independent evaluator and hand-authored normal direction.</summary>
    /// <param name="expected">The ordinary geometry sample with no auxiliary declarations.</param>
    /// <param name="actual">The retained-source sample under test.</param>
    private static void AssertPair(SceneSampleWorkspace expected, SceneSampleWorkspace actual)
    {
        Assert.Equal(expected.Pose.GetWorldPositions(0).ToArray(), actual.Pose.GetWorldPositions(0).ToArray());
        Assert.Equal(expected.Normals.GetWorldNormals(0).ToArray(), actual.Normals.GetWorldNormals(0).ToArray());
        Assert.Equal(new[] { Vector3.UnitX, Vector3.UnitX, Vector3.UnitX },
            actual.Normals.GetWorldNormals(0).ToArray());
        Assert.Equal(SceneNormalStatus.Defined, actual.Normals.GetStatus(0));
        Assert.Equal(actual.Pose.Version, actual.Normals.PoseVersion);
        Assert.Same(actual.Pose.Instances, actual.Normals.Instances);
    }

    /// <summary>Creates bounded analytic geometry with padded opaque tuples and one deliberately overflowing scale clip.</summary>
    /// <param name="auxiliary">Whether independently indexed source topology and attributes remain attached.</param>
    /// <param name="sourceCoordinates">Whether original coordinate metadata is explicitly retained.</param>
    /// <returns>A lit three-vertex source with exact finite rest and ordinary animated samples.</returns>
    private static ModelDocument Fixture(bool auxiliary, bool sourceCoordinates = false)
    {
        var primitive = new ScenePrimitive("same",
        [
            new SceneVertex(new Vector3(2, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.Zero, Vector3.UnitX, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitX, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0)
        {
            Faces = auxiliary ? new SceneFaceList([3], [2, 1, 0]) : null,
            PointIndices = auxiliary ? new ScenePointIndices(5, [4, 0, 2]) : null,
            Attributes = auxiliary
                ?
                [
                    new SceneAttributeStream("raw", "source.byte", SceneAttributeDomain.Vertex,
                        SceneAttributeComponentType.UInt8, 1, 3, new byte[] { 1, 241, 2, 242, 3, 243 }, byteStride: 2)
                ]
                : []
        };
        return new ModelDocument("fixture", "sample", [new SceneDefinition("same", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("same", [primitive])],
            [
                SceneMaterial.FromSource("pending", new SceneMaterialSource(Vector4.One, false,
                    SceneLightingModel.Lambert,
                    requiredPreparation: new SceneMaterialPreparationRequirement("fixture.texture", "Decode source.")))
            ],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 3, 1])]),
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, float.MaxValue, 1, 1])])
            ],
            units: sourceCoordinates ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: sourceCoordinates
                ? new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ,
                    SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored, right: Vector3.UnitX)
                : null);
    }
}
