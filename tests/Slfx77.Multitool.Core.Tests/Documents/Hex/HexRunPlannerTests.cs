// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     Run planning for the hex and ASCII columns: one run per region stretch, a split where the region changes
///     mid-row, plain runs outside regions, the highlight splitting both columns, Gap and Emphasis colors, padding,
///     rows joined inside a run, nested regions, and High Contrast. The base colors are chosen so the Dark palette
///     keeps them unchanged (each already passes 4.5 to 1 on #1E1E1E), so every expected color is a known constant.
/// </summary>
public sealed class HexRunPlannerTests
{
    private static readonly ArgbColor Yellow = Color("#FFE119");
    private static readonly ArgbColor Cyan = Color("#42D4F4");
    private static readonly ArgbColor DarkHighlight = Color("#FF8C00");
    private static readonly byte[] Letters = Encoding.ASCII.GetBytes("abcdefghijklmnopABCDEFGHIJKLMNOP");

    /// <summary>A region that covers the whole row gives one run in the region's color.</summary>
    [Fact]
    public void ARegionCoveringTheRowIsOneRun()
    {
        var region = new HexRegion(0x40, 0x50, "header", Yellow);
        var planner = Planner(HexViewPalette.Dark, region);

        var runs = planner.PlanHexColumn(Sequence(0x00, 16), 0x40);

        var run = Assert.Single(runs);
        Assert.Equal(new HexRun("00 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F ", 0x40, 16, Yellow, region, false),
            run);
    }

    /// <summary>A region change in the middle of a row splits the row into one run per region.</summary>
    [Fact]
    public void ARegionChangeMidRowSplitsTheRun()
    {
        var first = new HexRegion(0, 5, "first", Yellow);
        var second = new HexRegion(5, 16, "second", Cyan);
        var planner = Planner(HexViewPalette.Dark, first, second);

        var runs = planner.PlanHexColumn(Repeat(0xAB, 16), 0);

        HexRun[] expected =
        [
            new("AB AB AB AB AB ", 0, 5, Yellow, first, false),
            new(Cells("AB", 11), 5, 11, Cyan, second, false)
        ];
        Assert.Equal(expected, runs);
    }

    /// <summary>Bytes no region covers are plain runs with no color and no region.</summary>
    [Fact]
    public void BytesOutsideRegionsArePlain()
    {
        var region = new HexRegion(4, 8, "middle", Yellow);
        var planner = Planner(HexViewPalette.Dark, region);

        var runs = planner.PlanHexColumn(Repeat(0x11, 16), 0);

        HexRun[] expected =
        [
            new("11 11 11 11 ", 0, 4, null, null, false),
            new("11 11 11 11 ", 4, 4, Yellow, region, false),
            new(Cells("11", 8), 8, 8, null, null, false)
        ];
        Assert.Equal(expected, runs);
    }

    /// <summary>
    ///     The highlight takes the fitted match color and splits the runs of both columns; the ASCII column is
    ///     otherwise plain.
    /// </summary>
    [Fact]
    public void TheHighlightSplitsBothColumns()
    {
        var region = new HexRegion(0, 16, "record", Yellow);
        var planner = Planner(HexViewPalette.Dark, region);
        var bytes = Encoding.ASCII.GetBytes("ABCDEFGHIJKLMNOP");

        var hex = planner.PlanHexColumn(bytes, 0, 6, 9);
        var ascii = planner.PlanAsciiColumn(bytes, 0, 6, 9);

        HexRun[] expectedHex =
        [
            new("41 42 43 44 45 46 ", 0, 6, Yellow, region, false),
            new("47 48 49 ", 6, 3, DarkHighlight, null, true),
            new("4A 4B 4C 4D 4E 4F 50 ", 9, 7, Yellow, region, false)
        ];
        HexRun[] expectedAscii =
        [
            new("ABCDEF", 0, 6, null, null, false),
            new("GHI", 6, 3, DarkHighlight, null, true),
            new("JKLMNOP", 9, 7, null, null, false)
        ];
        Assert.Equal(expectedHex, hex);
        Assert.Equal(expectedAscii, ascii);
    }

