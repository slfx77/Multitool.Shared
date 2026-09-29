namespace Slfx77.Multitool.Core.Maps;

/// <summary>An ordered native presentation layer with an invariant identity and localized display label.</summary>
public sealed class MapLayer
{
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
        if (labelResourceKey is not null) ArgumentException.ThrowIfNullOrWhiteSpace(labelResourceKey);
        Id = id;
        Label = label;
        LabelResourceKey = labelResourceKey;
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

    /// <summary>Gets an optional shared catalog key for live localization; null preserves the source's display label.</summary>
    public string? LabelResourceKey { get; }

    /// <summary>Gets copied raster placements, drawn before this layer's vector primitives.</summary>
    public IReadOnlyList<MapRaster> Rasters { get; }

    /// <summary>Gets copied vector shapes in drawing order.</summary>
    public IReadOnlyList<MapShape> Shapes { get; }

    /// <summary>Gets the initial visibility; the active view owns subsequent visibility state.</summary>
    public bool Visible { get; }
}
