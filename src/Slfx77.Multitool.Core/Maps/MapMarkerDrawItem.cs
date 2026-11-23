// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>One marker as a view draws it this frame: screen position, resolved sizes, look and label decision.</summary>
/// <remarks>
///     Produced by <see cref="MapMarkerDrawPlan" /> from the layer's <see cref="MapMarkerStyle" />, so drawing and hit
///     testing read the same metrics and thresholds. Positions and sizes are device-independent pixels (DIPs) in
///     viewport coordinates.
/// </remarks>
public readonly record struct MapMarkerDrawItem
{
    /// <summary>Resolves the style's metrics for one marker at one view scale.</summary>
    /// <param name="marker">The marker.</param>
    /// <param name="layerIndex">The index of the marker's layer in the document.</param>
    /// <param name="center">The marker position in viewport DIPs.</param>
    /// <param name="style">The layer's marker style.</param>
    /// <param name="scale">The view scale in DIPs per map unit.</param>
    /// <param name="color">The straight-alpha category color, or white for an uncategorized marker.</param>
    /// <param name="drawsLabel">Whether the label is drawn this frame.</param>
    internal MapMarkerDrawItem(MapMarker marker, int layerIndex, MapPoint center, MapMarkerStyle style, double scale,
        Vector4 color, bool drawsLabel)
    {
        Marker = marker;
        LayerIndex = layerIndex;
        Center = center;
        Scale = scale;
        Diameter = style.ResolveDiameter(scale);
        IconHeight = Diameter * style.IconScale;
        HitRadius = style.ResolveHitRadius(scale);
        DrawsFootprint = marker.Footprint is not null && scale > style.FootprintMinimumScale;
        UsesFootprints = !double.IsPositiveInfinity(style.FootprintMinimumScale);
        Color = color;
        Opacity = (marker.Flags & MapMarkerStates.Disabled) != 0 ? style.DisabledOpacity : 1;
        DrawsLabel = drawsLabel;
    }

    /// <summary>Gets the marker.</summary>
    public MapMarker Marker { get; }

    /// <summary>Gets the index of the marker's layer in the document.</summary>
    public int LayerIndex { get; }

    /// <summary>Gets the marker position in viewport DIPs.</summary>
    public MapPoint Center { get; }

    /// <summary>Gets the view scale the item was resolved at, in DIPs per map unit.</summary>
    public double Scale { get; }

    /// <summary>Gets the drawn dot diameter in DIPs, the style's zoom-aware diameter.</summary>
    public double Diameter { get; }

    /// <summary>Gets the dot radius in DIPs.</summary>
    public double Radius => Diameter * .5;

    /// <summary>Gets the icon height in DIPs, for views that draw icon art instead of the dot.</summary>
    public double IconHeight { get; }

    /// <summary>Gets the hit radius in DIPs, also the half extent of the marker's hover and selection square.</summary>
    public double HitRadius { get; }

    /// <summary>Gets whether the marker's rotated footprint is drawn instead of its dot.</summary>
    /// <remarks>True exactly when a hit test at the same scale tests the footprint (scale above the style's threshold).</remarks>
    public bool DrawsFootprint { get; }

    /// <summary>
    ///     Gets whether the layer's style draws footprints at some scale; a marker of such a layer without a footprint is
    ///     outlined with a circle instead of its hit square, as placed objects without bounds are.
    /// </summary>
    public bool UsesFootprints { get; }

    /// <summary>Gets the straight-alpha category color, or white for an uncategorized marker.</summary>
    public Vector4 Color { get; }

    /// <summary>Gets the opacity multiplier: the style's disabled opacity for a disabled marker, else one.</summary>
    public double Opacity { get; }

    /// <summary>Gets whether the label is drawn this frame.</summary>
    public bool DrawsLabel { get; }

    /// <summary>Gets whether the footprint was reduced or approximated by the adapter.</summary>
    public bool IsApproximateFootprint => (Marker.Flags & MapMarkerStates.ApproximateFootprint) != 0;

    /// <summary>Writes the footprint's four corners in viewport DIPs, rotated by the heading.</summary>
    /// <param name="corners">Receives the low-X/low-Y, high-X/low-Y, high-X/high-Y and low-X/high-Y corners.</param>
    /// <returns>False when the marker has no footprint.</returns>
    /// <exception cref="ArgumentException">The span holds fewer than four points.</exception>
    public bool TryGetFootprintCorners(Span<MapPoint> corners)
    {
        if (corners.Length < 4)
        {
            throw new ArgumentException("Four corners are required.", nameof(corners));
        }

        if (Marker.Footprint is not { } footprint)
        {
            return false;
        }

        var heading = Marker.Heading ?? 0;
        var cos = Math.Cos(heading) * Scale;
        var sin = Math.Sin(heading) * Scale;
        corners[0] = Corner(footprint.Left, footprint.Top, cos, sin);
        corners[1] = Corner(footprint.Right, footprint.Top, cos, sin);
        corners[2] = Corner(footprint.Right, footprint.Bottom, cos, sin);
        corners[3] = Corner(footprint.Left, footprint.Bottom, cos, sin);
        return true;
    }

    /// <summary>Rotates and scales one footprint offset from map +X toward map +Y and places it at the center.</summary>
    /// <param name="x">The offset along the unrotated footprint X axis.</param>
    /// <param name="y">The offset along the unrotated footprint Y axis.</param>
    /// <param name="cos">The heading cosine times the scale.</param>
    /// <param name="sin">The heading sine times the scale.</param>
    /// <returns>The corner in viewport DIPs.</returns>
    private MapPoint Corner(double x, double y, double cos, double sin)
    {
        return new MapPoint(Center.X + x * cos - y * sin, Center.Y + x * sin + y * cos);
    }
}
