// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Finds the markers under a map point, ranked the way native world maps choose what a click selects.</summary>
/// <remarks>
///     A layer takes part when it is visible, its style is selectable, it is not superseded by a visible layer and,
///     with a known scale, the scale exceeds its style's <see cref="MapMarkerStyle.MinimumScale" />. A marker takes
///     part when its category is visible (uncategorized markers always are) and it is not disabled unless the context
///     includes disabled markers.
///     <para>
///         With a known scale, style sizes convert from device-independent pixels to map units; the context tolerance
///         is a floor under every converted radius and padding. When footprints apply (the scale exceeds
///         <see cref="MapMarkerStyle.FootprintMinimumScale" />) a marker with a footprint is hit inside its rotated,
///         padded footprint and one without is hit within <see cref="MapMarkerStyle.MinimumHitRadius" />; otherwise a
///         marker is hit within <see cref="MapMarkerStyle.ResolveHitRadius" />. Without a scale, the context tolerance
///         is the radius and the padding, and footprints apply unless the style disables them. Edges are inclusive.
///     </para>
///     <para>
///         Hits rank by style hit priority (higher first), then small before large footprints, then distance to the
///         marker position (nearer first), then drawing order (the layer drawn last first, then the marker drawn
///         last first). The ranking is total, so results are deterministic.
///     </para>
/// </remarks>
public static class MapMarkerHitTest
{
    /// <summary>The most hits returned, matching the shared map selection controller's result limit.</summary>
    public const int MaximumResults = 64;

