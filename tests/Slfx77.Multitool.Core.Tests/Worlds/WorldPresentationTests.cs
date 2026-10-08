// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks the per-entry map and scene presentations, their defaults and the document source contract.</summary>
public sealed class WorldPresentationTests
{
    /// <summary>
    ///     A map presentation needs an entry that offers a map, and every provider or bridge it carries must use the
    ///     document's exact domain.
    /// </summary>
    [Fact]
    public void MapPresentationRequiresAMapEntryAndTheDocumentDomain()
    {
        var document = Document(Domain(1), Marker(1));
        Assert.Throws<ArgumentException>(() => new WorldMapPresentation(Entry(WorldCapabilities.Scene3D), document));
        Assert.Throws<ArgumentNullException>(() => new WorldMapPresentation(null!, document));
        Assert.Throws<ArgumentNullException>(() => new WorldMapPresentation(Entry(), null!));
        var foreign = Document(Domain(1), Marker(1));
        var foreignTargets = new MaterializedMarkerTargets(foreign.Domain, foreign.Layers);
        Assert.Throws<ArgumentException>(() => new WorldMapPresentation(Entry(), document)
        {
            Elements = foreignTargets
        });
        Assert.Throws<ArgumentException>(() => new WorldMapPresentation(Entry(), document)
        {
            Inspection = new MapMarkerInspectionProvider(foreign, foreignTargets)
        });
    }

    /// <summary>
    ///     Without explicit members, a domain sized for the materialized markers gets the materialized bridge and the
    ///     marker provider over it, created once; the provider's results map back to marker identities.
    /// </summary>
    /// <remarks>Control: resolving afresh on every call returns different instances.</remarks>
    [Fact]
    public void MapPresentationResolvesMaterializedDefaultsOnce()
    {
        var document = Document(Domain(2), Marker(7), Marker(9, 50));
        var presentation = new WorldMapPresentation(Entry(), document);
        var elements = Assert.IsType<MaterializedMarkerTargets>(presentation.ResolveElements());
        Assert.Same(elements, presentation.ResolveElements());
        var provider = Assert.IsType<MapMarkerInspectionProvider>(presentation.ResolveInspection());
        Assert.Same(provider, presentation.ResolveInspection());
        Assert.Same(elements, provider.Targets);
        var hit = Assert.Single(provider.Query(
            new MapInspectionContext(new MapPoint(50, 0), 0, new HashSet<string> { "markers" }) { Scale = 1 },
            TestContext.Current.CancellationToken));
        Assert.True(elements.TryGetElementId(hit.Target, out var id));
        Assert.Equal(9UL, id);
        Assert.Null(presentation.Inspection);
        Assert.Null(presentation.Elements);
        Assert.Null(presentation.ViewOptions);
    }

    /// <summary>Explicit members win over the defaults; a domain too small for the markers has no default.</summary>
    [Fact]
    public void ExplicitMembersWinAndUndersizedDomainsHaveNoDefault()
    {
        var document = Document(Domain(3), Marker(1));
        var elements = new MaterializedMarkerTargets(document.Domain, document.Layers);
        var provider = new MapMarkerInspectionProvider(document, elements);
        Func<InspectionTarget, string?> hover = static _ => "hover";
        var presentation = new WorldMapPresentation(Entry(), document)
        {
            Elements = elements, Inspection = provider, DescribeHover = hover, ViewOptions = MapViewOptions.WorldMap
        };
        Assert.Same(elements, presentation.ResolveElements());
        Assert.Same(provider, presentation.ResolveInspection());
        Assert.Same(hover, presentation.DescribeHover);
        Assert.Same(MapViewOptions.WorldMap, presentation.ViewOptions);
        var undersized = new WorldMapPresentation(Entry(), Document(Domain(0), Marker(1)));
        Assert.Null(undersized.ResolveElements());
        Assert.Null(undersized.ResolveInspection());
    }

