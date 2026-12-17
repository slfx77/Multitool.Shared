// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;
using System.Text;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The hex view's row geometry and column text for one source: 16 bytes per row, an offset column of 8 hex digits
///     while every shown offset stays below 2^32 and 16 digits otherwise, "XX " cells in the hex column, "   " cells
///     for the missing bytes of a short last row, and the ASCII rule (0x20 through 0x7E as themselves, every other byte
///     as a dot).
/// </summary>
/// <remarks>
///     Rows and offsets are longs, so a source above 4 GiB or with more than 2^31 rows is laid out exactly. A shown
///     offset is the source offset plus <see cref="OffsetBase" />, such as a slice's start in its memory dump. Ported
///     from BMT HexRowRenderer (the X8 offsets, the cells, the padding and the ASCII rule) and AWE's
///     AssetContentFormatting.FormatHex (the X16 offsets). A layout is immutable and may be used from any thread.
/// </remarks>
public sealed class HexRowLayout
{
    /// <summary>The bytes in one row of the hex and ASCII columns.</summary>
    public const int BytesPerRow = 16;

    /// <summary>The characters one byte takes in the hex column: two digits and a space.</summary>
    public const int CellWidth = 3;

    /// <summary>The hex column's text for a byte past the end of a short last row.</summary>
    public const string PaddingCell = "   ";

    /// <summary>A row's height as a multiple of the font size, as BMT sets its line height (12 px text in 14.4 px rows).</summary>
    public const double RowHeightScale = 1.2;

    /// <summary>The offset column's digits while every shown offset stays below 2^32.</summary>
    public const int NarrowOffsetDigits = 8;

    /// <summary>The offset column's digits once a shown offset reaches 2^32.</summary>
    public const int WideOffsetDigits = 16;

    /// <summary>The first shown offset that needs more than eight hex digits.</summary>
    private const long FirstWideOffset = 0x1_0000_0000;

    /// <summary>The upper-case hex digits, indexed by nibble.</summary>
    private const string HexDigits = "0123456789ABCDEF";

    private readonly string _offsetFormat;

