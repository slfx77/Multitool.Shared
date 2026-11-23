// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks which instances the default 3D view composes, how models are shared, and which scenes it refuses.</summary>
public sealed class WorldSceneCompositionPlanTests
{
    private static readonly int[] DefaultKept = [0, 4, 5];
    private static readonly string[] DefaultKeys = ["a", "b", "c"];
    private static readonly int[] DefaultModels = [0, 1, 2];
    private static readonly int[] AllModels = [0, 1, 0, 2, 1, 2, 0];
    private static readonly bool[] AllSelectable = [true, true, true, true, false, false, false];

    /// <summary>
    ///     By default disabled objects, helpers and stand-ins are left out; the rest keep document order, each model key
    ///     is listed once in first-use order, and an unselectable instance or a repeated identity cannot be selected.
    /// </summary>
    [Fact]
    public void DefaultFiltersKeepDocumentOrderAndShareModels()
    {
        var plan = WorldSceneCompositionPlan.Create(Document(Instances()),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(plan.IsRefused);
        Assert.Equal(DefaultKept, plan.InstanceIndices);
        Assert.Equal(DefaultKeys, plan.ModelKeys);
        Assert.Equal(DefaultModels, plan.ModelIndices);
        Assert.Equal(3, plan.CandidateCount);
        Assert.Equal(4, plan.ExcludedCount);
        Assert.Equal(10UL, plan.GetElementId(0));
        Assert.Equal(10UL, plan.GetElementId(2));
        Assert.True(plan.IsSelectable(0));
        Assert.False(plan.IsSelectable(1));
        Assert.False(plan.IsSelectable(2));
        Assert.Equal("c", plan.GetModelKey(2));
        Assert.Equal(WorldSceneCompositionStates.DuplicateElementIds, plan.States);
        Assert.Throws<ArgumentOutOfRangeException>(() => plan.GetElementId(3));
    }

    /// <summary>Without exclusions every instance is kept, and a model placed several times is still listed once.</summary>
    /// <remarks>Control: an instance that is both disabled and unselectable is kept but cannot be selected.</remarks>
    [Fact]
    public void WithoutExclusionsEveryInstanceIsComposed()
    {
        var plan = WorldSceneCompositionPlan.Create(Document(Instances()), WorldElementStates.None,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(7, plan.PlacementCount);
        Assert.Equal(0, plan.ExcludedCount);
        Assert.Equal(DefaultKeys, plan.ModelKeys);
        Assert.Equal(AllModels, plan.ModelIndices);
        Assert.Equal(AllSelectable, Enumerable.Range(0, plan.PlacementCount).Select(plan.IsSelectable));
    }

    /// <summary>A scene over the placement limit is refused whole; the limit itself is admitted.</summary>
    /// <remarks>Control: a limit equal to the candidate count composes all three.</remarks>
    [Fact]
    public void ScenesOverTheLimitAreRefused()
    {
        var document = Document(Instances());
        var refused = WorldSceneCompositionPlan.Create(document, maximumPlacements: 2,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(refused.IsRefused);
        Assert.Equal(WorldSceneCompositionStates.TooManyPlacements,
            refused.States & WorldSceneCompositionStates.TooManyPlacements);
        Assert.Equal(3, refused.CandidateCount);
        Assert.Equal(0, refused.PlacementCount);
        Assert.Empty(refused.ModelKeys);
        var admitted = WorldSceneCompositionPlan.Create(document, maximumPlacements: 3,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(admitted.IsRefused);
        Assert.Equal(3, admitted.PlacementCount);
        Assert.Equal(4096, WorldSceneCompositionPlan.DefaultMaximumPlacements);
    }

    /// <summary>
    ///     A scene that only streams cells, and one with nothing left after filtering, are refused; a scene that places
    ///     instances and also streams cells is composed with a note.
    /// </summary>
    [Fact]
    public void StreamedAndEmptyScenesAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var streamed = WorldSceneCompositionPlan.Create(Document([], new TestChunkSource()),
            cancellationToken: token);
        Assert.True(streamed.IsRefused);
        Assert.Equal(WorldSceneCompositionStates.StreamedContentOnly, streamed.States);
        var mixed = WorldSceneCompositionPlan.Create(Document(Instances(), new TestChunkSource()),
            cancellationToken: token);
        Assert.False(mixed.IsRefused);
        Assert.True((mixed.States & WorldSceneCompositionStates.StreamedContentSkipped) != 0);
        var hidden = WorldSceneCompositionPlan.Create(Document([Instance(1, "a", WorldElementStates.Disabled)]),
            cancellationToken: token);
        Assert.True(hidden.IsRefused);
        Assert.Equal(WorldSceneCompositionStates.Empty, hidden.States);
        Assert.Equal(1, hidden.ExcludedCount);
        Assert.Equal(WorldSceneCompositionStates.Empty,
            WorldSceneCompositionPlan.Create(Document([]), cancellationToken: token).States);
    }

    /// <summary>Billboards and lights beside placed instances are noted, not refused.</summary>
    [Fact]
    public void UndrawnContentIsNoted()
    {
        var document = new WorldSceneDocument(new MapCoordinateSpace("w", null, "u"), Vector3.UnitZ,
            SceneUnits.Unknown, Bounds())
        {
            Instances = [Instance(1, "a")],
            Billboards = [new WorldSceneBillboard(2, "sprite", Vector3.Zero, Vector2.One)],
            Lights = [WorldSceneLight.Ambient(3, Vector3.One)]
        };
        var plan = WorldSceneCompositionPlan.Create(document, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(plan.IsRefused);
        Assert.Equal(WorldSceneCompositionStates.BillboardsSkipped | WorldSceneCompositionStates.LightsSkipped,
            plan.States);
    }

    /// <summary>Arguments outside their ranges and cancellation are rejected.</summary>
    [Fact]
    public void ArgumentsAndCancellationAreChecked()
    {
        var document = Document(Instances());
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => WorldSceneCompositionPlan.Create(null!, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneCompositionPlan.Create(document, maximumPlacements: 0, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneCompositionPlan.Create(document, maximumPlacements: 4097, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneCompositionPlan.Create(document, (WorldElementStates)256, cancellationToken: token));
        Assert.Throws<OperationCanceledException>(() =>
            WorldSceneCompositionPlan.Create(document, cancellationToken: new CancellationToken(true)));
    }

    /// <summary>Creates the seven-instance fixture with every flag and a repeated identity.</summary>
    /// <returns>The instances.</returns>
    private static WorldSceneInstance[] Instances()
    {
        return
        [
            Instance(10, "a"), Instance(11, "b", WorldElementStates.Disabled),
            Instance(12, "a", WorldElementStates.Helper),
            Instance(13, "c", WorldElementStates.LodStandIn), Instance(14, "b", WorldElementStates.Unselectable),
            Instance(10, "c"), Instance(15, "a", WorldElementStates.Disabled | WorldElementStates.Unselectable)
        ];
    }

    /// <summary>Creates one instance at the origin.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="key">The model key.</param>
    /// <param name="flags">The flags.</param>
    /// <returns>The instance.</returns>
    private static WorldSceneInstance Instance(ulong id, string key, WorldElementStates flags = WorldElementStates.None)
    {
        return new WorldSceneInstance(id, key, Matrix4x4.CreateTranslation(id, 0, 0), flags: flags);
    }

    /// <summary>Creates a document placing the instances, optionally streaming cells too.</summary>
    /// <param name="instances">The instances.</param>
    /// <param name="chunks">The chunk source, or null.</param>
    /// <returns>The document.</returns>
    private static WorldSceneDocument Document(WorldSceneInstance[] instances, IWorldSceneChunkSource? chunks = null)
    {
        return new WorldSceneDocument(new MapCoordinateSpace("w", null, "u"), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds()) { Instances = instances, ChunkSource = chunks };
    }

    /// <summary>Creates the fixture bounds.</summary>
    /// <returns>The bounds.</returns>
    private static Bounds3 Bounds()
    {
        return new Bounds3(new Vector3(-100), new Vector3(100));
    }

    /// <summary>A chunk source that reports no cells; only its presence matters here.</summary>
    private sealed class TestChunkSource : IWorldSceneChunkSource
    {
        /// <summary>Gets the fixed generation.</summary>
        public long Generation => 1;

        /// <summary>Gets a one-unit grid.</summary>
        public MapGrid Grid { get; } = new(new MapPoint(0, 0), 1, 1);

        /// <summary>Gets the default radius.</summary>
        public int DefaultLoadRadius => 1;

        /// <summary>Reports no cells.</summary>
        /// <param name="area">The area.</param>
        /// <param name="results">The results.</param>
        /// <param name="cancellationToken">The cancellation.</param>
        public void QueryChunks(MapRectangle area, ICollection<MapGridCell> results,
            CancellationToken cancellationToken = default)
        {
        }

        /// <summary>Loads nothing.</summary>
        /// <param name="cell">The cell.</param>
        /// <param name="cancellationToken">The cancellation.</param>
        /// <returns>Null.</returns>
        public ValueTask<WorldSceneChunk?> LoadChunkAsync(MapGridCell cell,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<WorldSceneChunk?>(null);
        }
    }
}
