using System.Collections.Frozen;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Copied map-space input and visibility for one provider query.</summary>
public sealed class MapInspectionContext
{
    /// <summary>Retains a finite map point, nonnegative map-unit tolerance, and an immutable visibility snapshot.</summary>
    public MapInspectionContext(MapPoint point, double tolerance, IReadOnlySet<string> visibleLayers)
    {
        MapValidation.Point(point, nameof(point));
        if (!double.IsFinite(tolerance) || tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        ArgumentNullException.ThrowIfNull(visibleLayers);
        if (visibleLayers.Count > MapLimits.MaximumLayers) throw new ArgumentOutOfRangeException(nameof(visibleLayers));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in visibleLayers)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            if (ids.Count >= MapLimits.MaximumLayers && !ids.Contains(id))
                throw new ArgumentOutOfRangeException(nameof(visibleLayers));
            ids.Add(id);
        }

        Point = point;
        Tolerance = tolerance;
        VisibleLayers = ids.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Gets the point in document coordinates.</summary>
    public MapPoint Point { get; }

    /// <summary>Gets hit-padding tolerance in map units, converted from screen units by the view.</summary>
    public double Tolerance { get; }

    /// <summary>Gets the copied, ordinally compared set of currently visible layer identities.</summary>
    public IReadOnlySet<string> VisibleLayers { get; }
}
