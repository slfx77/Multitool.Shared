namespace Slfx77.Multitool.Core.Maps;

/// <summary>An ordered native presentation layer with an invariant identity and localized display label.</summary>
/// <remarks>
///     Beyond the constructor's rasters and shapes, a layer may carry markers and streamed content through init-only
///     properties: materialized <see cref="Markers" />, and adapter-kept <see cref="MarkerSource" />,
///     <see cref="ShapeSource" />, <see cref="TileSource" /> and <see cref="ViewRasterSource" /> that views query by
///     viewport instead of copying. Within one layer views draw the tiles, the placed rasters, the view raster, the
///     shapes, the source shapes, the markers and the source markers, in that order. A layer that sets none of the
///     init-only properties behaves exactly as before.
/// </remarks>
public sealed class MapLayer
{
    private readonly string? _exclusiveGroupId;
    private readonly MapMarkerStyle _markerStyle = MapMarkerStyle.Default;
    private readonly IReadOnlyList<MapMarker> _markers = Array.Empty<MapMarker>();
    private readonly IReadOnlyList<string> _supersedesLayerIds = Array.Empty<string>();

    /// <summary>Copies bounded raster and shape collections; initial visibility does not mutate source content.</summary>
    /// <param name="id">Invariant layer identity, independent of its caption.</param>
    /// <param name="label">Source display name or fallback shared caption.</param>
    /// <param name="rasters">Ordered borrowed immutable raster placements copied into this layer.</param>
    /// <param name="shapes">Ordered immutable vector shapes copied into this layer.</param>
    /// <param name="visible">Initial visibility; the view retains later checkbox changes.</param>
    /// <param name="labelResourceKey">Optional shared resource key resolved live by native controls.</param>
    public MapLayer(string id, string label, IReadOnlyList<MapRaster> rasters, IReadOnlyList<MapShape> shapes,
        bool visible = true, string? labelResourceKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(label);
        if (labelResourceKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(labelResourceKey);
        }

        Id = id;
        Label = label;
        LabelResourceKey = labelResourceKey;
        Rasters = MapValidation.Copy(rasters, MapLimits.MaximumRasters, nameof(rasters));
        Shapes = MapValidation.Copy(shapes, MapLimits.MaximumShapes, nameof(shapes));
        Visible = visible;
        long pixels = 0;
        long points = 0;
        foreach (var raster in Rasters)
        {
            pixels += raster.Image.Pixels.Length;
        }

        foreach (var shape in Shapes)
        {
            points += shape.Points.Count;
        }

        if (pixels > MapLimits.MaximumRasterBytes || points > MapLimits.MaximumPoints)
        {
            throw new ArgumentOutOfRangeException(nameof(rasters), "The map layer exceeds the presentation budget.");
        }
    }

    /// <summary>Gets the invariant layer identity.</summary>
    public string Id { get; }

    /// <summary>Gets the display label.</summary>
    public string Label { get; }

    /// <summary>Gets an optional shared catalog key for live localization; null preserves the source's display label.</summary>
    public string? LabelResourceKey { get; }

    /// <summary>Gets copied raster placements, drawn before this layer's vector primitives.</summary>
    public IReadOnlyList<MapRaster> Rasters { get; }

    /// <summary>Gets copied vector shapes in drawing order.</summary>
    public IReadOnlyList<MapShape> Shapes { get; }

    /// <summary>Gets the initial visibility; the active view owns subsequent visibility state.</summary>
    public bool Visible { get; }

    /// <summary>Gets copied markers in drawing order; later markers appear above earlier ones. Empty by default.</summary>
    /// <remarks>
    ///     Identities must be unique within the layer, and the document checks them across layers and against its
    ///     legend. Use <see cref="MarkerSource" /> instead for sets larger than <see cref="MapLimits.MaximumMarkers" />.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">A marker is the uninitialized default value or an identity repeats.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the marker limit.</exception>
    public IReadOnlyList<MapMarker> Markers
    {
        get => _markers;
        init => _markers = CopyMarkers(value, nameof(Markers));
    }