    /// <summary>A highlight that ends at or before its start highlights nothing.</summary>
    [Fact]
    public void AnEmptyHighlightHighlightsNothing()
    {
        var planner = Planner(HexViewPalette.Dark);

        var runs = planner.PlanAsciiColumn(Encoding.ASCII.GetBytes("ABCD"), 0, 2, 2);

        Assert.Equal(new HexRun("ABCD", 0, 4, null, null, false), Assert.Single(runs));
    }

    /// <summary>
    ///     A Gap region's bytes take the muted ASCII color and an Emphasis region's bytes the ink, in each theme,
    ///     whatever their base colors.
    /// </summary>
    /// <param name="dark">True for the Dark palette, false for Light.</param>
    /// <param name="gapText">The theme's ASCII text color.</param>
    /// <param name="ink">The theme's ink.</param>
    [Theory]
    [InlineData(true, "#868686", "#FFFFFF")]
    [InlineData(false, "#606060", "#000000")]
    public void GapAndEmphasisBytesTakeTheMutedTextAndTheInk(bool dark, string gapText, string ink)
    {
        var gap = new HexRegion(0, 8, "gap", Color("#323232"), HexRegionKind.Gap);
        var signatures = new HexRegion(8, 16, "signatures", Yellow, HexRegionKind.Emphasis);
        var planner = Planner(dark ? HexViewPalette.Dark : HexViewPalette.Light, gap, signatures);

        var runs = planner.PlanHexColumn(new byte[16], 0);

        Assert.Equal(2, runs.Count);
        Assert.Same(gap, runs[0].Region);
        Assert.Equal(Color(gapText), runs[0].Foreground);
        Assert.Same(signatures, runs[1].Region);
        Assert.Equal(Color(ink), runs[1].Foreground);
    }

    /// <summary>
    ///     A short last hex row ends in plain padding cells: a separate run after a colored run, part of the run after
    ///     a plain one. The ASCII column is not padded.
    /// </summary>
    [Fact]
    public void AShortLastRowIsPaddedWithPlainCells()
    {
        var region = new HexRegion(0, 100, "file", Yellow);
        var colored = Planner(HexViewPalette.Dark, region);
        var plain = Planner(HexViewPalette.Dark);
        var bytes = Encoding.ASCII.GetBytes("ABCDE");

        HexRun[] expectedColored =
        [
            new("41 42 43 44 45 ", 0, 5, Yellow, region, false),
            new(new string(' ', 33), 5, 0, null, null, false)
        ];
        Assert.Equal(expectedColored, colored.PlanHexColumn(bytes, 0));
        Assert.Equal(new HexRun("41 42 43 44 45 " + new string(' ', 33), 0, 5, null, null, false),
            Assert.Single(plain.PlanHexColumn(bytes, 0)));
        Assert.Equal(new HexRun("ABCDE", 0, 5, null, null, false), Assert.Single(colored.PlanAsciiColumn(bytes, 0)));
    }

    /// <summary>Rows are joined by a line feed, and a region that spans two rows stays one run in each column.</summary>
    [Fact]
    public void RowsAreJoinedByLineFeedsInsideARun()
    {
        var region = new HexRegion(0, 32, "two rows", Yellow);
        var planner = Planner(HexViewPalette.Dark, region);

        var hex = Assert.Single(planner.PlanHexColumn(Sequence(0x00, 32), 0));
        var ascii = Assert.Single(planner.PlanAsciiColumn(Letters, 0));

        Assert.Equal(
            "00 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F \n10 11 12 13 14 15 16 17 18 19 1A 1B 1C 1D 1E 1F ",
            hex.Text);
        Assert.Equal(32, hex.ByteCount);
        Assert.Equal("abcdefghijklmnop\nABCDEFGHIJKLMNOP", ascii.Text);
        Assert.Equal(32, ascii.ByteCount);
    }

