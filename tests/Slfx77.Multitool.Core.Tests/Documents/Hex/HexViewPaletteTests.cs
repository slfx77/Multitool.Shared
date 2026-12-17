// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in Core for source provenance.

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The hex view's color table (HexViewPalette, moved from BethesdaMultitool's HexViewPaletteTests) keeps WCAG AA in
///     every theme: every pair the view draws is computed (text against its background at 4.5 to 1, a non-text mark at
///     3 to 1) for Dark and for Light, and for High Contrast from sets of system colors. The colors BMT's view had
///     before fail the same checks, so each check can fail. The region bases are synthetic: eight well-separated hues,
///     the slate gray of BMT's header category, a record-signature emphasis region and a gap.
/// </summary>
public sealed class HexViewPaletteTests
{
    private static readonly HexViewPalette[] Themes = [HexViewPalette.Dark, HexViewPalette.Light];
    private static readonly ArgbColor White = Color("#FFFFFF");
    private static readonly ArgbColor Black = Color("#000000");
    private static readonly ArgbColor Header = Color("#708090");
    private static readonly ArgbColor GapBase = Color("#323232");

    private static readonly HexLegendEntry[] Regions =
    [
        new("Red", Color("#E6194B")),
        new("Green", Color("#3CB44B")),
        new("Yellow", Color("#FFE119")),
        new("Blue", Color("#4363D8")),
        new("Orange", Color("#F58231")),
        new("Purple", Color("#911EB4")),
        new("Cyan", Color("#42D4F4")),
        new("Magenta", Color("#F032E6")),
        new("Header", Header),
        new("Record Signatures", White, HexRegionKind.Emphasis),
        new("Gap", GapBase, HexRegionKind.Gap)
    ];

    /// <summary>
    ///     Every pair of both themes: 12 of the view's own text and icons, and for each region its bytes, its swatch
    ///     (or the swatch's edge) and the viewport frame over its band, and for each region but the gap its band
    ///     against the track and against the well.
    /// </summary>
    [Fact]
    public void EveryTextAndMarkPairOfBothThemesKeepsItsFloor()
    {
        foreach (var palette in Themes)
        {
            var pairs = palette.Pairs(Regions);

            Assert.Equal(12 + (3 * Regions.Length) + (2 * (Regions.Length - 1)), pairs.Count);
            Assert.All(pairs, pair =>
                Assert.True(pair.Floor is HexViewPalette.TextFloor or HexViewPalette.MarkFloor, pair.Name));
            Assert.Empty(Failures(pairs));
        }
    }

    /// <summary>A spread of 64 base colors: every fitted byte color keeps 4.5 and every band 3, in both themes.</summary>
    [Fact]
    public void EveryFittedColorOfASpreadKeepsItsFloor()
    {
        byte[] levels = [0x00, 0x55, 0xAA, 0xFF];
        foreach (var palette in Themes)
        {
            var colors = palette.Colors;
            foreach (var red in levels)
            {
                foreach (var green in levels)
                {
                    foreach (var blue in levels)
                    {
                        var baseColor = new ArgbColor(0xFF, red, green, blue);
                        var text = palette.RegionText(baseColor);
                        var mark = palette.RegionMark(baseColor);

                        Assert.True(Ratio(text, colors.Surface) >= HexViewPalette.TextFloor, $"{baseColor} bytes");
                        Assert.True(Ratio(mark, colors.Track) >= HexViewPalette.MarkFloor, $"{baseColor} on track");
                        Assert.True(Ratio(mark, colors.Surface) >= HexViewPalette.MarkFloor, $"{baseColor} swatch");
                        Assert.True(Ratio(mark, colors.Well) >= HexViewPalette.MarkFloor, $"{baseColor} by well");
                    }
                }
            }
        }
    }

