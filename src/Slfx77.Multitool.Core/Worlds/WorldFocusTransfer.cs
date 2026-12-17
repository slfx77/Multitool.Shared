// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     A world viewer's place and selection while it switches one catalog entry between its 2D map and its 3D scene:
///     the entry, a map point in the shared frame and the selected element identity.
/// </summary>
/// <remarks>
///     This is the host side of Bethesda Multitool's <c>WorldViewFocus</c>, with the entry identity in place of the
///     worldspace combo index and the full element identity in place of the selected reference. It reproduces the World
///     tab's two directions exactly. From the map, the view center is clamped into the entry's
///     <see cref="WorldEntry.DefaultFrame" /> (else the map bounds), because the 3D camera is moved straight onto it and
///     must land among the authored content; applied to the scene, the camera's eye moves there keeping its height,
///     orientation and lens (<see cref="WorldFocus.TryApply" /> with <see cref="WorldFocusAnchor.Eye" />). From the
///     scene, the eye's map position is taken unclamped and the map is centered on it keeping its zoom. Transfers are
///     immutable; applying one never changes the camera it is given.
/// </remarks>
public sealed class WorldFocusTransfer
{
    /// <summary>Retains a validated transfer.</summary>
    /// <param name="entryId">The catalog entry the focus belongs to.</param>
    /// <param name="coordinates">The frame of <paramref name="point" />.</param>
    /// <param name="point">The map point.</param>
    /// <param name="elementId">The selected element, or null.</param>
    private WorldFocusTransfer(string entryId, MapCoordinateSpace coordinates, MapPoint point, ulong? elementId)
    {
        EntryId = entryId;
        Coordinates = coordinates;
        Point = point;
        ElementId = elementId;
    }

    /// <summary>Gets the identity of the catalog entry the focus was captured in.</summary>
    public string EntryId { get; }

    /// <summary>Gets the coordinate frame of <see cref="Point" />, shared by the entry's map and scene.</summary>
    public MapCoordinateSpace Coordinates { get; }

    /// <summary>Gets the focused map point: the clamped 2D view center, or the 3D eye projected onto the map plane.</summary>
    public MapPoint Point { get; }

    /// <summary>Gets the full identity of the selected element, carried unchanged into the other view; null for none.</summary>
    public ulong? ElementId { get; }