    /// <summary>Returns the ranked markers under a point, best first.</summary>
    /// <param name="document">The map document whose layers, legend and marker sources are searched.</param>
    /// <param name="context">The point, tolerance, visible layers and categories, scale and disabled filter.</param>
    /// <param name="cancellationToken">Checked between layers and while scanning markers.</param>
    /// <returns>At most <see cref="MaximumResults" /> hits; the first is the one a click selects.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     A marker source returned an uninitialized marker, a category outside the legend or an invalid footprint radius.
    /// </exception>
    /// <exception cref="OperationCanceledException">The query was canceled.</exception>
    public static IReadOnlyList<MapMarkerHit> Query(MapDocument document, MapInspectionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var visibleCategories = VisibleCategories(document.Legend, context.VisibleCategories);
        var superseded = Superseded(document, context.VisibleLayers);
        var candidates = new List<Candidate>();
        var scratch = new List<MapMarker>();
        for (var layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = document.Layers[layerIndex];
            if (!context.VisibleLayers.Contains(layer.Id) || superseded.Contains(layer.Id))
            {
                continue;
            }

            var style = layer.MarkerStyle;
            if (!style.Selectable || (context.Scale is { } gate && !(gate > style.MinimumScale)))
            {
                continue;
            }

            var rules = new Rules(style, context);
            var scan = new Scan(layerIndex, style, rules, context, visibleCategories, candidates);
            var order = 0;
            foreach (var marker in layer.Markers)
            {
                if ((order & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                scan.Test(marker, order++);
            }

            if (layer.MarkerSource is not { } source)
            {
                continue;
            }

            var footprintRadius = source.MaximumFootprintRadius;
            if (double.IsNaN(footprintRadius) || footprintRadius < 0)
            {
                throw new InvalidDataException("A map marker source reported an invalid maximum footprint radius.");
            }

            // Padding extends both local axes; rotating its corner can add sqrt(2) times the padding to the reach.
            var footprintPadding = rules.FootprintsApply ? Math.Sqrt(2) * rules.Padding : rules.Padding;
            scratch.Clear();
            source.Query(Around(context.Point,
                    Math.Max(Math.Max(rules.Radius, rules.FallbackRadius), footprintRadius + footprintPadding)),
                scratch,
                cancellationToken);
            foreach (var marker in scratch)
            {
                if ((order & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (!marker.IsInitialized || marker.CategoryIndex >= document.Legend.Categories.Count)
                {
                    throw new InvalidDataException("A map marker source returned an invalid marker.");
                }

                scan.Test(marker, order++);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        candidates.Sort(Compare);
        var count = Math.Min(candidates.Count, MaximumResults);
        var hits = new MapMarkerHit[count];
        for (var index = 0; index < count; index++)
        {
            var candidate = candidates[index];
            hits[index] = new MapMarkerHit(candidate.Marker, document.Layers[candidate.LayerIndex].Id,
                candidate.LayerIndex, candidate.Distance, candidate.IsFootprintHit);
        }

        return Array.AsReadOnly(hits);
    }

    /// <summary>Resolves the legend ordinals that are visible, or null when categories are not filtered.</summary>
    /// <param name="legend">The document legend.</param>
    /// <param name="visible">The context's visible category identities.</param>
    /// <returns>A visibility flag per legend ordinal, or null.</returns>
    private static bool[]? VisibleCategories(MapLegend legend, IReadOnlySet<string>? visible)
    {
        if (visible is null)
        {
            return null;
        }

        var flags = new bool[legend.Categories.Count];
        for (var index = 0; index < flags.Length; index++)
        {
            flags[index] = visible.Contains(legend.Categories[index].Id);
        }

        return flags;
    }

    /// <summary>Collects the layers superseded by a visible layer.</summary>
    /// <param name="document">The document.</param>
    /// <param name="visibleLayers">The visible layer identities.</param>
    /// <returns>The superseded layer identities.</returns>
    private static HashSet<string> Superseded(MapDocument document, IReadOnlySet<string> visibleLayers)
    {
        var superseded = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in document.Layers.Where(candidate => visibleLayers.Contains(candidate.Id)))
        {
            superseded.UnionWith(layer.SupersedesLayerIds);
        }

        return superseded;
    }

    /// <summary>Builds the square query area around a point, or the whole representable plane when it overflows.</summary>
    /// <param name="center">The query point.</param>
    /// <param name="reach">The nonnegative half extent in map units.</param>
    /// <returns>A valid map rectangle.</returns>
    private static MapRectangle Around(MapPoint center, double reach)
    {
        var size = Math.Max(reach, 1e-9 * Math.Max(1, Math.Max(Math.Abs(center.X), Math.Abs(center.Y)))) * 2;
        var left = center.X - size / 2;
        var top = center.Y - size / 2;
        if (double.IsFinite(size) && double.IsFinite(left + size) && double.IsFinite(top + size) &&
            left + size > left && top + size > top)
        {
            return new MapRectangle(left, top, size, size);
        }

        return new MapRectangle(-double.MaxValue / 2, -double.MaxValue / 2, double.MaxValue, double.MaxValue);
    }

    /// <summary>Orders candidates by priority, size class, distance and reverse drawing order.</summary>
    /// <param name="left">The first candidate.</param>
    /// <param name="right">The second candidate.</param>
    /// <returns>A negative value when the first candidate ranks higher.</returns>
    private static int Compare(Candidate left, Candidate right)
    {
        var order = right.Priority.CompareTo(left.Priority);
        if (order == 0)
        {
            order = left.IsLarge.CompareTo(right.IsLarge);
        }

        if (order == 0)
        {
            order = left.Distance.CompareTo(right.Distance);
        }

        if (order == 0)
        {
            order = right.LayerIndex.CompareTo(left.LayerIndex);
        }

        return order != 0 ? order : right.Order.CompareTo(left.Order);
    }

    /// <summary>One hit before ranking.</summary>
    /// <param name="Marker">The marker.</param>
    /// <param name="LayerIndex">The layer index.</param>
    /// <param name="Order">The marker's drawing order within its layer.</param>
    /// <param name="Priority">The layer style's hit priority.</param>
    /// <param name="IsLarge">Whether the footprint exceeds the style's small area.</param>
    /// <param name="Distance">The distance to the marker position.</param>
    /// <param name="IsFootprintHit">Whether the footprint, rather than a radius, was hit.</param>
    private readonly record struct Candidate(
        MapMarker Marker,
        int LayerIndex,
        int Order,
        int Priority,
        bool IsLarge,
        double Distance,
        bool IsFootprintHit);

    /// <summary>The map-unit radii, padding and footprint switch of one layer for one query.</summary>
    private readonly struct Rules
    {
        /// <summary>Converts the style's pixel sizes at the context scale, with the tolerance as a floor.</summary>
        /// <param name="style">The layer style.</param>
        /// <param name="context">The query context.</param>
        internal Rules(MapMarkerStyle style, MapInspectionContext context)
        {
            var tolerance = context.Tolerance;
            if (context.Scale is { } scale)
            {
                Radius = Math.Max(tolerance, style.ResolveHitRadius(scale) / scale);
                FallbackRadius = Math.Max(tolerance, style.MinimumHitRadius / scale);
                Padding = Math.Max(tolerance, style.FootprintPadding / scale);
                FootprintsApply = scale > style.FootprintMinimumScale;
            }
            else
            {
                Radius = tolerance;
                FallbackRadius = tolerance;
                Padding = tolerance;
                FootprintsApply = !double.IsPositiveInfinity(style.FootprintMinimumScale);
            }
        }

        /// <summary>Gets the radius used while footprints do not apply.</summary>
        internal double Radius { get; }

        /// <summary>Gets the radius for markers without a footprint while footprints apply.</summary>
        internal double FallbackRadius { get; }

        /// <summary>Gets the footprint padding.</summary>
        internal double Padding { get; }

        /// <summary>Gets whether footprints are hit-tested.</summary>
        internal bool FootprintsApply { get; }
    }

    /// <summary>Tests the markers of one layer and appends hits.</summary>
    private readonly struct Scan
    {
        private readonly List<Candidate> _candidates;
        private readonly bool _includeDisabled;
        private readonly int _layerIndex;
        private readonly MapPoint _point;
        private readonly Rules _rules;
        private readonly MapMarkerStyle _style;
        private readonly bool[]? _visibleCategories;

        /// <summary>Captures the per-layer inputs.</summary>
        /// <param name="layerIndex">The layer index.</param>
        /// <param name="style">The layer style.</param>
        /// <param name="rules">The converted rules.</param>
        /// <param name="context">The query context.</param>
        /// <param name="visibleCategories">The visible legend ordinals, or null for no filter.</param>
        /// <param name="candidates">The shared candidate list.</param>
        internal Scan(int layerIndex, MapMarkerStyle style, Rules rules, MapInspectionContext context,
            bool[]? visibleCategories, List<Candidate> candidates)
        {
            _layerIndex = layerIndex;
            _style = style;
            _rules = rules;
            _point = context.Point;
            _includeDisabled = context.IncludeDisabled;
            _visibleCategories = visibleCategories;
            _candidates = candidates;
        }

        /// <summary>Applies the filters and the hit rule to one marker.</summary>
        /// <param name="marker">The marker.</param>
        /// <param name="order">Its drawing order within the layer.</param>
        internal void Test(MapMarker marker, int order)
        {
            if (marker.CategoryIndex >= 0 && _visibleCategories is { } visible && !visible[marker.CategoryIndex])
            {
                return;
            }

            if ((marker.Flags & MapMarkerStates.Disabled) != 0 && !_includeDisabled)
            {
                return;
            }

            var dx = _point.X - marker.Position.X;
            var dy = _point.Y - marker.Position.Y;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            bool footprintHit;
            if (_rules.FootprintsApply && marker.Footprint is { } footprint)
            {
                var heading = marker.Heading ?? 0;
                var cos = Math.Cos(heading);
                var sin = Math.Sin(heading);
                if (!footprint.Contains(dx * cos + dy * sin, dy * cos - dx * sin, _rules.Padding))
                {
                    return;
                }

                footprintHit = true;
            }
            else
            {
                var radius = _rules.FootprintsApply ? _rules.FallbackRadius : _rules.Radius;
                if (!(distance <= radius))
                {
                    return;
                }

                footprintHit = false;
            }

            var large = marker.Footprint is { } extent && extent.Area > _style.SmallFootprintArea;
            _candidates.Add(new Candidate(marker, _layerIndex, order, _style.HitPriority, large, distance,
                footprintHit));
        }
    }
}
