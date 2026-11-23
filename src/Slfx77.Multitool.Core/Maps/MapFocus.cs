using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A source-bound map position and selection transferable only to the same explicit coordinate frame.</summary>
public sealed class MapFocus
{
    /// <summary>Retains a finite position and optional selection from the exact supplied inspection domain.</summary>
    /// <exception cref="ArgumentException">Selection belongs to a different source or catalog mapping.</exception>
    public MapFocus(InspectionDomain domain, MapCoordinateSpace coordinates, MapPoint point,
        InspectionTarget? selectedTarget = null)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(coordinates);
        MapValidation.Point(point, nameof(point));
        if (selectedTarget is not null && !ReferenceEquals(selectedTarget.Domain, domain))
        {
            throw new ArgumentException("The selected occurrence belongs to a different inspection domain.",
                nameof(selectedTarget));
        }

        Domain = domain;
        Coordinates = coordinates;
        Point = point;
        SelectedTarget = selectedTarget;
    }

    /// <summary>Gets the exact source/catalog domain for rejecting stale focus.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Gets the coordinate identity and explicit mapping associated with the position.</summary>
    public MapCoordinateSpace Coordinates { get; }

    /// <summary>Gets the position in map coordinates.</summary>
    public MapPoint Point { get; }

    /// <summary>Gets the optional selected source occurrence.</summary>
    public InspectionTarget? SelectedTarget { get; }

    /// <summary>Rejects replaced sources, different occurrence mappings, worlds, cells, units, or axis conventions.</summary>
    public bool IsCompatibleWith(MapDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return IsCompatibleWith(document.Domain, document.Coordinates);
    }

    /// <summary>Checks the expected exact inspection domain and explicit world/cell coordinate frame.</summary>
    /// <param name="domain">The destination's current source/catalog/provider binding, compared by reference.</param>
    /// <param name="coordinates">The destination's explicit coordinate identity and basis.</param>
    /// <returns>True only for the same domain reference and matching frame.</returns>
    public bool IsCompatibleWith(InspectionDomain domain, MapCoordinateSpace coordinates)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(coordinates);
        return ReferenceEquals(Domain, domain) && Coordinates.HasSameFrame(coordinates);
    }

    /// <summary>Captures the active camera pivot in map coordinates with an optional exact-domain selected occurrence.</summary>
    /// <param name="domain">The caller's current source/catalog/provider identity.</param>
    /// <param name="coordinates">The explicit mapping from map units to the camera's document coordinates.</param>
    /// <param name="camera">The active camera, including its projection's actual pivot.</param>
    /// <param name="selectedTarget">Optional selection from exactly the supplied domain.</param>
    /// <param name="focus">The owned immutable focus on success; null on failure.</param>
    /// <returns>False for a stale selection, absent world mapping or unrepresentable map coordinates.</returns>
    /// <remarks>
    ///     The caller must check source cancellation and view lifetime before capture and before applying the
    ///     result. Domain objects are borrowed identity markers and do not own or independently expire a source.
    /// </remarks>
    public static bool TryCreate(InspectionDomain domain, MapCoordinateSpace coordinates, CameraNavigationState camera,
        InspectionTarget? selectedTarget, [NotNullWhen(true)] out MapFocus? focus)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(coordinates);
        ArgumentNullException.ThrowIfNull(camera);
        focus = null;
        if ((selectedTarget is not null && !ReferenceEquals(selectedTarget.Domain, domain)) ||
            !coordinates.TryFromWorld(camera.Pivot, out var point))
        {
            return false;
        }

        focus = new MapFocus(domain, coordinates, point, selectedTarget);
        return true;
    }

    /// <summary>Translates the active camera within its explicit map plane while preserving height, roll, lens and limits.</summary>
    /// <param name="domain">The destination's current exact inspection domain; a replaced binding rejects stale focus.</param>
    /// <param name="coordinates">The destination's current explicit map frame.</param>
    /// <param name="camera">The valid immutable camera to move, never changed by this method.</param>
    /// <param name="next">The complete translated camera on success; the original camera on failure.</param>
    /// <returns>False for incompatible identities, absent mapping, overflow or an unrepresentable bounded camera.</returns>
    /// <remarks>
    ///     The signed normal component of the existing pivot and eye is retained, rather than guessing
    ///     terrain elevation. Native callers own source cancellation, view activation and selection publication;
    ///     they must recheck their current binding before publishing this immutable result.
    /// </remarks>
    public bool TryApplyToCamera(InspectionDomain domain, MapCoordinateSpace coordinates, CameraNavigationState camera,
        out CameraNavigationState next)
    {
        ArgumentNullException.ThrowIfNull(camera);
        next = camera;
        if (!IsCompatibleWith(domain, coordinates) ||
            !coordinates.TryMoveInPlane(camera.Pivot, Point, out var pivot))
        {
            return false;
        }

        try
        {
            next = CameraNavigation.Recenter(camera, pivot);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or ArithmeticException)
        {
            return false;
        }
    }
}
