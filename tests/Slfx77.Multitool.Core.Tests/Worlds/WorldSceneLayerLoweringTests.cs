// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Checks the world view's layer policy: every set is drawn, an exclusive group resolves to its default-on
///     alternative, the lowered document declares no set, and the native stack's own validation admits it.
/// </summary>
public sealed class WorldSceneLayerLoweringTests
{
    private const string LegacyRefusal =
        "Source layer sets require explicit model-writer lowering before legacy scene interpretation.";

    private const string MultipleDefaultRefusal = "An exclusive layer group cannot have multiple default-on sets.";

    private const int Body = 1;
    private const int Ground = 2;
    private const int Editor = 3;
    private const int Lod0 = 4;
    private const int Lod1 = 5;
    private const int Day = 6;
    private const int Night = 7;
    private const int SkinA = 8;
    private const int SkinB = 9;
    private const int Veiled = 10;
    private const int Shared = 11;
    private const int Quiet = 12;

    private static readonly string[] SetIds =
        ["scene.terrain", "scene.editor", "lod:0", "lod:1", "time:day", "time:night", "skin:0", "skin:1"];

    private static readonly bool[] SetDrawn = [true, true, true, false, true, true, false, false];
    private static readonly bool[] SetDefaults = [false, true, true, false, true, true, false, false];
    private static readonly int[] SetMembers = [3, 1, 1, 2, 1, 1, 1, 1];
    private static readonly string?[] SetGroups = [null, null, "lod", "lod", "time", "time", "skin", "skin"];
    private static readonly string[] TimeGroup = ["time"];
    private static readonly string[] SkinGroup = ["skin"];
    private static readonly int[] VisibleNodes = [0, Body, Ground, Editor, Lod0, Day, Night, Shared];
    private static readonly int[] HiddenNodes = [Lod1, SkinA, SkinB, Veiled, Quiet];
    private static readonly int[] CopiedNodes = [Lod1, SkinA, SkinB, Quiet];
    private static readonly int[] Children = [Quiet];
    private static readonly bool[] ViewerDrawn = [true, false, false, false, true, true, false, false];
    private static readonly bool[] ViewerHidden = [false, true, true, false, false, false, false, false];

    /// <summary>
    ///     Every set without a group is drawn, default-on or not; a group draws its default-on alternative, all of them
    ///     when several are default-on (recorded), none when none is (recorded); a node in a drawn and a hidden set is
    ///     drawn; a hidden member and every node under it keep their nodes and lose their visibility and geometry; the
    ///     rest of the document is shared.
    /// </summary>
    [Fact]
    public void WorldPolicyDrawsEverySetAndResolvesExclusiveGroups()
    {
        var source = Fixture();
        var lowering = WorldSceneLayerLowering.Lower(source, "block", TestContext.Current.CancellationToken);

        Assert.True(lowering.IsLowered);
        Assert.Same(source, lowering.Source);
        Assert.NotSame(source, lowering.Document);
        Assert.Equal("block", lowering.ModelKey);
        Assert.Empty(lowering.Document.LayerSets);
        Assert.Equal(8, lowering.SetCount);
        Assert.Equal(5, lowering.DrawnSetCount);
        Assert.Equal(3, lowering.HiddenSetCount);
        // lod1, skin0 and skin1, plus quiet under skin0: a hidden member suppresses its subtree.
        Assert.Equal(4, lowering.HiddenNodeCount);
        Assert.Equal(TimeGroup, lowering.MultipleDefaultGroups);
        Assert.Equal(SkinGroup, lowering.UndecidedGroups);
        Assert.Equal(SetIds, lowering.Sets.Select(static set => set.Id));
        Assert.Equal(SetDrawn, lowering.Sets.Select(static set => set.IsDrawn));
        Assert.Equal(SetDefaults, lowering.Sets.Select(static set => set.DefaultOn));
        Assert.Equal(SetMembers, lowering.Sets.Select(static set => set.MemberCount));
        Assert.Equal(SetGroups, lowering.Sets.Select(static set => set.ExclusiveGroup));
        Assert.All(lowering.Sets, static set => Assert.Equal("fixture.layer", set.SourceKind));
        Assert.Equal("Terrain", lowering.Sets[0].Label);

        var nodes = lowering.Document.Nodes;
        Assert.Equal(source.Nodes.Count, nodes.Count);
        Assert.All(VisibleNodes, node => Assert.True(nodes[node].Visible, "node " + node));
        Assert.All(HiddenNodes, node => Assert.False(nodes[node].Visible, "node " + node));
        // Only the suppressed nodes are copies; every other node, hidden by its reader or drawn, is shared.
        for (var node = 0; node < nodes.Count; node++)
        {
            if (CopiedNodes.Contains(node))
            {
                Assert.NotSame(source.Nodes[node], nodes[node]);
            }
            else
            {
                Assert.Same(source.Nodes[node], nodes[node]);
            }
        }

        Assert.Equal("lod1", nodes[Lod1].Name);
        Assert.Null(nodes[Lod1].MeshIndex);
        Assert.Null(nodes[Quiet].MeshIndex);
        Assert.Equal(0, nodes[Veiled].MeshIndex);
        Assert.Equal(0, nodes[Shared].MeshIndex);
        Assert.Equal(Children, nodes[SkinA].Children);
        Assert.Same(source.Meshes[0], lowering.Document.Meshes[0]);
        Assert.Same(source.Materials[0], lowering.Document.Materials[0]);
        Assert.Equal(source.Scenes[0].RootNodeIndices, lowering.Document.Scenes[0].RootNodeIndices);
        Assert.Equal(source.Name, lowering.Document.Name);
        Assert.Equal(source.SourceIdentity, lowering.Document.SourceIdentity);
        Assert.Same(source.Units, lowering.Document.Units);
    }