    /// <summary>A scene presentation needs an entry that offers a scene and retains its optional members.</summary>
    [Fact]
    public void ScenePresentationRequiresASceneEntry()
    {
        var scene = Scene();
        Assert.Throws<ArgumentException>(() => new WorldScenePresentation(Entry(WorldCapabilities.Map2D), scene));
        Assert.Throws<ArgumentNullException>(() => new WorldScenePresentation(Entry(), null!));
        var targets = new MaterializedMarkerTargets(Domain(0), []);
        Func<ulong, MapInspectionDetails?> describe = static id => new MapInspectionDetails("#" + id, []);
        var entry = Entry();
        var presentation = new WorldScenePresentation(entry, scene) { Elements = targets, DescribeElement = describe };
        Assert.Same(entry, presentation.Entry);
        Assert.Same(scene, presentation.Document);
        Assert.Same(targets, presentation.Elements);
        Assert.Equal("#5", presentation.DescribeElement!(5)!.DisplayName);
    }

    /// <summary>
    ///     A map document, or a scene bridge, of another source generation than its entry is rejected, so occurrences
    ///     stay scoped to one loaded source.
    /// </summary>
    /// <remarks>Control: without the check, a stale reloaded document would pair with a current entry.</remarks>
    [Fact]
    public void PresentationsRejectAnotherSourceGeneration()
    {
        var stale = new InspectionDomain(new object(), 2, new object(), new object(), new object(), 1);
        Assert.Throws<ArgumentException>(() => new WorldMapPresentation(Entry(), Document(stale, Marker(1))));
        Assert.Throws<ArgumentException>(() => new WorldScenePresentation(Entry(), Scene())
        {
            Elements = MaterializedMarkerTargets.FromElements(stale, [1])
        });
    }

    /// <summary>
    ///     One selection follows the element identity between the 2D map and the 3D scene: each view keeps its own dense
    ///     occurrences in its own domain and order, the full 64-bit identity carries the selection both ways, and an
    ///     element present in only one view resolves to nothing in the other.
    /// </summary>
    /// <remarks>Control: carrying the occurrence index instead of the identity selects another element in 3D.</remarks>
    [Fact]
    public void SelectionCorrespondsBetweenMapAndSceneByIdentity()
    {
        var ids = new[] { 0xFFFF_0000_0000_0001UL, 0x1_0000_0007UL, 0x2_0000_0007UL };
        var map = new WorldMapPresentation(Entry(),
            Document(Domain(3), Marker(ids[0]), Marker(ids[1], 50), Marker(ids[2], 90)));
        const ulong helper = 0x8000_0000_0000_0099UL;
        var instances = new[] { ids[2], helper, ids[0], ids[1] }
            .Select(static id => new WorldSceneInstance(id, "mesh#" + id, Matrix4x4.Identity)).ToArray();
        var scene = new WorldScenePresentation(Entry(), Scene(instances))
        {
            Elements = MaterializedMarkerTargets.FromElements(Domain(instances.Length),
                instances.Select(static instance => instance.Id).ToArray())
        };
        var mapElements = map.ResolveElements()!;
        var sceneElements = scene.Elements!;
        foreach (var id in ids)
        {
            Assert.True(mapElements.TryGetTarget(id, out var mapTarget));
            Assert.True(mapElements.TryGetElementId(mapTarget, out var carried));
            Assert.True(sceneElements.TryGetTarget(carried, out var sceneTarget));
            Assert.NotEqual(mapTarget.OccurrenceIndex, sceneTarget.OccurrenceIndex);
            Assert.Equal(id, scene.Document.Instances[sceneTarget.OccurrenceIndex].Id);
            Assert.True(sceneElements.TryGetElementId(sceneTarget, out var back));
            Assert.True(mapElements.TryGetTarget(back, out var mapAgain));
            Assert.Equal(mapTarget, mapAgain);
            Assert.False(sceneElements.TryGetElementId(mapTarget, out _));
        }

        Assert.True(sceneElements.TryGetTarget(helper, out _));
        Assert.False(mapElements.TryGetTarget(helper, out var none));
        Assert.Null(none);
    }