    /// <summary>The ratios the stated text colors were set for, to two places.</summary>
    [Fact]
    public void TheStatedTextColorsHaveTheRatiosTheyWereSetFor()
    {
        Assert.Equal(12, HexViewPalette.Dark.Pairs([]).Count);

        AssertRatio(11.25, HexViewPalette.Dark, "byte text");
        AssertRatio(5.65, HexViewPalette.Dark, "offset column");
        AssertRatio(4.58, HexViewPalette.Dark, "ASCII column");
        AssertRatio(4.55, HexViewPalette.Dark, "search result count");
        AssertRatio(4.58, HexViewPalette.Dark, "zoom labels");
        AssertRatio(9.54, HexViewPalette.Dark, "position line");

        AssertRatio(11.39, HexViewPalette.Light, "byte text");
        AssertRatio(5.02, HexViewPalette.Light, "offset column");
        AssertRatio(5.67, HexViewPalette.Light, "ASCII column");
        AssertRatio(4.69, HexViewPalette.Light, "search result count");
        AssertRatio(4.60, HexViewPalette.Light, "zoom labels");
        AssertRatio(10.31, HexViewPalette.Light, "position line");
    }

    /// <summary>
    ///     The colors BMT's view had before fail: the dark ASCII gray (which the gap's bytes share), the dark zoom
    ///     labels, the dark result count on the search bar, and the light zoom labels of BMT's unused key.
    /// </summary>
    [Fact]
    public void TheTextColorsTheViewHadBeforeFail()
    {
        var dark = HexViewColors.Dark;
        var light = HexViewColors.Light;

        var ascii = Failures(new HexViewPalette(dark with { AsciiText = Color("#808080") }).Pairs(Regions));
        Assert.Equal(2, ascii.Count);
        Assert.Equal("ASCII column: #808080 on #1E1E1E = 4.22, needs 4.5", ascii[0]);
        Assert.Equal("Gap bytes: #808080 on #1E1E1E = 4.22, needs 4.5", ascii[1]);
        Assert.Equal("zoom labels: #666666 on #1E1E1E = 2.90, needs 4.5", Assert.Single(
            Failures(new HexViewPalette(dark with { TertiaryText = Color("#666666") }).Pairs(Regions))));
        Assert.Equal("search result count: #888888 on #252526 = 4.32, needs 4.5", Assert.Single(
            Failures(new HexViewPalette(dark with { SecondaryText = Color("#888888") }).Pairs(Regions))));
        Assert.Equal("zoom labels: #888888 on #F3F3F3 = 3.19, needs 4.5", Assert.Single(
            Failures(new HexViewPalette(light with { TertiaryText = Color("#888888") }).Pairs(Regions))));
    }

    /// <summary>
    ///     The dark colors drawn on the light surfaces fail, which is why Light has its own: the dark byte color and
    ///     the dark offset blue.
    /// </summary>
    [Fact]
    public void TheDarkTextColorsFailOnTheLightSurface()
    {
        var light = HexViewColors.Light;
        var dark = HexViewColors.Dark;

        Assert.Equal("byte text: #D4D4D4 on #F3F3F3 = 1.34, needs 4.5", Assert.Single(
            Failures(new HexViewPalette(light with { ByteText = dark.ByteText }).Pairs(Regions))));
        Assert.Equal("offset column: #569CD6 on #F3F3F3 = 2.66, needs 4.5", Assert.Single(
            Failures(new HexViewPalette(light with { OffsetText = dark.OffsetText }).Pairs(Regions))));
    }

    /// <summary>
    ///     A region color drawn as it is (as BMT's view once did) fails where the palette's color for it passes: the
    ///     header gray as bytes on the dark surface (4.11) and on the light one (3.65), the gap's own dark gray as bytes
    ///     (1.30), a record signature's white on the light surface (1.11), and the header band on the gray BMT's
    ///     minimap drew where no region was (2.15; the track is the gap color now, 3.16).
    /// </summary>
    [Fact]
    public void ARegionColorDrawnAsItIsFailsWhereThePalettesColorPasses()
    {
        var dark = HexViewPalette.Dark;
        var light = HexViewPalette.Light;

        Assert.Equal(4.11, Ratio(Header, dark.Colors.Surface), 2);
        Assert.Equal(4.53, Ratio(dark.RegionText(Header), dark.Colors.Surface), 2);
        Assert.Equal(3.65, Ratio(Header, light.Colors.Surface), 2);
        Assert.Equal(4.50, Ratio(light.RegionText(Header), light.Colors.Surface), 2);
        Assert.True(Ratio(light.RegionText(Header), light.Colors.Surface) >= HexViewPalette.TextFloor);

        Assert.Equal(1.30, Ratio(GapBase, dark.Colors.Surface), 2);
        Assert.Equal(4.58, Ratio(dark.RegionText(GapBase, HexRegionKind.Gap), dark.Colors.Surface), 2);

        Assert.Equal(1.11, Ratio(White, light.Colors.Surface), 2);
        Assert.Equal(Black, light.RegionText(White, HexRegionKind.Emphasis));
        Assert.Equal(Black, light.RegionMark(White, HexRegionKind.Emphasis));

        Assert.Equal(2.15, Ratio(Header, Color("#4B4B4B")), 2);
        Assert.Equal(3.16, Ratio(dark.RegionMark(Header), dark.Colors.Track), 2);
    }

