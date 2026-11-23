namespace Slfx77.Multitool.Core.Maps;

/// <summary>Accumulates finite projected points without retaining source vertex buffers.</summary>
internal struct ScenePlanMapBounds
{
    private double _left;
    private double _top;
    private double _right;
    private double _bottom;

    /// <summary>Gets whether at least one projected point was added.</summary>
    internal bool HasPoints { get; private set; }

    /// <summary>Includes one already validated projected point in the accumulated extent.</summary>
    internal void Add(MapPoint point)
    {
        if (!HasPoints)
        {
            _left = _right = point.X;
            _top = _bottom = point.Y;
            HasPoints = true;
            return;
        }

        _left = Math.Min(_left, point.X);
        _top = Math.Min(_top, point.Y);
        _right = Math.Max(_right, point.X);
        _bottom = Math.Max(_bottom, point.Y);
    }

    /// <summary>Returns a positive extent, padding collapsed axes by a documented numerical marker margin.</summary>
    /// <returns>Null when no geometry was added; otherwise an immutable map rectangle.</returns>
    /// <remarks>
    ///     A collapsed axis receives max(10^-6 map units, 10^-12 times its absolute coordinate)
    ///     on each side. This is a labeled bounds marker, not additional source geometry.
    /// </remarks>
    internal readonly MapRectangle? GetBounds()
    {
        if (!HasPoints)
        {
            return null;
        }

        var left = _left;
        var top = _top;
        var right = _right;
        var bottom = _bottom;
        ExpandCollapsed(ref left, ref right);
        ExpandCollapsed(ref top, ref bottom);
        return new MapRectangle(left, top, right - left, bottom - top);
    }

    /// <summary>Expands a zero-width interval enough to remain representable at its current coordinate scale.</summary>
    private static void ExpandCollapsed(ref double minimum, ref double maximum)
    {
        if (minimum != maximum)
        {
            return;
        }

        var padding = Math.Max(1e-6, Math.Abs(minimum) * 1e-12);
        minimum -= padding;
        maximum += padding;
    }
}
