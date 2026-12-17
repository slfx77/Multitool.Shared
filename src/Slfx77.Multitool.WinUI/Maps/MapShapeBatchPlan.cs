// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>
///     Splits one layer's shapes, in paint order, into runs that the map draws from cached stroke geometry or with one
///     path a frame, decided from plain style values.
/// </summary>
/// <remarks>
///     <para>
///         Every run is a contiguous range of the layer's shapes and the runs follow one another in the layer's order, so
///         drawing the runs in order paints each shape where it painted before. No shape ever moves across a shape of
///         another run, even when a later shape has the style of an earlier one: grouping by style instead would paint the
///         later shape under the shapes between them.
///     </para>
///     <para>
///         A <see cref="RunKind.Merged" /> run holds consecutive stroke-only polylines and polygons of one opaque stroke
///         color and one width, at most <see cref="MaximumMergedSegments" /> segments, which the map strokes as one
///         geometry. Opaque strokes of one color cover the same pixels whatever their order; the only change is at edge
///         pixels where two of the run's shapes overlap, which take the union of their coverage instead of compounding it,
///         at most a quarter of the color contrast. A <see cref="RunKind.Separate" /> run holds consecutive stroke-only
///         polylines and polygons with a translucent stroke: stroked as one geometry their overlaps would blend once
///         instead of twice, so each keeps a draw of its own. A <see cref="RunKind.PerFrame" /> run holds everything else,
///         drawn exactly as before: filled shapes (each shape's fill and stroke interleave with the next shape's),
///         rectangles and ellipses (which build no path), and any shape of more than <see cref="MaximumMergedSegments" />
///         segments. A shape that paints nothing, with neither a visible stroke nor a visible fill by the color bytes the
///         map draws, joins the run around it and never splits one.
///     </para>
///     <para>
///         Colors are compared as the byte channels the map draws (<see cref="ToArgb" />) and widths exactly. This file
///         names no Win2D, XAML or map type, so the portable WinUI tests link it alone.
///     </para>
/// </remarks>
internal sealed class MapShapeBatchPlan
{
    /// <summary>
    ///     The most stroke segments one merged run holds, and the most a shape may have to be drawn from cached geometry
    ///     at all; it bounds one realization's size and the time to rebuild it.
    /// </summary>
    /// <remarks>The worst Arena thin-wall list, one level of 1,684 shapes, holds 6,538 segments.</remarks>
    internal const int MaximumMergedSegments = 16_384;

    /// <summary>
    ///     The farthest, in device pixels, a cached batch's stroke outline may reach from its origin: single precision keeps
    ///     coordinates there within 1/512 of a device pixel.
    /// </summary>
    internal const double MaximumRealizedReach = 32_768;

    /// <summary>
    ///     How far, in stroke widths, a stroke may reach beyond its points: the default miter's reach with room to spare.
    ///     The map's culling margin and the realization reach both use it.
    /// </summary>
    internal const double StrokeReachWidths = 10;

    private readonly ShapeRole[] _roles;
    private readonly Run[] _runs;

    /// <summary>Retains a computed plan.</summary>
    /// <param name="runs">The runs, contiguous and in paint order.</param>
    /// <param name="roles">Each shape's role.</param>
    private MapShapeBatchPlan(Run[] runs, ShapeRole[] roles)
    {
        _runs = runs;
        _roles = roles;
    }

    /// <summary>Gets the runs, contiguous, in paint order and covering every shape.</summary>
    internal IReadOnlyList<Run> Runs => _runs;

    /// <summary>Gets each shape's role, in the layer's order.</summary>
    internal IReadOnlyList<ShapeRole> Roles => _roles;

    /// <summary>
    ///     Packs a straight-alpha normalized color into the byte channels the map draws, alpha in the top byte: each
    ///     channel times 255, rounded to nearest with ties to even.
    /// </summary>
    /// <param name="color">The validated color, each component between zero and one.</param>
    /// <returns>The packed alpha, red, green and blue bytes.</returns>
    internal static uint ToArgb(Vector4 color)
    {
        return ((uint)Channel(color.W) << 24) | ((uint)Channel(color.X) << 16) | ((uint)Channel(color.Y) << 8) |
               Channel(color.Z);
    }

    /// <summary>Decides one shape's role from its style.</summary>
    /// <param name="style">The shape's style.</param>
    /// <returns>The role.</returns>
    internal static ShapeRole Classify(ShapeStyle style)
    {
        var strokeAlpha = Alpha(style.StrokeArgb);
        var stroked = style.StrokeWidth > 0 && strokeAlpha > 0;
        var filled = style.FillArgb is { } fill && Alpha(fill) > 0;
        if (!stroked && !filled)
        {
            return ShapeRole.Hidden;
        }

        if (!style.IsPath || filled || style.Segments > MaximumMergedSegments)
        {
            return ShapeRole.PerFrame;
        }

        return strokeAlpha == byte.MaxValue ? ShapeRole.Merged : ShapeRole.Separate;
    }

