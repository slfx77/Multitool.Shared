// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit auxiliary-geometry retention without weakening numerical pose admission.</summary>
public sealed class SceneSourceGeometryPoseTests
{
    private static readonly int[] ExpectedFaceCorners = [2, 1, 0];
    private static readonly int[] ExpectedTriangleIndices = [0, 1, 2];

    /// <summary>Source topology and padded tuples remain untouched while ordinary morph and TRS sampling still operate.</summary>
    /// <param name="sourceCoordinates">Whether declared source units and basis require explicit numerical admission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestAndAnimatedPosesRetainExactSourceGeometry(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(Primitive(), sourceCoordinates);
        var original = source.Meshes[0].Primitives[0];
        var bytes = original.Attributes.Select(stream => stream.CopyContent()).ToArray();
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateRetainingSourceMaterials(source, token));
        Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(source, true, token));
        if (sourceCoordinates)
        {
            Assert.Throws<InvalidDataException>(() =>
                ScenePoseEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: token));
        }

        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(source, sourceCoordinates, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var baseline = ScenePoseEvaluator.CreateRetainingSourceMaterials(Document(Primitive(false)), token);
        var reference = baseline.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        baseline.EvaluateRest(reference, token);
        Assert.Equal(reference.GetWorldPositions(0).ToArray(), pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(10.5f, 20, 30), pose.GetWorldPositions(0).Span[0]);
        evaluator.EvaluateClip(pose, 0, 2, token);
        baseline.EvaluateClip(reference, 0, 2, token);
        Assert.Equal(reference.GetWorldPositions(0).ToArray(), pose.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(18, 20, 30), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(reference.WorldMatrices.ToArray(), pose.WorldMatrices.ToArray());
        Assert.Same(source, evaluator.Document);
        Assert.Same(source, pose.Document);
        Assert.Same(original, evaluator.Document.Meshes[0].Primitives[0]);
        Assert.Same(original.Faces, pose.Document.Meshes[0].Primitives[0].Faces);
        Assert.Same(original.PointIndices, pose.Document.Meshes[0].Primitives[0].PointIndices);
        Assert.Same(original.Attributes, pose.Document.Meshes[0].Primitives[0].Attributes);
        Assert.Same(source.Materials[0].Source, evaluator.Document.Materials[0].Source);
        Assert.Same(source.Units, evaluator.Document.Units);
        Assert.Same(source.SourceBasis, evaluator.Document.SourceBasis);
        for (var index = 0; index < original.Attributes.Count; index++)
        {
            Assert.Same(original.Attributes[index], pose.Document.Meshes[0].Primitives[0].Attributes[index]);
            Assert.Equal(bytes[index], original.Attributes[index].CopyContent());
        }

        Assert.Equal(new byte[] { 11, 241, 22, 242, 33, 243 }, original.Attributes[0].CopyContent());
        Assert.Equal(ExpectedFaceCorners, original.Faces!.CornerIndices);
        Assert.Equal(ExpectedTriangleIndices, original.Indices);
        Assert.Throws<NotSupportedException>(() => SceneValidation.RequirePreparedMaterials(source, token));
    }

    /// <summary>Pose-based presentation and independent rest framing carry the exact auxiliary-geometry policy.</summary>
    /// <param name="sourceCoordinates">Whether source coordinate metadata must remain uninterpreted.</param>
    /// <param name="explicitBudget">Whether presentation uses the overload with an explicit storage budget.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PresentationAndRestBoundsRetainExplicitSourceGeometry(bool sourceCoordinates, bool explicitBudget)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(Primitive(), sourceCoordinates);
        var primitive = source.Meshes[0].Primitives[0];
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(source, sourceCoordinates, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = explicitBudget
            ? ScenePresentationWorkspace.CreateForPose(pose, ScenePresentationWorkspace.DefaultMaximumBytes, token)
            : ScenePresentationWorkspace.CreateForPose(pose, token);
        Assert.Same(source, presentation.Document);
        Assert.Same(primitive.Attributes, presentation.Document.Meshes[0].Primitives[0].Attributes);
        Assert.Same(primitive.Faces, presentation.Document.Meshes[0].Primitives[0].Faces);
        Assert.Same(primitive.PointIndices, presentation.Document.Meshes[0].Primitives[0].PointIndices);
        Assert.Same(source.Materials[0].Source, presentation.Document.Materials[0].Source);
        Assert.Same(source.Units, presentation.Document.Units);
        Assert.Same(source.SourceBasis, presentation.Document.SourceBasis);

        evaluator.EvaluateRest(pose, token);
        presentation.Update(pose, null, token);
        AssertMeasuredBounds(presentation.MeasurePreviewBounds(pose, token), new Vector3(10.5f, 20, 30),
            new Vector3(12.5f, 23, 30));
        evaluator.EvaluateClip(pose, 0, 2, token);
        presentation.Update(pose, null, token);
        AssertMeasuredBounds(presentation.MeasurePreviewBounds(pose, token), new Vector3(14, 20, 30),
            new Vector3(18, 23, 30));
        var poseVersion = pose.Version;
        var presentationVersion = presentation.Version;
        var positions = pose.GetWorldPositions(0).ToArray();
        AssertMeasuredBounds(presentation.MeasureRestPreviewBounds(pose.BufferByteCount, token),
            new Vector3(10.5f, 20, 30), new Vector3(12.5f, 23, 30));
        Assert.Same(pose, presentation.Pose);
        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(presentationVersion, presentation.Version);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Throws<NotSupportedException>(() => SceneValidation.RequirePreparedMaterials(source, token));

        var ordinaryMaterial = Document(Primitive(), sourceCoordinates, false);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(ordinaryMaterial, token));
        Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateInSourceCoordinates(ordinaryMaterial, token));
        Assert.Throws<InvalidDataException>(() => new ScenePresentationWorkspace(ordinaryMaterial, 0, token));
    }

    /// <summary>Carrying source geometry does not bypass presentation, rest-pose storage or cancellation guards.</summary>
    /// <param name="sourceCoordinates">Whether explicit source coordinates accompany geometry retention.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceGeometryPresentationPreservesCancellationAndBudgets(bool sourceCoordinates)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(Document(Primitive(), sourceCoordinates),
            sourceCoordinates, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePresentationWorkspace.CreateForPose(pose, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => ScenePresentationWorkspace.CreateForPose(pose,
            ScenePresentationWorkspace.DefaultMaximumBytes, canceled.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScenePresentationWorkspace.CreateForPose(pose, -1, token));
        Assert.Throws<InvalidOperationException>(() => ScenePresentationWorkspace.CreateForPose(pose, 0, token));

        var presentation = ScenePresentationWorkspace.CreateForPose(pose, token);
        Assert.Equal(presentation.BufferByteCount,
            ScenePresentationWorkspace.CreateForPose(pose, presentation.BufferByteCount, token).BufferByteCount);
        presentation.Update(pose, null, token);
        var poseVersion = pose.Version;
        var presentationVersion = presentation.Version;
        Assert.Throws<OperationCanceledException>(() => presentation.Update(pose, null, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => presentation.MeasurePreviewBounds(pose, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            presentation.MeasureRestPreviewBounds(pose.BufferByteCount, canceled.Token));
        Assert.Throws<InvalidOperationException>(() => presentation.MeasureRestPreviewBounds(0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => presentation.MeasureRestPreviewBounds(-1, token));
        Assert.Same(pose, presentation.Pose);
        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(presentationVersion, presentation.Version);
        AssertMeasuredBounds(presentation.MeasurePreviewBounds(pose, token), new Vector3(10.5f, 20, 30),
            new Vector3(12.5f, 23, 30));
    }

    /// <summary>Auxiliary retention still validates stream cardinality, sparse point mappings and both index domains.</summary>
    [Fact]
    public void MalformedSourceDomainsAreStillRejected()
    {
        ScenePrimitive[] invalid =
        [
            new("count", Vertices(), [0, 1, 2])
            {
                Attributes =
                [
                    new SceneAttributeStream("raw", "source.raw", SceneAttributeDomain.Vertex,
                        SceneAttributeComponentType.UInt8, 1, 2, new byte[2])
                ]
            },
            new("mapping", Vertices(), [0, 1, 2]) { PointIndices = new ScenePointIndices(3, [0, 1]) },
            new("alias", Vertices(), [0, 1, 2]) { PointIndices = new ScenePointIndices(3, [0, 0, 1]) },
            new("face", Vertices(), [0, 1, 2]) { Faces = new SceneFaceList([3], [0, 1, 3]) },
            new("triangle", Vertices(), [0, 1, 3]) { Faces = new SceneFaceList([3], [0, 1, 2]) },
            new("missing-point-domain", Vertices(), [0, 1, 2])
            {
                Attributes =
                [
                    new SceneAttributeStream("raw", "source.raw", SceneAttributeDomain.Point,
                        SceneAttributeComponentType.UInt8, 1, 3, new byte[3])
                ]
            }
        ];
        foreach (var primitive in invalid)
        {
            Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateRetainingSourceGeometry(
                Document(primitive), cancellationToken: TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Raw numerical values, absolute morphs and special skin binds are not admitted by retaining metadata.</summary>
    [Fact]
    public void OrdinaryPoseInterpretationGuardsRemainRequired()
    {
        var token = TestContext.Current.CancellationToken;
        var rawNormal = Vertices();
        rawNormal[0] = rawNormal[0] with { Normal = 2 * Vector3.UnitZ };
        var rawColor = Vertices();
        rawColor[0] = rawColor[0] with { Color = new Vector4(2, 1, 1, 1) };
        ScenePrimitive[] invalid =
        [
            new("normal", rawNormal, [0, 1, 2]),
            new("color", rawColor, [0, 1, 2]),
            new("absolute", Vertices(), [0, 1, 2], morphTargets:
                [new SceneMorphTarget("absolute", [], absolutePositions: [Vector3.Zero, Vector3.UnitX, Vector3.UnitY])])
        ];
        foreach (var primitive in invalid)
        {
            var source = Document(primitive);
            SceneValidation.ValidateStructure(source, token);
            Assert.Throws<InvalidDataException>(() =>
                ScenePoseEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: token));
        }

        var jointLocal = SkinDocument(SceneSkinBindMode.JointLocalIdentity);
        SceneValidation.ValidateStructure(jointLocal, token);
        Assert.Throws<InvalidDataException>(() =>
            ScenePoseEvaluator.CreateRetainingSourceGeometry(jointLocal, cancellationToken: token));
    }

    /// <summary>All five authored skin slots and relative morphs still contribute without metadata lowering or welding.</summary>
    [Fact]
    public void CompleteSkinAndRelativeMorphEvaluationRemainUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var source = SkinDocument(SceneSkinBindMode.InverseBind);
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(new Vector3(4.25f, 0, 0), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(new Vector3(5.25f, 0, 0), pose.GetWorldPositions(0).Span[1]);
        evaluator.EvaluateClip(pose, 0, 2, token);
        Assert.Equal(new Vector3(5, 0, 0), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(new Vector3(6, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(5, source.Meshes[0].Primitives[0].SkinInfluences!.InfluencesPerVertex);
        Assert.Same(source.Skins[0], evaluator.Document.Skins[0]);
        Assert.Same(source.Meshes[0].Primitives[0].Attributes,
            evaluator.Document.Meshes[0].Primitives[0].Attributes);
    }

    /// <summary>New admission observes cancellation and existing workspace budgets without changing an active pose.</summary>
    [Fact]
    public void CancellationAndBudgetsKeepExistingAdmissionAndPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(Primitive());
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<ArgumentNullException>(() =>
            ScenePoseEvaluator.CreateRetainingSourceGeometry(null!, cancellationToken: token));
        Assert.Throws<OperationCanceledException>(() =>
            ScenePoseEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: canceled.Token));
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(source, cancellationToken: token);
        Assert.Throws<InvalidOperationException>(() => evaluator.CreateWorkspace(0, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => evaluator.CreateWorkspace(1, token));
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var before = pose.GetWorldPositions(0).ToArray();
        var version = pose.Version;
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 2, canceled.Token));
        Assert.Equal(version, pose.Version);
        Assert.Equal(before, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(pose.BufferByteCount,
            evaluator.CreateWorkspace(0, pose.BufferByteCount, token).BufferByteCount);
    }

    /// <summary>Creates an ordinary triangle carrying independently indexed opaque source tuples and opposite face order.</summary>
    /// <param name="auxiliary">Whether the exact auxiliary declarations are retained.</param>
    /// <param name="influences">Optional complete vertex-major skin influences.</param>
    /// <returns>One relative-morph primitive with unchanged renderer-supplied triangles.</returns>
    private static ScenePrimitive Primitive(bool auxiliary = true, SceneSkinInfluences? influences = null)
    {
        return new ScenePrimitive("source", Vertices(), [0, 1, 2], 0,
            morphTargets: [new SceneMorphTarget("move", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX])],
            skinInfluences: influences)
        {
            Faces = auxiliary ? new SceneFaceList([3], [2, 1, 0]) : null,
            PointIndices = auxiliary ? new ScenePointIndices(5, [4, 1, 3]) : null,
            Attributes = auxiliary
                ?
                [
                    new SceneAttributeStream("same", "raw.vertex", SceneAttributeDomain.Vertex,
                        SceneAttributeComponentType.UInt8, 1, 3, new byte[] { 11, 241, 22, 242, 33, 243 },
                        byteStride: 2),
                    new SceneAttributeStream("same", "raw.point", SceneAttributeDomain.Point,
                        SceneAttributeComponentType.UInt8, 1, 5, new byte[5]),
                    new SceneAttributeStream("same", "raw.face", SceneAttributeDomain.Face,
                        SceneAttributeComponentType.UInt8, 1, 1, new byte[] { 7 }),
                    new SceneAttributeStream("same", "raw.corner", SceneAttributeDomain.FaceCorner,
                        SceneAttributeComponentType.UInt8, 1, 3, new byte[] { 9, 8, 7 })
                ]
                : []
        };
    }

    /// <summary>Creates exact dyadic morph/TRS values and an explicitly unresolved source material.</summary>
    /// <param name="primitive">The immutable primitive retained by the document.</param>
    /// <param name="sourceCoordinates">Whether source coordinate metadata remains uninterpreted.</param>
    /// <param name="sourceMaterial">Whether the material retains an explicitly unresolved source preparation requirement.</param>
    /// <returns>A tiny animated source with known rest and endpoint coordinates.</returns>
    private static ModelDocument Document(ScenePrimitive primitive, bool sourceCoordinates = false,
        bool sourceMaterial = true)
    {
        return new ModelDocument("fixture", "auxiliary", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0)
            ],
            [new SceneMesh("same", [primitive], morphWeights: primitive.MorphTargets.Count == 0 ? null : [.25f])],
            [
                sourceMaterial
                    ? SceneMaterial.FromSource("pending", new SceneMaterialSource(Vector4.One, true,
                        SceneLightingModel.Lambert,
                        requiredPreparation: new SceneMaterialPreparationRequirement("fixture.texture",
                            "Decode source.")))
                    : new SceneMaterial("ordinary", Vector4.One)
            ],
            animations:
            [
                new SceneAnimation("same", primitive.MorphTargets.Count == 0
                        ? []
                        : [new SceneMorphTrack(0, 1, [0, 2], [0, 1])], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 2], [2, 3, 4, 4, 3, 4])])
            ],
            units: sourceCoordinates ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: sourceCoordinates
                ? new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ,
                    SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored, right: Vector3.UnitX)
                : null);
    }

    /// <summary>Compares independently authored exact bounds after presentation or independent rest sampling.</summary>
    /// <param name="bounds">The measured indexed geometry, which must not be absent.</param>
    /// <param name="minimum">Expected world-space minimum.</param>
    /// <param name="maximum">Expected world-space maximum.</param>
    private static void AssertMeasuredBounds(Bounds3? bounds, Vector3 minimum, Vector3 maximum)
    {
        Assert.NotNull(bounds);
        Assert.Equal(minimum, bounds.Minimum);
        Assert.Equal(maximum, bounds.Maximum);
    }

    /// <summary>Retains five distinct translated joints under one root with ordinary or explicitly special binds.</summary>
    /// <param name="bindMode">The exact bind interpretation subjected to ordinary pose admission.</param>
    /// <returns>A skinned morph source whose expected joint contribution is exactly four units on X.</returns>
    private static ModelDocument SkinDocument(SceneSkinBindMode bindMode)
    {
        var primitive = Primitive(influences: Influences([0, 1, 2, 3, 4], [.125f, .25f, .125f, .25f, .25f]));
        return new ModelDocument("fixture", "skin", [new SceneDefinition("same", [0, 6])],
            [
                new SceneNode("same", Matrix4x4.Identity, [1, 2, 3, 4, 5]),
                new SceneNode("same", Matrix4x4.CreateTranslation(2, 0, 0)),
                new SceneNode("same", Matrix4x4.CreateTranslation(6, 0, 0)),
                new SceneNode("same", Matrix4x4.CreateTranslation(2, 0, 0)),
                new SceneNode("same", Matrix4x4.CreateTranslation(6, 0, 0)),
                new SceneNode("same", Matrix4x4.CreateTranslation(2, 0, 0)),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("same", [primitive], morphWeights: [.25f])],
            [new SceneMaterial("same", Vector4.One)],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(6, 1, [0, 2], [0, 1])])],
            skins:
            [
                new SceneSkin("same", [1, 2, 3, 4, 5],
                    [
                        Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity,
                        Matrix4x4.Identity
                    ], 0)
                    { BindMode = bindMode }
            ]);
    }
}
