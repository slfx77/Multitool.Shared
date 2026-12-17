// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the arithmetic of the columns' sideways scroll (HexSideScroll, BMT review update 141: in a pane narrower
///     than the hex and ASCII columns both keep their full width and scroll sideways), without XAML or a window.
/// </summary>
/// <remarks>
///     The match cases use columns laid out as the view lays them out, with a 6.5 px character: the offset column's 8
///     digits and 8 px margin put the hex column at 60 px, its 48 characters and 16 px margin put the ASCII column at
///     388 px, and its 16 characters end the columns at 492 px.
/// </remarks>
public sealed class HexSideScrollTests
{
    private const double CharacterWidth = 6.5;
    private const double HexLeft = 60;
    private const double AsciiLeft = 388;
    private const double ExtentWidth = 492;

    /// <summary>
    ///     Catches a pane narrower than the columns that cannot reach the ASCII column's end, and a pane as wide as the
    ///     columns or wider that shows a slider (the view must look as before there).
    /// </summary>
    [Theory]
    [InlineData(560.0, 200.0, 360.0)]
    [InlineData(560.0, 559.0, 1.0)]
    [InlineData(560.0, 560.0, 0.0)]
    [InlineData(560.0, 900.0, 0.0)]
    [InlineData(0.0, 200.0, 0.0)]
    public void TheColumnsMoveByHowMuchWiderTheyAreThanThePane(double extent, double viewport, double expected)
    {
        Assert.Equal(expected, HexSideScroll.MaximumOffset(extent, viewport));
    }

    /// <summary>
    ///     Catches a slider shown for half a pixel of layout rounding, and an overflow just past the tolerance hidden.
    /// </summary>
    [Fact]
    public void RoundingWithinHalfAPixelStillFits()
    {
        Assert.Equal(0d, HexSideScroll.MaximumOffset(200 + HexSideScroll.FitTolerance, 200));
        Assert.Equal(0.6, HexSideScroll.MaximumOffset(200.6, 200), 9);
    }

    /// <summary>
    ///     Catches a pane not laid out yet (no width, an unbounded one, NaN) turned into a huge or negative scroll, and
    ///     a pane squeezed past zero that hides the columns' start.
    /// </summary>
    [Fact]
    public void UnknownWidthsScrollNothingAndANegativePaneCountsAsZero()
    {
        Assert.Equal(0d, HexSideScroll.MaximumOffset(double.NaN, 200));
        Assert.Equal(0d, HexSideScroll.MaximumOffset(560, double.NaN));
        Assert.Equal(0d, HexSideScroll.MaximumOffset(560, double.PositiveInfinity));
        Assert.Equal(0d, HexSideScroll.MaximumOffset(double.PositiveInfinity, 200));
        Assert.Equal(560d, HexSideScroll.MaximumOffset(560, -10));
    }

    /// <summary>
    ///     Catches an offset before the columns' start or past their end kept, and a pane widened past the columns that
    ///     leaves them moved (they must sit at the start again, as in a wide pane).
    /// </summary>
    [Fact]
    public void OffsetsStayWithinTheOverflow()
    {
        Assert.Equal(0d, HexSideScroll.Clamp(-5, 100));
        Assert.Equal(40d, HexSideScroll.Clamp(40, 100));
        Assert.Equal(100d, HexSideScroll.Clamp(150, 100));
        Assert.Equal(0d, HexSideScroll.Clamp(50, 0));
        Assert.Equal(0d, HexSideScroll.Clamp(double.NaN, 100));
        Assert.Equal(0d, HexSideScroll.Clamp(50, double.NaN));
        Assert.Equal(0d, HexSideScroll.Clamp(50, -1));
    }

    /// <summary>
    ///     Catches a horizontal wheel that moves the wrong way (positive is to the right), a notch other than 48 px, a
    ///     touchpad's small deltas rounded away, and a wheel that carries the columns past either end.
    /// </summary>
    [Fact]
    public void AHorizontalNotchMovesFortyEightPixelsWithinTheOverflow()
    {
        Assert.Equal(48d, HexSideScroll.WheelOffset(0, HexSideScroll.NotchDelta, 360));
        Assert.Equal(0d, HexSideScroll.WheelOffset(48, -HexSideScroll.NotchDelta, 360));
        Assert.Equal(12d, HexSideScroll.WheelOffset(0, 30, 360));
        Assert.Equal(360d, HexSideScroll.WheelOffset(340, HexSideScroll.NotchDelta, 360));
        Assert.Equal(0d, HexSideScroll.WheelOffset(20, -HexSideScroll.NotchDelta, 360));
        Assert.Equal(0d, HexSideScroll.WheelOffset(0, HexSideScroll.NotchDelta, 0));
    }

    /// <summary>
    ///     Catches Page Up and Page Down on the focused slider stepping other than one pane, or not at all in a pane
    ///     that is not laid out.
    /// </summary>
    [Fact]
    public void PageStepIsOnePaneAndAtLeastOneLine()
    {
        Assert.Equal(200d, HexSideScroll.PageStep(200));
        Assert.Equal(HexSideScroll.LineStep, HexSideScroll.PageStep(4));
        Assert.Equal(HexSideScroll.LineStep, HexSideScroll.PageStep(0));
        Assert.Equal(HexSideScroll.LineStep, HexSideScroll.PageStep(double.NaN));
    }

