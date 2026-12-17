// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Decides which materialized markers a view draws this frame, where, how large, and which get labels.</summary>
/// <remarks>
///     The rules are those of <see cref="MapMarkerHitTest" />, so what is drawn is exactly what can be hit: a layer
///     takes part when it is visible, not superseded by a visible layer and the view scale is strictly above its
///     style's <see cref="MapMarkerStyle.MinimumScale" />; a marker takes part when its category is visible
///     (uncategorized markers always are) and it is not disabled unless disabled markers are shown. Footprints replace
///     dots strictly above <see cref="MapMarkerStyle.FootprintMinimumScale" />, as they do for hits. Unlike hit
///     testing, layers whose style is not selectable are still drawn.
///     <para>
///         A marker is culled when its position lies outside the viewport widened by
///         <c>max(hitRadius, iconHeight * 2) / scale</c> map units (and by its footprint radius when the footprint is
///         drawn), edges included, which is the World tab's map-marker margin. Labels are drawn strictly above
///         <see cref="MapMarkerStyle.LabelMinimumScale" /> for non-empty labels, at most
///         <see cref="MapMarkerStyle.MaximumLabels" /> per layer and frame in drawing order. Items are produced in
///         drawing order: document layer order, then marker order within a layer.
///     </para>
/// </remarks>
public static class MapMarkerDrawPlan
{
    /// <summary>Appends the drawn markers of every layer in drawing order.</summary>
    /// <param name="document">The map document.</param>
    /// <param name="view">The current viewport.</param>
    /// <param name="visibleLayers">The visible layer identities.</param>
    /// <param name="visibleCategories">The visible category identities, or null when categories are not filtered.</param>
    /// <param name="includeDisabled">Whether disabled markers are shown (dimmed by their style).</param>
    /// <param name="results">The caller's reusable collection; existing items are kept.</param>
    /// <param name="cancellationToken">Checked between layers and while scanning markers.</param>
    /// <returns>The number of items appended.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="OperationCanceledException">The plan was canceled.</exception>
    public static int Build(MapDocument document, MapViewportState view, IReadOnlySet<string> visibleLayers,
        IReadOnlySet<string>? visibleCategories, bool includeDisabled, ICollection<MapMarkerDrawItem> results,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(visibleLayers);
        ArgumentNullException.ThrowIfNull(results);
        cancellationToken.ThrowIfCancellationRequested();
        var filter = new MarkerFilter(CategoryFlags(document.Legend, visibleCategories), includeDisabled);
        var frame = new Frame(document.Legend, view, filter);
        var superseded = Superseded(document, visibleLayers);
        var added = 0;
        for (var layerIndex = 0; layerIndex < document.Layers.Count; layerIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = document.Layers[layerIndex];
            if (!visibleLayers.Contains(layer.Id) || superseded.Contains(layer.Id) ||
                !(view.Scale > layer.MarkerStyle.MinimumScale) || layer.Markers.Count == 0)
            {
                continue;
            }

            added += AddLayer(frame, layer, layerIndex, results, cancellationToken);
        }

        return added;
    }

    /// <summary>Resolves one marker for a hover or selection outline, ignoring visibility filters and culling.</summary>
    /// <param name="document">The map document.</param>
    /// <param name="layerIndex">The index of the marker's layer.</param>
    /// <param name="marker">The marker.</param>
    /// <param name="view">The current viewport.</param>
    /// <param name="item">The resolved item on success.</param>
    /// <returns>False when the marker's screen position is not representable.</returns>
    /// <exception cref="ArgumentNullException">The document or view is null.</exception>
    /// <exception cref="ArgumentException">The marker is the uninitialized default value.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The layer index is outside the document.</exception>
    public static bool TryCreateItem(MapDocument document, int layerIndex, MapMarker marker, MapViewportState view,
        out MapMarkerDrawItem item)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentOutOfRangeException.ThrowIfNegative(layerIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(layerIndex, document.Layers.Count);
        if (!marker.IsInitialized)
        {
            throw new ArgumentException("A map marker cannot be the uninitialized default value.", nameof(marker));
        }

        item = default;
        var x = (marker.Position.X - view.Center.X) * view.Scale + view.ViewportWidth * .5;
        var y = (marker.Position.Y - view.Center.Y) * view.Scale + view.ViewportHeight * .5;
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            return false;
        }

