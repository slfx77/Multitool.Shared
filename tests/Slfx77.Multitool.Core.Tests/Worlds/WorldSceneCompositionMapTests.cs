// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Checks the composed scene's element map against the real composer and the real shared triangle picker, which
///     is the independent oracle for the pick numbering.
/// </summary>
public sealed class WorldSceneCompositionMapTests
{
    private const ulong High = 0xFFFF_FFFF_0000_0001;
    private const ulong Low = 0x1_0000_0001;
    private static readonly ulong[] SelectableIds = [100, High, 7];
    private static readonly int[] OccurrencePlacements = [0, 1, 2];

    /// <summary>
    ///     The map numbers exactly the occurrences the shared picker numbers (one per selected mesh node, in node
    ///     order), and every occurrence resolves to the placement whose node range holds the picker's node.
    /// </summary>
    /// <remarks>
    ///     Controls: the alternative-scene mesh of the second model and the mesh-less third model add no occurrence,
    ///     so the count is three, not four or five.
    /// </remarks>
    [Fact]
    public void PickNumberingMatchesTheSharedPicker()
    {
        var token = TestContext.Current.CancellationToken;
        var (composition, map) = Compose();
        var evaluator = new ScenePoseEvaluator(composition.Document, token);
        var layout = evaluator.CreateWorkspace(composition.Document.DefaultSceneIndex, token);
        var picker = new SceneTriangleInspectionProvider(new object(), 0, layout,
            new SceneTriangleInspectionLimits(64, 128, 4096, 64), token);

        Assert.Equal(3, picker.Domain.TargetCount);
        Assert.Equal(3, map.PickOccurrenceCount);
        Assert.True(map.MatchesPickDomain(picker.Domain));
        var placements = new int[map.PickOccurrenceCount];
        for (var occurrence = 0; occurrence < placements.Length; occurrence++)
        {
            Assert.True(map.TryGetPlacementOfPickOccurrence(occurrence, out placements[occurrence]));
            Assert.True(map.TryGetPlacementOfNode(picker.NodeIndices[occurrence], out var byNode));
            Assert.Equal(placements[occurrence], byNode);
        }

        Assert.Equal(OccurrencePlacements, placements);
        Assert.True(map.TryGetPickOccurrence(1, out var second));
        Assert.Equal(1, second);
        Assert.False(map.TryGetPickOccurrence(3, out var none));
        Assert.Equal(-1, none);
        Assert.False(map.TryGetPlacementOfPickOccurrence(3, out _));
    }

    /// <summary>A picker domain of another document, or with another target count, is not trusted.</summary>
    [Fact]
    public void ForeignPickDomainsAreNotTrusted()
    {
        var (composition, map) = Compose();
        Assert.False(map.MatchesPickDomain(null));
        Assert.False(map.MatchesPickDomain(new InspectionDomain(new object(), 0, new object(), new object(),
            new object(), 3)));
        Assert.False(map.MatchesPickDomain(new InspectionDomain(new object(), 0, composition.Document,
            new object(), new object(), 2)));
        Assert.True(map.MatchesPickDomain(new InspectionDomain(new object(), 0, composition.Document,
            new object(), new object(), 3)));
    }

    /// <summary>
    ///     Identities stay whole: only selectable placements are reachable by identity, and two identities sharing their
    ///     low 32 bits stay distinct.
    /// </summary>
    [Fact]
    public void ElementIdentitiesStayWholeAndSelectableOnly()
    {
        var (_, map) = Compose();
        Assert.Equal(4, map.PlacementCount);
        Assert.Equal(SelectableIds, map.SelectableElementIds);
        Assert.True(map.TryGetPlacement(High, out var placement));
        Assert.Equal(1, placement);
        Assert.False(map.TryGetPlacement(Low, out var unselectable));
        Assert.Equal(-1, unselectable);
        Assert.False(map.TryGetPlacement(1, out _));
        Assert.Equal(Low, map.GetElementId(2));
        Assert.False(map.IsSelectable(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetElementId(4));
    }

    /// <summary>Every node of the composed document belongs to the placement whose node range starts at or before it.</summary>
    [Fact]
    public void NodesResolveToTheirPlacements()
    {
        var (composition, map) = Compose();
        var offsets = composition.Placements.Select(static placement => placement.NodeOffset).ToArray();
        for (var node = 0; node < composition.Document.Nodes.Count; node++)
        {
            Assert.True(map.TryGetPlacementOfNode(node, out var placement));
            Assert.True(offsets[placement] <= node);
            Assert.True(placement == offsets.Length - 1 || node < offsets[placement + 1]);
        }

        Assert.False(map.TryGetPlacementOfNode(-1, out _));
        Assert.False(map.TryGetPlacementOfNode(composition.Document.Nodes.Count, out _));
    }

    /// <summary>The lists must match the placements, and selectable placements must not share an identity.</summary>
    [Fact]
    public void InconsistentListsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var model = SceneTriangleInspectionTestScenes.Scene([SceneTriangleInspectionTestScenes.Triangle()]);
        var composition = ModelSceneComposer.Compose("pair",
            [
                new ModelScenePlacement("a", model, Matrix4x4.Identity),
                new ModelScenePlacement("b", model, Matrix4x4.CreateTranslation(5, 0, 0))
            ], SceneUnits.Unknown, cancellationToken: token);
        Assert.Throws<ArgumentException>(() =>
            WorldSceneCompositionMap.Create(composition, [5UL, 5UL], [true, true], token));
        Assert.Throws<ArgumentException>(() => WorldSceneCompositionMap.Create(composition, [5UL], [true], token));
        var repeatedUnselectable = WorldSceneCompositionMap.Create(composition, [5UL, 5UL], [true, false], token);
        Assert.Single(repeatedUnselectable.SelectableElementIds);
    }

    /// <summary>
    ///     Composes four placements: a one-mesh model, a model whose second scene holds another mesh node, the first
    ///     model again (unselectable) and a model without a mesh.
    /// </summary>
    /// <returns>The composition and its map.</returns>
    private static (ModelCompositionResult Composition, WorldSceneCompositionMap Map) Compose()
    {
        var token = TestContext.Current.CancellationToken;
        var single = SceneTriangleInspectionTestScenes.Scene([SceneTriangleInspectionTestScenes.Triangle()]);
        var branched = new ModelDocument("fixture", "branched",
            [new SceneDefinition("main", [0]), new SceneDefinition("alternative", [3])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 2]), new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("empty", Matrix4x4.Identity), new SceneNode("other", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("triangle", [SceneTriangleInspectionTestScenes.Triangle()])]);
        var meshless = new ModelDocument("fixture", "meshless", [new SceneDefinition("main", [0])],
            [new SceneNode("marker", Matrix4x4.Identity)], []);
        var composition = ModelSceneComposer.Compose("world",
            [
                new ModelScenePlacement("0", single, Matrix4x4.Identity),
                new ModelScenePlacement("1", branched, Matrix4x4.CreateTranslation(10, 0, 0)),
                new ModelScenePlacement("2", single, Matrix4x4.CreateTranslation(20, 0, 0)),
                new ModelScenePlacement("3", meshless, Matrix4x4.CreateTranslation(30, 0, 0))
            ], SceneUnits.Unknown, cancellationToken: token);
        var map = WorldSceneCompositionMap.Create(composition, [100UL, High, Low, 7UL], [true, true, false, true],
            token);
        return (composition, map);
    }
}