    /// <summary>
    ///     Fit moves a color toward the ink only as far as the floor asks: not at all when it passes, to the first
    ///     step that passes otherwise (the step before fails), against every color named, and to the ink itself when
    ///     no step passes. The base color's alpha is not read.
    /// </summary>
    [Fact]
    public void FitMovesAColorTowardTheInkOnlyAsFarAsTheFloorAsks()
    {
        var darkSurface = Color("#1E1E1E");
        var lightSurface = Color("#F3F3F3");

        Assert.Equal(Header, HexViewPalette.Fit(Header, White, 3.0, Color("#323232"), darkSurface, Color("#2D2D2D")));

        Assert.Equal(Color("#788796"), HexViewPalette.Fit(Header, White, 4.5, darkSurface));
        Assert.True(Ratio(Color("#778696"), darkSurface) < 4.5);

        Assert.Equal(Color("#637180"), HexViewPalette.Fit(Header, Black, 4.5, lightSurface));
        Assert.True(Ratio(Color("#647280"), lightSurface) < 4.5);

        // On the light surface alone the header gray already keeps 3 to 1; the well beside the strip asks for more.
        Assert.Equal(Header, HexViewPalette.Fit(Header, Black, 3.0, lightSurface));
        Assert.Equal(Color("#6F7E8E"),
            HexViewPalette.Fit(Header, Black, 3.0, Color("#E8E8E8"), lightSurface, Color("#DCDCDC")));

        Assert.Equal(White, HexViewPalette.Fit(Color("#808080"), White, 4.5, White));
        Assert.Equal(Color("#788796"), HexViewPalette.Fit(Color("#80708090"), White, 4.5, darkSurface));
    }

    /// <summary>
    ///     A region whose base color keeps its floors is drawn in that color, in either theme: the dark theme keeps
    ///     the header band, and its stated colors that already passed are the ones BMT's view had.
    /// </summary>
    [Fact]
    public void AColorThatKeepsItsFloorIsNotMoved()
    {
        foreach (var palette in Themes)
        {
            var colors = palette.Colors;
            foreach (var region in Regions.Where(static region => region.Kind == HexRegionKind.Data))
            {
                if (Ratio(region.BaseColor, colors.Surface) >= HexViewPalette.TextFloor)
                {
                    Assert.True(palette.RegionText(region.BaseColor) == region.BaseColor,
                        $"{region.Label} bytes were moved");
                }

                if (new[] { colors.Track, colors.Surface, colors.Well }
                    .All(under => Ratio(region.BaseColor, under) >= HexViewPalette.MarkFloor))
                {
                    Assert.True(palette.RegionMark(region.BaseColor) == region.BaseColor,
                        $"{region.Label} band was moved");
                }
            }
        }

        var dark = HexViewPalette.Dark;
        Assert.Same(HexViewColors.Dark, dark.Colors);
        Assert.Equal(Header, dark.RegionMark(Header));
        Assert.Equal(White, dark.RegionMark(White, HexRegionKind.Emphasis));
        Assert.Equal(White, dark.RegionText(White, HexRegionKind.Emphasis));
        Assert.Equal(Color("#1E1E1E"), dark.Colors.Surface);
        Assert.Equal(Color("#252526"), dark.Colors.Bar);
        Assert.Equal(Color("#2D2D2D"), dark.Colors.Well);
        Assert.Equal(Color("#D4D4D4"), dark.Colors.ByteText);
        Assert.Equal(Color("#569CD6"), dark.Colors.OffsetText);
        Assert.Equal(Color("#CCCCCC"), dark.Colors.PositionText);
        Assert.Equal(Color("#FF8C00"), dark.HighlightText);
    }

