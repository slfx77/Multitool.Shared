// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     Where the hex view is in its source: the top row of Hex mode and its line, page, wheel, Home and End steps (BMT
///     Raw View), the page offset of Text mode, an offset that waits until the source is loaded, and the Previous and
///     Next page history (AWE Contents).
/// </summary>
/// <remarks>
///     <para>
///         Rows and offsets are longs, so a source above 4 GiB or with more than 2^31 rows scrolls exactly. The top
///         row stays from 0 through <see cref="MaxTopRow" />, the total rows minus the visible rows.
///     </para>
///     <para>
///         History follows AWE: Next page, <see cref="GoToOffset" /> (the offset box and search matches) remember the
///         offset they leave, at most <see cref="HistoryCapacity" /> of them, oldest dropped first. Previous page
///         returns to the last remembered offset, or with none steps back one screen in Hex mode or one page in Text
///         mode. Line, page, wheel, Home and End steps and <see cref="NavigateToOffset" /> (host requests) never touch
///         the history; changing the mode clears it, and the view clears it when the encoding changes.
///     </para>
///     <para>
///         A Text-mode step back lands on a character start: it sets <see cref="TextNeedsAlignment" />, the view reads
///         <see cref="TextAlignmentWindowBytes" /> bytes at <see cref="TextAlignmentWindowOffset" /> and passes them to
///         <see cref="AlignText" />, which applies AssetContentFormatting.AlignTextOffset.
///     </para>
///     <para>
///         Ported from BMT HexViewerControl (row count, scrolling, wheel and keys, pending offset) and AWE
///         AssetContentView (history, Previous and Next, aligned step back). A navigator is not thread-safe; use it on
///         the view's thread.
///     </para>
/// </remarks>
public sealed class HexNavigator
{
    /// <summary>The visible rows assumed before the view is laid out, as BMT assumes.</summary>
    public const int DefaultVisibleRows = 30;

    /// <summary>The most offsets the Previous page history keeps.</summary>
    public const int HistoryCapacity = 256;

    /// <summary>The rows one wheel notch scrolls with Ctrl held; one without it.</summary>
    public const int ControlWheelRows = 10;

    /// <summary>The bytes of a Text-mode page; a step back without history moves back this far.</summary>
    public const int TextPageBytes = AssetContentFormatting.DefaultTextPageBytes;

    /// <summary>The bytes the view reads around a Text-mode step back to align it: four before and four after.</summary>
    public const int TextAlignmentWindowBytes = 8;

    /// <summary>The bytes of the alignment window before the step back's target.</summary>
    private const int TextAlignmentLookBehind = 4;

    private readonly LinkedList<long> _history = new();

    /// <summary>Whether the source's length is known; until then offsets wait in <see cref="PendingOffset" />.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>The source's exact length; zero until loaded.</summary>
    public long Length { get; private set; }

    /// <summary>The source's rows of 16 bytes.</summary>
    public long TotalRows { get; private set; }

    /// <summary>The rows the hex area shows.</summary>
    public int VisibleRows { get; private set; } = DefaultVisibleRows;

    /// <summary>The first row the hex area shows.</summary>
    public long TopRow { get; private set; }

    /// <summary>The last top row: the total rows minus the visible rows, or zero when all rows fit.</summary>
    public long MaxTopRow => Math.Max(0, TotalRows - VisibleRows);

    /// <summary>The source offset of the top row's first byte.</summary>
    public long TopOffset => TopRow * HexRowLayout.BytesPerRow;

    /// <summary>The source offset after the last byte the hex area shows, at most the length.</summary>
    public long VisibleEndOffset =>
        TopOffset + Math.Min((long)VisibleRows * HexRowLayout.BytesPerRow, Length - TopOffset);

    /// <summary>The offset asked for before the source loaded, applied by <see cref="Load" />; null when none waits.</summary>
    public long? PendingOffset { get; private set; }

    /// <summary>The mode the view shows, which decides what Previous and Next page step.</summary>
    public HexViewMode Mode { get; private set; }

    /// <summary>The source offset of the Text-mode page.</summary>
    public long TextOffset { get; private set; }

