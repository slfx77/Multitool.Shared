namespace Slfx77.Multitool.Core.Maps;

/// <summary>An ordered native presentation layer with an invariant identity and localized display label.</summary>
public sealed class MapLayer
{
    /// <summary>Copies bounded raster and shape collections; initial visibility does not mutate source content.</summary>
    public MapLayer(string id, string label, IReadOnlyList<MapRaster> rasters, IReadOnlyList<MapShape> shapes, bool visible = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(label);
        Id = id;
        Label = label;
        Rasters = MapValidation.Copy(rasters, MapLimits.MaximumRasters, nameof(rasters));
        Shapes = MapValidation.Copy(shapes, MapLimits.MaximumShapes, nameof(shapes));
        Visible = visible;
        long pixels = 0;
        long points = 0;
        foreach (var raster in Rasters) pixels += raster.Image.Pixels.Length;
        foreach (var shape in Shapes) points += shape.Points.Count;
        if (pixels > MapLimits.MaximumRasterBytes || points > MapLimits.MaximumPoints)
            throw new ArgumentOutOfRangeException(nameof(rasters), "The map layer exceeds the presentation budget.");
    }

    /// <summary>Gets the invariant layer identity.</summary>
    public string Id { get; }
    /// <summary>Gets the display label.</summary>
    public string Label { get; }
    /// <summary>Gets copied raster placements, drawn before this layer's vector primitives.</summary>
    public IReadOnlyList<MapRaster> Rasters { get; }
    /// <summary>Gets copied vector shapes in drawing order.</summary>
    public IReadOnlyList<MapShape> Shapes { get; }
    /// <summary>Gets the initial visibility; the active view owns subsequent visibility state.</summary>
    public bool Visible { get; }
}
