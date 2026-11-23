using System.Collections.Frozen;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Copied map-space input and visibility for one provider query.</summary>
/// <remarks>
///     The init-only <see cref="VisibleCategories" />, <see cref="Scale" /> and <see cref="IncludeDisabled" /> carry the
///     marker filters and zoom that marker hit tests need; providers that ignore markers are unaffected by them.
/// </remarks>
public sealed class MapInspectionContext
{
    private readonly double? _scale;
    private readonly IReadOnlySet<string>? _visibleCategories;

    /// <summary>Retains a finite map point, nonnegative map-unit tolerance, and an immutable visibility snapshot.</summary>
    public MapInspectionContext(MapPoint point, double tolerance, IReadOnlySet<string> visibleLayers)
    {
        MapValidation.Point(point, nameof(point));
        if (!double.IsFinite(tolerance) || tolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        }

        ArgumentNullException.ThrowIfNull(visibleLayers);
        if (visibleLayers.Count > MapLimits.MaximumLayers)
        {
            throw new ArgumentOutOfRangeException(nameof(visibleLayers));
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in visibleLayers)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            if (ids.Count >= MapLimits.MaximumLayers && !ids.Contains(id))
            {
                throw new ArgumentOutOfRangeException(nameof(visibleLayers));
            }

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

    /// <summary>Gets the copied visible marker category identities, or null when categories are not filtered (the default).</summary>
    /// <exception cref="ArgumentException">An identity is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The set exceeds the category limit.</exception>
    public IReadOnlySet<string>? VisibleCategories
    {
        get => _visibleCategories;
        init => _visibleCategories = value is null
            ? null
            : MapValidation.IdentitySet(value, MapLimits.MaximumCategories, nameof(VisibleCategories));
    }

    /// <summary>
    ///     Gets the view scale in device-independent pixels per map unit, or null when unknown (the default); marker
    ///     styles need it to convert pixel sizes and apply zoom thresholds.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The scale is outside the admitted viewport scale range.</exception>
    public double? Scale
    {
        get => _scale;
        init => _scale = value is not { } scale ||
                         (scale >= MapViewportState.MinScale && scale <= MapViewportState.MaxScale)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Scale));
    }

    /// <summary>Gets whether markers flagged disabled can be hit; false by default, as views hide them by default.</summary>
    public bool IncludeDisabled { get; init; }
}