    /// <summary>
    ///     The kind decides, not the base color: a gap is the track and the muted text, and its swatch is the only one
    ///     that needs an edge (its fill is 1.30 on the dark surface, 1.10 on the light); an emphasis region is the ink.
    /// </summary>
    [Fact]
    public void TheGapIsTheTrackAndEmphasisIsTheInk()
    {
        foreach (var palette in Themes)
        {
            Assert.Equal(palette.Colors.Track, palette.RegionMark(Header, HexRegionKind.Gap));
            Assert.Equal(palette.Colors.AsciiText, palette.RegionText(Header, HexRegionKind.Gap));
            Assert.Equal(palette.Colors.Ink, palette.RegionMark(Header, HexRegionKind.Emphasis));
            Assert.Equal(palette.Colors.Ink, palette.RegionText(Header, HexRegionKind.Emphasis));
            Assert.Equal("Gap", Assert.Single(Regions
                .Where(region => palette.SwatchNeedsEdge(region.BaseColor, region.Kind))
                .Select(region => region.Label)));
            Assert.True(Ratio(palette.SwatchEdge, palette.Colors.Surface) >= HexViewPalette.MarkFloor);
        }
    }

    /// <summary>The legend tells the regions apart: no two have the same band color, or the same byte color.</summary>
    [Fact]
    public void EveryRegionHasItsOwnBandColorAndByteColor()
    {
        foreach (var palette in Themes)
        {
            Assert.Equal(Regions.Length,
                Regions.Select(region => palette.RegionMark(region.BaseColor, region.Kind)).Distinct().Count());
            Assert.Equal(Regions.Length,
                Regions.Select(region => palette.RegionText(region.BaseColor, region.Kind)).Distinct().Count());
        }
    }

    /// <summary>
    ///     The viewport frame shows over a band of its own outer color: over the white emphasis band of the dark theme
    ///     the white line is 1.00, the inner line (the surface color) 16.67.
    /// </summary>
    [Fact]
    public void TheViewportFrameShowsOverABandOfItsOuterLinesColor()
    {
        var dark = HexViewPalette.Dark;
        var band = dark.RegionMark(White, HexRegionKind.Emphasis);

        Assert.Equal(1.00, Ratio(dark.ViewportEdge, band), 2);
        Assert.Equal(dark.ViewportInnerEdge, dark.ViewportEdgeOver(band));
        Assert.Equal(16.67, Ratio(dark.ViewportEdgeOver(band), band), 2);
        Assert.Equal(dark.ViewportEdge, dark.ViewportEdgeOver(dark.Colors.Track));
    }