    /// <summary>Gets the rectangle a map focus is clamped into: the entry's default frame, else the map bounds.</summary>
    /// <param name="entry">The catalog entry.</param>
    /// <param name="map">The entry's map.</param>
    /// <returns>The clamp rectangle, which is also the rectangle a fit frames.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static MapRectangle ResolveClampArea(WorldEntry entry, MapDocument map)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(map);
        return entry.DefaultFrame ?? map.Bounds;
    }

    /// <summary>Clamps a point into a rectangle, edges included.</summary>
    /// <param name="point">A finite point.</param>
    /// <param name="area">The rectangle.</param>
    /// <returns>The nearest point of the rectangle; the point itself when it is inside.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The point is not finite or the rectangle is uninitialized.</exception>
    public static MapPoint Clamp(MapPoint point, MapRectangle area)
    {
        MapValidation.Point(point, nameof(point));
        MapValidation.Rectangle(area, nameof(area));
        return new MapPoint(Math.Clamp(point.X, area.X, area.Right), Math.Clamp(point.Y, area.Y, area.Bottom));
    }

    /// <summary>Captures a map view only when it names a place beyond the entry's default framing or selects an element.</summary>
    /// <param name="entry">The catalog entry the map belongs to.</param>
    /// <param name="map">The entry's current map document.</param>
    /// <param name="view">The current viewport, or null before layout.</param>
    /// <param name="elementId">The selected element, or null.</param>
    /// <returns>The clamped focus, or null before layout or at the unselected default center.</returns>
    /// <remarks>
    ///     Default framing uses the entry's authored frame, else the map bounds. It is independent of any intermediate
    ///     full-document fit during installation. Centered zoom and resize preserve home; a center displacement of at
    ///     least half a DIP on either axis carries a focus, as does a selection even at home.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The entry or map is null.</exception>
    public static WorldFocusTransfer? FromMapView(WorldEntry entry, MapDocument map, MapViewportState? view,
        ulong? elementId)
    {
        var home = ResolveClampArea(entry, map).Center;
        if (view is null || (elementId is null && Math.Abs(view.Center.X - home.X) * view.Scale < .5 &&
                             Math.Abs(view.Center.Y - home.Y) * view.Scale < .5))
        {
            return null;
        }

        return FromMap(entry, map, view.Center, elementId);
    }

    /// <summary>Captures the 2D view as a focus for the 3D scene: the view center clamped into the clamp area.</summary>
    /// <param name="entry">The catalog entry the map belongs to.</param>
    /// <param name="map">The entry's current map document.</param>
    /// <param name="center">The map view's current center.</param>
    /// <param name="elementId">The selected element, or null.</param>
    /// <returns>The focus.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The center is not finite.</exception>
    public static WorldFocusTransfer FromMap(WorldEntry entry, MapDocument map, MapPoint center, ulong? elementId)
    {
        var area = ResolveClampArea(entry, map);
        return new WorldFocusTransfer(entry.Id, map.Coordinates, Clamp(center, area), elementId);
    }

    /// <summary>Captures the 3D camera as a focus for the 2D map: the eye's map position, unclamped.</summary>
    /// <param name="entry">The catalog entry the scene belongs to.</param>
    /// <param name="map">The entry's map, whose frame the scene must share.</param>
    /// <param name="scene">The entry's scene document.</param>
    /// <param name="camera">The current camera.</param>
    /// <param name="elementId">The selected element, or null.</param>
    /// <param name="focus">The focus on success; otherwise null.</param>
    /// <returns>False when the frames differ, the frame has no world mapping or the eye is not representable.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool TryFromScene(WorldEntry entry, MapDocument map, WorldSceneDocument scene,
        CameraNavigationState camera, ulong? elementId, [NotNullWhen(true)] out WorldFocusTransfer? focus)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(scene);
        focus = null;
        if (!WorldFocus.TryCapture(map, scene.Coordinates, camera, WorldFocusAnchor.Eye, null, out var captured))
        {
            return false;
        }

        focus = new WorldFocusTransfer(entry.Id, map.Coordinates, captured.Point, elementId);
        return true;
    }

    /// <summary>Computes the map area the World tab frames when navigating to an element's marker.</summary>
    /// <param name="map">The map document; its grid supplies the cell size.</param>
    /// <param name="marker">The element's marker.</param>
    /// <returns>A square centered on the marker.</returns>
    /// <remarks>
    ///     Bethesda Multitool frames a radius of half a cell around an object without bounds, else the larger of three
    ///     times its bounds and a quarter cell, and shows four radii across. Here the cell is the map grid's larger cell
    ///     dimension, or one sixteenth of the larger map bounds dimension without a grid, and the bounds are the
    ///     marker footprint's largest edge offset. For a 4,096-unit cell this is exactly the World tab's 2,048 and
    ///     1,024 units.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The map is null.</exception>
    /// <exception cref="ArgumentException">The marker is the uninitialized default value.</exception>
    public static MapRectangle FrameElement(MapDocument map, MapMarker marker)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (!marker.IsInitialized)
        {
            throw new ArgumentException("The marker is uninitialized.", nameof(marker));
        }

        var cell = map.Grid is { } grid
            ? Math.Max(grid.CellWidth, grid.CellHeight)
            : Math.Max(map.Bounds.Width, map.Bounds.Height) / 16;
        var radius = marker.Footprint is { } footprint
            ? Math.Max(3 * Math.Max(Math.Max(Math.Abs(footprint.Left), Math.Abs(footprint.Right)),
                Math.Max(Math.Abs(footprint.Top), Math.Abs(footprint.Bottom))), cell / 4)
            : cell / 2;
        var side = 4 * radius;
        return new MapRectangle(marker.Position.X - side / 2, marker.Position.Y - side / 2, side, side);
    }

    /// <summary>Tests whether this focus belongs to an entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>True for the same entry identity.</returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public bool IsFor(WorldEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return string.Equals(EntryId, entry.Id, StringComparison.Ordinal);
    }

    /// <summary>Moves a 3D camera so its eye stands over the focus, keeping height, orientation, lens and limits.</summary>
    /// <param name="map">The entry's map document, which supplies the focus's frame and domain.</param>
    /// <param name="scene">The entry's scene document.</param>
    /// <param name="camera">The current camera; never changed.</param>
    /// <param name="next">The moved camera on success; the original camera otherwise.</param>
    /// <returns>False when the map or scene frame differs from the focus frame or the move is not representable.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public bool TryApplyToScene(MapDocument map, WorldSceneDocument scene, CameraNavigationState camera,
        out CameraNavigationState next)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(camera);
        next = camera;
        if (!Coordinates.HasSameFrame(map.Coordinates))
        {
            return false;
        }

        var focus = new MapFocus(map.Domain, map.Coordinates, Point);
        return WorldFocus.TryApply(focus, scene.Coordinates, camera, WorldFocusAnchor.Eye, out next);
    }

    /// <summary>Gets the map center that puts the focus in the middle of the 2D view.</summary>
    /// <param name="map">The entry's map document.</param>
    /// <param name="center">The center on success; otherwise the focus point.</param>
    /// <returns>False when the map's frame differs from the focus frame.</returns>
    /// <exception cref="ArgumentNullException">The map is null.</exception>
    public bool TryApplyToMap(MapDocument map, out MapPoint center)
    {
        ArgumentNullException.ThrowIfNull(map);
        center = Point;
        return Coordinates.HasSameFrame(map.Coordinates);
    }
}
