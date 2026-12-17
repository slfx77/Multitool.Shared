// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks the host's request, view, selection and pending-focus bookkeeping.</summary>
public sealed class WorldViewerSessionTests
{
    private const long Generation = 6;

    /// <summary>
    ///     An entry opens in the requested view when it offers it, else the map, else the scene; a value that is not a
    ///     single view is rejected.
    /// </summary>
    [Fact]
    public void ViewsResolveToOfferedOnes()
    {
        var both = Entry("both", WorldCapabilities.Map2D | WorldCapabilities.Scene3D);
        Assert.Equal(WorldCapabilities.Map2D, WorldViewerSession.ResolveView(both, null));
        Assert.Equal(WorldCapabilities.Scene3D, WorldViewerSession.ResolveView(both, WorldCapabilities.Scene3D));
        var map = Entry("map", WorldCapabilities.Map2D);
        Assert.Equal(WorldCapabilities.Map2D, WorldViewerSession.ResolveView(map, WorldCapabilities.Scene3D));
        var scene = Entry("scene", WorldCapabilities.Scene3D);
        Assert.Equal(WorldCapabilities.Scene3D, WorldViewerSession.ResolveView(scene, null));
        Assert.Equal(WorldCapabilities.None,
            WorldViewerSession.ResolveView(Entry("none", WorldCapabilities.None), null));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldViewerSession.ResolveView(both, WorldCapabilities.Map2D | WorldCapabilities.Scene3D));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldViewerSession.ResolveView(both, WorldCapabilities.None));
    }

    /// <summary>Each new catalog and entry starts a new request; older requests and other generations are stale.</summary>
    /// <remarks>Control: the current request with the current generation is current.</remarks>
    [Fact]
    public void LoadsArePublishedOnlyWhileCurrent()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        var catalogRequest = session.Reset(catalog);
        Assert.True(session.IsCurrent(catalogRequest, Generation));
        Assert.False(session.IsCurrent(catalogRequest, Generation + 1));
        var first = session.BeginEntry(Find(catalog, "both"), null);
        Assert.False(session.IsCurrent(catalogRequest, Generation));
        Assert.True(session.IsCurrent(first, Generation));
        var second = session.BeginEntry(Find(catalog, "scene"), null);
        Assert.False(session.IsCurrent(first, Generation));
        Assert.True(session.IsCurrent(second, Generation));
        Assert.Equal(WorldCapabilities.Scene3D, session.View);
        session.Reset(null);
        Assert.False(session.IsCurrent(second, Generation));
        Assert.Null(session.Entry);
        Assert.Equal(WorldCapabilities.None, session.View);
    }

    /// <summary>A refresh invalidates in-flight loads without reopening the catalog or changing its UI state.</summary>
    [Fact]
    public void RefreshKeepsEntryViewAndSelectionButSupersedesOlderLoads()
    {
        var session = new WorldViewerSession();
        Assert.Throws<InvalidOperationException>(() => session.BeginRefresh());
        var catalog = Catalog();
        session.Reset(catalog);
        var entry = Find(catalog, "both");
        var initial = session.BeginEntry(entry, WorldCapabilities.Scene3D);
        session.TrySetSplitView(true);
        session.TrySetCover(true);
        session.Select(42);

        var refreshed = session.BeginRefresh();
        Assert.False(session.IsCurrent(initial, Generation));
        Assert.True(session.IsCurrent(refreshed, Generation));
        Assert.False(session.IsCurrent(refreshed, Generation + 1));
        Assert.Same(catalog, session.Catalog);
        Assert.Same(entry, session.Entry);
        Assert.Equal(WorldCapabilities.Scene3D, session.View);
        Assert.True(session.IsSplitView);
        Assert.True(session.IsCoverShown);
        Assert.Equal(42UL, session.SelectedElementId);
    }

    /// <summary>Only entries of the current catalog that offer a view can be opened.</summary>
    [Fact]
    public void EntriesMustBelongToTheCatalogAndOfferAView()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        Assert.Throws<ArgumentException>(() => session.BeginEntry(Find(catalog, "both"), null));
        session.Reset(catalog);
        Assert.Throws<ArgumentException>(() => session.BeginEntry(Find(Catalog(), "both"), null));
        Assert.Throws<ArgumentException>(() => session.BeginEntry(Find(catalog, "none"), null));
        Assert.Equal(1, session.Request);
    }

    /// <summary>
    ///     A switch is refused when the entry lacks the view; it keeps the selection and holds the focus captured for
    ///     this entry until it is applied once.
    /// </summary>
    /// <remarks>Control: a focus captured for another entry is dropped instead of held.</remarks>
    [Fact]
    public void SwitchesCarrySelectionAndHoldFocusOnce()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        var entry = Find(catalog, "both");
        session.BeginEntry(entry, null);
        Assert.True(session.Select(0xFFFF_FFFF_0000_0001));
        Assert.False(session.Select(0xFFFF_FFFF_0000_0001));
        var focus = WorldFocusTransfer.FromMap(entry, Map(), new MapPoint(3, 4), session.SelectedElementId);
        Assert.True(session.TrySwitch(WorldCapabilities.Scene3D, focus));
        Assert.Same(focus, session.PendingFocus);
        Assert.Equal(0xFFFF_FFFF_0000_0001, session.SelectedElementId);
        Assert.True(session.CompleteFocus(focus));
        Assert.False(session.CompleteFocus(focus));
        Assert.Null(session.PendingFocus);

        var stranger = WorldFocusTransfer.FromMap(Find(catalog, "map"), Map(), new MapPoint(1, 1), null);
        Assert.True(session.TrySwitch(WorldCapabilities.Map2D, stranger));
        Assert.Null(session.PendingFocus);

        session.BeginEntry(Find(catalog, "map"), null);
        Assert.Null(session.SelectedElementId);
        Assert.False(session.CanShow(WorldCapabilities.Scene3D));
        Assert.False(session.TrySwitch(WorldCapabilities.Scene3D, null));
        Assert.Equal(WorldCapabilities.Map2D, session.View);
    }

    /// <summary>Split is a layout, so active-pane navigation preserves the same entry request and selection.</summary>
    [Fact]
    public void SplitLayoutKeepsEntryLifetimeAndActivePaneSeparate()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        var entry = Find(catalog, "both");
        var request = session.BeginEntry(entry, WorldCapabilities.Map2D);
        session.Select(42);
        Assert.True(session.TrySetSplitView(true));
        Assert.True(session.IsSplitView);
        Assert.Equal(WorldCapabilities.Map2D, session.View);
        Assert.True(session.TrySwitch(WorldCapabilities.Scene3D, null));
        Assert.True(session.IsSplitView);
        Assert.Equal(WorldCapabilities.Scene3D, session.View);
        Assert.Equal(request, session.Request);
        Assert.Same(entry, session.Entry);
        Assert.Equal(42UL, session.SelectedElementId);
        Assert.True(session.TrySetSplitView(false));
        Assert.False(session.IsSplitView);
        Assert.Equal(WorldCapabilities.Scene3D, session.View);
        Assert.Equal(request, session.Request);
    }

    /// <summary>Changing the layout does not discard focus already waiting for the destination view.</summary>
    [Fact]
    public void SplitLayoutPreservesPendingFocus()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        var entry = Find(catalog, "both");
        session.BeginEntry(entry, null);
        var focus = WorldFocusTransfer.FromMap(entry, Map(), new MapPoint(3, 4), null);
        session.TrySwitch(WorldCapabilities.Scene3D, focus);
        Assert.True(session.TrySetSplitView(true));
        Assert.Same(focus, session.PendingFocus);
        Assert.True(session.TrySetSplitView(false));
        Assert.Same(focus, session.PendingFocus);
    }

    /// <summary>An empty host and single-view documents remain usable without a split layout.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("map")]
    [InlineData("scene")]
    public void SplitLayoutRefusesUnavailableView(string? entryId)
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        if (entryId is not null)
        {
            session.BeginEntry(Find(catalog, entryId), null);
        }

        var active = session.View;
        Assert.False(session.TrySetSplitView(true));
        Assert.False(session.IsSplitView);
        Assert.Equal(active, session.View);
        Assert.True(session.TrySetSplitView(false));
    }

    /// <summary>Another entry or source cannot inherit a split layout invalid for its own capabilities.</summary>
    [Fact]
    public void EntryAndSourceChangesResetSplitLayout()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        session.BeginEntry(Find(catalog, "both"), null);
        session.TrySetSplitView(true);
        session.BeginEntry(Find(catalog, "map"), null);
        Assert.False(session.IsSplitView);
        session.BeginEntry(Find(catalog, "both"), null);
        session.TrySetSplitView(true);
        session.Reset(null);
        Assert.False(session.IsSplitView);
    }

    [Fact]
    public void CoverRequiresASceneAndSurvivesSplitLayoutChanges()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        Assert.False(session.TrySetCover(true));
        session.BeginEntry(Find(catalog, "map"), null);
        Assert.False(session.TrySetCover(true));
        Assert.False(session.TryTakeSettledCoverChange());

        session.BeginEntry(Find(catalog, "both"), WorldCapabilities.Scene3D);
        Assert.True(session.TrySetCover(true));
        Assert.True(session.IsCoverShown);
        Assert.True(session.TryTakeSettledCoverChange());
        session.TrySetSplitView(true);
        session.TrySwitch(WorldCapabilities.Map2D, null);
        Assert.True(session.IsCoverShown);
        session.TrySetSplitView(false);
        Assert.True(session.TrySetCover(true));
        Assert.False(session.TryTakeSettledCoverChange());
        Assert.True(session.TrySetCover(false));
        Assert.False(session.IsCoverShown);
        Assert.True(session.TryTakeSettledCoverChange());
        Assert.False(session.TryTakeSettledCoverChange());
    }

    [Fact]
    public void CoverWaitsForTheCurrentFocusAndSupersededChangesMerge()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        var both = Find(catalog, "both");
        session.Reset(catalog);
        session.BeginEntry(both, null);
        var first = WorldFocusTransfer.FromMap(both, Map(), new MapPoint(1, 2), null);
        var second = WorldFocusTransfer.FromMap(both, Map(), new MapPoint(3, 4), null);
        session.TrySetCover(true);
        session.TrySwitch(WorldCapabilities.Scene3D, first);
        Assert.False(session.TryTakeSettledCoverChange());
        session.TrySetCover(false);
        session.TrySwitch(WorldCapabilities.Map2D, second);
        Assert.False(session.CompleteFocus(first));
        Assert.False(session.TryTakeSettledCoverChange());
        Assert.True(session.CompleteFocus(second));
        Assert.True(session.TryTakeSettledCoverChange());
        Assert.False(session.IsCoverShown);
        Assert.False(session.TryTakeSettledCoverChange());
    }

    [Fact]
    public void ReplacingAPendingTransferSettlesAChangeWithoutApplyingItsFocus()
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        var both = Find(catalog, "both");
        session.Reset(catalog);
        session.BeginEntry(both, null);
        var focus = WorldFocusTransfer.FromMap(both, Map(), new MapPoint(2, 4), null);
        session.TrySetCover(true);
        session.TrySwitch(WorldCapabilities.Scene3D, focus);
        Assert.False(session.TryTakeSettledCoverChange());
        session.TrySwitch(WorldCapabilities.Map2D, null);
        Assert.True(session.TryTakeSettledCoverChange());
        Assert.False(session.CompleteFocus(focus));
        Assert.False(session.TryTakeSettledCoverChange());
    }

    [Theory]
    [InlineData("both", WorldCapabilities.Scene3D, true, true)]
    [InlineData("both", WorldCapabilities.Map2D, true, false)]
    [InlineData("both", WorldCapabilities.Scene3D, false, false)]
    [InlineData("map", WorldCapabilities.Scene3D, true, false)]
    public void EntryKeepsACoverOnlyForAnOfferedResolvedScene(string nextId, WorldCapabilities requested,
        bool offered, bool kept)
    {
        var session = new WorldViewerSession();
        var catalog = Catalog();
        session.Reset(catalog);
        session.BeginEntry(Find(catalog, "scene"), null, coverOffered: true);
        Assert.False(session.IsCoverShown);
        session.TrySetCover(true);
        Assert.True(session.TryTakeSettledCoverChange());
        session.BeginEntry(Find(catalog, nextId), requested, offered);
        Assert.Equal(kept, session.IsCoverShown);
        Assert.Equal(!kept, session.TryTakeSettledCoverChange());
        Assert.False(session.TryTakeSettledCoverChange());
        session.Reset(null);
        Assert.False(session.IsCoverShown);
        Assert.Equal(kept, session.TryTakeSettledCoverChange());
        Assert.False(session.TryTakeSettledCoverChange());
    }

    /// <summary>Builds a catalog with entries offering both views, one view each, and none.</summary>
    /// <returns>A new catalog.</returns>
    private static WorldCatalog Catalog()
    {
        return new WorldCatalog(Generation, [new WorldCatalogGroup("g", "Group")],
        [
            Entry("both", WorldCapabilities.Map2D | WorldCapabilities.Scene3D), Entry("map", WorldCapabilities.Map2D),
            Entry("scene", WorldCapabilities.Scene3D), Entry("none", WorldCapabilities.None)
        ]);
    }

    /// <summary>Creates an entry of the fixture generation.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="capabilities">The views it offers.</param>
    /// <returns>The entry.</returns>
    private static WorldEntry Entry(string id, WorldCapabilities capabilities)
    {
        return new WorldEntry(id, id, WorldEntryKind.Other, "g", capabilities, Generation);
    }

    /// <summary>Finds an entry the fixture contains.</summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="id">The identity.</param>
    /// <returns>The entry.</returns>
    private static WorldEntry Find(WorldCatalog catalog, string id)
    {
        Assert.True(catalog.TryGetEntry(id, out var entry));
        return entry;
    }

    /// <summary>Creates a small mapped map document.</summary>
    /// <returns>The map.</returns>
    private static MapDocument Map()
    {
        return new MapDocument(new InspectionDomain(new object(), Generation, new object(), new object(),
                new object(), 0), new MapCoordinateSpace("w", null, "u", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY),
            new MapRectangle(0, 0, 10, 10), []);
    }
}
