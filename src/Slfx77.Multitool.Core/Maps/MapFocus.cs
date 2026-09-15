using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A source-bound map position and selection transferable only to the same explicit coordinate frame.</summary>
public sealed class MapFocus
{
    /// <summary>Retains a finite position and optional selection from the exact supplied inspection domain.</summary>
    /// <exception cref="ArgumentException">Selection belongs to a different source or catalog mapping.</exception>
    public MapFocus(InspectionDomain domain, MapCoordinateSpace coordinates, MapPoint point, InspectionTarget? selectedTarget = null)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(coordinates);
        MapValidation.Point(point, nameof(point));
        if (selectedTarget is not null && !ReferenceEquals(selectedTarget.Domain, domain))
            throw new ArgumentException("The selected occurrence belongs to a different inspection domain.", nameof(selectedTarget));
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
        return ReferenceEquals(Domain, document.Domain) && Coordinates.HasSameFrame(document.Coordinates);
    }
}