    /// <summary>A row's line feed stays in the run that is open when the row ends, here the highlight.</summary>
    [Fact]
    public void AHighlightAcrossARowEndKeepsTheLineFeed()
    {
        var planner = Planner(HexViewPalette.Dark);

        var runs = planner.PlanAsciiColumn(Letters, 0x100, 0x10E, 0x112);

        HexRun[] expected =
        [
            new("abcdefghijklmn", 0x100, 14, null, null, false),
            new("op\nAB", 0x10E, 4, DarkHighlight, null, true),
            new("CDEFGHIJKLMNOP", 0x112, 14, null, null, false)
        ];
        Assert.Equal(expected, runs);
    }

    /// <summary>A region nested in another shows inside it, and the outer region resumes after it.</summary>
    [Fact]
    public void ANestedRegionShowsInsideItsOuterRegion()
    {
        var outer = new HexRegion(0, 16, "outer", Yellow);
        var inner = new HexRegion(4, 8, "inner", Cyan);
        var planner = Planner(HexViewPalette.Dark, outer, inner);

        var runs = planner.PlanHexColumn(new byte[16], 0);

        Assert.Equal(3, runs.Count);
        Assert.Same(outer, runs[0].Region);
        Assert.Equal(4, runs[0].ByteCount);
        Assert.Same(inner, runs[1].Region);
        Assert.Equal(Cyan, runs[1].Foreground);
        Assert.Equal(4, runs[1].ByteCount);
        Assert.Same(outer, runs[2].Region);
        Assert.Equal(8, runs[2].Start);
        Assert.Equal(8, runs[2].ByteCount);
    }

    /// <summary>Under High Contrast regions do not color the bytes; only the highlight has a color, the hotlight.</summary>
    [Fact]
    public void HighContrastLeavesRegionBytesPlain()
    {
        var palette = HexViewPalette.ForSystemColors(Color("#000000"), Color("#FFFFFF"), Color("#FFFF00"));
        var planner = Planner(palette, new HexRegion(0, 16, "record", Yellow));

        var runs = planner.PlanHexColumn(Sequence(0x00, 16), 0, 2, 4);

        HexRun[] expected =
        [
            new("00 01 ", 0, 2, null, null, false),
            new("02 03 ", 2, 2, Color("#FFFF00"), null, true),
            new("04 05 06 07 08 09 0A 0B 0C 0D 0E 0F ", 4, 12, null, null, false)
        ];
        Assert.Equal(expected, runs);
    }

    /// <summary>No bytes give no runs; a negative start, an end past a long and null arguments are refused.</summary>
    [Fact]
    public void EmptyAndInvalidInput()
    {
        var planner = Planner(HexViewPalette.Dark);
        var one = new byte[1];

        Assert.Empty(planner.PlanHexColumn([], 0));
        Assert.Empty(planner.PlanAsciiColumn([], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.PlanHexColumn(one, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.PlanAsciiColumn(one, long.MaxValue));
        Assert.Throws<ArgumentNullException>(() => new HexRunPlanner(null!, HexViewPalette.Dark));
        Assert.Throws<ArgumentNullException>(() => new HexRunPlanner(HexRegionSet.Empty, null!));
    }

    /// <summary>A planner over some regions with no legend.</summary>
    private static HexRunPlanner Planner(HexViewPalette palette, params HexRegion[] regions) =>
        new(HexRegionSet.Create(regions, []), palette);

    /// <summary>Consecutive byte values.</summary>
    private static byte[] Sequence(int first, int count) =>
        Enumerable.Range(first, count).Select(static value => (byte)value).ToArray();

    /// <summary>One byte value repeated.</summary>
    private static byte[] Repeat(byte value, int count) => Enumerable.Repeat(value, count).ToArray();

    /// <summary>A cell text repeated, written independently of the layout code.</summary>
    private static string Cells(string digits, int count) => string.Concat(Enumerable.Repeat(digits + " ", count));

    /// <summary>A color from its XAML text.</summary>
    private static ArgbColor Color(string text) => WcagContrast.ParseXamlColor(text);
}
