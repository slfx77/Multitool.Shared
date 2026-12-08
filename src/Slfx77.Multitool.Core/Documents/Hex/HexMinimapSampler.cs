// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The minimap's math, without UI: the canvas size for a zoom, the color bands of the whole source, the viewport
///     frame over the visible rows, the scroll offset that keeps the frame in view when zoomed, the top row for a
///     pointer position, and the grab offset that keeps a dragged frame under the pointer.
/// </summary>
/// <remarks>
///     <para>
///         Each pixel row of the canvas stands for the span of bytes [row / height * length, (row + 1) / height *
///         length), at least one byte, and takes the color of <see cref="HexRegionSet.FirstIntersecting" /> over that
///         span. BMT sampled a single offset per pixel row, so a region narrower than a pixel row's span could vanish;
///         here any region that covers a byte of the span is seen. Neighboring pixel rows of the same color merge into
///         one band.
///     </para>
///     <para>
///         Ported from BMT HexMinimapRenderer (Render, UpdateViewport, GetRowFromPosition and HandlePointerPressed),
///         math only. Every member is pure and may be used from any thread.
///     </para>
/// </remarks>
public static class HexMinimapSampler
{
    /// <summary>The zoom slider's lowest value: the whole source fits the minimap's height.</summary>
    public const double MinimumZoom = 1;

    /// <summary>The zoom slider's highest value: the canvas is ten times the minimap's height.</summary>
    public const double MaximumZoom = 10;

    /// <summary>The narrowest canvas.</summary>
    public const double MinimumCanvasWidth = 20;

    /// <summary>The shortest viewport frame, so it stays visible and easy to grab over a large source.</summary>
    public const double MinimumViewportHeight = 12;

    /// <summary>The narrowest viewport frame.</summary>
    public const double MinimumViewportWidth = 10;

    /// <summary>The gap between the canvas's sides and the viewport frame.</summary>
    public const double ViewportInset = 2;