        item = new MapMarkerDrawItem(marker, layerIndex, new MapPoint(x, y), document.Layers[layerIndex].MarkerStyle,
            view.Scale, ColorOf(document.Legend, marker), false);
        return true;
    }

    /// <summary>Appends the drawn markers of one admitted layer.</summary>
    /// <param name="frame">The per-frame inputs.</param>
    /// <param name="layer">The layer.</param>
    /// <param name="layerIndex">Its index.</param>
    /// <param name="results">The output collection.</param>
    /// <param name="cancellationToken">Checked while scanning.</param>
    /// <returns>The number of items appended.</returns>
    private static int AddLayer(Frame frame, MapLayer layer, int layerIndex, ICollection<MapMarkerDrawItem> results,
        CancellationToken cancellationToken)
    {
        var style = layer.MarkerStyle;
        var view = frame.View;
        var scale = view.Scale;
        var margin = Math.Max(style.ResolveHitRadius(scale), style.ResolveDiameter(scale) * style.IconScale * 2) /
                     scale;
        var footprints = scale > style.FootprintMinimumScale;
        var labels = scale > style.LabelMinimumScale;
        var labeled = 0;
        var added = 0;
        for (var order = 0; order < layer.Markers.Count; order++)
        {
            if ((order & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var marker = layer.Markers[order];
            if (!frame.Filter.Admits(marker))
            {
                continue;
            }

            var reach = footprints && marker.Footprint is { } footprint ? Math.Max(margin, footprint.Radius) : margin;
            if (!frame.Contains(marker.Position, reach))
            {
                continue;
            }

            var label = labels && labeled < style.MaximumLabels && marker.Label.Length > 0;
            if (label)
            {
                labeled++;
            }

            var center = new MapPoint((marker.Position.X - view.Center.X) * scale + view.ViewportWidth * .5,
                (marker.Position.Y - view.Center.Y) * scale + view.ViewportHeight * .5);
            results.Add(new MapMarkerDrawItem(marker, layerIndex, center, style, scale, ColorOf(frame.Legend, marker),
                label));
            added++;
        }

        return added;
    }

    /// <summary>Gets a marker's category color, or white for an uncategorized marker.</summary>
    /// <param name="legend">The document legend.</param>
    /// <param name="marker">The marker.</param>
    /// <returns>The straight-alpha color.</returns>
    private static Vector4 ColorOf(MapLegend legend, MapMarker marker)
    {
        return marker.CategoryIndex >= 0 && marker.CategoryIndex < legend.Categories.Count
            ? legend.Categories[marker.CategoryIndex].Color
            : Vector4.One;
    }

    /// <summary>Resolves the legend ordinals that are visible, or null when categories are not filtered.</summary>
    /// <param name="legend">The document legend.</param>
    /// <param name="visible">The visible category identities.</param>
    /// <returns>A visibility flag per legend ordinal, or null.</returns>
    private static bool[]? CategoryFlags(MapLegend legend, IReadOnlySet<string>? visible)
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

    /// <summary>The per-frame inputs shared by every layer: legend, viewport, visible map area and marker filter.</summary>
    private readonly struct Frame
    {
        /// <summary>Captures the viewport's visible map area once per frame.</summary>
        /// <param name="legend">The document legend.</param>
        /// <param name="view">The viewport.</param>
        /// <param name="filter">The category and disabled filter.</param>
        internal Frame(MapLegend legend, MapViewportState view, MarkerFilter filter)
        {
            var topLeft = view.ToMap(new MapPoint(0, 0));
            var bottomRight = view.ToMap(new MapPoint(view.ViewportWidth, view.ViewportHeight));
            Legend = legend;
            View = view;
            Filter = filter;
            MinX = Math.Min(topLeft.X, bottomRight.X);
            MinY = Math.Min(topLeft.Y, bottomRight.Y);
            MaxX = Math.Max(topLeft.X, bottomRight.X);
            MaxY = Math.Max(topLeft.Y, bottomRight.Y);
        }

        /// <summary>Gets the document legend.</summary>
        internal MapLegend Legend { get; }

        /// <summary>Gets the viewport.</summary>
        internal MapViewportState View { get; }

        /// <summary>Gets the category and disabled filter.</summary>
        internal MarkerFilter Filter { get; }

        /// <summary>Gets the smallest visible map X.</summary>
        private double MinX { get; }

        /// <summary>Gets the smallest visible map Y.</summary>
        private double MinY { get; }

        /// <summary>Gets the largest visible map X.</summary>
        private double MaxX { get; }

        /// <summary>Gets the largest visible map Y.</summary>
        private double MaxY { get; }

        /// <summary>Tests a map point against the visible area widened by a margin, edges included.</summary>
        /// <param name="point">The marker position.</param>
        /// <param name="margin">The nonnegative margin in map units.</param>
        /// <returns>True when the point lies inside the widened area.</returns>
        internal bool Contains(MapPoint point, double margin)
        {
            return point.X >= MinX - margin && point.X <= MaxX + margin &&
                   point.Y >= MinY - margin && point.Y <= MaxY + margin;
        }
    }

    /// <summary>The per-frame marker filter shared by every layer.</summary>
    /// <param name="Categories">The visible legend ordinals, or null for no category filter.</param>
    /// <param name="IncludeDisabled">Whether disabled markers are shown.</param>
    private readonly record struct MarkerFilter(bool[]? Categories, bool IncludeDisabled)
    {
        /// <summary>Applies the category and disabled filter to one marker.</summary>
        /// <param name="marker">The marker.</param>
        /// <returns>True when the marker is shown.</returns>
        internal bool Admits(MapMarker marker)
        {
            if (marker.CategoryIndex >= 0 && Categories is { } visible &&
                (marker.CategoryIndex >= visible.Length || !visible[marker.CategoryIndex]))
            {
                return false;
            }

            return IncludeDisabled || (marker.Flags & MapMarkerStates.Disabled) == 0;
        }
    }
}
