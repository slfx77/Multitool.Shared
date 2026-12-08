// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The view's position: the top row kept within total rows minus visible rows (with row counts above 2^31), wheel
///     steps of 1 and 10, the scrolling keys, an offset that waits for the source, host navigation that puts a row on
///     top, the Previous and Next page history (push, pop, the 256 cap, a step back without history), mode switches,
///     and the Text-mode step back aligned to a character start. Every expected row and offset is worked out by hand.
/// </summary>
public sealed class HexNavigatorTests
{
    /// <summary>
    ///     A 1 TiB source has 2^36 rows: the end, a host offset and overflowing steps all stay within total rows
    ///     minus visible rows.
    /// </summary>
    [Fact]
    public void TheTopRowIsClampedWithRowCountsAboveTwoToTheThirtyFirst()
    {
        var navigator = Loaded(1L << 40, 40);

        Assert.Equal(1L << 36, navigator.TotalRows);
        Assert.Equal((1L << 36) - 40, navigator.MaxTopRow);
        Assert.True(navigator.ScrollToEnd());
        Assert.Equal((1L << 36) - 40, navigator.TopRow);
        Assert.False(navigator.ScrollBy(long.MaxValue));
        Assert.True(navigator.NavigateToOffset(1L << 39));
        Assert.Equal(1L << 35, navigator.TopRow);
        Assert.Equal(1L << 39, navigator.TopOffset);
        Assert.True(navigator.NavigateToOffset((1L << 40) - 1));
        Assert.Equal((1L << 36) - 40, navigator.TopRow);
        Assert.True(navigator.ScrollBy(long.MinValue));
        Assert.Equal(0, navigator.TopRow);
        Assert.False(navigator.ScrollTo(-5));
    }

    /// <summary>One wheel notch scrolls one row, ten with Ctrl; a positive delta scrolls up; zero does nothing.</summary>
    [Fact]
    public void TheWheelScrollsOneRowOrTenWithControl()
    {
        var navigator = Loaded(1600, 10);
        navigator.ScrollTo(50);

        Assert.True(navigator.Wheel(120, false));
        Assert.Equal(49, navigator.TopRow);
        Assert.True(navigator.Wheel(-120, false));
        Assert.Equal(50, navigator.TopRow);
        Assert.True(navigator.Wheel(-120, true));
        Assert.Equal(60, navigator.TopRow);
        Assert.True(navigator.Wheel(120, true));
        Assert.Equal(50, navigator.TopRow);
        Assert.False(navigator.Wheel(0, true));
        Assert.Equal(50, navigator.TopRow);
        Assert.Equal(0, navigator.HistoryCount);
    }

    /// <summary>Up and Down move a row, Page Up and Page Down a screen, Home and End to the ends; none touches the history.</summary>
    [Fact]
    public void TheScrollingKeysStepAndStopAtTheEnds()
    {
        var navigator = Loaded(1600 + 5, 10);

        Assert.Equal(101, navigator.TotalRows);
        Assert.False(navigator.LineUp());
        Assert.True(navigator.LineDown());
        Assert.Equal(1, navigator.TopRow);
        Assert.True(navigator.PageDown());
        Assert.Equal(11, navigator.TopRow);
        Assert.True(navigator.PageUp());
        Assert.Equal(1, navigator.TopRow);
        Assert.True(navigator.PageUp());
        Assert.Equal(0, navigator.TopRow);
        Assert.True(navigator.ScrollToEnd());
        Assert.Equal(91, navigator.TopRow);
        Assert.False(navigator.PageDown());
        Assert.False(navigator.LineDown());
        Assert.Equal(1456, navigator.TopOffset);
        Assert.Equal(1605, navigator.VisibleEndOffset);
        Assert.True(navigator.ScrollToStart());
        Assert.Equal(0, navigator.TopRow);
        Assert.Equal(160, navigator.VisibleEndOffset);
        Assert.Equal(0, navigator.HistoryCount);
    }

