namespace Slfx77.Multitool.Core.Maps;

/// <summary>A finite positive rectangle in document coordinates, including its boundary.</summary>
public readonly record struct MapRectangle
{
    /// <summary>Validates a rectangle whose positive extents and far edges remain representable.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An origin, extent, or resulting edge is invalid.</exception>
    public MapRectangle(double x, double y, double width, double height)
    {
        MapValidation.Point(new MapPoint(x, y), nameof(x));
        if (!double.IsFinite(width) || width <= 0 || !double.IsFinite(x + width) || x + width <= x)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (!double.IsFinite(height) || height <= 0 || !double.IsFinite(y + height) || y + height <= y)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    /// <summary>Gets the left edge in document units.</summary>
    public double X { get; }

    /// <summary>Gets the top edge in document units.</summary>
    public double Y { get; }

    /// <summary>Gets the positive horizontal extent.</summary>
    public double Width { get; }

    /// <summary>Gets the positive vertical extent.</summary>
    public double Height { get; }

    /// <summary>Gets the right edge.</summary>
    public double Right => X + Width;

    /// <summary>Gets the bottom edge.</summary>
    public double Bottom => Y + Height;

    /// <summary>Gets the rectangle's center.</summary>
    public MapPoint Center => new(X + Width * .5, Y + Height * .5);

    /// <summary>Tests a finite point against inclusive edges; an uninitialized rectangle contains nothing.</summary>
    public bool Contains(MapPoint point)
    {
        return Width > 0 && Height > 0 &&
               point.X >= X && point.X <= Right && point.Y >= Y && point.Y <= Bottom;
    }

    /// <summary>Tests inclusive overlap to avoid dropping edge tiles during subpixel panning.</summary>
    public bool Intersects(MapRectangle other)
    {
        return Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0 &&
               other.Right >= X && other.X <= Right && other.Bottom >= Y && other.Y <= Bottom;
    }
}