    /// <summary>
    ///     A document source answers the catalog and the per-entry documents, returning null for a view the entry does
    ///     not offer.
    /// </summary>
    [Fact]
    public async Task DocumentSourceLoadsPresentationsPerEntry()
    {
        var source = new TestSource();
        var token = TestContext.Current.CancellationToken;
        var catalog = await source.LoadCatalogAsync(token);
        Assert.True(catalog.TryGetEntry("map", out var mapOnly));
        Assert.True(catalog.TryGetEntry("both", out var both));
        Assert.NotNull(await source.LoadMapAsync(mapOnly, token));
        Assert.Null(await source.LoadSceneAsync(mapOnly, token));
        var scene = await source.LoadSceneAsync(both, token);
        Assert.Same(both, scene!.Entry);
    }

    /// <summary>Creates an entry of generation one.</summary>
    /// <param name="capabilities">The entry's views.</param>
    /// <param name="id">The entry identity.</param>
    /// <returns>The entry.</returns>
    private static WorldEntry Entry(
        WorldCapabilities capabilities = WorldCapabilities.Map2D | WorldCapabilities.Scene3D, string id = "entry")
    {
        return new WorldEntry(id, "Entry", WorldEntryKind.Level, "levels", capabilities, 1);
    }

    /// <summary>Creates a fresh domain.</summary>
    /// <param name="count">The occurrence count.</param>
    /// <returns>The domain.</returns>
    private static InspectionDomain Domain(int count)
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), count);
    }

    /// <summary>Creates a marker on the map's X axis.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="x">The X position.</param>
    /// <returns>The marker.</returns>
    private static MapMarker Marker(ulong id, double x = 0)
    {
        return new MapMarker(id, new MapPoint(x, 0), "m");
    }

    /// <summary>Creates a one-layer marker document.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="markers">The markers.</param>
    /// <returns>The document.</returns>
    private static MapDocument Document(InspectionDomain domain, params MapMarker[] markers)
    {
        return new MapDocument(domain, Frame(), new MapRectangle(-100, -100, 200, 200),
            [new MapLayer("markers", "Markers", [], []) { Markers = markers }]);
    }

    /// <summary>Creates a scene in the map's frame.</summary>
    /// <param name="instances">The placed instances.</param>
    /// <returns>The scene.</returns>
    private static WorldSceneDocument Scene(params WorldSceneInstance[] instances)
    {
        return new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            new Bounds3(new Vector3(-100), new Vector3(100))) { Instances = instances };
    }

    /// <summary>Creates a north-up frame.</summary>
    /// <returns>The frame.</returns>
    private static MapCoordinateSpace Frame()
    {
        return new MapCoordinateSpace("level", null, "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
    }

    /// <summary>A two-entry source: one entry with a map only, one with a map and a scene.</summary>
    private sealed class TestSource : IWorldDocumentSource
    {
        /// <summary>Gets the fixed generation.</summary>
        public long CurrentGeneration => 1;

        /// <summary>Lists both entries.</summary>
        /// <param name="cancellationToken">Cancels the load.</param>
        /// <returns>The catalog.</returns>
        public ValueTask<WorldCatalog> LoadCatalogAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new WorldCatalog(1, [new WorldCatalogGroup("levels", "Levels")],
                [Entry(WorldCapabilities.Map2D, "map"), Entry(id: "both")]));
        }

        /// <summary>Loads a map for an entry that offers one.</summary>
        /// <param name="entry">The entry.</param>
        /// <param name="cancellationToken">Cancels the load.</param>
        /// <returns>The map, or null.</returns>
        public ValueTask<WorldMapPresentation?> LoadMapAsync(WorldEntry entry,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<WorldMapPresentation?>(entry.HasMap2D
                ? new WorldMapPresentation(entry, Document(Domain(1), Marker(1)))
                : null);
        }

        /// <summary>Loads a scene for an entry that offers one.</summary>
        /// <param name="entry">The entry.</param>
        /// <param name="cancellationToken">Cancels the load.</param>
        /// <returns>The scene, or null.</returns>
        public ValueTask<WorldScenePresentation?> LoadSceneAsync(WorldEntry entry,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<WorldScenePresentation?>(
                entry.HasScene3D ? new WorldScenePresentation(entry, Scene()) : null);
        }
    }
}
