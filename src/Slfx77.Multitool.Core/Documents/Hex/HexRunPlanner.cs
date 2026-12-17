// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Text;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     Plans the colored text runs of the hex and ASCII columns for the visible rows, so the view only maps each
///     <see cref="HexRun" /> to a run and a brush.
/// </summary>
/// <remarks>
///     <para>
///         Hex column: one run per stretch of bytes with the same owning region (<see cref="HexRegionSet.Find" />, so
///         a region nested in another shows inside it), a plain run where no region covers the bytes, and a
///         highlight run over the search match. Region runs take <see cref="HexViewPalette.RegionText" />: a Data
///         region's fitted color, a Gap region's muted ASCII color, an Emphasis region's ink. Where the palette does
///         not tint text (High Contrast) every byte outside the highlight is plain.
///     </para>
///     <para>
///         ASCII column: plain, as in BMT, split only by the highlight; the merged view highlights the match in both
///         columns where BMT highlighted only the hex column.
///     </para>
///     <para>
///         Rows of 16 bytes are joined by line feeds inside the runs, so a run that continues on the next row stays
///         one run and the view adds few runs per render. A short last hex row ends in plain padding cells. Ported
///         from BMT HexRowRenderer.RenderHexRow and RenderAsciiRow. A planner is immutable and may be used from any
///         thread.
///     </para>
/// </remarks>
public sealed class HexRunPlanner
{
    /// <summary>Plans runs for one source's regions in one theme.</summary>
    /// <param name="regions">The source's regions; <see cref="HexRegionSet.Empty" /> for none.</param>
    /// <param name="palette">The theme's palette.</param>
    /// <exception cref="ArgumentNullException">The regions or the palette are null.</exception>
    public HexRunPlanner(HexRegionSet regions, HexViewPalette palette)
    {
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(palette);
        Regions = regions;
        Palette = palette;
    }

    /// <summary>The regions that color the hex column.</summary>
    public HexRegionSet Regions { get; }

    /// <summary>The palette that gives the runs their colors.</summary>
    public HexViewPalette Palette { get; }

    /// <summary>The hex column's runs for consecutive rows of bytes.</summary>
    /// <param name="bytes">The bytes of the rows, 16 per row; the last row may be short.</param>
    /// <param name="startOffset">The source offset of the first byte.</param>
    /// <param name="highlightStart">The first highlighted source offset.</param>
    /// <param name="highlightEnd">The source offset after the highlight (exclusive); at or below the start for none.</param>
    /// <returns>The runs in column order; empty when there are no bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The start offset is negative or the bytes would end past a long.</exception>
    public IReadOnlyList<HexRun> PlanHexColumn(ReadOnlySpan<byte> bytes, long startOffset, long highlightStart = 0,
        long highlightEnd = 0) => Plan(bytes, startOffset, highlightStart, highlightEnd, true);

    /// <summary>The ASCII column's runs for consecutive rows of bytes.</summary>
    /// <param name="bytes">The bytes of the rows, 16 per row; the last row may be short and is not padded.</param>
    /// <param name="startOffset">The source offset of the first byte.</param>
    /// <param name="highlightStart">The first highlighted source offset.</param>
    /// <param name="highlightEnd">The source offset after the highlight (exclusive); at or below the start for none.</param>
    /// <returns>The runs in column order; empty when there are no bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The start offset is negative or the bytes would end past a long.</exception>
    public IReadOnlyList<HexRun> PlanAsciiColumn(ReadOnlySpan<byte> bytes, long startOffset, long highlightStart = 0,
        long highlightEnd = 0) => Plan(bytes, startOffset, highlightStart, highlightEnd, false);

    /// <summary>Plans the ASCII column with its regions, for a view that colors the text as it colors the bytes.</summary>
    /// <param name="bytes">The page's bytes.</param>
    /// <param name="startOffset">The source offset of the first byte.</param>
    /// <param name="highlightStart">The first highlighted byte.</param>
    /// <param name="highlightEnd">The end of the highlighted bytes, excluded.</param>
    /// <returns>The runs, split where the region or the highlight changes.</returns>
    public IReadOnlyList<HexRun> PlanTintedAsciiColumn(ReadOnlySpan<byte> bytes, long startOffset, long highlightStart = 0,
        long highlightEnd = 0) => Plan(bytes, startOffset, highlightStart, highlightEnd, false, true);

