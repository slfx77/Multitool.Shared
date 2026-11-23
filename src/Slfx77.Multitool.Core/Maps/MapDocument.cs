using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A bounded portable raster/vector map tied to an existing source and inspection domain.</summary>
public sealed class MapDocument
{
    /// <summary>Copies ordered layers and validates unique identities and aggregate presentation budgets.</summary>
    /// <remarks>Equivalent to the legend overload with <see cref="MapLegend.Empty" /> and no grid.</remarks>
    /// <exception cref="ArgumentException">Layer identities repeat within the document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Bounds or aggregate collection/pixel limits are invalid.</exception>
    public MapDocument(InspectionDomain domain, MapCoordinateSpace coordinates, MapRectangle bounds,
        IReadOnlyList<MapLayer> layers)
        : this(domain, coordinates, bounds, layers, MapLegend.Empty)
    {
    }

    /// <summary>Copies ordered layers with a marker legend and an optional cell grid, validating the whole document.</summary>
    /// <param name="domain">The exact existing source/catalog/occurrence domain.</param>
    /// <param name="coordinates">Explicit coordinate conventions and optional world mapping.</param>
    /// <param name="bounds">Authored content bounds used for initial framing.</param>
    /// <param name="layers">Ordered layers; later layers appear above earlier layers.</param>
    /// <param name="legend">The categories that markers of every layer refer to by ordinal.</param>
    /// <param name="grid">An optional cell grid drawn by views and used for cursor cell readouts.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Layer or marker identities repeat, a marker names a category outside the legend, or a layer supersedes
    ///     a layer that is not in the document.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Bounds or aggregate collection, pixel or marker limits are invalid.</exception>
    public MapDocument(InspectionDomain domain, MapCoordinateSpace coordinates, MapRectangle bounds,
        IReadOnlyList<MapLayer> layers, MapLegend legend, MapGrid? grid = null)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(coordinates);
        MapValidation.Rectangle(bounds, nameof(bounds));
        Layers = MapValidation.Copy(layers, MapLimits.MaximumLayers, nameof(layers));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        long rasters = 0, shapes = 0, points = 0, pixels = 0;
        foreach (var layer in Layers)
        {
            if (!ids.Add(layer.Id))
            {
                throw new ArgumentException("Map layer identities must be unique.", nameof(layers));
            }

            rasters += layer.Rasters.Count;
            shapes += layer.Shapes.Count;
            foreach (var raster in layer.Rasters)
            {
                pixels += raster.Image.Pixels.Length;
            }

            foreach (var shape in layer.Shapes)
            {
                points += shape.Points.Count;
            }

            if (rasters > MapLimits.MaximumRasters || shapes > MapLimits.MaximumShapes ||
                points > MapLimits.MaximumPoints || pixels > MapLimits.MaximumRasterBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(layers),
                    "The map document exceeds the presentation budget.");
            }
        }

        ArgumentNullException.ThrowIfNull(legend);
        ValidateMarkers(Layers, legend);
        if (Layers.SelectMany(static layer => layer.SupersedesLayerIds).Any(superseded => !ids.Contains(superseded)))
        {
            throw new ArgumentException("A map layer supersedes a layer that is not in the document.",
                nameof(layers));
        }

        Domain = domain;
        Coordinates = coordinates;
        Bounds = bounds;
        Legend = legend;
        Grid = grid;
    }

    /// <summary>Gets the exact existing source/catalog/occurrence domain.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Gets explicit coordinate conventions and optional world mapping.</summary>
    public MapCoordinateSpace Coordinates { get; }

    /// <summary>Gets authored content bounds used for initial framing.</summary>
    public MapRectangle Bounds { get; }

    /// <summary>Gets ordered copied layers; later layers appear above earlier layers.</summary>
    public IReadOnlyList<MapLayer> Layers { get; }

    /// <summary>Gets the marker categories; <see cref="MapLegend.Empty" /> for documents built without one.</summary>
    public MapLegend Legend { get; }

    /// <summary>Gets the optional cell grid.</summary>
    public MapGrid? Grid { get; }

    /// <summary>Checks the aggregate marker budget, document-wide marker identities and legend ordinals.</summary>
    /// <param name="layers">The copied layers.</param>
    /// <param name="legend">The document legend.</param>
    private static void ValidateMarkers(IReadOnlyList<MapLayer> layers, MapLegend legend)
    {
        long count = 0;
        var ids = new HashSet<ulong>();
        foreach (var markers in layers.Select(static layer => layer.Markers))
        {
            count += markers.Count;
            if (count > MapLimits.MaximumMarkers)
            {
                throw new ArgumentOutOfRangeException(nameof(layers), "The map document exceeds the marker budget.");
            }

            foreach (var marker in markers)
            {
                if (marker.CategoryIndex >= legend.Categories.Count)
                {
                    throw new ArgumentException("A map marker names a category that is not in the legend.",
                        nameof(layers));
                }

                if (!ids.Add(marker.Id))
                {
                    throw new ArgumentException("Map marker identities must be unique within a document.",
                        nameof(layers));
                }
            }
        }
    }
}
