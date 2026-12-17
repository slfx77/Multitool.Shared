// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks the host's 2D/3D switch: clamping, the eye anchor, frames, identity carry and element framing.</summary>
public sealed class WorldFocusTransferTests
{
    private const long Generation = 4;

    /// <summary>The map center is clamped into the entry's default frame, else the map bounds, edges included.</summary>
    /// <remarks>Control: a center already inside is kept exactly.</remarks>
    [Fact]
    public void MapFocusClampsIntoTheDefaultFrameElseTheBounds()
    {
        var map = Map(Frame());
        var framed = Entry(new MapRectangle(0, 0, 1000, 1000));
        Assert.Equal(new MapPoint(1000, 0),
            WorldFocusTransfer.FromMap(framed, map, new MapPoint(5000, -20), null).Point);
        Assert.Equal(new MapPoint(250, 750),
            WorldFocusTransfer.FromMap(framed, map, new MapPoint(250, 750), null).Point);
        Assert.Equal(new MapPoint(4096, -4096),
            WorldFocusTransfer.FromMap(Entry(), map, new MapPoint(5000, -5000), null).Point);
        Assert.Equal(new MapRectangle(-4096, -4096, 8192, 8192), WorldFocusTransfer.ResolveClampArea(Entry(), map));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldFocusTransfer.Clamp(new MapPoint(double.NaN, 0), new MapRectangle(0, 0, 1, 1)));
    }

    /// <summary>
    ///     Applied to the scene, the eye stands over the focus (map Y is minus world Y here), keeping its height, view
    ///     direction, lens and eye-to-pivot offset.
    /// </summary>
    /// <remarks>Control: the pivot is not placed at the focus, which a pivot anchor would do.</remarks>
    [Fact]
    public void MapFocusMovesTheEyeKeepingHeightAndView()
    {
        var map = Map(Frame());
        var camera = Camera();
        var focus = WorldFocusTransfer.FromMap(Entry(), map, new MapPoint(-50, -1000), null);
        Assert.True(focus.TryApplyToScene(map, Scene(Frame()), camera, out var moved));
        Assert.Equal(new Vector3(-50, 1000, 700), moved.Pose.Position);
        Assert.Equal(new Vector3(-50, 1100, 650), moved.Pivot);
        Assert.Equal(camera.Pose.Forward, moved.Pose.Forward);
        Assert.Same(camera.Lens, moved.Lens);
        Assert.NotEqual(new Vector3(-50, 1000, 650), moved.Pivot);
    }

    /// <summary>From the scene, the eye is taken unclamped and centers the map exactly there.</summary>
    /// <remarks>Control: the same point captured from the map is clamped to the bounds edge 4,096.</remarks>
    [Fact]
    public void SceneFocusUsesTheEyeUnclamped()
    {
        var map = Map(Frame());
        var camera = new CameraNavigationState(new Vector3(9000, 200, 700), new Vector3(9000, 300, 650),
            Vector3.UnitZ, CameraLens.Perspective(1.1f, .25f, 100_000), new CameraNavigationLimits(1, 1000, 1, 100));
        Assert.True(WorldFocusTransfer.TryFromScene(Entry(), map, Scene(Frame()), camera, null, out var focus));
        Assert.Equal(new MapPoint(9000, -200), focus.Point);
        Assert.True(focus.TryApplyToMap(map, out var center));
        Assert.Equal(new MapPoint(9000, -200), center);
        Assert.Equal(new MapPoint(4096, -200), WorldFocusTransfer.FromMap(Entry(), map, focus.Point, null).Point);
    }

    /// <summary>A switch to 3D and back returns the map center within float precision.</summary>
    [Fact]
    public void FocusRoundTripsBetweenMapAndScene()
    {
        var map = Map(Frame());
        var scene = Scene(Frame());
        var start = new MapPoint(1234.5, -2345.25);
        Assert.True(WorldFocusTransfer.FromMap(Entry(), map, start, null)
            .TryApplyToScene(map, scene, Camera(), out var moved));
        Assert.True(WorldFocusTransfer.TryFromScene(Entry(), map, scene, moved, null, out var back));
        Assert.Equal(start.X, back.Point.X, 1e-3);
        Assert.Equal(start.Y, back.Point.Y, 1e-3);
    }

    /// <summary>The selected element identity travels unchanged, including identities beyond 32 bits.</summary>
    /// <remarks>Control: two identities that share their low 32 bits stay distinct.</remarks>
    [Fact]
    public void ElementIdentitiesTravelWhole()
    {
        var map = Map(Frame());
        const ulong high = 0xFFFF_FFFF_0000_0001;
        const ulong low = 0x1_0000_0001;
        Assert.Equal(high, WorldFocusTransfer.FromMap(Entry(), map, default, high).ElementId);
        Assert.True(WorldFocusTransfer.TryFromScene(Entry(), map, Scene(Frame()), Camera(), low, out var focus));
        Assert.Equal(low, focus.ElementId);
        Assert.NotEqual(high, focus.ElementId);
        Assert.Null(WorldFocusTransfer.FromMap(Entry(), map, default, null).ElementId);
    }

    /// <summary>A focus applies only to documents of its own frame and reports its entry.</summary>
    [Fact]
    public void OtherFramesAndEntriesAreRejected()
    {
        var map = Map(Frame());
        var otherCell = new MapCoordinateSpace("wrld", "cell", "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
        var focus = WorldFocusTransfer.FromMap(Entry(), map, new MapPoint(10, 10), null);
        var camera = Camera();
        Assert.False(focus.TryApplyToScene(Map(otherCell), Scene(Frame()), camera, out var kept));
        Assert.Same(camera, kept);
        Assert.False(focus.TryApplyToScene(map, Scene(otherCell), camera, out kept));
        Assert.Same(camera, kept);
        Assert.False(focus.TryApplyToMap(Map(otherCell), out _));
        Assert.False(WorldFocusTransfer.TryFromScene(Entry(), map, Scene(otherCell), camera, null, out var none));
        Assert.Null(none);
        Assert.True(focus.IsFor(Entry()));
        Assert.False(focus.IsFor(new WorldEntry("other", "", WorldEntryKind.Exterior, "worlds",
            WorldCapabilities.Map2D, Generation)));
    }

    /// <summary>
    ///     Navigating to an element frames four radii: half a 4,096-unit cell without a footprint and the larger of three
    ///     footprint extents and a quarter cell otherwise, exactly the World tab's 2,048 and 1,024 units.
    /// </summary>
    [Fact]
    public void ElementFramesMatchTheWorldTab()
    {
        var gridded = Map(Frame(), new MapGrid(new MapPoint(0, 0), 4096, 4096, true));
        var plain = new MapMarker(1, new MapPoint(100, 200), "a");
        Assert.Equal(new MapRectangle(100 - 4096, 200 - 4096, 8192, 8192),
            WorldFocusTransfer.FrameElement(gridded, plain));
        var small = new MapMarker(2, new MapPoint(0, 0), "b", footprint: new MapMarkerFootprint(-100, -50, 100, 50));
        Assert.Equal(new MapRectangle(-2048, -2048, 4096, 4096), WorldFocusTransfer.FrameElement(gridded, small));
        var large = new MapMarker(3, new MapPoint(0, 0), "c", footprint: new MapMarkerFootprint(-1000, -10, 2000, 10));
        Assert.Equal(new MapRectangle(-12_000, -12_000, 24_000, 24_000),
            WorldFocusTransfer.FrameElement(gridded, large));
        // Without a grid the cell is a sixteenth of the 8,192-unit bounds: 512 units.
        var origin = new MapMarker(4, new MapPoint(0, 0), "d");
        Assert.Equal(new MapRectangle(-512, -512, 1024, 1024), WorldFocusTransfer.FrameElement(Map(Frame()), origin));
        Assert.Equal(new MapRectangle(-600, -600, 1200, 1200), WorldFocusTransfer.FrameElement(Map(Frame()), small));
        Assert.Throws<ArgumentException>(() => WorldFocusTransfer.FrameElement(gridded, default));
    }

    /// <summary>
    ///     The selected entry's final frame stays home whether document installation already had a surface or awaited
    ///     layout.
    /// </summary>
    /// <param name="layoutReady">Whether SetDocument first exposes its full-bounds fit before the entry's FrameArea.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefaultMapFocusDoesNotDependOnTheFirstLayout(bool layoutReady)
    {
        var map = Map(Frame());
        var area = new MapRectangle(100, 200, 400, 600);
        var entry = Entry(area);
        var initial = layoutReady ? MapViewportState.Fit(map.Bounds, 800, 600) : null;
        if (layoutReady)
        {
            // SetDocument can report this transient fit before the host calls FrameArea for the selected entry.
            Assert.NotNull(WorldFocusTransfer.FromMapView(entry, map, initial, null));
        }
        else
        {
            Assert.Null(WorldFocusTransfer.FromMapView(entry, map, initial, null));
        }

        var framed = initial?.Frame(area) ?? MapViewportState.Fit(area, 800, 600);
        Assert.Equal(area.Center, framed.Center);
        Assert.Null(WorldFocusTransfer.FromMapView(entry, map, framed, null));
        Assert.Null(WorldFocusTransfer.FromMapView(entry, map, framed.Resize(1100, 500), null));
    }

    /// <summary>
    ///     Without an entry frame, centered zoom remains home while a pan or cursor-anchored off-center zoom carries its
    ///     actual place.
    /// </summary>
    [Fact]
    public void MapFocusPreservesTheExistingCenterOnlyHomePolicy()
    {
        var map = Map(Frame());
        var entry = Entry();
        var home = MapViewportState.Fit(map.Bounds, 800, 600);
        Assert.Null(WorldFocusTransfer.FromMapView(entry, map, home.ZoomAt(new MapPoint(400, 300), 2), null));
        var panned = home.Pan(80, -40);
        var panFocus = WorldFocusTransfer.FromMapView(entry, map, panned, null);
        Assert.NotNull(panFocus);
        Assert.Equal(panned.Center, panFocus.Point);
        var zoomed = home.ZoomAt(new MapPoint(200, 150), 2);
        var zoomFocus = WorldFocusTransfer.FromMapView(entry, map, zoomed, null);
        Assert.NotNull(zoomFocus);
        Assert.Equal(zoomed.Center, zoomFocus.Point);
    }

    /// <summary>An explicit selection at the authored home still carries its exact element identity and location.</summary>
    [Fact]
    public void SelectedElementAtMapHomeStillCarriesFocus()
    {
        var map = Map(Frame());
        var area = new MapRectangle(100, 200, 400, 600);
        const ulong selected = 0xFFFF_FFFF_0000_0001;
        var focus = WorldFocusTransfer.FromMapView(Entry(area), map, MapViewportState.Fit(area, 800, 600), selected);
        Assert.NotNull(focus);
        Assert.Equal(selected, focus.ElementId);
        Assert.Equal(area.Center, focus.Point);
    }

    /// <summary>Home tolerance remains strictly less than half a DIP on each axis at the current zoom.</summary>
    /// <param name="vertical">Whether the displacement is on the map's vertical axis.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapHomeToleranceRetainsItsHalfDipBoundary(bool vertical)
    {
        var map = Map(Frame());
        var entry = Entry();
        var near = new MapPoint(vertical ? 0 : .24, vertical ? -.24 : 0);
        var edge = new MapPoint(vertical ? 0 : .25, vertical ? -.25 : 0);
        Assert.Null(WorldFocusTransfer.FromMapView(entry, map, new MapViewportState(near, 2, 800, 600), null));
        var focus = WorldFocusTransfer.FromMapView(entry, map, new MapViewportState(edge, 2, 800, 600), null);
        Assert.NotNull(focus);
        Assert.Equal(edge, focus.Point);
    }

    /// <summary>Unknown or unsupported ground does not invalidate a deliberate focus for a flying camera.</summary>
    /// <param name="canSampleGround">Whether this provider offers queries whose floor is unknown at the destination.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingGroundDoesNotRejectDeliberateMapFocus(bool canSampleGround)
    {
        var coordinates = Frame();
        var map = Map(coordinates);
        var collision = new MissingGroundCollision(canSampleGround);
        var scene = new WorldSceneDocument(coordinates, Vector3.UnitZ, new SceneUnits(1 / 69.99125),
            new Bounds3(new Vector3(-4096, -4096, 0), new Vector3(4096, 4096, 1024)))
        {
            Collision = collision
        };
        var focus = WorldFocusTransfer.FromMapView(Entry(), map,
            new MapViewportState(new MapPoint(200, 400), 1, 800, 600), null);
        Assert.NotNull(focus);
        var camera = Camera();
        Assert.True(focus.TryApplyToScene(map, scene, camera, out var moved));
        Assert.Equal(new Vector3(200, -400, 700), moved.Pose.Position);
        Assert.Equal(camera.Pose.Forward, moved.Pose.Forward);
        Assert.Same(camera.Lens, moved.Lens);
        Assert.Equal(0, collision.GroundQueries);
    }

    /// <summary>Creates the north-up frame of a Z-up world: map X = world X, map Y = -world Y.</summary>
    /// <returns>A new, equal-framed coordinate space.</returns>
    private static MapCoordinateSpace Frame()
    {
        return new MapCoordinateSpace("wrld", null, "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
    }

    /// <summary>Creates a map document spanning -4,096 to 4,096 on both axes.</summary>
    /// <param name="coordinates">The frame.</param>
    /// <param name="grid">An optional grid.</param>
    /// <returns>The map.</returns>
    private static MapDocument Map(MapCoordinateSpace coordinates, MapGrid? grid = null)
    {
        return new MapDocument(new InspectionDomain(new object(), Generation, new object(), new object(),
            new object(), 1), coordinates, new MapRectangle(-4096, -4096, 8192, 8192), [], MapLegend.Empty, grid);
    }

    /// <summary>Creates a Z-up scene in a frame.</summary>
    /// <param name="coordinates">The frame.</param>
    /// <returns>The scene.</returns>
    private static WorldSceneDocument Scene(MapCoordinateSpace coordinates)
    {
        return new WorldSceneDocument(coordinates, Vector3.UnitZ, new SceneUnits(1 / 69.99125),
            new Bounds3(new Vector3(-4096, -4096, 0), new Vector3(4096, 4096, 1024)));
    }

    /// <summary>Creates an entry offering both views, optionally with a default frame.</summary>
    /// <param name="frame">The default frame, or null.</param>
    /// <returns>The entry.</returns>
    private static WorldEntry Entry(MapRectangle? frame = null)
    {
        return new WorldEntry("wrld", "World", WorldEntryKind.Exterior, "worlds",
            WorldCapabilities.Map2D | WorldCapabilities.Scene3D, Generation) { DefaultFrame = frame };
    }

    /// <summary>Creates a camera standing at (100, 200, 700) looking north and down at (100, 300, 650).</summary>
    /// <returns>A camera.</returns>
    private static CameraNavigationState Camera()
    {
        return new CameraNavigationState(new Vector3(100, 200, 700), new Vector3(100, 300, 650), Vector3.UnitZ,
            CameraLens.Perspective(1.1f, .25f, 100_000), new CameraNavigationLimits(1, 1000, 1, 100));
    }

    /// <summary>Exposes the collision contract's unknown-ground result without constraining free camera placement.</summary>
    /// <param name="canSampleGround">Whether ground queries are supported.</param>
    private sealed class MissingGroundCollision(bool canSampleGround) : ICameraCollisionProvider
    {
        public bool CanSampleGround => canSampleGround;
        public bool CanSampleCeiling => false;
        public bool CanResolveHorizontal => false;
        public int GroundQueries { get; private set; }

        public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GroundQueries++;
            return null;
        }

        public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
        {
            return null;
        }

        public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
            CancellationToken cancellationToken)
        {
            return requestedDisplacement;
        }
    }
}
