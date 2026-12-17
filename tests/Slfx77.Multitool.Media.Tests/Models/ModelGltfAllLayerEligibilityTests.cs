// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Distinguishes absent own bindings from genuine per-scene graph conflicts in serialized All output.</summary>
public sealed class ModelGltfAllLayerEligibilityTests
{
    /// <summary>Omitted joint displays do not conflict, while scenes, skin identities and animation remain exact.</summary>
    /// <param name="role">The role that permits or suppresses the display's own mesh.</param>
    /// <param name="purpose">The original purpose of the display primitive.</param>
    [Theory]
    [InlineData(SceneNodeRole.NoDraw, ScenePrimitivePurpose.Render)]
    [InlineData(SceneNodeRole.Collision, ScenePrimitivePurpose.Render)]
    [InlineData(SceneNodeRole.Helper, ScenePrimitivePurpose.Render)]
    [InlineData(SceneNodeRole.Marker, ScenePrimitivePurpose.Render)]
    [InlineData(null, ScenePrimitivePurpose.Collision)]
    [InlineData(SceneNodeRole.Transform, ScenePrimitivePurpose.Shadow)]
    [InlineData(SceneNodeRole.Joint, ScenePrimitivePurpose.NoDraw)]
    public async Task AllSerializesOnlyDrawableBindingsWithoutChangingSource(SceneNodeRole? role,
        ScenePrimitivePurpose purpose)
    {
        var source = Fixture(role, purpose);
        var original = Snapshot(source);
        var (graph, plan) = await Export(source);

        Assert.True(plan.IsSupported);
        Assert.Equal(6, graph.LogicalScenes.Count);
        Assert.Equal(1, graph.DefaultScene!.LogicalIndex);
        Assert.Equal([0, 1], Roots(graph, 0));
        Assert.Empty(Roots(graph, 1));
        Assert.Equal([0, 1], Roots(graph, 2));
        Assert.Empty(Roots(graph, 3));
        Assert.Equal([0, 1, 2], Roots(graph, 4));
        Assert.Empty(Roots(graph, 5));
        Assert.Null(graph.LogicalNodes[0].Mesh);
        Assert.NotNull(graph.LogicalNodes[1].Mesh);
        Assert.Same(graph.LogicalNodes[1].Mesh, graph.LogicalNodes[2].Mesh);
        Assert.Single(graph.LogicalMeshes);
        Assert.Single(graph.LogicalMaterials);
        Assert.Empty(graph.LogicalImages);
        Assert.Equal([-1, 0], plan.Draw.MeshMap);
        Assert.Equal([0, -1], plan.Draw.MaterialMap);
        Assert.Equal([-1], plan.Draw.ImageMap);
        var skin = Assert.Single(graph.LogicalSkins);
        Assert.Equal(0, Assert.Single(skin.Joints).LogicalIndex);
        Assert.Equal(0, skin.Skeleton!.LogicalIndex);
        Assert.Equal(Matrix4x4.Identity, Assert.Single(skin.InverseBindMatrices));
        Assert.Same(skin, graph.LogicalNodes[1].Skin);
        Assert.Same(skin, graph.LogicalNodes[2].Skin);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Single(animation.Channels);
        var keys = animation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler()
            .GetLinearKeys().ToArray();
        Assert.Equal([0f, 1f], keys.Select(key => key.Key));
        Assert.Equal([Vector3.Zero, Vector3.UnitX], keys.Select(key => key.Value));
        Assert.Equal(original, Snapshot(source));
        Assert.Equal(role, source.Nodes[0].Role);
        Assert.Equal(purpose, source.Meshes[0].Primitives[0].Purpose);
    }

    /// <summary>Actual Render bindings require independent choices instead of incorrectly sharing one mesh decision.</summary>
    /// <param name="role">Every ordinary source role remains drawable, including the legacy null default.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(SceneNodeRole.Transform)]
    [InlineData(SceneNodeRole.Joint)]
    public void ActualOwnMeshDifferencesRequireInstances(SceneNodeRole? role)
    {
        var plan = Layers(Fixture(role, ScenePrimitivePurpose.Render));
        Assert.True(plan.IsSupported);
        Assert.Equal(3, plan.InstanceChoices.Count);
        Assert.True(plan.InstanceChoices[0].Active[0]);
        Assert.True(plan.InstanceChoices[1].Active[0]);
        Assert.False(plan.InstanceChoices[2].Active[0]);
    }