    /// <summary>Lays out a source of a known length.</summary>
    /// <param name="length">The source's exact length in bytes.</param>
    /// <param name="offsetBase">The offset shown for byte 0; zero by default.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The length or the base is negative, or the shown offset of the end does not fit in a long.
    /// </exception>
    public HexRowLayout(long length, long offsetBase = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegative(offsetBase);
        if (offsetBase > long.MaxValue - length)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetBase), offsetBase,
                "The shown offset of the source's end must fit in a long.");
        }

        Length = length;
        OffsetBase = offsetBase;
        RowCount = RowCountFor(length);
        OffsetDigits = offsetBase + length < FirstWideOffset ? NarrowOffsetDigits : WideOffsetDigits;
        _offsetFormat = "X" + OffsetDigits.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The source's exact length in bytes.</summary>
    public long Length { get; }

    /// <summary>The offset shown for byte 0.</summary>
    public long OffsetBase { get; }

    /// <summary>The number of rows: the length divided by 16, rounded up.</summary>
    public long RowCount { get; }

    /// <summary>
    ///     The offset column's width in hex digits: 8 while the largest shown offset (the base plus the length) is
    ///     below 2^32, otherwise 16.
    /// </summary>
    public int OffsetDigits { get; }

    /// <summary>The number of rows a length needs, without overflow for any length.</summary>
    /// <param name="length">A length in bytes.</param>
    /// <returns>The length divided by 16, rounded up.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    public static long RowCountFor(long length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var whole = length / BytesPerRow;
        return length % BytesPerRow == 0 ? whole : whole + 1;
    }

    /// <summary>The row height for a font size.</summary>
    /// <param name="fontSize">The columns' font size in pixels.</param>
    /// <returns>The font size times <see cref="RowHeightScale" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The font size is zero or negative.</exception>
    public static double RowHeight(double fontSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fontSize);
        return fontSize * RowHeightScale;
    }

    /// <summary>The ASCII column's character for a byte.</summary>
    /// <param name="value">The byte.</param>
    /// <returns>The byte itself from 0x20 through 0x7E, otherwise '.'.</returns>
    public static char AsciiChar(byte value) => value is >= 0x20 and <= 0x7E ? (char)value : '.';

    /// <summary>Appends one hex column cell: two upper-case digits and a space.</summary>
    /// <param name="builder">The text being built.</param>
    /// <param name="value">The byte.</param>
    /// <exception cref="ArgumentNullException">The builder is null.</exception>
    public static void AppendCell(StringBuilder builder, byte value)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Append(HexDigits[value >> 4]).Append(HexDigits[value & 0xF]).Append(' ');
    }

    /// <summary>One row of the hex column: a cell per byte, then a padding cell per missing byte.</summary>
    /// <param name="rowBytes">At most 16 bytes; fewer on a short last row.</param>
    /// <returns>48 characters.</returns>
    /// <exception cref="ArgumentException">More than 16 bytes are given.</exception>
    public static string HexCells(ReadOnlySpan<byte> rowBytes)
    {
        if (rowBytes.Length > BytesPerRow)
        {
            throw new ArgumentException("A row holds at most 16 bytes.", nameof(rowBytes));
        }

        var builder = new StringBuilder(BytesPerRow * CellWidth);
        foreach (var value in rowBytes)
        {
            AppendCell(builder, value);
        }

        for (var missing = rowBytes.Length; missing < BytesPerRow; missing++)
        {
            builder.Append(PaddingCell);
        }

        return builder.ToString();
    }

    /// <summary>The ASCII column's text for some bytes, one character per byte and no padding.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The characters of <see cref="AsciiChar" />.</returns>
    public static string AsciiText(ReadOnlySpan<byte> bytes)
    {
        var characters = new char[bytes.Length];
        for (var index = 0; index < bytes.Length; index++)
        {
            characters[index] = AsciiChar(bytes[index]);
        }

        return new string(characters);
    }

    /// <summary>The row that holds a byte.</summary>
    /// <param name="offset">A source offset from 0 through <see cref="Length" />.</param>
    /// <returns>The offset divided by 16; <see cref="RowCount" /> for the end of a source whose last row is full.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside 0 through <see cref="Length" />.</exception>
    public long RowOf(long offset)
    {
        CheckOffset(offset);
        return offset / BytesPerRow;
    }

    /// <summary>How many bytes a row shows.</summary>
    /// <param name="row">A row, zero or more.</param>
    /// <returns>16 for a full row, fewer for a short last row, 0 past the last row.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The row is negative.</exception>
    public int RowByteCount(long row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        if (row >= RowCount)
        {
            return 0;
        }

        return (int)Math.Min(BytesPerRow, Length - (row * BytesPerRow));
    }

    /// <summary>The offset shown for a source offset.</summary>
    /// <param name="offset">A source offset from 0 through <see cref="Length" />.</param>
    /// <returns>The offset plus <see cref="OffsetBase" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside 0 through <see cref="Length" />.</exception>
    public long ShownOffset(long offset)
    {
        CheckOffset(offset);
        return OffsetBase + offset;
    }

    /// <summary>The shown offset of a source offset in upper-case hex, <see cref="OffsetDigits" /> wide, with no prefix.</summary>
    /// <param name="offset">A source offset from 0 through <see cref="Length" />; the length itself is the end.</param>
    /// <returns>For example "00000010", or "0000000100000010" for a wide source.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside 0 through <see cref="Length" />.</exception>
    public string FormatOffset(long offset) =>
        ShownOffset(offset).ToString(_offsetFormat, CultureInfo.InvariantCulture);

    /// <summary>The offset column's text for consecutive rows: each row's shown start offset, separated by line feeds.</summary>
    /// <param name="firstRow">The first row, from 0 through <see cref="RowCount" />.</param>
    /// <param name="rowCount">How many rows to show; rows past the last one are left out.</param>
    /// <returns>The offsets with no trailing line feed; empty when no row is shown.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The first row is outside its range or the count is negative.</exception>
    public string OffsetColumn(long firstRow, int rowCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstRow);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstRow, RowCount);
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
        var shown = (int)Math.Min(rowCount, RowCount - firstRow);
        var builder = new StringBuilder(shown * (OffsetDigits + 1));
        for (var index = 0; index < shown; index++)
        {
            if (index > 0)
            {
                builder.Append('\n');
            }

            builder.Append(FormatOffset((firstRow + index) * BytesPerRow));
        }

        return builder.ToString();
    }

    /// <summary>Refuses an offset outside the source.</summary>
    /// <param name="offset">A source offset.</param>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside 0 through <see cref="Length" />.</exception>
    private void CheckOffset(long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
    }
}