    /// <summary>Plans a layer's shapes.</summary>
    /// <param name="styles">Each shape's style, in paint order.</param>
    /// <returns>The plan; an empty layer has no runs.</returns>
    /// <exception cref="ArgumentNullException">The list is null.</exception>
    internal static MapShapeBatchPlan Create(IReadOnlyList<ShapeStyle> styles)
    {
        ArgumentNullException.ThrowIfNull(styles);
        var roles = new ShapeRole[styles.Count];
        var runs = new List<Run>();
        var start = 0;
        RunKind? open = null;
        var key = default(ShapeStyle);
        long segments = 0;
        for (var index = 0; index < roles.Length; index++)
        {
            var style = styles[index];
            var role = Classify(style);
            roles[index] = role;
            if (role == ShapeRole.Hidden)
            {
                continue;
            }

            var kind = KindOf(role);
            if (open != kind || (kind == RunKind.Merged && !Continues(key, style, segments)))
            {
                if (open is { } closing)
                {
                    runs.Add(new Run(closing, start, index - start));
                    start = index;
                }

                open = kind;
                key = style;
                segments = 0;
            }

            segments += style.Segments;
        }

        if (roles.Length > start)
        {
            runs.Add(new Run(open ?? RunKind.PerFrame, start, roles.Length - start));
        }

        return new MapShapeBatchPlan(runs.ToArray(), roles);
    }

    /// <summary>Checks that a cached batch's stroke, in device pixels, stays where single precision keeps it exact.</summary>
    /// <param name="halfWidth">Half the width of the points' extent, in map units.</param>
    /// <param name="halfHeight">Half the height of the points' extent, in map units.</param>
    /// <param name="pixelsPerUnit">Device pixels per map unit: the view scale times the device pixels per DIP.</param>
    /// <param name="strokePixels">The stroke width in device pixels.</param>
    /// <returns>
    ///     True when the extent's farther half, plus <see cref="StrokeReachWidths" /> stroke widths, stays within
    ///     <see cref="MaximumRealizedReach" /> device pixels of the extent's center; false for any value that is not a
    ///     finite number.
    /// </returns>
    internal static bool FitsRealization(double halfWidth, double halfHeight, double pixelsPerUnit,
        double strokePixels)
    {
        var reach = Math.Max(halfWidth, halfHeight) * pixelsPerUnit + strokePixels * StrokeReachWidths;
        return reach <= MaximumRealizedReach;
    }

    /// <summary>Converts one normalized channel to the byte the map draws.</summary>
    /// <param name="value">The channel between zero and one.</param>
    /// <returns>The byte.</returns>
    private static byte Channel(float value)
    {
        return (byte)MathF.Round(value * 255);
    }

    /// <summary>Reads the alpha byte of a packed color.</summary>
    /// <param name="argb">The packed color.</param>
    /// <returns>The alpha byte.</returns>
    private static byte Alpha(uint argb)
    {
        return (byte)(argb >> 24);
    }

    /// <summary>Gives the run kind a drawn role opens.</summary>
    /// <param name="role">A role other than <see cref="ShapeRole.Hidden" />.</param>
    /// <returns>The run kind.</returns>
    private static RunKind KindOf(ShapeRole role)
    {
        return role switch
        {
            ShapeRole.Merged => RunKind.Merged,
            ShapeRole.Separate => RunKind.Separate,
            _ => RunKind.PerFrame
        };
    }

    /// <summary>Checks that a merged shape may join the open merged run.</summary>
    /// <param name="key">The style of the run's first drawn shape.</param>
    /// <param name="style">The candidate's style.</param>
    /// <param name="segments">The segments the run holds so far.</param>
    /// <returns>True for the same stroke color bytes and width while the run stays within its segment limit.</returns>
    private static bool Continues(ShapeStyle key, ShapeStyle style, long segments)
    {
        return key.StrokeArgb == style.StrokeArgb && BitConverter.SingleToInt32Bits(key.StrokeWidth) ==
               BitConverter.SingleToInt32Bits(style.StrokeWidth) &&
               segments + style.Segments <= MaximumMergedSegments;
    }

    /// <summary>How the map draws a run.</summary>
    internal enum RunKind
    {
        /// <summary>One stroke of cached geometry for every shape of the run.</summary>
        Merged,

        /// <summary>One stroke of cached geometry for each shape of the run, in order.</summary>
        Separate,

        /// <summary>Each shape of the run through a path built that frame, as before.</summary>
        PerFrame
    }

    /// <summary>What one shape contributes to the run that holds it.</summary>
    internal enum ShapeRole
    {
        /// <summary>The shape paints nothing and is never drawn.</summary>
        Hidden,

        /// <summary>An opaque stroke-only polyline or polygon, merged with the run's other shapes.</summary>
        Merged,

        /// <summary>A translucent stroke-only polyline or polygon, drawn on its own from cached geometry.</summary>
        Separate,

        /// <summary>A shape drawn through a path built each frame, or directly for a rectangle or an ellipse.</summary>
        PerFrame
    }

    /// <summary>One shape's style as the plan reads it.</summary>
    /// <param name="IsPath">Whether the shape is a polyline or a polygon, which the map draws as a path.</param>
    /// <param name="StrokeArgb">The stroke's byte channels (<see cref="ToArgb" />).</param>
    /// <param name="StrokeWidth">The stroke width in DIPs, zero for none.</param>
    /// <param name="FillArgb">The fill's byte channels, or null for no fill.</param>
    /// <param name="Segments">The straight segments the stroke draws: points less one, or points for a closed figure.</param>
    internal readonly record struct ShapeStyle(
        bool IsPath,
        uint StrokeArgb,
        float StrokeWidth,
        uint? FillArgb,
        int Segments);

    /// <summary>A contiguous range of shapes drawn one way.</summary>
    /// <param name="Kind">How the run is drawn.</param>
    /// <param name="Start">The index of the run's first shape.</param>
    /// <param name="Count">The number of shapes in the run, at least one.</param>
    internal readonly record struct Run(RunKind Kind, int Start, int Count)
    {
        /// <summary>Gets the index one past the run's last shape.</summary>
        internal int End => Start + Count;
    }
}
