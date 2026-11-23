// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>An exact light, haze or fog table a palette light program reads by id.</summary>
/// <remarks>
///     The bytes are a <see cref="ScenePaletteTable" /> (exact content, SHA-256 and provenance), normally the same table
///     the consumer keeps on the document's palette, so a writer can later resolve a program's tables from the document.
///     Every multi-byte entry is little-endian. Row and level counts follow from the byte length, which must tile.
/// </remarks>
public sealed class ScenePaletteLightTable
{
    /// <summary>The entries of one IndexRemap row and the columns of every ChannelTables level.</summary>
    public const int IndexColumns = 256;

    /// <summary>The bytes of one ChannelTables channel: 32 levels of 32 little-endian u32 entries.</summary>
    public const int ChannelBytes = 32 * 32 * 4;

    /// <summary>The codes of one PackedCodes level.</summary>
    public const int PackedColumns = 4096;

    /// <summary>Retains a table and checks that its bytes tile its layout.</summary>
    /// <param name="id">The nonblank table id.</param>
    /// <param name="layout">The byte layout.</param>
    /// <param name="content">The exact bytes.</param>
    /// <param name="columns">ColorCodes: the codes per row, 1 to 256; ignored otherwise.</param>
    /// <param name="columnShift">ColorCodes: the right shift from texel to column, 0 to 7; ignored otherwise.</param>
    /// <param name="codeFormat">ColorCodes: the code format; ignored otherwise.</param>
    /// <exception cref="ArgumentException">The id is blank or the bytes do not tile the layout.</exception>
    /// <exception cref="ArgumentNullException">The content is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An enumeration, column count or shift is invalid.</exception>
    public ScenePaletteLightTable(string id, ScenePaletteLightTableLayout layout, ScenePaletteTable content,
        int columns = IndexColumns, int columnShift = 0,
        ScenePaletteLightCodeFormat codeFormat = ScenePaletteLightCodeFormat.X555)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!Enum.IsDefined(layout))
        {
            throw new ArgumentOutOfRangeException(nameof(layout));
        }

        ArgumentNullException.ThrowIfNull(content);
        if (!Enum.IsDefined(codeFormat))
        {
            throw new ArgumentOutOfRangeException(nameof(codeFormat));
        }

        var length = content.ByteLength;
        int rows;
        switch (layout)
        {
            case ScenePaletteLightTableLayout.IndexRemap:
                columns = IndexColumns;
                columnShift = 0;
                rows = length / IndexColumns;
                if (length == 0 || length % IndexColumns != 0)
                {
                    throw new ArgumentException("An IndexRemap table is whole rows of 256 bytes.", nameof(content));
                }

                break;
            case ScenePaletteLightTableLayout.ColorCodes:
                if (columns is < 1 or > IndexColumns)
                {
                    throw new ArgumentOutOfRangeException(nameof(columns));
                }

                if (columnShift is < 0 or > 7)
                {
                    throw new ArgumentOutOfRangeException(nameof(columnShift));
                }

                if ((IndexColumns - 1) >> columnShift >= columns)
                {
                    throw new ArgumentException("Every texel's column must be below the column count.",
                        nameof(columns));
                }

                if (length == 0 || length % (columns * 2) != 0)
                {
                    throw new ArgumentException("A ColorCodes table is whole rows of 16-bit codes.", nameof(content));
                }

                rows = length / (columns * 2);
                break;
            case ScenePaletteLightTableLayout.ChannelTables:
                columns = 32;
                columnShift = 0;
                rows = 32;
                if (length != ChannelBytes * 3)
                {
                    throw new ArgumentException("A ChannelTables table is exactly 12,288 bytes.", nameof(content));
                }

                break;
            default:
                columns = PackedColumns;
                columnShift = 0;
                if (length == 0 || length % (PackedColumns * 2) != 0)
                {
                    throw new ArgumentException("A PackedCodes table is whole levels of 4,096 16-bit codes.",
                        nameof(content));
                }

                rows = length / (PackedColumns * 2);
                break;
        }

        Id = id;
        Layout = layout;
        Content = content;
        Columns = columns;
        ColumnShift = columnShift;
        CodeFormat = codeFormat;
        Rows = rows;
    }

    /// <summary>The table id.</summary>
    public string Id { get; }

    /// <summary>The byte layout.</summary>
    public ScenePaletteLightTableLayout Layout { get; }

    /// <summary>The exact bytes, digest and provenance.</summary>
    public ScenePaletteTable Content { get; }

    /// <summary>The entries per row (IndexRemap 256, ColorCodes as declared, ChannelTables 32, PackedCodes 4,096).</summary>
    public int Columns { get; }

    /// <summary>ColorCodes: the right shift from texel to column; zero otherwise.</summary>
    public int ColumnShift { get; }

    /// <summary>ColorCodes: the code format.</summary>
    public ScenePaletteLightCodeFormat CodeFormat { get; }

    /// <summary>The rows (IndexRemap, ColorCodes) or levels (ChannelTables 32 per channel, PackedCodes).</summary>
    public int Rows { get; }

    /// <summary>Reads an IndexRemap entry.</summary>
    /// <param name="row">The row, inside the table.</param>
    /// <param name="index">The index, 0 to 255.</param>
    /// <returns>The remapped index.</returns>
    public int IndexAt(int row, int index)
    {
        return Content.Content[row * IndexColumns + index];
    }

    /// <summary>Reads a ColorCodes or PackedCodes entry.</summary>
    /// <param name="row">The row or level, inside the table.</param>
    /// <param name="column">The column, inside the row.</param>
    /// <returns>The 16-bit code.</returns>
    public int CodeAt(int row, int column)
    {
        var offset = (row * Columns + column) * 2;
        var bytes = Content.Content;
        return bytes[offset] | (bytes[offset + 1] << 8);
    }

    /// <summary>Reads a ChannelTables entry.</summary>
    /// <param name="channel">0 red, 1 green, 2 blue.</param>
    /// <param name="level">The level, 0 to 31.</param>
    /// <param name="input">The five-bit channel input.</param>
    /// <returns>The 32-bit entry, already in its x555 field.</returns>
    public uint ChannelAt(int channel, int level, int input)
    {
        var offset = channel * ChannelBytes + (level * 32 + input) * 4;
        var bytes = Content.Content;
        return bytes[offset] | ((uint)bytes[offset + 1] << 8) | ((uint)bytes[offset + 2] << 16) |
               ((uint)bytes[offset + 3] << 24);
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("table");
        writer.WriteString(Id);
        writer.WriteInt32((int)Layout);
        writer.WriteInt32(Columns);
        writer.WriteInt32(ColumnShift);
        writer.WriteInt32((int)CodeFormat);
        writer.WriteString(Content.Sha256);
    }
}
