// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The sideways scroll of the hex view's columns: how far the offset, hex and ASCII columns can move when the pane
///     is narrower than they are, where an offset is kept, how far a horizontal wheel or the slider's keys move them,
///     and where they move to show a search match.
/// </summary>
/// <remarks>
///     <para>
///         For a pane narrower than the columns the owner chose to scroll sideways (BMT review update 141): both byte
///         columns keep their full width, and a slider under them (<see cref="HexSideScrollBar" />) moves them while
///         the pane is narrower, so nothing is hidden and nothing is cut. <see cref="HexColumnsViewport" /> lays the
///         columns out at their full width and shows the part from the offset. A pane at least as wide as the columns
///         has nothing to scroll, and the view looks as it did before. A search match, or an offset a host goes to,
///         is moved into view (<see cref="OffsetToShowBytes" />), so Find next never leaves its match outside the
///         pane.
///     </para>
///     <para>
///         Columns that pass the pane by up to <see cref="FitTolerance" /> still fit, so layout rounding never shows a
///         slider for half a pixel. Offsets are in device-independent pixels from the columns' left edge. This file
///         depends only on the base class library and Core's <see cref="HexRowLayout" />, so it is linked into the
///         WinUI test project with it. Every member is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexSideScroll
{
    /// <summary>
    ///     How far the columns may pass the pane and still fit: the most layout rounding moves an edge, half a pixel.
    /// </summary>
    public const double FitTolerance = 0.5;

    /// <summary>The wheel delta of one notch (Win32 WHEEL_DELTA).</summary>
    public const int NotchDelta = 120;

    /// <summary>
    ///     How far one horizontal wheel notch moves the columns: 48 px, as far as a WinUI scroller moves.
    /// </summary>
    public const double PixelsPerNotch = 48;

    /// <summary>How far the slider's arrow keys move the columns: 16 px, a WinUI scroller's line.</summary>
    public const double LineStep = 16;

    /// <summary>The farthest the columns can move: how much wider they are than the pane.</summary>
    /// <param name="extentWidth">The columns' full width.</param>
    /// <param name="viewportWidth">The pane's width; a negative width counts as zero.</param>
    /// <returns>
    ///     The columns' width less the pane's; zero when they fit within <see cref="FitTolerance" />, or while either
    ///     width is not a finite number (the pane is not laid out yet).
    /// </returns>
    public static double MaximumOffset(double extentWidth, double viewportWidth)
    {
        if (!double.IsFinite(extentWidth) || !double.IsFinite(viewportWidth))
        {
            return 0;
        }

        var overflow = extentWidth - Math.Max(0, viewportWidth);
        return overflow > FitTolerance ? overflow : 0;
    }

    /// <summary>An offset kept within the columns' overflow.</summary>
    /// <param name="offset">The asked offset.</param>
    /// <param name="maximumOffset">The farthest offset (<see cref="MaximumOffset" />).</param>
    /// <returns>
    ///     The offset from zero through the maximum; zero for an offset or a maximum that is not a number, and zero
    ///     once the pane is wide enough, so a widened pane shows the columns from their start.
    /// </returns>
    public static double Clamp(double offset, double maximumOffset)
    {
        if (double.IsNaN(offset) || double.IsNaN(maximumOffset) || maximumOffset <= 0)
        {
            return 0;
        }

        return Math.Clamp(offset, 0, maximumOffset);
    }

    /// <summary>The offset after a horizontal wheel turn or a touchpad's sideways swipe.</summary>
    /// <param name="offset">The current offset.</param>
    /// <param name="delta">
    ///     The wheel delta: positive to the right, <see cref="NotchDelta" /> for one notch; a touchpad sends a
    ///     fraction.
    /// </param>
    /// <param name="maximumOffset">The farthest offset (<see cref="MaximumOffset" />).</param>
    /// <returns>The moved offset, <see cref="PixelsPerNotch" /> per notch, kept within the overflow.</returns>
    public static double WheelOffset(double offset, int delta, double maximumOffset) =>
        Clamp(offset + (delta * PixelsPerNotch / NotchDelta), maximumOffset);

    /// <summary>The slider's Page Up and Page Down step: the pane's width, at least one line.</summary>
    /// <param name="viewportWidth">The pane's width.</param>
    /// <returns>The pane's width, or <see cref="LineStep" /> for a narrower or unknown width.</returns>
    public static double PageStep(double viewportWidth) =>
        double.IsFinite(viewportWidth) && viewportWidth > LineStep ? viewportWidth : LineStep;

    /// <summary>The offset that brings a span of the columns into view with the smallest move.</summary>
    /// <param name="start">The span's left edge, in pixels from the columns' left edge.</param>
    /// <param name="end">The span's right edge.</param>
    /// <param name="offset">The current offset.</param>
    /// <param name="viewportWidth">The pane's width; a negative width counts as zero.</param>
    /// <param name="maximumOffset">The farthest offset (<see cref="MaximumOffset" />).</param>
    /// <returns>
    ///     The current offset while the span is in view; else the nearest offset that shows it, with its left edge at
    ///     the pane's left when the span is wider than the pane; kept within the overflow. An edge that is not a
    ///     finite number, or an end before the start, keeps the current offset.
    /// </returns>
    public static double OffsetToShow(double start, double end, double offset, double viewportWidth,
        double maximumOffset)
    {
        var current = Clamp(offset, maximumOffset);
        if (!double.IsFinite(start) || !double.IsFinite(end) || !double.IsFinite(viewportWidth) || end < start)
        {
            return current;
        }

        var width = Math.Max(0, viewportWidth);
        if (start >= current && end <= current + width)
        {
            return current;
        }

        var wanted = start < current || end - start > width ? start : end - width;
        return Clamp(wanted, maximumOffset);
    }

    /// <summary>
    ///     A match's bytes on its first row: the place of its first byte in the row, and of its last byte on that row.
    /// </summary>
    /// <param name="offset">The match's first source offset.</param>
    /// <param name="length">Its byte count; less than one counts as one.</param>
    /// <returns>
    ///     The first byte's place from 0 through 15, and the last one's from there through 15: a match that goes on to
    ///     the next row ends at the row's last byte.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    public static (int First, int Last) RowBytes(long offset, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        var first = (int)(offset % HexRowLayout.BytesPerRow);
        var last = first + (long)Math.Max(1, length) - 1;
        return (first, (int)Math.Min(HexRowLayout.BytesPerRow - 1, last));
    }

    /// <summary>
    ///     The offset that shows a match's bytes on one row: from the hex cell of its first byte through the ASCII
    ///     character of its last byte while the pane holds both, else its hex cells, starting at the pane's left when
    ///     even they are wider than the pane.
    /// </summary>
    /// <param name="firstByte">The first byte's place in its row (<see cref="RowBytes" />).</param>
    /// <param name="lastByte">The last byte's place on that row, from the first through 15.</param>
    /// <param name="hexLeft">The hex column's left edge, in pixels from the columns' left edge.</param>
    /// <param name="showAscii">Whether the text counterpart is visible.</param>
    /// <param name="asciiLeft">The ASCII column's left edge, in pixels from the columns' left edge.</param>
    /// <param name="characterWidth">The width of one character of the columns' monospace font.</param>
    /// <param name="offset">The current offset.</param>
    /// <param name="viewportWidth">The pane's width.</param>
    /// <param name="maximumOffset">The farthest offset (<see cref="MaximumOffset" />).</param>
    /// <returns>
    ///     The offset from <see cref="OffsetToShow" />; the current offset while the character width is not a
    ///     positive finite number (the columns are not laid out yet).
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A byte's place is outside 0 through 15, or the last is before the first.
    /// </exception>
    public static double OffsetToShowBytes(int firstByte, int lastByte, double hexLeft, double asciiLeft,
        double characterWidth, double offset, double viewportWidth, double maximumOffset, bool showAscii = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstByte);
        ArgumentOutOfRangeException.ThrowIfLessThan(lastByte, firstByte);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(lastByte, HexRowLayout.BytesPerRow);
        if (!double.IsFinite(characterWidth) || characterWidth <= 0)
        {
            return Clamp(offset, maximumOffset);
        }

        // A hex cell is two digits and a space; the match ends after its last byte's second digit.
        var hexStart = hexLeft + (firstByte * HexRowLayout.CellWidth * characterWidth);
        var hexEnd = hexLeft + (((lastByte * HexRowLayout.CellWidth) + HexRowLayout.CellWidth - 1) * characterWidth);
        var asciiEnd = asciiLeft + ((lastByte + 1) * characterWidth);
        return showAscii && asciiEnd - hexStart <= viewportWidth
            ? OffsetToShow(hexStart, asciiEnd, offset, viewportWidth, maximumOffset)
            : OffsetToShow(hexStart, hexEnd, offset, viewportWidth, maximumOffset);
    }
}
