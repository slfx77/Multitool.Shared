// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Checks a world scene's ground collision source: its validation, and the composed nodes it covers, against the real
///     world layer lowering and composer.
/// </summary>
/// <remarks>
///     The world is four placements, composed as the world presenter composes them (each model's layer sets lowered
///     first): a model whose terrain node (with a detail node under it) is in <c>scene.terrain</c>, a model without layer
///     sets, the first model again, and a decoy whose only node is in another set.
/// </remarks>
public sealed class WorldSceneGroundCollisionTests
{
    private const string TerrainSet = "scene.terrain";
    private const int TerrainNode = 2;
    private const int DetailNode = 4;
    private static readonly string[] CoveredNames = ["terrain", "detail", "terrain", "detail"];

    /// <summary>The source keeps its provider and set identity; it must sample ground and name a set.</summary>
    [Fact]
    public void TheSourceMustSampleGroundAndNameASet()
    {
        var provider = new CameraMotionTestCollision { Ground = 0 };
        var source = new WorldSceneGroundCollision(provider, TerrainSet);
        Assert.Same(provider, source.Provider);
        Assert.Equal(TerrainSet, source.LayerSetId);
        Assert.Throws<ArgumentNullException>(() => new WorldSceneGroundCollision(null!, TerrainSet));
        Assert.Throws<ArgumentNullException>(() => new WorldSceneGroundCollision(provider, null!));
        Assert.Throws<ArgumentException>(() => new WorldSceneGroundCollision(provider, " "));
        Assert.Throws<ArgumentException>(() =>
            new WorldSceneGroundCollision(new CameraMotionTestCollision { CanSampleGround = false }, TerrainSet));
    }

    /// <summary>
    ///     The set's members and every node under them are covered in each placement of a model declaring it, at that
    ///     placement's own node offset, whether a model without layer sets is passed as itself or as null.
    /// </summary>
    /// <remarks>
    ///     Controls: model-local indices would cover only the first placement's nodes; members alone would miss the
    ///     detail nodes; a match on any set would also cover the decoy. The composer's own node offsets and the covered
    ///     nodes' names are the independent oracles.
    /// </remarks>
    [Fact]
    public void CoverageFollowsEveryPlacementOfTheDeclaringModel()
    {
        var token = TestContext.Current.CancellationToken;
        var (composition, map, models) = Compose();
        var source = new WorldSceneGroundCollision(new CameraMotionTestCollision { Ground = 0 }, TerrainSet);
        int[] expected =
        [
            composition.Placements[0].NodeOffset + TerrainNode, composition.Placements[0].NodeOffset + DetailNode,
            composition.Placements[2].NodeOffset + TerrainNode, composition.Placements[2].NodeOffset + DetailNode
        ];
        ModelDocument?[][] variants = [models, [models[0], null, models[2], models[3]]];
        foreach (var placed in variants)
        {
            var covered = source.FindCoveredNodes(map, placed, token);
            Assert.Equal(composition.Document.Nodes.Count, covered.Length);
            var nodes = Enumerable.Range(0, covered.Length).Where(node => covered[node]).ToArray();
            Assert.Equal(expected, nodes);
            Assert.Equal(CoveredNames, nodes.Select(node => composition.Document.Nodes[node].Name));
        }

        Assert.DoesNotContain(true,
            new WorldSceneGroundCollision(new CameraMotionTestCollision { Ground = 0 }, "scene.lava")
                .FindCoveredNodes(map, models, token));
        Assert.DoesNotContain(true, source.FindCoveredNodes(map, [null, null, null, null], token));
    }

    /// <summary>
    ///     Models that are not one per placement, a declaring model larger than its placement and a member outside its
    ///     model are refused, as are missing arguments and cancellation.
    /// </summary>
    [Fact]
    public void MismatchedModelsMembersAndCancellationAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (_, map, models) = Compose();
        var source = new WorldSceneGroundCollision(new CameraMotionTestCollision { Ground = 0 }, TerrainSet);
        Assert.Throws<ArgumentNullException>(() => source.FindCoveredNodes(null!, models, token));
        Assert.Throws<ArgumentNullException>(() => source.FindCoveredNodes(map, null!, token));
        Assert.Throws<ArgumentException>(() => source.FindCoveredNodes(map, models[..3], token));
        // The plain model's placement holds its one node and one root helper: a declaring model of five nodes cannot fit.
        Assert.Throws<ArgumentException>(() =>
            source.FindCoveredNodes(map, [models[0], Terrained(), models[2], models[3]], token));
        var stray = Single("stray", new SceneLayerSet(TerrainSet, "terrain", [7], false, "test.scene"));
        Assert.Throws<InvalidDataException>(() =>
            source.FindCoveredNodes(map, [models[0], stray, models[2], models[3]], token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => source.FindCoveredNodes(map, models, canceled.Token));
    }

    /// <summary>Lowers and composes the four placements and maps them.</summary>
    /// <returns>The composition, its map and the placed models as loaded (with their layer sets).</returns>
    private static (ModelCompositionResult Composition, WorldSceneCompositionMap Map, ModelDocument?[] Models)
        Compose()
    {
        var token = TestContext.Current.CancellationToken;
        var terrained = Terrained();
        ModelDocument?[] models =
        [
            terrained, SceneTriangleInspectionTestScenes.Scene([SceneTriangleInspectionTestScenes.Triangle()]),
            terrained, Single("decoy", new SceneLayerSet("scene.water", "water", [0], false, "test.scene"))
        ];
        var placements = models.Select((model, index) => new ModelScenePlacement(
            string.Create(CultureInfo.InvariantCulture, $"p{index}"),
            WorldSceneLayerLowering.Lower(model!, cancellationToken: token).Document,
            Matrix4x4.CreateTranslation(10 * index, 0, 0)));
        var composition = ModelSceneComposer.Compose("world", placements, SceneUnits.Unknown, cancellationToken: token);
        var map = WorldSceneCompositionMap.Create(composition, [1UL, 2UL, 3UL, 4UL], [true, true, true, true], token);
        return (composition, map, models);
    }

    /// <summary>
    ///     Builds a model of five nodes: a root over a body, a terrain node (in <c>scene.terrain</c>) with a detail node
    ///     under it, and another node; the empty ceiling set is declared too, as the classic readers declare it.
    /// </summary>
    /// <returns>The model.</returns>
    private static ModelDocument Terrained()
    {
        return new ModelDocument("fixture", "terrained", [new SceneDefinition("main", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, TerrainNode, 3]),
                new SceneNode("body", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("terrain", Matrix4x4.Identity, [DetailNode], meshIndex: 0),
                new SceneNode("other", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("detail", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("triangle", [SceneTriangleInspectionTestScenes.Triangle()])],
            layerSets:
            [
                new SceneLayerSet(TerrainSet, "terrain", [TerrainNode], false, "test.scene"),
                new SceneLayerSet("scene.ceilings", "ceilings", [], true, "test.scene")
            ]);
    }

    /// <summary>Builds a one-node model with one layer set.</summary>
    /// <param name="name">The model name.</param>
    /// <param name="set">The set.</param>
    /// <returns>The model.</returns>
    private static ModelDocument Single(string name, SceneLayerSet set)
    {
        return new ModelDocument("fixture", name, [new SceneDefinition("main", [0])],
            [new SceneNode(name, Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("triangle", [SceneTriangleInspectionTestScenes.Triangle()])], layerSets: [set]);
    }
}
