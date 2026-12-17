// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the widths that fit the whole hex view into a 288 DIP pane (HexNarrowFit; BMT's narrowest asset preview
///     column, review update 141's HEX-3), without XAML or a window. Go is taken as 44 px wide with AWE's caption.
/// </summary>
public sealed class HexNarrowFitTests
{
    private const double GoWidth = 44;
    private const double PairSpacing = 6;

    /// <summary>
    ///     Catches a bytes column floor, splitter and minimum minimap that do not add up to the 288 pane, so the body
    ///     grid would be wider than the pane and cut the minimap.
    /// </summary>
    [Fact]
    public void TheBodyFitsTheNarrowestPane()
    {
        Assert.Equal(187d, HexNarrowFit.MainMinimum);
        Assert.Equal(HexNarrowFit.PaneWidth,
            HexNarrowFit.MainMinimum + HexNarrowFit.SplitterWidth +
            HexNarrowFit.MinimapWidthFor(HexNarrowFit.PaneWidth));
    }

    /// <summary>
    ///     Catches a minimap that narrows in a view wide enough for the old 240 bytes column beside it (the view must
    ///     look as before there), or keeps its 120 where the bytes would be squeezed under their old floor.
    /// </summary>
    [Theory]
    [InlineData(288.0, 100.0)]
    [InlineData(360.5, 100.0)]
    [InlineData(361.0, 120.0)]
    [InlineData(900.0, 120.0)]
    public void TheMinimapNarrowsOnlyInANarrowView(double viewWidth, double expected) =>
        Assert.Equal(expected, HexNarrowFit.MinimapWidthFor(viewWidth));

    /// <summary>File Carver puts its slider in the legend, freeing space for the byte columns.</summary>
    [Theory]
    [InlineData(0, 44)]
    [InlineData(double.NaN, 44)]
    [InlineData(double.PositiveInfinity, 44)]
    [InlineData(288, 44)]
    [InlineData(641, 45)]
    [InlineData(853, 60)]
    [InlineData(1280, 90)]
    [InlineData(2560, 96)]
    public void DocumentStripFollowsTheBytePaneWidth(double width, double expected) =>
        Assert.Equal(expected, HexNarrowFit.MinimapWidthFor(width, document: true));

    /// <summary>Catches a view not laid out yet (zero, negative or not a number) that narrows the minimap.</summary>
    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AViewNotLaidOutKeepsTheDefaultMinimap(double viewWidth) =>
        Assert.Equal(HexNarrowFit.MinimapDefault, HexNarrowFit.MinimapWidthFor(viewWidth));

    /// <summary>
    ///     Catches an offset box that does not fit beside Go in the 288 toolbar (the old 240 box with Go was 290), one
    ///     that narrows in a toolbar with room for it, and one narrower than a 16-digit 0x offset.
    /// </summary>
    [Theory]
    [InlineData(288.0, 238.0)]
    [InlineData(290.0, 240.0)]
    [InlineData(1000.0, 240.0)]
    [InlineData(200.0, 160.0)]
    public void TheOffsetBoxTakesTheRoomBesideGo(double rowWidth, double expected)
    {
        var width = HexNarrowFit.OffsetBoxWidthFor(rowWidth, GoWidth, PairSpacing);
        Assert.Equal(expected, width);
        if (rowWidth >= HexNarrowFit.OffsetBoxMinimum + PairSpacing + GoWidth)
        {
            Assert.True(width + PairSpacing + GoWidth <= rowWidth, $"The offset pair passes a {rowWidth} toolbar");
        }
    }

    /// <summary>
    ///     Catches a toolbar not laid out yet narrowing the box, and Go's width before its first layout (zero) or a
    ///     bad spacing taken as anything but nothing.
    /// </summary>
    [Fact]
    public void UnknownWidthsKeepTheBoxSafe()
    {
        Assert.Equal(HexNarrowFit.OffsetBoxDefault, HexNarrowFit.OffsetBoxWidthFor(0, GoWidth, PairSpacing));
        Assert.Equal(HexNarrowFit.OffsetBoxDefault, HexNarrowFit.OffsetBoxWidthFor(double.NaN, GoWidth, PairSpacing));
        Assert.Equal(234d, HexNarrowFit.OffsetBoxWidthFor(240, double.NaN, PairSpacing));
        Assert.Equal(196d, HexNarrowFit.OffsetBoxWidthFor(240, GoWidth, -3));
    }

    /// <summary>
    ///     Catches a minimap width read back from WinUI (a 32-bit float) taken for a drag, and a one-pixel drag at 500
    ///     percent scale (0.2 DIP) taken for the width the view set.
    /// </summary>
    [Fact]
    public void SameWidthToleratesFloatReadBackButNotADrag()
    {
        Assert.True(HexNarrowFit.SameWidth((float)100.3, 100.3));
        Assert.True(HexNarrowFit.SameWidth(120, 120.005));
        Assert.False(HexNarrowFit.SameWidth(120, 120.2));
        Assert.False(HexNarrowFit.SameWidth(double.NaN, 120));
    }
}