    /// <summary>The canvas height for the minimap container's height and the zoom.</summary>
    /// <param name="containerHeight">The height available to the strip.</param>
    /// <param name="zoom">The zoom slider's value, clamped to 1 through 10.</param>
    /// <returns>The container height times the zoom; 0 while the container has no height.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The zoom is not a finite number.</exception>
    public static double CanvasHeight(double containerHeight, double zoom)
    {
        if (!double.IsFinite(zoom))
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "The zoom must be a finite number.");
        }

        if (!double.IsFinite(containerHeight) || containerHeight <= 0)
        {
            return 0;
        }

        return containerHeight * Math.Clamp(zoom, MinimumZoom, MaximumZoom);
    }

    /// <summary>The canvas width for the minimap container's width.</summary>
    /// <param name="containerWidth">The width available to the strip.</param>
    /// <returns>The container width, at least <see cref="MinimumCanvasWidth" />.</returns>
    public static double CanvasWidth(double containerWidth) =>
        double.IsFinite(containerWidth) ? Math.Max(MinimumCanvasWidth, containerWidth) : MinimumCanvasWidth;

    /// <summary>The color bands of the whole source, from the top of the canvas to its bottom.</summary>
    /// <param name="regions">The source's regions.</param>
    /// <param name="palette">The theme's palette.</param>
    /// <param name="length">The source's exact length.</param>
    /// <param name="canvasHeight">The canvas height in pixels; a fractional last pixel row is kept.</param>
    /// <returns>
    ///     Bands that tile [0, canvasHeight) in order, no two neighbors of the same color; empty when the source or
    ///     the canvas is empty.
    /// </returns>
    /// <exception cref="ArgumentNullException">The regions or the palette are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative or the canvas has more than int.MaxValue rows.</exception>
    public static IReadOnlyList<HexMinimapBand> Sample(HexRegionSet regions, HexViewPalette palette, long length,
        double canvasHeight)
    {
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var bands = new List<HexMinimapBand>();
        if (length == 0 || !double.IsFinite(canvasHeight) || canvasHeight <= 0)
        {
            return bands;
        }

        // The canvas has at least one pixel row, so the loop always opens a band and the last one closes after it.
        var rows = PixelRows(canvasHeight);
        var color = palette.Colors.Track;
        HexRegion? bandRegion = null;
        double bandTop = 0;
        long bandStart = 0;
        long bandEnd = 0;
        for (var row = 0; row < rows; row++)
        {
            var (start, end) = PixelSpan(length, canvasHeight, row);
            var region = regions.FirstIntersecting(start, end);
            var mark = region is null ? palette.Colors.Track : palette.RegionMark(region.BaseColor, region.Kind);
            if (row > 0 && mark == color)
            {
                bandEnd = Math.Max(bandEnd, end);
                continue;
            }

            if (row > 0)
            {
                bands.Add(new HexMinimapBand(bandTop, row - bandTop, color, bandRegion, bandStart, bandEnd));
            }

            color = mark;
            bandRegion = region;
            bandTop = row;
            bandStart = start;
            bandEnd = end;
        }

        bands.Add(new HexMinimapBand(bandTop, canvasHeight - bandTop, color, bandRegion, bandStart, bandEnd));
        return bands;
    }

    /// <summary>The region whose color a pixel row of the canvas shows, by the same rule as <see cref="Sample" />.</summary>
    /// <param name="regions">The source's regions.</param>
    /// <param name="length">The source's exact length.</param>
    /// <param name="canvasHeight">The canvas height in pixels.</param>
    /// <param name="pointerY">The pointer's height on the canvas; it is clamped to the canvas.</param>
    /// <returns>The region for a band's tooltip, or null where no region covers the pixel row.</returns>
    /// <exception cref="ArgumentNullException">The regions are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative or the canvas has more than int.MaxValue rows.</exception>
    public static HexRegion? RegionAt(HexRegionSet regions, long length, double canvasHeight, double pointerY)
    {
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length == 0 || !double.IsFinite(canvasHeight) || canvasHeight <= 0 || double.IsNaN(pointerY))
        {
            return null;
        }

        var lastRow = PixelRows(canvasHeight) - 1;
        var row = (int)Math.Clamp(Math.Floor(pointerY), 0, lastRow);
        var (start, end) = PixelSpan(length, canvasHeight, row);
        return regions.FirstIntersecting(start, end);
    }

    /// <summary>
    ///     The viewport frame over the visible rows: centered on them, as tall as their share of the canvas but at
    ///     least <see cref="MinimumViewportHeight" />, and kept inside the canvas.
    /// </summary>
    /// <param name="length">The source's exact length.</param>
    /// <param name="topRow">The hex view's top row.</param>
    /// <param name="visibleRows">The rows the hex view shows.</param>
    /// <param name="canvasWidth">The canvas width in pixels.</param>
    /// <param name="canvasHeight">The canvas height in pixels.</param>
    /// <returns>The frame, or null when the source is empty or the canvas is shorter than the frame (not laid out yet).</returns>
    /// <exception cref="ArgumentOutOfRangeException">The length, the top row or the visible rows are negative.</exception>
    public static HexMinimapViewport? Viewport(long length, long topRow, int visibleRows, double canvasWidth,
        double canvasHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegative(topRow);
        ArgumentOutOfRangeException.ThrowIfNegative(visibleRows);
        if (length == 0 || !double.IsFinite(canvasHeight) || canvasHeight <= 0)
        {
            return null;
        }

        var start = topRow > (length - 1) / HexRowLayout.BytesPerRow ? length : topRow * HexRowLayout.BytesPerRow;
        var end = start + Math.Min((long)visibleRows * HexRowLayout.BytesPerRow, length - start);
        var centerFraction = (((double)start / length) + ((double)end / length)) / 2;
        var heightFraction = (double)(end - start) / length;
        var height = Math.Max(MinimumViewportHeight, heightFraction * canvasHeight);
        if (canvasHeight < height)
        {
            return null;
        }

        var top = Math.Clamp((centerFraction * canvasHeight) - (height / 2), 0, canvasHeight - height);
        var width = double.IsFinite(canvasWidth)
            ? Math.Max(MinimumViewportWidth, canvasWidth - (2 * ViewportInset))
            : MinimumViewportWidth;
        return new HexMinimapViewport(ViewportInset, top, width, height);
    }

    /// <summary>
    ///     Where to scroll the zoomed minimap so the viewport frame is centered in its scroll viewer, kept inside the
    ///     canvas.
    /// </summary>
    /// <param name="viewport">The viewport frame.</param>
    /// <param name="canvasHeight">The canvas height in pixels.</param>
    /// <param name="scrollViewportHeight">The height of the scroll viewer that shows the canvas.</param>
    /// <param name="zoom">The zoom slider's value.</param>
    /// <returns>The vertical scroll offset, or null when the minimap is not zoomed or the whole canvas is in view.</returns>
    public static double? ZoomScrollOffset(HexMinimapViewport viewport, double canvasHeight,
        double scrollViewportHeight, double zoom)
    {
        if (double.IsNaN(zoom) || zoom <= MinimumZoom || !double.IsFinite(canvasHeight) ||
            !double.IsFinite(scrollViewportHeight) || scrollViewportHeight <= 0 ||
            scrollViewportHeight >= canvasHeight)
        {
            return null;
        }

        return Math.Clamp(viewport.Center - (scrollViewportHeight / 2), 0, canvasHeight - scrollViewportHeight);
    }

    /// <summary>The top row that centers the visible rows on a pointer's height, kept within the scrollable rows.</summary>
    /// <param name="pointerY">
    ///     The pointer's height on the canvas, less the <see cref="GrabOffset" /> taken when a drag started on the
    ///     frame.
    /// </param>
    /// <param name="canvasHeight">The canvas height in pixels.</param>
    /// <param name="totalRows">The source's rows.</param>
    /// <param name="visibleRows">The rows the hex view shows.</param>
    /// <returns>A row from 0 through totalRows minus visibleRows, or null when there are no rows or no canvas.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The total or the visible rows are negative.</exception>
    public static long? RowAt(double pointerY, double canvasHeight, long totalRows, int visibleRows)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalRows);
        ArgumentOutOfRangeException.ThrowIfNegative(visibleRows);
        if (totalRows == 0 || double.IsNaN(pointerY) || !double.IsFinite(canvasHeight) || canvasHeight <= 0)
        {
            return null;
        }

        var fraction = Math.Clamp(pointerY / canvasHeight, 0, 1);
        var target = (long)(fraction * totalRows) - (visibleRows / 2);
        return Math.Clamp(target, 0, Math.Max(0, totalRows - visibleRows));
    }

    /// <summary>
    ///     The offset to keep for a drag that starts at a pointer's height: on the frame, the distance from the frame's
    ///     center, so the frame moves with the pointer instead of jumping to it; elsewhere zero, so the frame centers
    ///     on the pointer.
    /// </summary>
    /// <param name="pointerY">The pointer's height on the canvas when the drag starts.</param>
    /// <param name="viewport">The viewport frame, or null when none is shown.</param>
    /// <returns>The value to subtract from later pointer heights during the drag.</returns>
    public static double GrabOffset(double pointerY, HexMinimapViewport? viewport) =>
        viewport is { } frame && frame.Contains(pointerY) ? pointerY - frame.Center : 0;

    /// <summary>The number of pixel rows on a canvas, a fractional last row included.</summary>
    /// <param name="canvasHeight">A positive, finite canvas height.</param>
    /// <returns>The height rounded up.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The canvas has more than int.MaxValue rows.</exception>
    private static int PixelRows(double canvasHeight)
    {
        var rows = Math.Ceiling(canvasHeight);
        if (rows > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(canvasHeight), canvasHeight,
                "The canvas must have at most int.MaxValue pixel rows.");
        }

        return (int)rows;
    }

    /// <summary>The bytes a pixel row stands for: at least one byte, so a canvas taller than the source still samples.</summary>
    /// <param name="length">The source's exact length, above zero.</param>
    /// <param name="canvasHeight">A positive, finite canvas height.</param>
    /// <param name="row">The pixel row.</param>
    /// <returns>The span [Start, End).</returns>
    private static (long Start, long End) PixelSpan(long length, double canvasHeight, int row)
    {
        var start = OffsetAt(length, canvasHeight, row);
        var end = OffsetAt(length, canvasHeight, row + 1.0);
        if (end <= start)
        {
            end = Math.Min(length, start + 1);
        }

        return (start, end);
    }

    /// <summary>The source offset at a height on the canvas, rounded down.</summary>
    /// <param name="length">The source's exact length.</param>
    /// <param name="canvasHeight">A positive, finite canvas height.</param>
    /// <param name="position">A height on the canvas, zero or more.</param>
    /// <returns>An offset from 0 through the length; the length at or below the canvas's bottom.</returns>
    private static long OffsetAt(long length, double canvasHeight, double position)
    {
        if (position >= canvasHeight)
        {
            return length;
        }

        var offset = position / canvasHeight * length;
        return offset >= length ? length : (long)offset;
    }
}