    /// <summary>
    ///     Catches a span already in view moved anyway, a span to either side not brought in with the smallest move, a
    ///     span wider than the pane shown without its start, and a move past the columns' end.
    /// </summary>
    [Theory]
    [InlineData(50.0, 80.0, 40.0)]
    [InlineData(10.0, 30.0, 10.0)]
    [InlineData(150.0, 170.0, 70.0)]
    [InlineData(150.0, 400.0, 150.0)]
    [InlineData(500.0, 520.0, 300.0)]
    public void ASpanComesIntoViewWithTheSmallestMove(double start, double end, double expected)
    {
        Assert.Equal(expected, HexSideScroll.OffsetToShow(start, end, 40, 100, 300));
    }

    /// <summary>
    ///     Catches an unknown or reversed span that moves the columns, and a pane wide enough for the columns that
    ///     moves them at all.
    /// </summary>
    [Fact]
    public void AnUnknownSpanOrAWidePaneKeepsTheOffset()
    {
        Assert.Equal(40d, HexSideScroll.OffsetToShow(double.NaN, 10, 40, 100, 300));
        Assert.Equal(40d, HexSideScroll.OffsetToShow(30, 10, 40, 100, 300));
        Assert.Equal(40d, HexSideScroll.OffsetToShow(150, 170, 40, double.NaN, 300));
        Assert.Equal(0d, HexSideScroll.OffsetToShow(150, 170, 40, 100, 0));
    }

    /// <summary>
    ///     Catches a match's first row read from the wrong byte, a match that goes on to the next row ending past the
    ///     row's last byte, an empty or huge length, and a negative offset accepted.
    /// </summary>
    [Fact]
    public void AMatchsBytesOnItsFirstRow()
    {
        Assert.Equal((3, 6), HexSideScroll.RowBytes(0x23, 4));
        Assert.Equal((14, 15), HexSideScroll.RowBytes(0x1E, 5));
        Assert.Equal((15, 15), HexSideScroll.RowBytes(0x2F, 1));
        Assert.Equal((0, 0), HexSideScroll.RowBytes(0x10, 0));
        Assert.Equal((5, 15), HexSideScroll.RowBytes(5, int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSideScroll.RowBytes(-1, 1));
    }

    /// <summary>
    ///     Catches Find next leaving its match outside a narrow pane (the review's "nothing is hidden"): a match late
    ///     in its row brings its hex cell and ASCII character into view together, a match at the row's start seen
    ///     from the far right goes back to its hex cells, and one already in view stays put.
    /// </summary>
    [Theory]
    [InlineData(15, 15, 0.0, 200.0, 292.0)]
    [InlineData(4, 5, 0.0, 300.0, 127.0)]
    [InlineData(0, 3, 0.0, 200.0, 0.0)]
    [InlineData(0, 3, 292.0, 200.0, 60.0)]
    [InlineData(8, 8, 0.0, 200.0, 29.0)]
    public void AMatchComesIntoView(int first, int last, double offset, double pane, double expected)
    {
        var maximum = HexSideScroll.MaximumOffset(ExtentWidth, pane);

        Assert.Equal(expected, Show(first, last, offset, pane, maximum));
    }

    /// <summary>
    ///     Catches a whole row's match wider than the pane shown from its middle or end: it starts at the pane's left
    ///     edge, from either side.
    /// </summary>
    [Fact]
    public void AMatchWiderThanThePaneStartsAtItsLeftEdge()
    {
        var maximum = HexSideScroll.MaximumOffset(ExtentWidth, 120);

        Assert.Equal(372d, maximum);
        Assert.Equal(HexLeft, Show(0, 15, 0, 120, maximum));
        Assert.Equal(HexLeft, Show(0, 15, maximum, 120, maximum));
    }

    /// <summary>
    ///     Catches columns not laid out yet (no character width) or a wide pane moved by a match, and a byte place
    ///     outside the row accepted.
    /// </summary>
    [Fact]
    public void UnlaidColumnsOrAWidePaneStayAndBadPlacesAreRefused()
    {
        var maximum = HexSideScroll.MaximumOffset(ExtentWidth, 200);

        Assert.Equal(40d, HexSideScroll.OffsetToShowBytes(3, 3, HexLeft, AsciiLeft, double.NaN, 40, 200, maximum));
        Assert.Equal(40d, HexSideScroll.OffsetToShowBytes(3, 3, HexLeft, AsciiLeft, 0, 40, 200, maximum));
        Assert.Equal(0d, Show(15, 15, 0, 600, HexSideScroll.MaximumOffset(ExtentWidth, 600)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Show(-1, 3, 0, 200, maximum));
        Assert.Throws<ArgumentOutOfRangeException>(() => Show(4, 3, 0, 200, maximum));
        Assert.Throws<ArgumentOutOfRangeException>(() => Show(3, 16, 0, 200, maximum));
    }

    [Fact]
    public void HexOnlyRevealsAnOffscreenByteWithoutScrollingToTheHiddenTextColumn()
    {
        // Cell 15 ends at 60 + 47 * 6.5 = 365.5. A collapsed text column has no usable x coordinate.
        var maximum = HexSideScroll.MaximumOffset(388, 200);
        Assert.Equal(165.5, HexSideScroll.OffsetToShowBytes(15, 15, HexLeft, 0, CharacterWidth, 0, 200,
            maximum, showAscii: false));
    }

    /// <summary>The offset that shows a match's bytes in the columns of these tests.</summary>
    private static double Show(int first, int last, double offset, double pane, double maximum) =>
        HexSideScroll.OffsetToShowBytes(first, last, HexLeft, AsciiLeft, CharacterWidth, offset, pane, maximum);
}
