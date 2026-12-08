// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Presentation/NOTICE.md in Core for source provenance.

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     WCAG 2.x contrast arithmetic (WcagContrast, moved from BethesdaMultitool) against independently known values:
///     black on white 21.00, #767676 on white 4.54 (the lightest gray that passes 4.5 on white), #777777 on white 4.48
///     (the next one, which fails), #949494 on white 3.03 and #959595 just under 3, a dark accent link on a dark body
///     (#3259A3 on #373737, 1.75), and the compositing of a translucent fill (the hover fill #0FFFFFFF over #373737 is
///     #434343).
/// </summary>
public sealed class WcagContrastTests
{
    private static readonly ArgbColor White = WcagContrast.ParseXamlColor("#FFFFFF");

    /// <summary>The ratio of known pairs, to two places.</summary>
    [Fact]
    public void RatioMatchesTheKnownValues()
    {
        Assert.Equal(21.00, WcagContrast.Ratio(Color("#000000"), White), 2);
        Assert.Equal(4.54, WcagContrast.Ratio(Color("#767676"), White), 2);
        Assert.Equal(4.48, WcagContrast.Ratio(Color("#777777"), White), 2);
        Assert.Equal(1.75, WcagContrast.Ratio(Color("#3259A3"), Color("#373737")), 2);
        Assert.Equal(1.00, WcagContrast.Ratio(White, White), 2);
    }

    /// <summary>
    ///     The floors at their edge: text needs 4.5 (#767676 on white passes, #777777 fails); a mark needs 3 (#949494
    ///     passes at 3.03, #959595 fails at 2.995).
    /// </summary>
    [Fact]
    public void TheFloorsHoldAtTheirEdge()
    {
        Assert.True(WcagContrast.Ratio(Color("#767676"), White) >= 4.5);
        Assert.True(WcagContrast.Ratio(Color("#777777"), White) < 4.5);
        Assert.Equal(3.03, WcagContrast.Ratio(Color("#949494"), White), 2);
        Assert.True(WcagContrast.Ratio(Color("#949494"), White) >= 3.0);
        Assert.True(WcagContrast.Ratio(Color("#959595"), White) < 3.0);
    }

    /// <summary>The ratio puts the lighter color on top whatever the order (never below 1).</summary>
    [Fact]
    public void RatioDoesNotDependOnTheOrder()
    {
        var link = Color("#99EBFF");
        var body = Color("#373737");

        Assert.Equal(WcagContrast.Ratio(link, body), WcagContrast.Ratio(body, link), 10);
        Assert.Equal(8.89, WcagContrast.Ratio(body, link), 2);
    }

    /// <summary>Relative luminance runs from 0 for black to 1 for white; pure red is its red weight, 0.2126.</summary>
    [Fact]
    public void RelativeLuminanceSpansZeroToOne()
    {
        Assert.Equal(0.0, WcagContrast.RelativeLuminance(Color("#000000")), 10);
        Assert.Equal(1.0, WcagContrast.RelativeLuminance(White), 10);
        Assert.Equal(0.2126, WcagContrast.RelativeLuminance(Color("#FF0000")), 4);
    }

    /// <summary>
    ///     A translucent color over an opaque one: the hover fill over a dark body, a dark card and a light card over
    ///     their panes, a fully transparent fill, and the disabled link's #5C000000 over white (255 - 92 = 163, #A3A3A3).
    ///     A translucent bottom is refused.
    /// </summary>
    [Fact]
    public void OverCompositesATranslucentColorOnAnOpaqueOne()
    {
        Assert.Equal("#434343", Over("#0FFFFFFF", "#373737"));
        Assert.Equal("#3A3A3A", Over("#80202020", "#545454"));
        Assert.Equal("#DCDCDC", Over("#40FFFFFF", "#D0D0D0"));
        Assert.Equal("#373737", Over("#00FFFFFF", "#373737"));
        Assert.Equal("#A3A3A3", Over("#5C000000", "#FFFFFF"));
        Assert.Throws<ArgumentException>(() => WcagContrast.Over(Color("#0FFFFFFF"), Color("#80373737")));
    }

    /// <summary>A brush's Opacity scales its alpha (0.05 and 0.12 of 255 and of 228); out of range is refused.</summary>
    [Fact]
    public void WithOpacityScalesTheAlpha()
    {
        var white = Color("#FFFFFFFF");
        var lightText = Color("#E4000000");

        Assert.Equal(13, WcagContrast.WithOpacity(white, 0.05).A);
        Assert.Equal(31, WcagContrast.WithOpacity(white, 0.12).A);
        Assert.Equal(11, WcagContrast.WithOpacity(lightText, 0.05).A);
        Assert.Equal(27, WcagContrast.WithOpacity(lightText, 0.12).A);
        Assert.Throws<ArgumentOutOfRangeException>(() => WcagContrast.WithOpacity(white, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WcagContrast.WithOpacity(white, 1.5));
    }

    /// <summary>Parsing reads the two XAML hex forms and nothing else; printing gives the short form when opaque.</summary>
    [Fact]
    public void ParseReadsTheTwoXamlHexFormsAndNothingElse()
    {
        Assert.Equal(new ArgbColor(0xFF, 0x99, 0xEB, 0xFF), Color("#FF99EBFF"));
        Assert.Equal(new ArgbColor(0xFF, 0x99, 0xEB, 0xFF), Color("#99EBFF"));
        Assert.Equal(new ArgbColor(0x5D, 0xFF, 0xFF, 0xFF), Color("#5DFFFFFF"));
        Assert.Equal("#5DFFFFFF", Color("#5DFFFFFF").ToString());
        Assert.Equal("#99EBFF", Color("#FF99EBFF").ToString());
        Assert.False(WcagContrast.TryParseXamlColor("White", out _));
        Assert.False(WcagContrast.TryParseXamlColor("#12345", out _));
        Assert.False(WcagContrast.TryParseXamlColor("{StaticResource AppLinkColor}", out _));
        Assert.False(WcagContrast.TryParseXamlColor(null, out _));
        Assert.Throws<FormatException>(() => WcagContrast.ParseXamlColor("White"));
    }

    /// <summary>A packed 0xAARRGGBB value unpacks channel by channel.</summary>
    [Fact]
    public void FromArgbUnpacksTheChannels()
    {
        var color = ArgbColor.FromArgb(0x80112233);

        Assert.Equal(new ArgbColor(0x80, 0x11, 0x22, 0x33), color);
        Assert.False(color.IsOpaque);
        Assert.Equal("#80112233", color.ToString());
        Assert.True(ArgbColor.FromArgb(0xFF112233).IsOpaque);
        Assert.Equal("#112233", ArgbColor.FromArgb(0xFF112233).ToString());
    }

    /// <summary>Parses a test color.</summary>
    /// <param name="text">The XAML hex text.</param>
    /// <returns>The color.</returns>
    private static ArgbColor Color(string text) => WcagContrast.ParseXamlColor(text);

    /// <summary>Composites two test colors and prints the result.</summary>
    /// <param name="top">The translucent color.</param>
    /// <param name="bottom">The opaque color under it.</param>
    /// <returns>The composite's XAML text.</returns>
    private static string Over(string top, string bottom) =>
        WcagContrast.Over(Color(top), Color(bottom)).ToString();
}
