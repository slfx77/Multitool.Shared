// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A marker's extent in map units, relative to its position and before its heading rotates it.</summary>
/// <remarks>
///     Edges are offsets from <see cref="MapMarker.Position" />, so an object bounds box that is not centered on its
///     origin keeps its true offset. One extent may be zero, as for a flat wall seen from above.
/// </remarks>
public readonly record struct MapMarkerFootprint
{
    /// <summary>Validates finite ordered edges with at least one positive extent.</summary>
    /// <param name="left">Offset of the low-X edge.</param>
    /// <param name="top">Offset of the low-Y edge.</param>
    /// <param name="right">Offset of the high-X edge, not below <paramref name="left" />.</param>
    /// <param name="bottom">Offset of the high-Y edge, not below <paramref name="top" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">An edge is non-finite, the edges are reversed or both extents are zero.</exception>
    public MapMarkerFootprint(double left, double top, double right, double bottom)
    {
        if (!double.IsFinite(left))
        {
            throw new ArgumentOutOfRangeException(nameof(left));
        }

        if (!double.IsFinite(top))
        {
            throw new ArgumentOutOfRangeException(nameof(top));
        }

        if (right < left || !double.IsFinite(right - left))
        {
            throw new ArgumentOutOfRangeException(nameof(right));
        }

        if (bottom < top || !double.IsFinite(bottom - top))
        {
            throw new ArgumentOutOfRangeException(nameof(bottom));
        }

        if (right - left <= 0 && bottom - top <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(right), "A marker footprint needs a positive extent.");
        }

        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>Gets the low-X edge offset.</summary>
    public double Left { get; }

    /// <summary>Gets the low-Y edge offset.</summary>
    public double Top { get; }

    /// <summary>Gets the high-X edge offset.</summary>
    public double Right { get; }

    /// <summary>Gets the high-Y edge offset.</summary>
    public double Bottom { get; }

    /// <summary>Gets the extent along map X.</summary>
    public double Width => Right - Left;

    /// <summary>Gets the extent along map Y.</summary>
    public double Height => Bottom - Top;

    /// <summary>Gets the covered area in square map units.</summary>
    public double Area => Width * Height;

    /// <summary>Gets the largest distance from the marker position to a footprint corner.</summary>
    public double Radius
    {
        get
        {
            var x = Math.Max(Math.Abs(Left), Math.Abs(Right));
            var y = Math.Max(Math.Abs(Top), Math.Abs(Bottom));
            return Math.Sqrt(x * x + y * y);
        }
    }

    /// <summary>Gets whether this value was produced by the validating constructor.</summary>
    internal bool IsValid => Width > 0 || Height > 0;

    /// <summary>Tests an offset already rotated into footprint space, with padding on every edge.</summary>
    /// <param name="x">Offset along the unrotated footprint X axis.</param>
    /// <param name="y">Offset along the unrotated footprint Y axis.</param>
    /// <param name="padding">Nonnegative padding in map units.</param>
    /// <returns>True when the offset lies inside the padded footprint, edges included.</returns>
    internal bool Contains(double x, double y, double padding)
    {
        return x >= Left - padding && x <= Right + padding && y >= Top - padding && y <= Bottom + padding;
    }
}