    /// <summary>An offset asked for before the source loads waits; the last one wins and Load applies it, clamped.</summary>
    [Fact]
    public void AnOffsetBeforeLoadWaitsForTheSource()
    {
        var navigator = new HexNavigator();
        navigator.SetVisibleRows(10);

        Assert.False(navigator.NavigateToOffset(64));
        Assert.False(navigator.GoToOffset(1000));
        Assert.Equal(1000, navigator.PendingOffset);
        Assert.Equal(0, navigator.TopRow);

        navigator.Load(4096);

        Assert.Null(navigator.PendingOffset);
        Assert.True(navigator.IsLoaded);
        Assert.Equal(62, navigator.TopRow);
        Assert.Equal(0, navigator.HistoryCount);

        navigator.Unload();
        navigator.NavigateToOffset(1_000_000);
        navigator.Load(1600);

        Assert.Equal(90, navigator.TopRow);
    }

    /// <summary>Unload forgets the source, the position, the history and a pending offset, but keeps the mode and rows.</summary>
    [Fact]
    public void UnloadForgetsTheSource()
    {
        var navigator = Loaded(1600, 10);
        navigator.SetMode(HexViewMode.Text);
        navigator.GoToOffset(500);

        navigator.Unload();

        Assert.False(navigator.IsLoaded);
        Assert.Equal(0, navigator.Length);
        Assert.Equal(0, navigator.TotalRows);
        Assert.Equal(0, navigator.TextOffset);
        Assert.Equal(0, navigator.HistoryCount);
        Assert.Null(navigator.PendingOffset);
        Assert.Equal(HexViewMode.Text, navigator.Mode);
        Assert.Equal(10, navigator.VisibleRows);
        Assert.False(navigator.CanGoPrevious);
        Assert.False(navigator.PreviousPage());
    }

    /// <summary>A host offset puts its row on top without touching the history; negative offsets are refused.</summary>
    [Fact]
    public void NavigateToOffsetPutsTheRowOnTop()
    {
        var navigator = Loaded(0x10000, 10);

        Assert.True(navigator.NavigateToOffset(0x1234));

        Assert.Equal(0x123, navigator.TopRow);
        Assert.Equal(0x1230, navigator.TopOffset);
        Assert.Equal(0, navigator.HistoryCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.NavigateToOffset(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.GoToOffset(-1));
    }

    /// <summary>
    ///     Hex mode: Next remembers the offset and moves a screen, Go remembers and jumps, Previous returns to each in
    ///     turn, and with an empty history Previous moves a screen up.
    /// </summary>
    [Fact]
    public void PreviousAndNextFollowTheHistoryInHexMode()
    {
        var navigator = Loaded(1600, 10);

        Assert.False(navigator.CanGoPrevious);
        Assert.True(navigator.NextPage());
        Assert.Equal(10, navigator.TopRow);
        Assert.True(navigator.GoToOffset(800));
        Assert.Equal(50, navigator.TopRow);
        Assert.Equal(2, navigator.HistoryCount);
        Assert.True(navigator.PageDown());
        Assert.Equal(2, navigator.HistoryCount);

        Assert.True(navigator.PreviousPage());
        Assert.Equal(10, navigator.TopRow);
        Assert.True(navigator.PreviousPage());
        Assert.Equal(0, navigator.TopRow);
        Assert.Equal(0, navigator.HistoryCount);
        Assert.False(navigator.CanGoPrevious);

        navigator.ScrollTo(55);
        Assert.True(navigator.CanGoPrevious);
        Assert.True(navigator.PreviousPage());
        Assert.Equal(45, navigator.TopRow);
        Assert.Equal(0, navigator.HistoryCount);
    }

    /// <summary>Next stops at the last top row.</summary>
    [Fact]
    public void NextStopsAtTheLastTopRow()
    {
        var navigator = Loaded(1600, 10);
        navigator.ScrollTo(85);

        Assert.True(navigator.CanGoNext);
        Assert.True(navigator.NextPage());
        Assert.Equal(90, navigator.TopRow);
        Assert.False(navigator.CanGoNext);
        Assert.False(navigator.NextPage());
        Assert.Equal(1, navigator.HistoryCount);
    }

    /// <summary>
    ///     The history keeps the 256 latest offsets: after 300 jumps, Previous returns 299 down to 44, then steps back
    ///     a page to the start.
    /// </summary>
    [Fact]
    public void TheHistoryKeepsTheLatest256Offsets()
    {
        var navigator = Loaded(1000, 10);
        navigator.SetMode(HexViewMode.Text);
        for (var offset = 1; offset <= 300; offset++)
        {
            navigator.GoToOffset(offset);
        }

        Assert.Equal(HexNavigator.HistoryCapacity, navigator.HistoryCount);
        for (var expected = 299; expected >= 44; expected--)
        {
            Assert.True(navigator.PreviousPage());
            Assert.Equal(expected, navigator.TextOffset);
        }

        Assert.Equal(0, navigator.HistoryCount);
        Assert.True(navigator.PreviousPage());
        Assert.Equal(0, navigator.TextOffset);
        Assert.False(navigator.TextNeedsAlignment);
        Assert.False(navigator.CanGoPrevious);
        Assert.False(navigator.PreviousPage());
    }

    /// <summary>Text mode: Next moves past the bytes the shown page consumed, and only once a page was shown.</summary>
    [Fact]
    public void NextInTextModeMovesPastTheConsumedBytes()
    {
        var navigator = Loaded(10_000, 10);
        navigator.SetMode(HexViewMode.Text);

        Assert.False(navigator.CanGoNext);
        navigator.SetTextPageByteCount(4097);
        Assert.True(navigator.NextPage());
        Assert.Equal(4097, navigator.TextOffset);
        Assert.Equal(0, navigator.TextPageByteCount);
        Assert.False(navigator.CanGoNext);

        navigator.SetTextPageByteCount(4096);
        Assert.True(navigator.NextPage());
        Assert.Equal(8193, navigator.TextOffset);
        navigator.SetTextPageByteCount(1807);
        Assert.False(navigator.CanGoNext);
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.SetTextPageByteCount(1808));
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.SetTextPageByteCount(-1));