    /// <summary>Plans one column's runs.</summary>
    /// <param name="bytes">The bytes of the rows.</param>
    /// <param name="startOffset">The source offset of the first byte.</param>
    /// <param name="highlightStart">The first highlighted source offset.</param>
    /// <param name="highlightEnd">The source offset after the highlight.</param>
    /// <param name="hex">True for the hex column (cells, region colors, padding), false for the ASCII column.</param>
    /// <param name="tinted">True to give the text its region's color.</param>
    /// <returns>The runs in column order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The start offset is negative or the bytes would end past a long.</exception>
    private List<HexRun> Plan(ReadOnlySpan<byte> bytes, long startOffset, long highlightStart, long highlightEnd,
        bool hex, bool tinted = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startOffset);
        if (startOffset > long.MaxValue - bytes.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(startOffset), startOffset,
                "The bytes must end at an offset that fits in a long.");
        }

        var runs = new List<HexRun>();
        if (bytes.IsEmpty)
        {
            return runs;
        }

        var tints = (hex || tinted) && Palette.Colors.TintsText;
        var rowWidth = hex ? HexRowLayout.BytesPerRow * HexRowLayout.CellWidth : HexRowLayout.BytesPerRow;
        var rows = (bytes.Length + HexRowLayout.BytesPerRow - 1) / HexRowLayout.BytesPerRow;
        var text = new StringBuilder(rows * (rowWidth + 1));
        var runStart = startOffset;
        var runBytes = 0;
        HexRegion? runRegion = null;
        var runHighlight = false;
        for (var index = 0; index < bytes.Length; index++)
        {
            if (index > 0 && index % HexRowLayout.BytesPerRow == 0)
            {
                // The row ends inside the open run, so a run that continues on the next row stays one run.
                text.Append('\n');
            }

            var offset = startOffset + index;
            var highlighted = offset >= highlightStart && offset < highlightEnd;
            HexRegion? region = null;
            if (tints && !highlighted)
            {
                region = Regions.Find(offset);
            }

            if (runBytes > 0 && (highlighted != runHighlight || !ReferenceEquals(region, runRegion)))
            {
                runs.Add(CreateRun(text, runStart, runBytes, runRegion, runHighlight));
                text.Clear();
                runBytes = 0;
            }

            if (runBytes == 0)
            {
                runStart = offset;
                runRegion = region;
                runHighlight = highlighted;
            }

            if (hex)
            {
                HexRowLayout.AppendCell(text, bytes[index]);
            }
            else
            {
                text.Append(HexRowLayout.AsciiChar(bytes[index]));
            }

            runBytes++;
        }

        var lastRowBytes = bytes.Length % HexRowLayout.BytesPerRow;
        var missing = hex && lastRowBytes > 0 ? HexRowLayout.BytesPerRow - lastRowBytes : 0;
        if (missing > 0 && (runRegion is not null || runHighlight))
        {
            // Padding is plain: it closes a colored run and starts a plain one that shows no byte.
            runs.Add(CreateRun(text, runStart, runBytes, runRegion, runHighlight));
            text.Clear();
            runStart = startOffset + bytes.Length;
            runBytes = 0;
            runRegion = null;
            runHighlight = false;
        }

        for (var cell = 0; cell < missing; cell++)
        {
            text.Append(HexRowLayout.PaddingCell);
        }

        runs.Add(CreateRun(text, runStart, runBytes, runRegion, runHighlight));
        return runs;
    }

    /// <summary>Closes a run with its color from the palette.</summary>
    /// <param name="text">The run's characters.</param>
    /// <param name="start">The source offset of its first byte.</param>
    /// <param name="byteCount">How many bytes it shows.</param>
    /// <param name="region">The region that colors it, or null.</param>
    /// <param name="highlight">Whether it is highlighted.</param>
    /// <returns>The run.</returns>
    private HexRun CreateRun(StringBuilder text, long start, int byteCount, HexRegion? region, bool highlight)
    {
        ArgbColor? foreground = null;
        if (highlight)
        {
            foreground = Palette.HighlightText;
        }
        else if (region is not null)
        {
            foreground = Palette.RegionText(region.BaseColor, region.Kind);
        }

        return new HexRun(text.ToString(), start, byteCount, foreground, region, highlight);
    }
}
