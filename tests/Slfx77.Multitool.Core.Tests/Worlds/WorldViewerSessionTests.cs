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
        Assert.Equal(WorldCapabilities.None, WorldViewerSession.ResolveView(Entry("none", WorldCapabilities.None), null));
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
