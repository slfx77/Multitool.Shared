// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Carries a focus between a world's 2D map and its 3D scene when they share one coordinate frame.</summary>
/// <remarks>
///     <see cref="MapFocus" /> alone transfers only within one inspection domain. A map and a scene of the same world
///     are usually different domains (their pickers differ), so these conversions require the same coordinate frame
///     (<see cref="MapCoordinateSpace.HasSameFrame" />) instead, and carry a selection only into the map's own domain.
///     Selection between views follows the shared numeric element identities, not this focus. The anchor chooses which
///     camera point is transferred: a flying or walking camera transfers its eye, an orbiting one its pivot. Moving the
///     camera keeps its height along the map plane normal, its orientation, lens and limits; after a move in walk mode,
///     create fresh motion state and advance it by zero time so the eye settles onto the ground. Callers check source
///     generation and view lifetime before applying a result.
/// </remarks>
public static class WorldFocus
{
    /// <summary>Captures where the 3D camera is as a focus on the map.</summary>
    /// <param name="map">The world's current map document.</param>
    /// <param name="sceneCoordinates">The coordinate space of the world scene the camera is in.</param>
    /// <param name="camera">The current camera.</param>
    /// <param name="anchor">Which camera point to capture.</param>
    /// <param name="selectedTarget">An optional selection from the map's own inspection domain.</param>
    /// <param name="focus">The map focus on success; otherwise null.</param>
    /// <returns>
    ///     False when the frames differ, the selection belongs to another domain, the frame has no world mapping or the
    ///     point is not representable in map coordinates.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The anchor is undefined.</exception>
    public static bool TryCapture(MapDocument map, MapCoordinateSpace sceneCoordinates, CameraNavigationState camera,
        WorldFocusAnchor anchor, InspectionTarget? selectedTarget, [NotNullWhen(true)] out MapFocus? focus)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(sceneCoordinates);
        ArgumentNullException.ThrowIfNull(camera);
        var point = Anchor(camera, anchor);
        focus = null;
        if (!map.Coordinates.HasSameFrame(sceneCoordinates) ||
            (selectedTarget is not null && !ReferenceEquals(selectedTarget.Domain, map.Domain)) ||
            !sceneCoordinates.TryFromWorld(point, out var mapPoint))
        {
            return false;
        }

        focus = new MapFocus(map.Domain, map.Coordinates, mapPoint, selectedTarget);
        return true;
    }

    /// <summary>Moves the 3D camera within the map plane so its anchor sits over a map focus.</summary>
    /// <param name="focus">A focus captured from the world's map.</param>
    /// <param name="sceneCoordinates">The coordinate space of the world scene the camera is in.</param>
    /// <param name="camera">The current camera; never changed.</param>
    /// <param name="anchor">Which camera point to place over the focus.</param>
    /// <param name="next">The moved camera on success; the original camera on failure.</param>
    /// <returns>
    ///     False when the frames differ, the frame has no world mapping, or the moved camera is not representable or
    ///     violates the camera's limits.
    /// </returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The anchor is undefined.</exception>
    public static bool TryApply(MapFocus focus, MapCoordinateSpace sceneCoordinates, CameraNavigationState camera,
        WorldFocusAnchor anchor, out CameraNavigationState next)
    {
        ArgumentNullException.ThrowIfNull(focus);
        ArgumentNullException.ThrowIfNull(sceneCoordinates);
        ArgumentNullException.ThrowIfNull(camera);
        var point = Anchor(camera, anchor);
        next = camera;
        if (!focus.Coordinates.HasSameFrame(sceneCoordinates) ||
            !sceneCoordinates.TryMoveInPlane(point, focus.Point, out var moved))
        {
            return false;
        }

        if (moved == point)
        {
            return true;
        }

        try
        {
            if (anchor == WorldFocusAnchor.Pivot)
            {
                next = CameraNavigation.Recenter(camera, moved);
                return true;
            }

            var eye = camera.Pose.Position;
            var pivot = new Vector3((float)(camera.Pivot.X + ((double)moved.X - eye.X)),
                (float)(camera.Pivot.Y + ((double)moved.Y - eye.Y)),
                (float)(camera.Pivot.Z + ((double)moved.Z - eye.Z)));
            if (!float.IsFinite(pivot.X) || !float.IsFinite(pivot.Y) || !float.IsFinite(pivot.Z))
            {
                return false;
            }

            next = new CameraNavigationState(camera, moved, pivot);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or ArithmeticException)
        {
            next = camera;
            return false;
        }
    }

    /// <summary>Selects the anchored camera point.</summary>
    /// <param name="camera">The camera.</param>
    /// <param name="anchor">The anchor.</param>
    /// <returns>The eye or the pivot.</returns>
    private static Vector3 Anchor(CameraNavigationState camera, WorldFocusAnchor anchor)
    {
        return anchor switch
        {
            WorldFocusAnchor.Pivot => camera.Pivot,
            WorldFocusAnchor.Eye => camera.Pose.Position,
            _ => throw new ArgumentOutOfRangeException(nameof(anchor))
        };
    }
}
