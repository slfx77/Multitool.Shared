// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks exact coordinate parents, scene membership, skin world points, and camera-independent source state.</summary>
public sealed class ModelGltfCoordinatesTests
{
    /// <summary>The mandated NIF conversion is an exact signed permutation and cannot pass with rotation omitted.</summary>
    /// <param name="normalizedByReader">Whether normalization provenance accompanies the still-declared Z-up axes.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NifPointReceivesExactNegativeQuarterTurn(bool normalizedByReader)
    {
        var basis = new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
            normalizedByReader, SceneValueProvenance.Authored, "NIF axes");
        var document = Document(basis: basis);
        var plan = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(),
            TestContext.Current.CancellationToken);
        var point = new Vector3(2, 3, 5);

        Assert.True(plan.IsSupported);
        Assert.True(plan.BasisEstablished);
        Assert.Equal(new Vector3(2, 5, -3), Vector3.Transform(point, plan.RootTransform));
        Assert.NotEqual(new Vector3(2, 5, -3), point);
        Assert.Equal(Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitZ, plan.RootTransform));
        Assert.Equal(ModelFidelityOutcome.Exact,
            plan.Fidelity.Single(row => row.FeatureId == "coordinates/basis").Outcome);
    }

    /// <summary>Already normalized Y-up coordinates keep their heading and receive no second reflection.</summary>
    [Fact]
    public void NormalizedYUpRemainsUnchanged()
    {
        var basis = new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
            true, SceneValueProvenance.Authored, "reader-applied reflection");
        var plan = ModelGltfCoordinates.Plan(Document(basis: basis), new ModelConvertOptions(),
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal(Matrix4x4.Identity, plan.RootTransform);
        Assert.Same(basis, plan.SourceBasis);
    }

    /// <summary>Every unit cardinal up axis maps exactly to Y without introducing a reflection for a right-handed source.</summary>
    [Fact]
    public void AllCardinalUpAxesUseExactOrthogonalTransforms()
    {
        Vector3[] axes = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var up in axes)
        {
            var forward = Math.Abs(up.Z) == 1 ? Vector3.UnitY : Vector3.UnitZ;
            var basis = new SceneSourceBasis(up, forward, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored);
            var plan = ModelGltfCoordinates.Plan(Document(basis: basis), new ModelConvertOptions(),
                TestContext.Current.CancellationToken);

            Assert.True(plan.IsSupported);
            Assert.Equal(Vector3.UnitY, Vector3.TransformNormal(up, plan.RootTransform));
            Assert.Equal(1, plan.RootTransform.GetDeterminant());
            Assert.Equal(Matrix4x4.Identity, plan.RootTransform * Matrix4x4.Transpose(plan.RootTransform));
        }
    }

    /// <summary>A declared left-handed domain receives the explicitly recorded forward-axis reflection.</summary>
    [Fact]
    public void LeftHandedReflectionIsExplicitConvertedEvidence()
    {
        var basis = new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.LeftHanded,
            provenance: SceneValueProvenance.Authored, right: Vector3.UnitX);
        var plan = ModelGltfCoordinates.Plan(Document(basis: basis), new ModelConvertOptions(),
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal(new Vector3(1, 2, -3), Vector3.Transform(new Vector3(1, 2, 3), plan.RootTransform));
        Assert.Equal(-1, plan.RootTransform.GetDeterminant());
        var row = plan.Fidelity.Single(item => item.FeatureId == "coordinates/basis");
        Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
        Assert.Contains("writer convention", row.Description, StringComparison.Ordinal);
        Assert.Contains("reader parity", row.Description, StringComparison.Ordinal);
    }

    /// <summary>Unknown units and axes retain arithmetic fallbacks without claiming verified meters or exact orientation.</summary>
    [Fact]
    public void UnknownDeclarationsRemainExplicitAssumptions()
    {
        var document = new ModelDocument("fixture", "unknown", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], [], units: SceneUnits.Unknown,
            sourceBasis: SceneSourceBasis.Unknown);
        var plan = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(scale: 2),
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.False(plan.UnitsEstablished);
        Assert.False(plan.BasisEstablished);
        Assert.Equal(2, plan.RequestedFactor);
        Assert.Equal(Matrix4x4.CreateScale(2), plan.RootTransform);
        Assert.All(plan.Fidelity, row => Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome));
        Assert.All(plan.Fidelity, row => Assert.Contains("Unknown", row.Description, StringComparison.Ordinal));
        Assert.Same(SceneUnits.Unknown, plan.SourceUnits);
    }

    /// <summary>The requested double scale and actual float32 coefficient remain distinct evidence.</summary>
    [Fact]
    public void ScaleRecordsDoubleRequestAndFloat32Storage()
    {
        var source = Document(new SceneUnits(0.1, SceneValueProvenance.Authored));
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(scale: 3),
            TestContext.Current.CancellationToken);

        Assert.Equal(0.1 * 3, plan.RequestedFactor);
        Assert.Equal((float)(0.1 * 3), plan.RoundedFactor);
        Assert.NotEqual(plan.RequestedFactor, plan.RoundedFactor!.Value);
        Assert.Equal(plan.RoundedFactor, plan.RootTransform.M11);
        Assert.Equal(ModelFidelityOutcome.Converted, plan.Fidelity[0].Outcome);
    }

    /// <summary>Unrepresentable positive scales cannot silently become zero or identity during application.</summary>
    /// <param name="factor">A valid double scale outside positive finite float32 range.</param>
    [Theory]
    [InlineData(double.Epsilon)]
    [InlineData(double.MaxValue)]
    public void UnrepresentableScaleFailsExplicitly(double factor)
    {
        var document = Document(new SceneUnits(factor, SceneValueProvenance.Authored));
        var plan = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(),
            TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Equal("coordinates.scale-unrepresentable", plan.LimitationCode);
        Assert.Null(plan.RoundedFactor);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCoordinates.Apply(document, plan, TestContext.Current.CancellationToken));
    }

    /// <summary>Skewed or scaled declared axes produce a visible limitation rather than guessed normalized coordinates.</summary>
    /// <param name="scaled">Whether the unsupported declaration has a scaled cardinal axis rather than skew.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsupportedBasisNeverSilentlyAppliesIdentity(bool scaled)
    {
        var basis = new SceneSourceBasis(scaled ? 2 * Vector3.UnitY : Vector3.UnitY,
            scaled ? Vector3.UnitZ : new Vector3(1, 1, 0), SceneHandedness.RightHanded,
            provenance: SceneValueProvenance.Authored);
        var document = Document(basis: basis);
        var plan = ModelGltfCoordinates.Plan(document, new ModelConvertOptions(),
            TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Equal("coordinates.basis-not-orthogonal-cardinal", plan.LimitationCode);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCoordinates.Apply(document, plan, TestContext.Current.CancellationToken));
    }

    /// <summary>Shared roots reuse one wrapper while distinct and empty scenes retain their exact contents and ordering.</summary>
    [Fact]
    public void SceneMembershipAndOriginalIndicesRemainExact()
    {
        SceneNode[] nodes =
        [
            new("first", Matrix4x4.Identity, [1]), new("child", Matrix4x4.Identity),
            new("second", Matrix4x4.Identity)
        ];
        var source = new ModelDocument("fixture", "scenes",
            [
                new SceneDefinition("first scene", [0], "{\"id\":1}"), new SceneDefinition("second scene", [2, 0]),
                new SceneDefinition("empty", [])
            ], nodes, [],
            defaultSceneIndex: 1, units: new SceneUnits(0.5, SceneValueProvenance.Authored), sourceBasis: YUp());
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(scale: 4),
            TestContext.Current.CancellationToken);
        var converted = ModelGltfCoordinates.Apply(source, plan, TestContext.Current.CancellationToken);

        Assert.Equal(5, converted.Nodes.Count);
        for (var index = 0; index < nodes.Length; index++)
        {
            Assert.Same(nodes[index], converted.Nodes[index]);
        }

        Assert.Equal([3], converted.Scenes[0].RootNodeIndices);
        Assert.Equal([4, 3], converted.Scenes[1].RootNodeIndices);
        Assert.Empty(converted.Scenes[2].RootNodeIndices);
        Assert.Equal([0], converted.Nodes[3].Children);
        Assert.Equal([2], converted.Nodes[4].Children);
        Assert.Equal("{\"id\":1}", converted.Scenes[0].ExtrasJson);
        Assert.Equal(1, converted.DefaultSceneIndex);
        Assert.Null(converted.Units);
        Assert.Null(converted.SourceBasis);
        SceneValidation.ValidateStructure(converted, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Existing serialized skin evaluation receives coordinates once through joints while rigid mesh children retain
    ///     transforms.
    /// </summary>
    [Fact]
    public void SerializedSkinAndRigidChildReceiveOneCoordinateTransform()
    {
        var skin = new SceneSkin("skin", [1], [Matrix4x4.Identity], 0);
        var primitive = Triangle(new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        var animation = new SceneAnimation("joint motion", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 2, 0, 0, 4, 0])]);
        SceneNode[] nodes =
        [
            new("skeleton", Matrix4x4.CreateTranslation(0, 0, 10), [1]),
            new("joint", new SceneTrs(new Vector3(0, 2, 0), Quaternion.Identity, Vector3.One)),
            new("mesh", Matrix4x4.CreateTranslation(100, 0, 0), [3], 0, skinIndex: 0),
            new("rigid child", Matrix4x4.CreateTranslation(0, 3, 0))
        ];
        var source = new ModelDocument("fixture", "skin", [new SceneDefinition("scene", [0, 2])], nodes,
            [new SceneMesh("mesh", [primitive])], skins: [skin], animations: [animation],
            units: new SceneUnits(0.5, SceneValueProvenance.Authored), sourceBasis:
            new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(scale: 4),
            TestContext.Current.CancellationToken);
        var converted = ModelGltfCoordinates.Apply(source, plan, TestContext.Current.CancellationToken);
        var model = RoundTrip(converted);

        Assert.Same(skin, converted.Skins[0]);
        Assert.Same(animation, converted.Animations[0]);
        Assert.Equal(1, converted.Animations[0].TransformTracks[0].NodeIndex);
        Assert.Equal(1, Assert.Single(model.LogicalSkins[0].Joints).LogicalIndex);
        Assert.Equal(0, model.LogicalSkins[0].Skeleton!.LogicalIndex);
        var position = model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("POSITION").AsVector3Array()[0];
        var world = Vector3.Transform(position, model.LogicalSkins[0].InverseBindMatrices[0] *
                                                model.LogicalSkins[0].Joints[0].WorldMatrix);
        Assert.Equal(new Vector3(2, 20, -4), world);
        Assert.Equal(new Vector3(200, 0, -6), model.LogicalNodes[3].WorldMatrix.Translation);
        Assert.Same(model.LogicalNodes[2], model.LogicalNodes[3].VisualParent);
        Assert.Equal(Matrix4x4.CreateTranslation(100, 0, 0), model.LogicalNodes[2].LocalMatrix);
    }

    /// <summary>Scaling source sky geometry leaves the camera translation outside the coordinate conversion.</summary>
    [Fact]
    public void SkyCameraTranslationIsNeitherBakedNorScaled()
    {
        var presentation = new SceneNodePresentation(true);
        var sky = new SceneNode("sky", Matrix4x4.CreateTranslation(3, 4, 5), meshIndex: 0, presentation: presentation);
        var source = new ModelDocument("fixture", "sky", [new SceneDefinition("scene", [0])], [sky],
            [new SceneMesh("mesh", [Triangle()])],
            units: new SceneUnits(0.5, SceneValueProvenance.Authored), sourceBasis: YUp());
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(scale: 4),
            TestContext.Current.CancellationToken);
        var converted = ModelGltfCoordinates.Apply(source, plan, TestContext.Current.CancellationToken);
        var evaluator = new ScenePoseEvaluator(converted, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var workspace = new ScenePresentationWorkspace(converted, 0, TestContext.Current.CancellationToken);
        var camera = new CameraFrame(new CameraPose(new Vector3(100, 200, 300), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(10, 0.1f, 1000), 1);
        workspace.Update(pose, camera, TestContext.Current.CancellationToken);

        Assert.Same(sky, converted.Nodes[0]);
        Assert.Same(presentation, converted.Nodes[0].Presentation);
        Assert.Equal(Vector3.Zero, converted.Nodes[1].LocalTransform.Translation);
        Assert.Equal(new Vector3(106, 208, 310), workspace.GetWorldTransform(0).Translation);
        Assert.Equal(camera.Pose.Position, workspace.GetWorldCorrection(0).Translation);
        Assert.Equal(new Vector3(3, 4, 5), source.Nodes[0].LocalTransform.Translation);
    }

    /// <summary>Parented scene roots and disconnected cycles fail before any source graph can be flattened or published.</summary>
    /// <param name="cycle">Whether to supply a cycle instead of a parented scene root.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidRootAncestryFailsInsteadOfFlattening(bool cycle)
    {
        SceneNode[] nodes =
        [
            new("parent", Matrix4x4.Identity, [1]),
            new("child", Matrix4x4.Identity, cycle ? [0] : [])
        ];
        var source = new ModelDocument("fixture", "invalid", [new SceneDefinition("scene", cycle ? [] : [1])], nodes,
            [],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: YUp());
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(), TestContext.Current.CancellationToken);

        Assert.Throws<InvalidDataException>(() =>
            ModelGltfCoordinates.Apply(source, plan, TestContext.Current.CancellationToken));
        Assert.Equal(2, source.Nodes.Count);
        Assert.Equal([1], source.Nodes[0].Children);
    }

    /// <summary>Cancellation and source-declaration mismatches cannot publish a derived graph from the wrong coordinate plan.</summary>
    [Fact]
    public void CancellationAndMetadataMismatchPreventApplication()
    {
        var source = Document();
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(), TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfCoordinates.Plan(source, new ModelConvertOptions(), cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfCoordinates.Apply(source, plan, cancellation.Token));
        Assert.Throws<ArgumentException>(() =>
            ModelGltfCoordinates.Apply(Document(), plan, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a minimal source graph with explicit established units and a caller-selected cardinal basis.</summary>
    /// <param name="units">Optional replacement source units.</param>
    /// <param name="basis">Optional replacement source axes.</param>
    /// <returns>A one-root immutable source model.</returns>
    private static ModelDocument Document(SceneUnits? units = null, SceneSourceBasis? basis = null)
    {
        return new ModelDocument("fixture", "coordinates", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], [],
            units: units ?? new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: basis ?? YUp());
    }

    /// <summary>Declares the existing exact right-handed Y-up coordinate convention.</summary>
    /// <returns>Fresh immutable authored axis metadata.</returns>
    private static SceneSourceBasis YUp()
    {
        return new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
            provenance: SceneValueProvenance.Authored);
    }

    /// <summary>Creates one nondegenerate triangle with an optional complete authored skin influence buffer.</summary>
    /// <param name="influences">Optional one-joint weights used by the skin fixture.</param>
    /// <returns>Three exact source vertices with portable normal and color values.</returns>
    private static ScenePrimitive Triangle(SceneSkinInfluences? influences = null)
    {
        return new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ], [0, 1, 2], skinInfluences: influences);
    }

    /// <summary>Identity skinned roots stay direct only when no coordinate parent is required.</summary>
    [Theory]
    [InlineData(true, 1, false)]
    [InlineData(false, 1, true)]
    [InlineData(true, 2, true)]
    public void KeepsIdentitySkinRootWhenCoordinatesPermit(bool omitParents, double scale, bool expectWrapper)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "skin",
            [new SceneDefinition("main", [0, 1]), new SceneDefinition("alternate", [1, 0])],
            [new SceneNode("joint", Matrix4x4.Identity),
                new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("mesh", [Triangle(new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]))])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        var plan = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(scale: scale), token);
        var converted = ModelGltfCoordinates.Apply(source, plan, omitParents, token);
        var graph = RoundTrip(converted);
        var root = expectWrapper ? 3 : 1;

        Assert.Equal(expectWrapper ? 4 : 3, graph.LogicalNodes.Count);
        Assert.Equal(new[] { 2, root }, graph.LogicalScenes[0].VisualChildren.Select(node => node.LogicalIndex));
        Assert.Equal(new[] { root, 2 }, graph.LogicalScenes[1].VisualChildren.Select(node => node.LogicalIndex));
        Assert.Equal(expectWrapper ? 3 : (int?)null, graph.LogicalNodes[1].VisualParent?.LogicalIndex);
        Assert.Same(source.Skins[0], converted.Skins[0]);
        Assert.Equal(0, Assert.Single(graph.LogicalSkins[0].Joints).LogicalIndex);
    }

    /// <summary>Exercises the existing public builder and real GLB parser without creating a file or launching a process.</summary>
    /// <param name="document">The coordinate-converted legacy-compatible document.</param>
    /// <returns>The parsed output hierarchy, skin palettes, and accessors.</returns>
    private static ModelRoot RoundTrip(ModelDocument document)
    {
        return ModelRoot.ParseGLB(GltfExporter.Encode(
            SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken));
    }
}