    /// <summary>
    ///     Under High Contrast the view is drawn from the system's colors: every surface the window color, every text
    ///     the window text color, no region coloring its bytes, nothing translucent, a search match in the hotlight
    ///     color (moved when it does not keep 4.5 on the window color: yellow on white becomes #7A7A00), and the bands
    ///     and swatches keeping 3 to 1 against the window color. Synthetic sets: light on black, dark on white, two
    ///     tinted ones, and a hotlight that fails on its window.
    /// </summary>
    /// <param name="window">SystemColorWindowColor.</param>
    /// <param name="windowText">SystemColorWindowTextColor.</param>
    /// <param name="hotlight">SystemColorHotlightColor.</param>
    /// <param name="match">The expected search match color.</param>
    [Theory]
    [InlineData("#000000", "#FFFFFF", "#FFFF00", "#FFFF00")]
    [InlineData("#FFFFFF", "#000000", "#00009F", "#00009F")]
    [InlineData("#2D3236", "#FFFFFF", "#70EBDE", "#70EBDE")]
    [InlineData("#FFFAEF", "#3D3D3D", "#1C5E75", "#1C5E75")]
    [InlineData("#FFFFFF", "#000000", "#FFFF00", "#7A7A00")]
    public void UnderHighContrastEveryPairIsDrawnFromTheSystemColors(
        string window, string windowText, string hotlight, string match)
    {
        var palette = HexViewPalette.ForSystemColors(Color(window), Color(windowText), Color(hotlight));
        var pairs = palette.Pairs(Regions);

        Assert.Equal(11 + (3 * Regions.Length) + (2 * (Regions.Length - 1)), pairs.Count);
        Assert.Empty(Failures(pairs));
        Assert.All(pairs.Where(pair => pair.Floor == HexViewPalette.TextFloor),
            pair => Assert.Equal(Color(window), pair.Background));
        Assert.All(Regions,
            region => Assert.Equal(Color(windowText), palette.RegionText(region.BaseColor, region.Kind)));
        Assert.False(palette.Colors.TintsText);
        Assert.Null(palette.Colors.ViewportFill);
        Assert.Null(palette.Colors.SearchOpenFill);
        Assert.Equal(Color(match), palette.HighlightText);
        Assert.Equal(Regions.Length,
            Regions.Select(region => palette.RegionMark(region.BaseColor, region.Kind)).Distinct().Count());
    }

    /// <summary>
    ///     Fitted colors are cached per base color within a bound: after 600 distinct bases the caches hold no more
    ///     than twice the bound, and a color fitted after the caches started over is still the known one.
    /// </summary>
    [Fact]
    public void FittedColorsAreCachedWithinABound()
    {
        var palette = new HexViewPalette(HexViewColors.Dark);
        for (var index = 0; index < 600; index++)
        {
            var baseColor = new ArgbColor(0xFF, (byte)index, (byte)(index >> 8), 0x40);
            palette.RegionText(baseColor);
            palette.RegionMark(baseColor);
        }

        Assert.InRange(palette.CachedColorCount, 2, 2 * HexViewPalette.MaximumCachedColors);
        Assert.Equal(Color("#788796"), palette.RegionText(Header));
        Assert.Equal(Color("#788796"), palette.RegionText(Header));
        Assert.Equal(Header, palette.RegionMark(Header));
    }

    /// <summary>A region kind outside the enumeration is refused, in a tinting theme and under High Contrast.</summary>
    [Fact]
    public void AnUnknownKindIsRefused()
    {
        var unknown = (HexRegionKind)7;
        var highContrast = HexViewPalette.ForSystemColors(Black, White, Color("#FFFF00"));

        Assert.Throws<ArgumentOutOfRangeException>(() => HexViewPalette.Dark.RegionText(Header, unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexViewPalette.Dark.RegionMark(Header, unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => highContrast.RegionText(Header, unknown));
        Assert.Throws<ArgumentNullException>(() => HexViewPalette.Dark.Pairs(null!));
    }

    /// <summary>Parses a test color.</summary>
    /// <param name="text">The XAML hex text.</param>
    /// <returns>The color.</returns>
    private static ArgbColor Color(string text) => WcagContrast.ParseXamlColor(text);

    /// <summary>The contrast ratio of two test colors.</summary>
    /// <param name="first">One color.</param>
    /// <param name="second">The other color.</param>
    /// <returns>The ratio.</returns>
    private static double Ratio(ArgbColor first, ArgbColor second) => WcagContrast.Ratio(first, second);

    /// <summary>The pairs that miss their floor, as their messages.</summary>
    /// <param name="pairs">The pairs to check.</param>
    /// <returns>One message per failing pair, in order.</returns>
    private static List<string> Failures(IEnumerable<HexViewPair> pairs) =>
        [.. pairs.Where(static pair => !pair.Passes).Select(static pair => pair.ToString())];

    /// <summary>Checks one named pair's ratio.</summary>
    /// <param name="expected">The ratio to two places.</param>
    /// <param name="palette">The palette.</param>
    /// <param name="name">The pair's name.</param>
    private static void AssertRatio(double expected, HexViewPalette palette, string name)
    {
        var pair = Assert.Single(palette.Pairs([]), candidate => candidate.Name == name);
        Assert.Equal(expected, pair.Ratio, 2);
    }
}