    /// <summary>Gets how this layer's markers, from either the list or the source, are sized, gated and hit-tested.</summary>
    /// <exception cref="ArgumentNullException">The style is null.</exception>
    public MapMarkerStyle MarkerStyle
    {
        get => _markerStyle;
        init => _markerStyle = value ?? throw new ArgumentNullException(nameof(MarkerStyle));
    }

    /// <summary>Gets optional adapter-kept markers queried by area; drawn after <see cref="Markers" />.</summary>
    public IMapMarkerSource? MarkerSource { get; init; }

    /// <summary>Gets optional adapter-kept shapes queried by area and scale; drawn after <see cref="Shapes" />.</summary>
    public IMapShapeSource? ShapeSource { get; init; }

    /// <summary>Gets an optional streamed raster drawn before <see cref="Rasters" />.</summary>
    public IMapRasterTileSource? TileSource { get; init; }

    /// <summary>Gets an optional view-dependent raster drawn after the tiled and placed rasters.</summary>
    public IMapViewRasterSource? ViewRasterSource { get; init; }

    /// <summary>Gets an optional group identity; views keep at most one layer of a group visible, like radio buttons.</summary>
    /// <exception cref="ArgumentException">The identity is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The identity exceeds the text limit.</exception>
    public string? ExclusiveGroupId
    {
        get => _exclusiveGroupId;
        init
        {
            MapValidation.OptionalIdentifier(value, nameof(ExclusiveGroupId));
            _exclusiveGroupId = value;
        }
    }

    /// <summary>
    ///     Gets the identities of layers this layer replaces while it is visible: views neither draw nor hit-test
    ///     them, as a rendered top-down view replaces object dots and flat water. Empty by default.
    /// </summary>
    /// <exception cref="ArgumentNullException">The collection is null.</exception>
    /// <exception cref="ArgumentException">An identity is blank, repeats or names this layer.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The collection exceeds the layer limit.</exception>
    public IReadOnlyList<string> SupersedesLayerIds
    {
        get => _supersedesLayerIds;
        init => _supersedesLayerIds = CopySuperseded(value, nameof(SupersedesLayerIds));
    }

    /// <summary>Copies markers, rejecting default values and repeated identities.</summary>
    /// <param name="markers">The caller's markers.</param>
    /// <param name="parameter">The public argument name.</param>
    /// <returns>A read-only copy.</returns>
    private static IReadOnlyList<MapMarker> CopyMarkers(IReadOnlyList<MapMarker> markers, string parameter)
    {
        var copy = MapValidation.Copy(markers, MapLimits.MaximumMarkers, parameter);
        var ids = new HashSet<ulong>();
        foreach (var marker in copy)
        {
            if (!marker.IsInitialized)
            {
                throw new ArgumentException("A map marker cannot be the uninitialized default value.", parameter);
            }

            if (!ids.Add(marker.Id))
            {
                throw new ArgumentException("Map marker identities must be unique within a layer.", parameter);
            }
        }

        return copy;
    }

    /// <summary>Copies superseded layer identities, rejecting blanks, repeats and this layer's own identity.</summary>
    /// <param name="layerIds">The caller's identities.</param>
    /// <param name="parameter">The public argument name.</param>
    /// <returns>A read-only copy.</returns>
    private IReadOnlyList<string> CopySuperseded(IReadOnlyList<string> layerIds, string parameter)
    {
        var copy = MapValidation.Copy(layerIds, MapLimits.MaximumLayers, parameter);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in copy)
        {
            MapValidation.Identifier(id, parameter);
            if (string.Equals(id, Id, StringComparison.Ordinal) || !ids.Add(id))
            {
                throw new ArgumentException("A layer cannot supersede itself or name a layer twice.",
                    parameter);
            }
        }

        return copy;
    }
}