    /// <summary>
    ///     The validation the native world path runs (source coordinates kept) admits layer sets but checks them, so it
    ///     refuses the source's exclusive group with two default-on alternatives, which only the world policy decides;
    ///     legacy validation refuses any layer set. Both admit the lowered document, which also needs a presentation
    ///     owner for its hidden rest nodes.
    /// </summary>
    [Fact]
    public void LoweredDocumentPassesTheValidationTheSourceFails()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture();
        var refusal =
            Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(source, token));
        Assert.Equal(MultipleDefaultRefusal, refusal.Message);
        var legacy = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(source, token));
        Assert.Equal(LegacyRefusal, legacy.Message);

        var lowered = WorldSceneLayerLowering.Lower(source, cancellationToken: token).Document;
        var evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(lowered, token);
        Assert.NotNull(evaluator);
        SceneValidation.Validate(lowered, token);
        Assert.True(ScenePresentationWorkspace.HasEffects(lowered));
        Assert.False(ScenePresentationWorkspace.HasEffects(Plain()));
    }

    /// <summary>
    ///     A set the viewer turns off is hidden like a non-default alternative and recorded as turned off: its members lose
    ///     their visibility and geometry unless a drawn set names them, an identity the model does not declare is ignored,
    ///     and turning off a group's default-on alternative draws none of the group (no other alternative is chosen).
    /// </summary>
    [Fact]
    public void ViewerHiddenSetsAreHiddenAndRecorded()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture();
        var hidden = new HashSet<string>(StringComparer.Ordinal) { "scene.editor", "lod:0", "scene.unknown" };

        var lowering = WorldSceneLayerLowering.Lower(source, "block", hidden, token);

        Assert.Equal(ViewerDrawn, lowering.Sets.Select(static set => set.IsDrawn));
        Assert.Equal(ViewerHidden, lowering.Sets.Select(static set => set.IsViewerHidden));
        Assert.Equal(3, lowering.DrawnSetCount);
        Assert.Equal(5, lowering.HiddenSetCount);
        Assert.Equal(2, lowering.ViewerHiddenSetCount);
        // The policy's four, plus the editor helper and lod0.
        Assert.Equal(6, lowering.HiddenNodeCount);
        var nodes = lowering.Document.Nodes;
        Assert.False(nodes[Editor].Visible);
        Assert.Null(nodes[Editor].MeshIndex);
        Assert.False(nodes[Lod0].Visible);
        Assert.Null(nodes[Lod0].MeshIndex);
        Assert.False(nodes[Lod1].Visible);
        // Shared is also a terrain member, and terrain is still drawn.
        Assert.True(nodes[Shared].Visible);
        Assert.Same(source.Nodes[Shared], nodes[Shared]);
        Assert.True(nodes[Ground].Visible);
        Assert.True(nodes[Body].Visible);
        Assert.Empty(lowering.Document.LayerSets);
    }

    /// <summary>
    ///     With no set turned off (null or empty), the lowering is the policy's: same decisions, nothing recorded as
    ///     turned off. Control: the overload without hidden sets agrees with it.
    /// </summary>
    [Fact]
    public void NoHiddenSetsIsThePolicyAlone()
    {
        var token = TestContext.Current.CancellationToken;
        var policy = WorldSceneLayerLowering.Lower(Fixture(), "block", token);
        Assert.Equal(SetDrawn, policy.Sets.Select(static set => set.IsDrawn));
        foreach (var hidden in new[] { null, new HashSet<string>(StringComparer.Ordinal) })
        {
            var lowering = WorldSceneLayerLowering.Lower(Fixture(), "block", hidden, token);
            Assert.Equal(SetDrawn, lowering.Sets.Select(static set => set.IsDrawn));
            Assert.All(lowering.Sets, static set => Assert.False(set.IsViewerHidden));
            Assert.Equal(0, lowering.ViewerHiddenSetCount);
            Assert.Equal(policy.HiddenNodeCount, lowering.HiddenNodeCount);
        }

        Assert.Equal(0, policy.ViewerHiddenSetCount);
    }

    /// <summary>A model without layer sets is returned as the same instance, with nothing recorded but the key.</summary>
    [Fact]
    public void ModelsWithoutLayerSetsAreReturnedUnchanged()
    {
        var source = Plain();
        var lowering = WorldSceneLayerLowering.Lower(source, "plain", TestContext.Current.CancellationToken);
        Assert.False(lowering.IsLowered);
        Assert.Same(source, lowering.Document);
        Assert.Same(source, lowering.Source);
        Assert.Equal("plain", lowering.ModelKey);
        Assert.Empty(lowering.Sets);
        Assert.Equal(0, lowering.SetCount);
        Assert.Equal(0, lowering.DrawnSetCount);
        Assert.Equal(0, lowering.HiddenSetCount);
        Assert.Equal(0, lowering.HiddenNodeCount);
        Assert.Empty(lowering.MultipleDefaultGroups);
        Assert.Empty(lowering.UndecidedGroups);
        Assert.Null(WorldSceneLayerLowering.Lower(source).ModelKey);
    }

    /// <summary>
    ///     A suppressed node keeps its authored transform form (components or linear slot), role, provenance and
    ///     metadata, and loses its mesh and morph weights.
    /// </summary>
    [Fact]
    public void HiddenNodesKeepTheirTransformFormAndProperties()
    {
        var trs = new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(2));
        var linear = new SceneLinearTrs(new Vector3(4, 5, 6), Matrix4x4.Identity, Vector3.One);
        var provenance = new SceneRestPoseProvenance(SceneValueProvenance.ReverseEngineered, evidence: "fixture");
        var source = new ModelDocument("fixture", "forms", [new SceneDefinition("main", [0, 1, 2])],
            [
                new SceneNode("components", trs, meshIndex: 0, extrasJson: "{\"a\":1}")
                    { Role = SceneNodeRole.Transform, RestPoseProvenance = provenance },
                new SceneNode("slot", linear, meshIndex: 0, morphWeights: [0f])
                    { WorldComposition = SceneWorldComposition.Standard },
                new SceneNode("matrix", Matrix4x4.CreateTranslation(7, 8, 9), meshIndex: 0)
            ],
            [new SceneMesh("triangle", [Triangle(true)])],
            layerSets:
            [
                new SceneLayerSet("alt:0", "a", [0], true, "fixture.layer", "alt"),
                new SceneLayerSet("alt:1", "b", [1, 2], false, "fixture.layer", "alt")
            ]);
        var nodes = WorldSceneLayerLowering.Lower(source, cancellationToken: TestContext.Current.CancellationToken)
            .Document.Nodes;

        Assert.True(nodes[0].Visible);
        Assert.Same(source.Nodes[0], nodes[0]);
        Assert.False(nodes[1].Visible);
        Assert.Equal(linear, nodes[1].LocalLinearTrs);
        Assert.Null(nodes[1].LocalTrs);
        Assert.Equal(SceneWorldComposition.Standard, nodes[1].WorldComposition);
        Assert.Null(nodes[1].MeshIndex);
        Assert.Null(nodes[1].MorphWeights);
        Assert.False(nodes[2].Visible);
        Assert.Null(nodes[2].LocalLinearTrs);
        Assert.Equal(Matrix4x4.CreateTranslation(7, 8, 9), nodes[2].LocalTransform);
        Assert.Null(nodes[2].MeshIndex);

        // Control: the same components node hidden keeps its quaternion form, role, provenance and metadata.
        var swapped = new ModelDocument("fixture", "forms", [new SceneDefinition("main", [0])], [source.Nodes[0]],
            source.Meshes, layerSets: [new SceneLayerSet("alt:1", "b", [0], false, "fixture.layer", "alt")]);
        var hidden = WorldSceneLayerLowering.Lower(swapped, cancellationToken: TestContext.Current.CancellationToken)
            .Document.Nodes[0];
        Assert.False(hidden.Visible);
        Assert.Equal(trs, hidden.LocalTrs);
        Assert.Equal(SceneNodeRole.Transform, hidden.Role);
        Assert.Same(provenance, hidden.RestPoseProvenance);
        Assert.Null(hidden.CameraIndex);
        Assert.Null(hidden.MeshIndex);
        Assert.Equal(source.Nodes[0].ExtrasJson, hidden.ExtrasJson);
    }

    /// <summary>
    ///     Composing placements of the lowered model keeps the picker's domain exactly what is drawn: a suppressed node
    ///     has no mesh, so the shared triangle picker and the composition map built over the lowered document both count
    ///     only the drawn mesh nodes, and they agree.
    /// </summary>
    [Fact]
    public void SuppressedNodesLeaveThePickerDomain()
    {
        var token = TestContext.Current.CancellationToken;
        var lowered = WorldSceneLayerLowering.Lower(Fixture(), cancellationToken: token).Document;
        var composition = ModelSceneComposer.Compose("world",
        [
            new ModelScenePlacement("a", lowered, Matrix4x4.Identity),
            new ModelScenePlacement("b", lowered, Matrix4x4.CreateTranslation(50, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);
        Assert.Empty(composition.Document.LayerSets);
        var map = WorldSceneCompositionMap.Create(composition, [1UL, 2UL], [true, true], token);
        var evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(composition.Document, token);
        var layout = evaluator.CreateWorkspace(composition.Document.DefaultSceneIndex, token);
        var picker = new SceneTriangleInspectionProvider(new object(), 0, layout,
            new SceneTriangleInspectionLimits(64, 128, 4096, 64), token);

        // Twelve mesh nodes per placement (the root carries none) less the four suppressed (lod1, skin0, skin1, quiet).
        Assert.Equal(16, picker.Domain.TargetCount);
        Assert.Equal(16, map.PickOccurrenceCount);
        Assert.True(map.MatchesPickDomain(picker.Domain));
        Assert.True(map.TryGetPlacementOfPickOccurrence(15, out var last));
        Assert.Equal(1, last);
    }

    /// <summary>A member outside the model, a null document and cancellation are rejected.</summary>
    [Fact]
    public void ArgumentsAndCancellationAreChecked()
    {
        var token = TestContext.Current.CancellationToken;
        var outside = new ModelDocument("fixture", "outside", [new SceneDefinition("main", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("triangle", [Triangle()])],
            layerSets: [new SceneLayerSet("scene.terrain", "Terrain", [1], false, "fixture.layer")]);
        Assert.Throws<InvalidDataException>(() => WorldSceneLayerLowering.Lower(outside, cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() => WorldSceneLayerLowering.Lower(null!, cancellationToken: token));
        Assert.Throws<OperationCanceledException>(() =>
            WorldSceneLayerLowering.Lower(Fixture(), cancellationToken: new CancellationToken(true)));
    }

    /// <summary>
    ///     Thirteen nodes: a root; a body in no set; a ground, an editor helper, two LOD alternatives (0 default), two
    ///     time-of-day alternatives (both default), two skins (neither default), a reader-hidden ground member, a node
    ///     in both the ground set and the hidden LOD, and, under skin0, a reader-hidden node in the hidden LOD only.
    /// </summary>
    /// <returns>The document.</returns>
    private static ModelDocument Fixture()
    {
        var nodes = new SceneNode[13];
        // The root parents nodes 1 to 11; skin0 parents the reader-hidden "quiet" node.
        nodes[0] = new SceneNode("root", Matrix4x4.Identity, Enumerable.Range(1, 11));
        string[] names =
        [
            "", "body", "ground", "editor", "lod0", "lod1", "day", "night", "skin0", "skin1", "veiled", "shared",
            "quiet"
        ];
        for (var node = 1; node < nodes.Length; node++)
        {
            nodes[node] = new SceneNode(names[node], Matrix4x4.CreateTranslation(node, 0, 0),
                    node == SkinA ? Children : null, 0)
                { Visible = node is not (Veiled or Quiet) };
        }

        return new ModelDocument("fixture", "block", [new SceneDefinition("main", [0])], nodes,
            [new SceneMesh("triangle", [Triangle()])], [new SceneMaterial("flat", Vector4.One)],
            sourceIdentity: "fixture:block", units: SceneUnits.Unknown,
            layerSets:
            [
                new SceneLayerSet("scene.terrain", "Terrain", [Ground, Veiled, Shared], false, "fixture.layer"),
                new SceneLayerSet("scene.editor", "Editor", [Editor], true, "fixture.layer"),
                new SceneLayerSet("lod:0", "LOD 0", [Lod0], true, "fixture.layer", "lod"),
                new SceneLayerSet("lod:1", "LOD 1", [Lod1, Shared], false, "fixture.layer", "lod"),
                new SceneLayerSet("time:day", "Day", [Day], true, "fixture.layer", "time"),
                new SceneLayerSet("time:night", "Night", [Night], true, "fixture.layer", "time"),
                new SceneLayerSet("skin:0", "Skin 0", [SkinA], false, "fixture.layer", "skin"),
                new SceneLayerSet("skin:1", "Skin 1", [SkinB], false, "fixture.layer", "skin")
            ]);
    }

    /// <summary>One visible mesh node with no layer set.</summary>
    /// <returns>The document.</returns>
    private static ModelDocument Plain()
    {
        return new ModelDocument("fixture", "plain", [new SceneDefinition("main", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("triangle", [Triangle()])]);
    }

    /// <summary>One counterclockwise triangle, optionally with a relative morph target so morph weights are admitted.</summary>
    /// <param name="withMorph">Whether to add one zero-displacement target.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Triangle(bool withMorph = false)
    {
        SceneVertex[] vertices =
        [
            SceneTriangleInspectionTestScenes.Vertex(new Vector3(-1, -1, -2)),
            SceneTriangleInspectionTestScenes.Vertex(new Vector3(1, -1, -2)),
            SceneTriangleInspectionTestScenes.Vertex(new Vector3(0, 1, -2))
        ];
        int[] indices = [0, 1, 2];
        return withMorph
            ? new ScenePrimitive("same", vertices, indices,
                morphTargets: [new SceneMorphTarget("shape", [Vector3.Zero, Vector3.Zero, Vector3.Zero])])
            : new ScenePrimitive("same", vertices, indices);
    }
}
