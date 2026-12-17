// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     Row geometry and column text: 8 offset digits below 2^32 and 16 from 2^32 with the offset base counted, "XX "
///     cells, "   " padding on a short last row, the ASCII rule, and row counts as longs. Every expected string is
///     written out by hand.
/// </summary>
public sealed class HexRowLayoutTests
{
    /// <summary>The offset column is 8 digits while the base plus the length stays below 2^32, otherwise 16.</summary>
    /// <param name="length">The source's length.</param>
    /// <param name="offsetBase">The offset shown for byte 0.</param>
    /// <param name="digits">The expected width.</param>
    [Theory]
    [InlineData(0L, 0L, 8)]
    [InlineData(0xFFFF_FFFFL, 0L, 8)]
    [InlineData(0x1_0000_0000L, 0L, 16)]
    [InlineData(16L, 0xFFFF_FFEFL, 8)]
    [InlineData(16L, 0xFFFF_FFF0L, 16)]
    [InlineData(0L, 0x1_0000_0000L, 16)]
    public void OffsetDigitsWidenFromTwoToTheThirtySecond(long length, long offsetBase, int digits)
    {
        Assert.Equal(digits, new HexRowLayout(length, offsetBase).OffsetDigits);
    }

    /// <summary>Shown offsets add the base and are upper-case hex at the layout's width, with no prefix.</summary>
    [Fact]
    public void FormatOffsetAddsTheBaseAtTheLayoutsWidth()
    {
        var narrow = new HexRowLayout(0x100);
        var based = new HexRowLayout(0x100, 0x1000);
        var wide = new HexRowLayout(0x100, 0x1_0000_0000);

        Assert.Equal("00000010", narrow.FormatOffset(0x10));
        Assert.Equal("000000AB", narrow.FormatOffset(0xAB));
        Assert.Equal("00000100", narrow.FormatOffset(0x100));
        Assert.Equal("00001010", based.FormatOffset(0x10));
        Assert.Equal(0x1010, based.ShownOffset(0x10));
        Assert.Equal("0000000100000010", wide.FormatOffset(0x10));
        Assert.Throws<ArgumentOutOfRangeException>(() => narrow.FormatOffset(0x101));
        Assert.Throws<ArgumentOutOfRangeException>(() => narrow.FormatOffset(-1));
    }

    /// <summary>A full row is sixteen "XX " cells; a short row is padded with "   " cells to the same 48 characters.</summary>
    [Fact]
    public void HexCellsArePaddedOnAShortRow()
    {
        byte[] full = [0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F];
        byte[] partial = [0x00, 0xAB, 0xFF];
        var tooLong = new byte[17];

        Assert.Equal("00 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F ", HexRowLayout.HexCells(full));
        Assert.Equal("00 AB FF " + new string(' ', 39), HexRowLayout.HexCells(partial));
        Assert.Equal(48, HexRowLayout.HexCells(partial).Length);
        Assert.Equal(new string(' ', 48), HexRowLayout.HexCells([]));
        Assert.Throws<ArgumentException>(() => HexRowLayout.HexCells(tooLong));
    }

    /// <summary>One cell is two upper-case digits and a space.</summary>
    [Fact]
    public void AppendCellWritesTwoDigitsAndASpace()
    {
        var builder = new StringBuilder("x");

        HexRowLayout.AppendCell(builder, 0x5C);
        HexRowLayout.AppendCell(builder, 0xE0);

        Assert.Equal("x5C E0 ", builder.ToString());
        Assert.Throws<ArgumentNullException>(() => HexRowLayout.AppendCell(null!, 0));
    }

