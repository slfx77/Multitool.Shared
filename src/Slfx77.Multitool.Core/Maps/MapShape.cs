using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>An immutable vector primitive with straight-alpha normalized colors and a screen-space stroke.</summary>
public sealed class MapShape
{
    /// <summary>Copies bounded finite points and validates primitive shape, colors, and nonnegative stroke width.</summary>
    /// <param name="kind">Primitive layout selecting point interpretation.</param>
    /// <param name="points">Map coordinates; rectangles and ellipses require two distinct opposite corners.</param>
    /// <param name="stroke">Straight-alpha RGBA components between zero and one.</param>
    /// <param name="fill">Optional fill for closed primitives; polylines cannot be filled.</param>
    /// <param name="strokeWidth">Nonnegative width in device-independent pixels, independent of map zoom.</param>
    public MapShape(MapShapeKind kind, IReadOnlyList<MapPoint> points, Vector4 stroke, Vector4? fill = null,
        float strokeWidth = 1)
    {
        if (kind is < MapShapeKind.Polyline or > MapShapeKind.Ellipse)
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        ArgumentNullException.ThrowIfNull(points);
        var validCount = kind switch
        {
            MapShapeKind.Polyline => points.Count >= 2,
            MapShapeKind.Polygon => points.Count >= 3,
            _ => points.Count == 2
        };
        if (!validCount)
        {
            throw new ArgumentException("The point count does not match the map primitive.", nameof(points));
        }

        if (kind == MapShapeKind.Polyline && fill.HasValue)
        {
            throw new ArgumentException("An open polyline cannot carry a fill.", nameof(fill));
        }

        MapValidation.Color(stroke, nameof(stroke));
        if (fill is { } color)
        {
            MapValidation.Color(color, nameof(fill));
        }

        if (!float.IsFinite(strokeWidth) || strokeWidth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(strokeWidth));
        }

        Points = MapValidation.Copy(points, MapLimits.MaximumPoints, nameof(points));
        foreach (var point in Points)
        {
            MapValidation.Point(point, nameof(points));
        }

        if (kind is MapShapeKind.Rectangle or MapShapeKind.Ellipse &&
            (Points[0].X == Points[1].X || Points[0].Y == Points[1].Y ||
             !double.IsFinite(Points[1].X - Points[0].X) || !double.IsFinite(Points[1].Y - Points[0].Y)))
        {
            throw new ArgumentException("Opposite corners must define finite positive extents.", nameof(points));
        }

        Kind = kind;
        Stroke = stroke;
        Fill = fill;
        StrokeWidth = strokeWidth;
    }

    /// <summary>Gets the primitive interpretation.</summary>
    public MapShapeKind Kind { get; }

    /// <summary>Gets copied read-only map points.</summary>
    public IReadOnlyList<MapPoint> Points { get; }

    /// <summary>Gets straight-alpha stroke color.</summary>
    public Vector4 Stroke { get; }

    /// <summary>Gets optional straight-alpha fill color.</summary>
    public Vector4? Fill { get; }

    /// <summary>Gets stroke width in device-independent pixels.</summary>
    public float StrokeWidth { get; }
}