    /// <summary>Suppressing the parent's own mesh never excuses a different retained child edge.</summary>
    [Fact]
    public void NoDrawParentDoesNotHideConflictingChildEdges()
    {
        var source = Fixture(SceneNodeRole.NoDraw, ScenePrimitivePurpose.Render);
        var nodes = source.Nodes.ToArray();
        nodes[0] = new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [2], 0)
            { Role = SceneNodeRole.NoDraw };
        source = Copy(source, nodes, scenes: [new SceneDefinition("same", [0, 1]), new SceneDefinition("same", [])]);
        var plan = Layers(source);
        Assert.True(plan.IsSupported);
        Assert.Equal(3, plan.InstanceChoices.Count);
        Assert.NotEqual(plan.InstanceChoices[1].Needed[2], plan.InstanceChoices[2].Needed[2]);
    }

    /// <summary>Invalid trailing declarations cannot disappear behind an early Render match or a suppressed role.</summary>
    /// <param name="fault">The malformed declaration after an otherwise valid source prefix.</param>
    [Theory]
    [InlineData("purpose-after-render")]
    [InlineData("unreferenced-purpose")]
    [InlineData("material-after-render")]
    [InlineData("suppressed-mesh-index")]
    [InlineData("role-without-mesh")]
    public void FullMetadataDomainsRemainValidated(string fault)
    {
        var source = Fixture(SceneNodeRole.NoDraw, ScenePrimitivePurpose.Render);
        var meshes = source.Meshes.ToList();
        var nodes = source.Nodes.ToArray();
        if (fault == "purpose-after-render")
        {
            meshes[0] = new SceneMesh("same", [Triangle(1), Triangle(1, (ScenePrimitivePurpose)999)]);
        }
        else if (fault == "unreferenced-purpose")
        {
            meshes.Add(new SceneMesh("same", [Triangle(1, (ScenePrimitivePurpose)999)]));
        }
        else if (fault == "material-after-render")
        {
            meshes[0] = new SceneMesh("same", [Triangle(1), Triangle(99, ScenePrimitivePurpose.Collision)]);
        }
        else if (fault == "suppressed-mesh-index")
        {
            nodes[0] = new SceneNode("same", Matrix4x4.Identity, meshIndex: 99) { Role = SceneNodeRole.NoDraw };
        }
        else
        {
            nodes[2] = new SceneNode("same", Matrix4x4.Identity) { Role = (SceneNodeRole)999 };
        }

        source = Copy(source, nodes, meshes);
        Assert.Throws<InvalidDataException>(() => Layers(source));
    }

    /// <summary>Eligibility never authorizes removal of a retained animated morph mesh.</summary>
    /// <param name="role">Role-suppressed and purpose-suppressed own meshes keep the same morph refusal.</param>
    [Theory]
    [InlineData(SceneNodeRole.NoDraw)]
    [InlineData(SceneNodeRole.Joint)]
    public void DisabledMorphTargetStillRefuses(SceneNodeRole role)
    {
        var source = Fixture(role, ScenePrimitivePurpose.Collision);
        var primitive = new ScenePrimitive("same", Triangle().Vertices, [0, 1, 2], 1,
                morphTargets: [new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])])
            { Purpose = ScenePrimitivePurpose.Collision };
        source = Copy(source, meshes: [new SceneMesh("same", [primitive]), source.Meshes[1]], animations:
            [new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var plan = Layers(source);
        Assert.False(plan.IsSupported);
        Assert.Contains("morph animation", plan.Limitation, StringComparison.Ordinal);
    }

    /// <summary>An always-active non-Render morph target still fails independent draw admission.</summary>
    [Fact]
    public void NonRenderMorphTargetDoesNotGainDrawableAdmission()
    {
        var source = Fixture(SceneNodeRole.Joint, ScenePrimitivePurpose.Collision);
        var primitive = new ScenePrimitive("same", Triangle().Vertices, [0, 1, 2], 1,
                morphTargets: [new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])])
            { Purpose = ScenePrimitivePurpose.Collision };
        source = Copy(source, meshes: [new SceneMesh("same", [primitive]), source.Meshes[1]], layers: [], animations:
            [new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var layers = Layers(source);
        Assert.True(layers.IsSupported);
        var draw = ModelGltfDrawSelection.Plan(source, layers, TestContext.Current.CancellationToken);
        Assert.False(draw.IsSupported);
        Assert.Contains(draw.Fidelity, row => row.ReasonCode == "draw.morph-target-suppressed");
    }

    /// <summary>A transform-only rigid palette dependency still refuses at the existing explicit lowering boundary.</summary>
    [Fact]
    public void RetainedRigidBindingIsNotConvertedToAnOrdinaryTransform()
    {
        var source = new ModelDocument("fixture", "rigid", [new SceneDefinition("same", [0, 3])],
            [
                new SceneNode("same", Matrix4x4.Identity, [1]) { Role = SceneNodeRole.Joint },
                new SceneNode("same", Matrix4x4.Identity, [2], 0)
                    { Role = SceneNodeRole.NoDraw, RigidSkinBinding = new SceneRigidSkinBinding(0, 0) },
                new SceneNode("same", Matrix4x4.Identity) { Role = SceneNodeRole.Joint },
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0)
            ],
            [new SceneMesh("same", [Triangle()]), new SceneMesh("same", [Triangle(skinned: true)])],
            skins: [new SceneSkin("same", [0, 2], [Matrix4x4.Identity, Matrix4x4.Identity], 0)],
            layerSets: [new SceneLayerSet("display", "same", [1], false, "opaque")]);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        var plan = Layers(source);
        Assert.True(plan.IsSupported);
        var exception = Assert.Throws<NotSupportedException>(() =>
            ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken));
        Assert.Contains("rigid palette mesh", exception.Message, StringComparison.Ordinal);
        Assert.NotNull(source.Nodes[1].RigidSkinBinding);
    }

    /// <summary>Pre-cancellation and existing scene expansion bounds remain admission failures.</summary>
    [Fact]
    public void CancellationAndSceneBudgetRemainEnforced()
    {
        var source = Fixture(SceneNodeRole.NoDraw, ScenePrimitivePurpose.Render);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfLayers.Plan(source, new ModelLayerSelection(ModelLayerSelectionMode.All), cancellation.Token));
        source = Copy(source,
            scenes: Enumerable.Range(0, 256).Select(_ => new SceneDefinition("same", [0, 1, 2])),
            layers: Enumerable.Range(0, 256).Select(index =>
                new SceneLayerSet("layer/" + index, "same", [0], false, "opaque")));
        var exception = Assert.Throws<InvalidDataException>(() => Layers(source));
        Assert.Contains("row budget", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A canceled publication cannot leave a GLB or a partial file after successful All admission.</summary>
    [Fact]
    public async Task CanceledPublicationDoesNotCreateOutput()
    {
        var writer = new ModelGlbWriter();
        var token = TestContext.Current.CancellationToken;
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var source = Fixture(SceneNodeRole.NoDraw, ScenePrimitivePurpose.Render);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment,
            new ModelConvertOptions(layers: new ModelLayerSelection(ModelLayerSelectionMode.All)), token));
        Assert.True(plan.IsSupported);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var directory = Directory.CreateTempSubdirectory("multitool-all-canceled-").FullName;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "choices.glb")), canceled.Token));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Builds a switched mesh-bearing palette joint plus a common draw and an independent alternative.</summary>
    private static ModelDocument Fixture(SceneNodeRole? role, ScenePrimitivePurpose purpose)
    {
        return new ModelDocument("fixture", "same",
            [new SceneDefinition("same", [0, 1, 2]), new SceneDefinition("same", [])],
            [
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
                    { Role = role },
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0)
            ],
            [new SceneMesh("same", [Triangle(1, purpose)]), new SceneMesh("same", [Triangle(0, skinned: true)])],
            [
                new SceneMaterial("same", Vector4.One),
                new SceneMaterial("same", Vector4.One, new SceneTextureBinding(0, 0))
            ],
            [new SceneImage("same", new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])])
            ],
            1, skins: [new SceneSkin("same", [0], [Matrix4x4.Identity], 0)],
            layerSets:
            [
                new SceneLayerSet("display", "same", [0], true, "opaque", "choice"),
                new SceneLayerSet("alternate", "same", [2], false, "opaque", "choice")
            ]);
    }

    /// <summary>Rebuilds only fixture collection domains while retaining all other fixture fields and identities.</summary>
    private static ModelDocument Copy(ModelDocument source, IEnumerable<SceneNode>? nodes = null,
        IEnumerable<SceneMesh>? meshes = null, IEnumerable<SceneDefinition>? scenes = null,
        IEnumerable<SceneLayerSet>? layers = null, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument(source.SourceFormat, source.Name, scenes ?? source.Scenes, nodes ?? source.Nodes,
            meshes ?? source.Meshes,
            source.Materials, source.Images, source.Samplers, animations ?? source.Animations, source.DefaultSceneIndex,
            skins: source.Skins, layerSets: layers ?? source.LayerSets);
    }

    /// <summary>Creates one declared-purpose triangle, with optional exact single-joint influence lanes.</summary>
    private static ScenePrimitive Triangle(int? material = null,
        ScenePrimitivePurpose purpose = ScenePrimitivePurpose.Render,
        bool skinned = false)
    {
        return new ScenePrimitive("same",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], material,
            skinInfluences: skinned ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null) { Purpose = purpose };
    }

    /// <summary>Plans the exact All policy without an output-owned declaration.</summary>
    private static ModelGltfLayerPlan Layers(ModelDocument source)
    {
        return ModelGltfLayers.Plan(source,
            new ModelLayerSelection(ModelLayerSelectionMode.All), TestContext.Current.CancellationToken);
    }

    /// <summary>Captures exact original source bytes to detect accidental source mutation during export.</summary>
    private static byte[] Snapshot(ModelDocument source)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, source, TestContext.Current.CancellationToken);
        return output.ToArray();
    }

    /// <summary>Reads the original root identities after coordinate lowering.</summary>
    private static int[] Roots(ModelRoot graph, int scene)
    {
        return graph.LogicalScenes[scene].VisualChildren
            .Select(node => node.Skin is not null && node.Mesh is not null
                ? node.LogicalIndex
                : Assert.Single(node.VisualChildren).LogicalIndex).ToArray();
    }

    /// <summary>Writes and independently reopens a real GLB through the public writer route.</summary>
    private static async Task<(ModelRoot Graph, ModelGlbPlan Plan)> Export(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment,
            new ModelConvertOptions(layers: new ModelLayerSelection(ModelLayerSelectionMode.All)), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-all-eligibility-").FullName;
        try
        {
            var path = Path.Combine(directory, "choices.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            return (ModelRoot.Load(path), plan);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