    /// <summary>Printable ASCII 0x20 through 0x7E shows as itself; 0x7F, controls and high bytes show as dots.</summary>
    /// <param name="value">The byte.</param>
    /// <param name="expected">Its ASCII column character.</param>
    [Theory]
    [InlineData((byte)0x20, ' ')]
    [InlineData((byte)0x41, 'A')]
    [InlineData((byte)0x7E, '~')]
    [InlineData((byte)0x7F, '.')]
    [InlineData((byte)0x00, '.')]
    [InlineData((byte)0x0A, '.')]
    [InlineData((byte)0x1F, '.')]
    [InlineData((byte)0x80, '.')]
    [InlineData((byte)0xFF, '.')]
    public void AsciiKeepsOnlyPrintableBytes(byte value, char expected)
    {
        Assert.Equal(expected, HexRowLayout.AsciiChar(value));
    }

    /// <summary>The ASCII text has one character per byte and no padding.</summary>
    [Fact]
    public void AsciiTextHasOneCharacterPerByte()
    {
        byte[] bytes = [0x48, 0x69, 0x00, 0x7F, 0x7E, 0xFF];

        Assert.Equal("Hi..~.", HexRowLayout.AsciiText(bytes));
        Assert.Equal(string.Empty, HexRowLayout.AsciiText([]));
    }

    /// <summary>Rows are the length divided by 16, rounded up, as a long and without overflow at long.MaxValue.</summary>
    /// <param name="length">The source's length.</param>
    /// <param name="rows">The expected rows.</param>
    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(1L, 1L)]
    [InlineData(15L, 1L)]
    [InlineData(16L, 1L)]
    [InlineData(17L, 2L)]
    [InlineData(0x1_0000_0000L, 0x1000_0000L)]
    [InlineData(0x8_0000_0000L, 0x8000_0000L)]
    [InlineData(long.MaxValue, 0x0800_0000_0000_0000L)]
    public void RowCountRoundsUpAsALong(long length, long rows)
    {
        Assert.Equal(rows, HexRowLayout.RowCountFor(length));
        Assert.Equal(rows, new HexRowLayout(length).RowCount);
    }

    /// <summary>Full rows show 16 bytes, the last row the rest, and rows past the end none.</summary>
    [Fact]
    public void RowByteCountShortensOnlyTheLastRow()
    {
        var layout = new HexRowLayout(20);

        Assert.Equal(16, layout.RowByteCount(0));
        Assert.Equal(4, layout.RowByteCount(1));
        Assert.Equal(0, layout.RowByteCount(2));
        Assert.Equal(0, layout.RowByteCount(long.MaxValue));
        Assert.Equal(1, layout.RowOf(16));
        Assert.Equal(1, layout.RowOf(20));
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.RowByteCount(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.RowOf(21));
    }

    /// <summary>The offset column lists each shown row's start, one per line, and stops at the last row.</summary>
    [Fact]
    public void OffsetColumnListsTheShownRows()
    {
        var layout = new HexRowLayout(40, 0x100);

        Assert.Equal("00000100\n00000110\n00000120", layout.OffsetColumn(0, 5));
        Assert.Equal("00000110", layout.OffsetColumn(1, 1));
        Assert.Equal(string.Empty, layout.OffsetColumn(3, 2));
        Assert.Equal(string.Empty, layout.OffsetColumn(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.OffsetColumn(4, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => layout.OffsetColumn(0, -1));
    }

    /// <summary>Rows are 1.2 times the font size, as BMT sets 12 px text in 14.4 px rows.</summary>
    [Fact]
    public void RowHeightIsOnePointTwoTimesTheFontSize()
    {
        Assert.Equal(14.4, HexRowLayout.RowHeight(12), 10);
        Assert.Equal(12.0, HexRowLayout.RowHeight(10), 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => HexRowLayout.RowHeight(0));
    }

    /// <summary>Negative lengths and bases are refused, and so is a base that would push the end past a long.</summary>
    [Fact]
    public void TheConstructorRefusesBadRanges()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexRowLayout(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexRowLayout(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexRowLayout(long.MaxValue, 1));
        Assert.Equal(16, new HexRowLayout(long.MaxValue).OffsetDigits);
    }
}