        Assert.True(navigator.PreviousPage());
        Assert.Equal(4097, navigator.TextOffset);
        Assert.True(navigator.PreviousPage());
        Assert.Equal(0, navigator.TextOffset);
    }

    /// <summary>
    ///     A Text-mode step back without history lands 4096 bytes back, then moves to the start of the UTF-8
    ///     character that holds it.
    /// </summary>
    [Fact]
    public void ATextStepBackIsAlignedToAUtf8CharacterStart()
    {
        var source = Filled(5000, (byte)'a');
        source[903] = 0xE2;
        source[904] = 0x82;
        source[905] = 0xAC;
        var navigator = Loaded(source.Length, 10);
        navigator.SetMode(HexViewMode.Text);
        navigator.NavigateToOffset(5000);

        Assert.True(navigator.PreviousPage());
        Assert.Equal(904, navigator.TextOffset);
        Assert.True(navigator.TextNeedsAlignment);
        Assert.Equal(900, navigator.TextAlignmentWindowOffset);

        var window = source.AsSpan(900, HexNavigator.TextAlignmentWindowBytes);
        Assert.True(navigator.AlignText(window, 900, AssetContentEncoding.Utf8));

        Assert.Equal(903, navigator.TextOffset);
        Assert.False(navigator.TextNeedsAlignment);
        Assert.Equal(56, navigator.TopRow);
        Assert.False(navigator.AlignText(window, 900, AssetContentEncoding.Utf8));
    }

    /// <summary>A UTF-16 step back lands on a code unit and does not split a surrogate pair.</summary>
    [Fact]
    public void ATextStepBackIsAlignedToAUtf16PairStart()
    {
        var source = new byte[6000];
        source[902] = 0x3D;
        source[903] = 0xD8;
        source[904] = 0x00;
        source[905] = 0xDE;
        var navigator = Loaded(source.Length, 10);
        navigator.SetMode(HexViewMode.Text);
        navigator.NavigateToOffset(5001);

        Assert.True(navigator.PreviousPage());
        Assert.Equal(905, navigator.TextOffset);
        Assert.Equal(901, navigator.TextAlignmentWindowOffset);
        Assert.True(navigator.AlignText(source.AsSpan(901, 8), 901, AssetContentEncoding.Utf16LittleEndian));
        Assert.Equal(902, navigator.TextOffset);
    }

    /// <summary>
    ///     Latin-1 needs no move; a window read for an earlier step is ignored; a step back that reaches the start
    ///     needs no alignment.
    /// </summary>
    [Fact]
    public void AlignmentIsSkippedWhenNotNeededOrStale()
    {
        var source = Filled(5000, (byte)'a');
        var navigator = Loaded(source.Length, 10);
        navigator.SetMode(HexViewMode.Text);
        navigator.NavigateToOffset(5000);
        navigator.PreviousPage();

        Assert.False(navigator.AlignText(source.AsSpan(896, 8), 896, AssetContentEncoding.Utf8));
        Assert.True(navigator.TextNeedsAlignment);
        Assert.False(navigator.AlignText(source.AsSpan(900, 8), 900, AssetContentEncoding.Latin1));
        Assert.Equal(904, navigator.TextOffset);
        Assert.False(navigator.TextNeedsAlignment);

        navigator.NavigateToOffset(3000);
        Assert.True(navigator.PreviousPage());
        Assert.Equal(0, navigator.TextOffset);
        Assert.False(navigator.TextNeedsAlignment);
    }

    /// <summary>Switching modes keeps the offset (a Text page starts at the top row; the top row becomes the page's row) and clears the history.</summary>
    [Fact]
    public void SwitchingModesKeepsTheOffsetAndClearsTheHistory()
    {
        var navigator = Loaded(16_000, 10);
        navigator.NextPage();

        Assert.True(navigator.SetMode(HexViewMode.Text));
        Assert.Equal(160, navigator.TextOffset);
        Assert.Equal(160, navigator.Offset);
        Assert.Equal(0, navigator.HistoryCount);
        Assert.False(navigator.SetMode(HexViewMode.Text));

        navigator.GoToOffset(1000);
        Assert.True(navigator.SetMode(HexViewMode.Hex));
        Assert.Equal(62, navigator.TopRow);
        Assert.Equal(992, navigator.Offset);
        Assert.Equal(0, navigator.HistoryCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.SetMode((HexViewMode)7));
    }

    /// <summary>Growing the view keeps the top row within the new last top row; at least one row is visible.</summary>
    [Fact]
    public void VisibleRowsClampTheTopRow()
    {
        var navigator = Loaded(1600, 10);
        navigator.ScrollToEnd();

        Assert.True(navigator.SetVisibleRows(30));
        Assert.Equal(70, navigator.TopRow);
        Assert.False(navigator.SetVisibleRows(30));
        Assert.True(navigator.SetVisibleRows(200));
        Assert.Equal(0, navigator.TopRow);
        Assert.Equal(0, navigator.MaxTopRow);
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.SetVisibleRows(0));
    }

    /// <summary>Visible rows are the whole rows that fit, at least one, and 30 before layout.</summary>
    [Fact]
    public void VisibleRowsForCountsWholeRows()
    {
        Assert.Equal(30, HexNavigator.VisibleRowsFor(480, 16));
        Assert.Equal(30, HexNavigator.VisibleRowsFor(495, 16));
        Assert.Equal(1, HexNavigator.VisibleRowsFor(10, 16));
        Assert.Equal(HexNavigator.DefaultVisibleRows, HexNavigator.VisibleRowsFor(0, 16));
        Assert.Equal(HexNavigator.DefaultVisibleRows, HexNavigator.VisibleRowsFor(480, 0));
        Assert.Equal(HexNavigator.DefaultVisibleRows, HexNavigator.VisibleRowsFor(double.NaN, 16));
        Assert.Equal(30, HexNavigator.DefaultVisibleRows);
        Assert.Equal(30, new HexNavigator().VisibleRows);
    }

    /// <summary>An empty source loads with no rows, and nothing moves.</summary>
    [Fact]
    public void AnEmptySourceHasNoRows()
    {
        var navigator = Loaded(0, 10);

        Assert.True(navigator.IsLoaded);
        Assert.Equal(0, navigator.TotalRows);
        Assert.Equal(0, navigator.VisibleEndOffset);
        Assert.False(navigator.PageDown());
        Assert.False(navigator.CanGoNext);
        Assert.False(navigator.CanGoPrevious);
        Assert.True(navigator.NavigateToOffset(10));
        Assert.Equal(0, navigator.TopRow);
        Assert.Throws<ArgumentOutOfRangeException>(() => navigator.Load(-1));
    }

    /// <summary>A navigator loaded with a length and a number of visible rows.</summary>
    private static HexNavigator Loaded(long length, int visibleRows)
    {
        var navigator = new HexNavigator();
        navigator.SetVisibleRows(visibleRows);
        navigator.Load(length);
        return navigator;
    }

    /// <summary>A buffer filled with one byte value.</summary>
    private static byte[] Filled(int length, byte value)
    {
        var bytes = new byte[length];
        Array.Fill(bytes, value);
        return bytes;
    }
}