    /// <summary>The bytes the shown Text-mode page consumed; zero until the view reports a page.</summary>
    public int TextPageByteCount { get; private set; }

    /// <summary>Whether a Text-mode step back still has to be moved to a character start (see <see cref="AlignText" />).</summary>
    public bool TextNeedsAlignment { get; private set; }

    /// <summary>Where the view reads the alignment window: four bytes before <see cref="TextOffset" />, or zero.</summary>
    public long TextAlignmentWindowOffset => Math.Max(0, TextOffset - TextAlignmentLookBehind);

    /// <summary>The offset of the current page: <see cref="TopOffset" /> in Hex mode, <see cref="TextOffset" /> in Text mode.</summary>
    public long Offset => Mode == HexViewMode.Text ? TextOffset : TopOffset;

    /// <summary>The offsets the history holds.</summary>
    public int HistoryCount => _history.Count;

    /// <summary>Whether Previous page can move: the history holds an offset, or the page does not start at zero.</summary>
    public bool CanGoPrevious => IsLoaded && (_history.Count > 0 || Offset > 0);

    /// <summary>
    ///     Whether Next page can move: in Hex mode the top row is above <see cref="MaxTopRow" />; in Text mode a page
    ///     was shown and bytes follow it.
    /// </summary>
    public bool CanGoNext
    {
        get
        {
            if (!IsLoaded)
            {
                return false;
            }

            if (Mode == HexViewMode.Text)
            {
                return TextPageByteCount > 0 && TextOffset + TextPageByteCount < Length;
            }

            return TopRow < MaxTopRow;
        }
    }

    /// <summary>The rows that fit a height, as BMT counts them.</summary>
    /// <param name="availableHeight">The hex area's height inside its padding (BMT: the area's height less 8).</param>
    /// <param name="rowHeight">The row height (<see cref="HexRowLayout.RowHeight" />).</param>
    /// <returns>
    ///     The whole rows that fit, at least one; <see cref="DefaultVisibleRows" /> while the area has no height or
    ///     the row height is unknown.
    /// </returns>
    public static int VisibleRowsFor(double availableHeight, double rowHeight)
    {
        if (!double.IsFinite(availableHeight) || !double.IsFinite(rowHeight) || availableHeight <= 0 ||
            rowHeight <= 0)
        {
            return DefaultVisibleRows;
        }

        var rows = Math.Floor(availableHeight / rowHeight);
        return rows >= int.MaxValue ? int.MaxValue : Math.Max(1, (int)rows);
    }

