// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks exact layer identity, static visibility, ancestor preservation, and unsupported shared hierarchy
///     variants.
/// </summary>
public sealed class ModelGltfLayerTests
{
    /// <summary>Defaults retain the base and enabled roots while explicit IDs ignore unrelated default-on layers.</summary>
    /// <param name="explicitSelection">Whether only the initially disabled alternative is requested.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultAndExplicitSelectionsPreserveBaseAndSource(bool explicitSelection)
    {
        var source = RootLayers();
        var selection = explicitSelection
            ? new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["B"])
            : new ModelLayerSelection();

        var plan = ModelGltfLayers.Plan(source, selection, TestContext.Current.CancellationToken);
        var result = ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        int[] firstRoots = explicitSelection ? [0, 2] : [0, 1];
        int[] secondRoots = explicitSelection ? [2] : [];
        Assert.Equal(firstRoots, result.Scenes[0].RootNodeIndices);
        Assert.Equal(secondRoots, result.Scenes[1].RootNodeIndices);
        Assert.Equal(1, result.DefaultSceneIndex);
        Assert.Equal([0, 1, 2], source.Scenes[0].RootNodeIndices);
        Assert.Equal(2, source.LayerSets.Count);
        Assert.Empty(result.LayerSets);
        Assert.Same(source, plan.Source);
        string[] expectedLayers = explicitSelection ? ["B"] : ["A"];
        Assert.Equal(expectedLayers, plan.Scenes[0].SelectedLayerIds);
        Assert.All(plan.Scenes, scene => Assert.Null(scene.LayerId));
        Assert.All(plan.Fidelity, row => Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome));
        SceneValidation.ValidateStructure(result, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Selected descendants retain exact transform ancestors while unrelated disabled descendants remain
    ///     disconnected.
    /// </summary>
    [Fact]
    public void NestedSelectionRetainsTransformOnlyAncestorsWithoutDrawingDisabledSiblings()
    {
        var ancestor = new SceneNode("duplicate",
            new SceneTrs(new Vector3(7, 8, 9), Quaternion.Identity, new Vector3(2, 3, 4)),
            [2, 3], 0, "{\"source\":1}") { Role = SceneNodeRole.Transform };
        SceneNode[] nodes =
        [
            new("root", Matrix4x4.Identity, [1, 4], 0), ancestor,
            new("duplicate", Matrix4x4.CreateTranslation(1, 2, 3), meshIndex: 0),
            new("duplicate", Matrix4x4.Identity, meshIndex: 0), new("base", Matrix4x4.Identity, meshIndex: 0)
        ];
        var source = Document(nodes, [new SceneDefinition("scene", [0])],
        [
            new SceneLayerSet("parent", "same", [1], false, "opaque"),
            new SceneLayerSet("child", "same", [2], true, "opaque")
        ]);

        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken);
        var result = ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal([1, 4], result.Nodes[0].Children);
        Assert.Equal([2], result.Nodes[1].Children);
        Assert.Null(result.Nodes[1].MeshIndex);
        Assert.Equal(ancestor.LocalTrs, result.Nodes[1].LocalTrs);
        Assert.Equal(ancestor.LocalTransform, result.Nodes[1].LocalTransform);
        Assert.Equal(ancestor.ExtrasJson, result.Nodes[1].ExtrasJson);
        Assert.Equal(ancestor.Role, result.Nodes[1].Role);
        Assert.Same(source.Nodes[2], result.Nodes[2]);
        Assert.Same(source.Nodes[3], result.Nodes[3]);
        Assert.DoesNotContain(3, Reachable(result, 0));
        Assert.Equal([2, 3], source.Nodes[1].Children);
        Assert.Equal(0, source.Nodes[1].MeshIndex);
        SceneValidation.ValidateStructure(result, TestContext.Current.CancellationToken);
    }

    /// <summary>A disabled member gates unlayered descendants until an explicit selected descendant exists.</summary>
    [Fact]
    public void DisabledSubtreeIsRemovedAtItsParentEdge()
    {
        var source = Document([
                new SceneNode("root", Matrix4x4.Identity, [1]), new SceneNode("off", Matrix4x4.Identity, [2], 0),
                new SceneNode("inherited off", Matrix4x4.Identity, meshIndex: 0)
            ], [new SceneDefinition("scene", [0])],
            [new SceneLayerSet("off", "off", [1], false, "opaque")]);
        var result = ModelGltfLayers.Apply(source,
            ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Nodes[0].Children);
        Assert.Equal([0], Reachable(result, 0));
        Assert.Same(source.Nodes[1], result.Nodes[1]);
        Assert.Same(source.Nodes[2], result.Nodes[2]);
        Assert.Equal([1], source.Nodes[0].Children);
        SceneValidation.ValidateStructure(result, TestContext.Current.CancellationToken);
    }

    /// <summary>Direct overlap uses any-selected inclusion and duplicate member occurrences do not multiply geometry.</summary>
    [Fact]
    public void OverlapUsesOrdinalMembershipWithoutDisabledVetoOrDuplication()
    {
        var source = Document(
            [new SceneNode("root", Matrix4x4.Identity, [1]), new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneDefinition("scene", [0])],
            [
                new SceneLayerSet("A", "same", [1, 1], true, "opaque"),
                new SceneLayerSet("B", "same", [1], false, "opaque")
            ]);
        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["B"]),
            TestContext.Current.CancellationToken);
        var result = ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken);

        Assert.Equal([1], result.Nodes[0].Children);
        Assert.Equal(2, result.Nodes.Count);
        Assert.Single(result.Meshes);
        Assert.Same(source.Meshes[0], result.Meshes[0]);
        Assert.Equal(["B"], plan.Scenes[0].SelectedLayerIds);
        Assert.Contains("any-selected", plan.Fidelity[0].Description, StringComparison.Ordinal);
    }

    /// <summary>All retains original scenes first, then exact sole-layer alternatives, with no duplicated nodes or meshes.</summary>
    [Fact]
    public void AllExportsDefaultAndIndividualRootAlternativesWithoutUnioningScenes()
    {
        var source = RootLayers();
        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(ModelLayerSelectionMode.All),
            TestContext.Current.CancellationToken);
        var result = ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal(6, result.Scenes.Count);
        Assert.Equal([0, 1], result.Scenes[0].RootNodeIndices);
        Assert.Empty(result.Scenes[1].RootNodeIndices);
        Assert.Equal([0, 1], result.Scenes[2].RootNodeIndices);
        Assert.Empty(result.Scenes[3].RootNodeIndices);
        Assert.Equal([0, 2], result.Scenes[4].RootNodeIndices);
        Assert.Equal([2], result.Scenes[5].RootNodeIndices);
        Assert.Equal(new[] { null, null, "A", "A", "B", "B" }, plan.Scenes.Select(scene => scene.LayerId));
        Assert.Equal([0, 1, 0, 1, 0, 1], plan.Scenes.Select(scene => scene.SourceSceneIndex));
        Assert.Equal(source.Nodes.Count, result.Nodes.Count);
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            Assert.Same(source.Nodes[index], result.Nodes[index]);
        }

        Assert.Same(source.Meshes[0], result.Meshes[0]);
        Assert.Equal(1, result.DefaultSceneIndex);
        SceneValidation.ValidateStructure(result, TestContext.Current.CancellationToken);
    }

    /// <summary>Conflicting internal alternatives retain their decisions beside a shared numerical preparation union.</summary>
    [Fact]
    public void AllInternalVariantsRetainIndependentInstanceDecisions()
    {
        var source = Document([
                new SceneNode("root", Matrix4x4.Identity, [1, 2]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ], [new SceneDefinition("scene", [0])],
            [
                new SceneLayerSet("A", "same", [1], true, "switch", "exclusive"),
                new SceneLayerSet("B", "same", [2], false, "switch", "exclusive")
            ]);
        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(ModelLayerSelectionMode.All),
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Null(plan.Limitation);
        Assert.Equal(ModelFidelityOutcome.Metadata, plan.Fidelity[0].Outcome);
        Assert.Equal(3, plan.InstanceChoices.Count);
        Assert.True(plan.InstanceChoices[1].Needed[1]);
        Assert.False(plan.InstanceChoices[1].Needed[2]);
        Assert.False(plan.InstanceChoices[2].Needed[1]);
        Assert.True(plan.InstanceChoices[2].Needed[2]);
        var prepared = ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken);
        Assert.Equal([1, 2], prepared.Nodes[0].Children);
        Assert.Equal([1, 2], source.Nodes[0].Children);
    }

    /// <summary>Unknown and wrong-case IDs are rejected independently of matching display labels.</summary>
    /// <param name="id">The unknown ordinal ID.</param>
    [Theory]
    [InlineData("a")]
    [InlineData("same")]
    public void LayerIdentityNeverUsesLabelsOrCaseFolding(string id)
    {
        Assert.Throws<ArgumentException>(() => ModelGltfLayers.Plan(RootLayers(),
            new ModelLayerSelection(ModelLayerSelectionMode.Explicit, [id]), TestContext.Current.CancellationToken));
    }

    /// <summary>Explicit alternatives in an exclusive group cannot be combined, even if their member lists overlap.</summary>
    [Fact]
    public void ExclusiveExplicitSelectionIsRejected()
    {
        var source = Document([new SceneNode("root", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneDefinition("scene", [0])],
            [
                new SceneLayerSet("A", "same", [0], true, "opaque", "group"),
                new SceneLayerSet("B", "same", [0], false, "opaque", "group")
            ]);

        Assert.Throws<ArgumentException>(() => ModelGltfLayers.Plan(source,
            new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["A", "B"]),
            TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Disabled joints retain their complete ancestry and animation target indices without drawing joint-attached
    ///     meshes.
    /// </summary>
    [Fact]
    public void SkinDependenciesAndTransformAnimationKeepOriginalIndices()
    {
        var skin = new SceneSkin("skin", [1], [Matrix4x4.Identity], 0);
        var skinned = new ScenePrimitive("skinned", Triangle().Vertices, [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        var animation = new SceneAnimation("move", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3])]);
        SceneNode[] nodes =
        [
            new("skeleton", Matrix4x4.Identity, [1]),
            new("joint", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
                { Role = SceneNodeRole.Joint },
            new("mesh", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0)
        ];
        var source = new ModelDocument("fixture", "skin", [new SceneDefinition("scene", [0, 2])], nodes,
                [new SceneMesh("rigid", [Triangle()]), new SceneMesh("skin", [skinned])], skins: [skin],
                animations: [animation],
                layerSets: [new SceneLayerSet("joint display", "same", [0], false, "opaque")],
                units: new SceneUnits(0.1, SceneValueProvenance.Authored), sourceBasis: SceneSourceBasis.Unknown)
            { SourceProvenance = new SceneSourceProvenance("models/skin.nif", new string('a', 64)) };

        var result = ModelGltfLayers.Apply(source,
            ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);

        Assert.Equal([0, 2], result.Scenes[0].RootNodeIndices);
        Assert.Equal([1], result.Nodes[0].Children);
        Assert.Null(result.Nodes[1].MeshIndex);
        Assert.Equal(SceneNodeRole.Joint, result.Nodes[1].Role);
        Assert.Same(skin, result.Skins[0]);
        Assert.Same(animation, result.Animations[0]);
        Assert.Equal(1, result.Animations[0].TransformTracks[0].NodeIndex);
        Assert.Equal([1], result.Skins[0].JointNodeIndices);
        Assert.Same(source.Units, result.Units);
        Assert.Same(source.SourceBasis, result.SourceBasis);
        Assert.Same(source.SourceProvenance, result.SourceProvenance);
        SceneValidation.ValidateStructure(result, TestContext.Current.CancellationToken);
    }

    /// <summary>A disabled ancestor with morph animation cannot lose its mesh while preserving a valid original target.</summary>
    [Fact]
    public void DisabledMorphAnimatedAncestorRequiresAnExplicitUnsupportedResult()
    {
        var primitive = new ScenePrimitive("morph", Triangle().Vertices, [0, 1, 2],
            morphTargets: [new SceneMorphTarget("target", Enumerable.Repeat(Vector3.UnitZ, 3))]);
        var source = new ModelDocument("fixture", "morph", [new SceneDefinition("scene", [0])],
            [new SceneNode("off", Matrix4x4.Identity, [1], 0), new SceneNode("on", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])],
            animations: [new SceneAnimation("morph", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])],
            layerSets:
            [
                new SceneLayerSet("off", "same", [0], false, "opaque"),
                new SceneLayerSet("on", "same", [1], true, "opaque")
            ]);
        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Contains("morph animation", plan.Limitation, StringComparison.Ordinal);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfLayers.Apply(source, plan, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Animations[0].MorphTracks[0].NodeIndex);
    }

    /// <summary>Exact source IDs and defaults remain in metadata and the original declarations remain in the plan.</summary>
    [Fact]
    public void MetadataRetainsExactIdsAndDefaultsWithoutUsingDisplayIdentity()
    {
        const string id = "Case/\"one\"\nsecond";
        var layer = new SceneLayerSet(id, "same", [0], false, "opaque", "group");
        var source = Document([new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneDefinition("same", [0])], [layer]);
        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(ModelLayerSelectionMode.Explicit, [id]),
            TestContext.Current.CancellationToken);
        var row = Assert.Single(plan.Fidelity, item => item.FeatureId == "layers/source/0");

        Assert.Equal(new SceneElementRef(SceneElementKind.Document), row.Target);
        const string prefix = "Source layer ID ";
        var end = row.Description.IndexOf("; defaultOn=", StringComparison.Ordinal);
        using var encodedId = JsonDocument.Parse(row.Description[prefix.Length..end]);
        Assert.Equal(id, encodedId.RootElement.GetString());
        Assert.Contains("defaultOn=false", row.Description, StringComparison.Ordinal);
        Assert.Equal([id], plan.Scenes[0].SelectedLayerIds);
        Assert.Same(layer, plan.Source.LayerSets[0]);
    }

    /// <summary>Plans cannot be applied to another document even when labels and collections appear identical.</summary>
    [Fact]
    public void PlanRequiresExactSourceObjectAndHonorsCancellation()
    {
        var source = RootLayers();
        var other = RootLayers();
        var plan = ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() =>
            ModelGltfLayers.Apply(other, plan, TestContext.Current.CancellationToken));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfLayers.Plan(source, new ModelLayerSelection(), cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => ModelGltfLayers.Apply(source, plan, cancellation.Token));
    }

    /// <summary>Invalid source hierarchy and exclusive defaults are rejected before static choices are produced.</summary>
    [Fact]
    public void MalformedSourceDeclarationsAreRejected()
    {
        var cycle = Document([new SceneNode("a", Matrix4x4.Identity, [1]), new SceneNode("b", Matrix4x4.Identity, [0])],
            [new SceneDefinition("scene", [0])], []);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfLayers.Plan(cycle, new ModelLayerSelection(), TestContext.Current.CancellationToken));
        var defaults = Document([new SceneNode("root", Matrix4x4.Identity)], [new SceneDefinition("scene", [0])],
        [
            new SceneLayerSet("A", "same", [0], true, "opaque", "group"),
            new SceneLayerSet("B", "same", [0], true, "opaque", "group")
        ]);
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfLayers.Plan(defaults, new ModelLayerSelection(), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates two original scenes with a base root, one enabled alternative and one disabled alternative.</summary>
    /// <returns>A source with duplicate labels and exact independent layer identities.</returns>
    private static ModelDocument RootLayers()
    {
        return Document(
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ],
            [
                new SceneDefinition("same", [0, 1, 2], "{\"ordinal\":0}"),
                new SceneDefinition("same", [2], "{\"ordinal\":1}")
            ],
            [new SceneLayerSet("A", "same", [1], true, "opaque"), new SceneLayerSet("B", "same", [2], false, "opaque")],
            1);
    }

    /// <summary>Builds a tiny scene around shared rigid geometry for hierarchy-only assertions.</summary>
    /// <param name="nodes">Original indexed nodes.</param>
    /// <param name="scenes">Original scene memberships.</param>
    /// <param name="layers">Declared ordinal layers.</param>
    /// <param name="defaultScene">The unchanged default scene index.</param>
    /// <returns>A source document with one reusable rigid mesh.</returns>
    private static ModelDocument Document(SceneNode[] nodes, SceneDefinition[] scenes, SceneLayerSet[] layers,
        int defaultScene = 0)
    {
        return new ModelDocument("fixture", "layers", scenes, nodes, [new SceneMesh("mesh", [Triangle()])],
            defaultSceneIndex: defaultScene,
            layerSets: layers);
    }

    /// <summary>Creates exact unit-normal triangle geometry without layer interpretation.</summary>
    /// <returns>One reusable primitive.</returns>
    private static ScenePrimitive Triangle()
    {
        return new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
    }

    /// <summary>Enumerates actual selected roots and children to detect leaked disabled subtrees.</summary>
    /// <param name="document">The derived source-indexed document.</param>
    /// <param name="scene">The exact scene index.</param>
    /// <returns>Reachable node indices in breadth-first order.</returns>
    private static List<int> Reachable(ModelDocument document, int scene)
    {
        var result = new List<int>(document.Scenes[scene].RootNodeIndices);
        for (var index = 0; index < result.Count; index++)
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            result.AddRange(document.Nodes[result[index]].Children);
        }

        return result;
    }
}
