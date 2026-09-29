using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A bounded portable raster/vector map tied to an existing source and inspection domain.</summary>
public sealed class MapDocument
{
    /// <summary>Copies ordered layers and validates unique identities and aggregate presentation budgets.</summary>
    /// <exception cref="ArgumentException">Layer identities repeat within the document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Bounds or aggregate collection/pixel limits are invalid.</exception>
    public MapDocument(InspectionDomain domain, MapCoordinateSpace coordinates, MapRectangle bounds,
        IReadOnlyList<MapLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(coordinates);
        MapValidation.Rectangle(bounds, nameof(bounds));
        Layers = MapValidation.Copy(layers, MapLimits.MaximumLayers, nameof(layers));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        long rasters = 0, shapes = 0, points = 0, pixels = 0;
        foreach (var layer in Layers)
        {
            if (!ids.Add(layer.Id)) throw new ArgumentException("Map layer identities must be unique.", nameof(layers));
            rasters += layer.Rasters.Count;
            shapes += layer.Shapes.Count;
            foreach (var raster in layer.Rasters) pixels += raster.Image.Pixels.Length;
            foreach (var shape in layer.Shapes) points += shape.Points.Count;
            if (rasters > MapLimits.MaximumRasters || shapes > MapLimits.MaximumShapes ||
                points > MapLimits.MaximumPoints || pixels > MapLimits.MaximumRasterBytes)
                throw new ArgumentOutOfRangeException(nameof(layers),
                    "The map document exceeds the presentation budget.");
        }

        Domain = domain;
        Coordinates = coordinates;
        Bounds = bounds;
    }

    /// <summary>Gets the exact existing source/catalog/occurrence domain.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Gets explicit coordinate conventions and optional world mapping.</summary>
    public MapCoordinateSpace Coordinates { get; }

    /// <summary>Gets authored content bounds used for initial framing.</summary>
    public MapRectangle Bounds { get; }

    /// <summary>Gets ordered copied layers; later layers appear above earlier layers.</summary>
    public IReadOnlyList<MapLayer> Layers { get; }
}