    /// <summary>
    ///     Starts a source: the top row and the text page go to zero, the history is cleared, then a pending offset is
    ///     applied. The mode and the visible rows stay.
    /// </summary>
    /// <param name="length">The source's exact length.</param>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    public void Load(long length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var pending = PendingOffset;
        Reset();
        IsLoaded = true;
        Length = length;
        TotalRows = HexRowLayout.RowCountFor(length);
        if (pending is { } offset)
        {
            Move(offset);
        }
    }

    /// <summary>Forgets the source, its position, its history and any pending offset. The mode and the visible rows stay.</summary>
    public void Unload() => Reset();

    /// <summary>Sets the rows the hex area shows and keeps the top row within the new last top row.</summary>
    /// <param name="rows">The visible rows, at least one (<see cref="VisibleRowsFor" />).</param>
    /// <returns>True when the visible rows changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rows are fewer than one.</exception>
    public bool SetVisibleRows(int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        if (rows == VisibleRows)
        {
            return false;
        }

        VisibleRows = rows;
        TopRow = Math.Min(TopRow, MaxTopRow);
        return true;
    }

    /// <summary>Moves the top row, kept from 0 through <see cref="MaxTopRow" />.</summary>
    /// <param name="row">The wanted top row.</param>
    /// <returns>True when the top row changed.</returns>
    public bool ScrollTo(long row)
    {
        var target = Math.Clamp(row, 0, MaxTopRow);
        if (target == TopRow)
        {
            return false;
        }

        TopRow = target;
        return true;
    }

    /// <summary>Moves the top row by some rows, kept from 0 through <see cref="MaxTopRow" />, without overflow.</summary>
    /// <param name="rows">The rows to move; negative moves up.</param>
    /// <returns>True when the top row changed.</returns>
    public bool ScrollBy(long rows)
    {
        if (rows >= MaxTopRow - TopRow)
        {
            return ScrollTo(MaxTopRow);
        }

        return rows <= -TopRow ? ScrollTo(0) : ScrollTo(TopRow + rows);
    }

    /// <summary>The Up key: one row up.</summary>
    /// <returns>True when the top row changed.</returns>
    public bool LineUp() => ScrollBy(-1);

    /// <summary>The Down key: one row down.</summary>
    /// <returns>True when the top row changed.</returns>
    public bool LineDown() => ScrollBy(1);

    /// <summary>The Page Up key: one screen up. It does not touch the history.</summary>
    /// <returns>True when the top row changed.</returns>
    public bool PageUp() => ScrollBy(-VisibleRows);

    /// <summary>The Page Down key: one screen down. It does not touch the history.</summary>
    /// <returns>True when the top row changed.</returns>
    public bool PageDown() => ScrollBy(VisibleRows);

    /// <summary>The Home key: the first row.</summary>
    /// <returns>True when the top row changed.</returns>
    public bool ScrollToStart() => ScrollTo(0);

    /// <summary>The End key: the last top row.</summary>
    /// <returns>True when the top row changed.</returns>
    public bool ScrollToEnd() => ScrollTo(MaxTopRow);

    /// <summary>One mouse wheel notch: one row, or <see cref="ControlWheelRows" /> with Ctrl; up for a positive delta.</summary>
    /// <param name="delta">The wheel delta; zero does nothing.</param>
    /// <param name="control">Whether Ctrl is held.</param>
    /// <returns>True when the top row changed.</returns>
    public bool Wheel(int delta, bool control)
    {
        if (delta == 0)
        {
            return false;
        }

        var rows = control ? ControlWheelRows : 1;
        return ScrollBy(delta > 0 ? -rows : rows);
    }

    /// <summary>
    ///     Shows an offset for a host (a record or a carved file selected elsewhere) without touching the history: in
    ///     Hex mode its row becomes the top row, kept within <see cref="MaxTopRow" />; in Text mode the page starts
    ///     there. An offset past the end shows the end. Before the source is loaded the offset waits and the last one
    ///     asked for wins.
    /// </summary>
    /// <param name="offset">A source offset, zero or more.</param>
    /// <returns>True when the view moved now; false when the offset waits for <see cref="Load" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    public bool NavigateToOffset(long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (!IsLoaded)
        {
            PendingOffset = offset;
            return false;
        }

        Move(offset);
        return true;
    }

    /// <summary>
    ///     The offset box's Go and a search match: remembers the current page's offset, then shows the offset as
    ///     <see cref="NavigateToOffset" /> does.
    /// </summary>
    /// <param name="offset">A source offset, zero or more.</param>
    /// <returns>True when the view moved now; false when the offset waits for <see cref="Load" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    public bool GoToOffset(long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (!IsLoaded)
        {
            PendingOffset = offset;
            return false;
        }

        Remember(Offset);
        Move(offset);
        return true;
    }

    /// <summary>
    ///     Next page: remembers the current page's offset, then moves one screen down in Hex mode, or in Text mode to
    ///     the byte after the shown page (<see cref="TextPageByteCount" />).
    /// </summary>
    /// <returns>True when the view moved; false when <see cref="CanGoNext" /> is false.</returns>
    public bool NextPage()
    {
        if (!CanGoNext)
        {
            return false;
        }

        Remember(Offset);
        if (Mode == HexViewMode.Text)
        {
            Move(TextOffset + TextPageByteCount);
            return true;
        }

        return ScrollBy(VisibleRows);
    }

    /// <summary>
    ///     Previous page: returns to the last remembered offset; with none, moves one screen up in Hex mode, or in
    ///     Text mode one page back (<see cref="TextPageBytes" />), which sets <see cref="TextNeedsAlignment" /> unless
    ///     the page reaches the start.
    /// </summary>
    /// <returns>True when the view moved.</returns>
    public bool PreviousPage()
    {
        if (!IsLoaded)
        {
            return false;
        }

        if (_history.Last is { } last)
        {
            var offset = last.Value;
            _history.RemoveLast();
            Move(offset);
            return true;
        }

        if (Mode == HexViewMode.Hex)
        {
            return PageUp();
        }

        if (TextOffset == 0)
        {
            return false;
        }

        var candidate = Math.Max(0, TextOffset - TextPageBytes);
        Move(candidate);
        TextNeedsAlignment = candidate > 0;
        return true;
    }

    /// <summary>
    ///     Moves a Text-mode step back to the start of the character that holds it, from the bytes the view read at
    ///     <see cref="TextAlignmentWindowOffset" />. A UTF-8 sequence or a UTF-16 surrogate pair is not split; Latin-1
    ///     needs no move.
    /// </summary>
    /// <param name="window">The bytes read, at most <see cref="TextAlignmentWindowBytes" />.</param>
    /// <param name="windowOffset">The offset the bytes were read from.</param>
    /// <param name="encoding">The encoding of the Text-mode page.</param>
    /// <returns>
    ///     True when the page offset moved. False when no alignment was pending or the window was read for an earlier
    ///     step (its offset is no longer <see cref="TextAlignmentWindowOffset" />), or the offset was already a
    ///     character start.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is unknown or the window does not reach the page offset.</exception>
    public bool AlignText(ReadOnlySpan<byte> window, long windowOffset, AssetContentEncoding encoding)
    {
        if (!TextNeedsAlignment || windowOffset != TextAlignmentWindowOffset)
        {
            return false;
        }

        var aligned = AssetContentFormatting.AlignTextOffset(window, windowOffset, TextOffset, encoding);
        TextNeedsAlignment = false;
        if (aligned == TextOffset)
        {
            return false;
        }

        Move(aligned);
        return true;
    }

    /// <summary>Records the bytes the shown Text-mode page consumed (AssetContentTextPage.ConsumedByteCount).</summary>
    /// <param name="byteCount">The consumed bytes, from zero through the bytes after <see cref="TextOffset" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">The count is negative or reaches past the end.</exception>
    public void SetTextPageByteCount(int byteCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(byteCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((long)byteCount, Length - TextOffset, nameof(byteCount));
        TextPageByteCount = byteCount;
    }

    /// <summary>
    ///     Switches between Hex and Text mode at the same offset (a Text page starts at the old top row; the top row
    ///     becomes the Text page's row) and clears the history, as AWE does when the display changes.
    /// </summary>
    /// <param name="mode">The mode to show.</param>
    /// <returns>True when the mode changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is not a defined value.</exception>
    public bool SetMode(HexViewMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown view mode.");
        }

        if (mode == Mode)
        {
            return false;
        }

        var offset = Offset;
        Mode = mode;
        _history.Clear();
        Move(offset);
        return true;
    }

    /// <summary>Empties the history, as AWE does when the encoding changes.</summary>
    public void ClearHistory() => _history.Clear();

    /// <summary>Shows an offset in both modes: the top row of its row and a Text page that starts there.</summary>
    /// <param name="offset">A source offset, zero or more; past the end shows the end.</param>
    private void Move(long offset)
    {
        var clamped = Math.Min(offset, Length);
        TopRow = Math.Min(clamped / HexRowLayout.BytesPerRow, MaxTopRow);
        TextOffset = clamped;
        TextPageByteCount = 0;
        TextNeedsAlignment = false;
    }

    /// <summary>Remembers an offset, dropping the oldest past <see cref="HistoryCapacity" />.</summary>
    /// <param name="offset">The offset the view leaves.</param>
    private void Remember(long offset)
    {
        _history.AddLast(offset);
        if (_history.Count > HistoryCapacity)
        {
            _history.RemoveFirst();
        }
    }

    /// <summary>Returns to the unloaded state, keeping the mode and the visible rows.</summary>
    private void Reset()
    {
        IsLoaded = false;
        Length = 0;
        TotalRows = 0;
        TopRow = 0;
        PendingOffset = null;
        TextOffset = 0;
        TextPageByteCount = 0;
        TextNeedsAlignment = false;
        _history.Clear();
    }
}
