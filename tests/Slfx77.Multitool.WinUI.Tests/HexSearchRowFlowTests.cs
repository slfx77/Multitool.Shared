// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the search row's narrow-pane rule (HexSearchRowFlow, BMT review update 141: with the columns scrolling
///     sideways, the search row keeps Search and the count in view) without XAML or a window. The parts are the bar's
///     own: a field of 59 px around the query box (border, divider and two 28 px Find buttons), Search 78 px with its
///     margin, a count such as "3 of 12" 60 px with its margins, Cancel 74 px with its margin, and on the line below,
///     the Text and Hex choices and Match case 250 px.
/// </summary>
public sealed class HexSearchRowFlowTests
{
    private const double Chrome = 59;
    private const double SearchWidth = 78;
    private const double CountWidth = 60;
    private const double CancelWidth = 74;
    private const double OptionsWidth = 250;

    /// <summary>
    ///     A bar in a 240 px bytes column (the column's floor before the view fit a 288 px pane) less the bar's 8 px
    ///     padding on each side, where Search still shares the box's line (it does down to 201: 59 + 64 + 78).
    /// </summary>
    private const double NarrowestBar = 224;

    /// <summary>
    ///     The narrowest bar the view allows since it fits a 288 px pane (HexNarrowFit): the bytes column's 187 px floor
    ///     less the bar's 8 px padding on each side. Search may take a line of its own there, but nothing is cut.
    /// </summary>
    private const double NarrowestFitBar = HexNarrowFit.MainMinimum - 16;

    /// <summary>The bar width at which every part fits at BMT's widths: 279 + 78 + 96 + 74.</summary>
    private const double FullWidth = 527;

    /// <summary>
    ///     Catches a wide bar that no longer looks as before: BMT's 220 px box, Search beside the field, the count
    ///     taking the spare width and Cancel at the right edge, all on one line.
    /// </summary>
    [Fact]
    public void AWideBarKeepsBmtsBoxAndCancelAtTheRightEdge()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 279, 30),
            (279, 0, 78, 30),
            (357, 0, 369, 30),
            (726, 0, 74, 30)
        ];

        Assert.Equal(HexSearchRowFlow.QueryWidth, QueryWidth(800));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.QueryWidth), 800));
        Assert.Equal((FullWidth, 30d), HexSearchRowFlow.Measure(Parts(HexSearchRowFlow.QueryWidth), 800));
    }

    /// <summary>
    ///     Catches a bar a little narrower than the parts that cuts Search or the count (the star column of the old
    ///     row gave the count what was left, nothing at 431 px) instead of narrowing the box to keep one line.
    /// </summary>
    [Fact]
    public void ANarrowerBarNarrowsTheBoxToKeepOneLine()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 202, 30),
            (202, 0, 78, 30),
            (280, 0, 96, 30),
            (376, 0, 74, 30)
        ];

        Assert.Equal(143d, QueryWidth(450));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(Parts(143), 450));
    }

    /// <summary>
    ///     Catches a box squeezed below the one-line minimum instead of wrapping, a wrapped row that drops Search from
    ///     the field's line or leaves Cancel away from the right edge, and a box that grows back when the row wraps.
    /// </summary>
    [Fact]
    public void BelowTheOneLineMinimumTheCountAndCancelTakeTheNextLine()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 179, 30),
            (179, 0, 78, 30),
            (0, 36, 326, 28),
            (326, 36, 74, 28)
        ];

        Assert.Equal(HexSearchRowFlow.OneLineQueryWidth, QueryWidth(400));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.OneLineQueryWidth), 400));
        Assert.Equal((257d, 64d), HexSearchRowFlow.Measure(Parts(HexSearchRowFlow.OneLineQueryWidth), 400));
    }

    /// <summary>
    ///     Catches the box jumping back to BMT's 220 px as the count and Cancel drop to the next line: at the wrap the
    ///     box keeps the one-line minimum, so narrowing the pane never widens it.
    /// </summary>
    [Theory]
    [InlineData(427.0, 0.0)]
    [InlineData(426.5, 0.0)]
    [InlineData(426.0, 36.0)]
    public void TheBoxKeepsItsWidthAcrossTheWrap(double bar, double countTop)
    {
        Assert.Equal(HexSearchRowFlow.OneLineQueryWidth, QueryWidth(bar));
        Assert.Equal(countTop, HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.OneLineQueryWidth), bar)[2].Top);
    }

    /// <summary>
    ///     Catches the narrowest pane the view allows cutting Search: the box takes what Search leaves on its line.
    /// </summary>
    [Fact]
    public void TheNarrowestBarKeepsSearchBesideANarrowerBox()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 146, 30),
            (146, 0, 78, 30),
            (0, 36, 150, 28),
            (150, 36, 74, 28)
        ];

        Assert.Equal(87d, QueryWidth(NarrowestBar));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(Parts(87), NarrowestBar));
    }

    /// <summary>
    ///     Catches the narrowest bar the view allows cutting Search: with the box at its minimum the field leaves Search
    ///     no room (123 + 78 past 171), so Search takes the next line. The count and Cancel fit together below it.
    /// </summary>
    [Fact]
    public void TheNarrowestFitBarPutsSearchOnALineOfItsOwn()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 123, 30),
            (0, 36, 78, 28),
            (0, 70, 97, 28),
            (97, 70, 74, 28)
        ];

        Assert.Equal(HexSearchRowFlow.MinimumQueryWidth, QueryWidth(NarrowestFitBar));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.MinimumQueryWidth), NarrowestFitBar));
        Assert.Equal((170d, 98d),
            HexSearchRowFlow.Measure(Parts(HexSearchRowFlow.MinimumQueryWidth), NarrowestFitBar));
    }

    [Fact]
    public void AStillNarrowerHostWrapsCancelToTheRightEdge()
    {
        var parts = Parts(HexSearchRowFlow.MinimumQueryWidth);
        var slots = HexSearchRowFlow.Arrange(parts, 164);
        Assert.Equal((0d, 70d, 164d, 16d), slots[2]);
        Assert.Equal((90d, 92d, 74d, 28d), slots[3]);
        Assert.Equal((123d, 120d), HexSearchRowFlow.Measure(parts, 164));
    }

    /// <summary>
    ///     Catches Search leaving the field's line while the two still fit (201 px with the box at its minimum, half a
    ///     pixel of rounding allowed), or staying there past the bar's edge.
    /// </summary>
    [Theory]
    [InlineData(201.0, 0.0)]
    [InlineData(200.5, 0.0)]
    [InlineData(200.0, 36.0)]
    public void SearchLeavesTheFieldsLineOnlyWhenTheyDoNotFit(double bar, double searchTop)
    {
        Assert.Equal(HexSearchRowFlow.MinimumQueryWidth, QueryWidth(bar));
        Assert.Equal(searchTop, HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.MinimumQueryWidth), bar)[1].Top);
    }

    /// <summary>
    ///     Catches a count too long to share a line with Cancel cut or trimmed: it takes a line of its own, and Cancel
    ///     the next one at the right edge.
    /// </summary>
    [Fact]
    public void ALongCountTakesALineOfItsOwn()
    {
        (double Width, double Height)[] parts = [(146, 30), (SearchWidth, 28), (160, 16), (CancelWidth, 28)];
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 146, 30),
            (146, 0, 78, 30),
            (0, 36, 224, 16),
            (150, 58, 74, 28)
        ];

        Assert.Equal(87d, HexSearchRowFlow.QueryWidthFor(Chrome, SearchWidth, 160, CancelWidth, NarrowestBar));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(parts, NarrowestBar));
        Assert.Equal((224d, 86d), HexSearchRowFlow.Measure(parts, NarrowestBar));
    }

    /// <summary>
    ///     Catches, at any bar width from the view's narrowest to well past the full row, Search or the count pushed
    ///     past the bar's edge, the count's slot narrower than its text, two parts of a line overlapping, a box
    ///     outside the text box's minimum and BMT's width, or a box wider than at a wider bar.
    /// </summary>
    [Fact]
    public void SearchAndTheCountStayInViewAtEveryWidthTheViewAllows()
    {
        var narrower = 0.0;
        for (var bar = NarrowestFitBar; bar <= 1000; bar += 0.5)
        {
            var queryWidth = QueryWidth(bar);
            Assert.True(queryWidth >= narrower, $"The box grows as the bar narrows to {bar}");
            narrower = queryWidth;
            var slots = HexSearchRowFlow.Arrange(Parts(queryWidth), bar);
            var search = slots[1];
            var count = slots[2];

            Assert.InRange(queryWidth, HexSearchRowFlow.MinimumQueryWidth, HexSearchRowFlow.QueryWidth);
            Assert.True(search.Left + search.Width <= bar + HexSearchRowFlow.FitTolerance, $"Search is cut at {bar}");
            Assert.True(count.Left + CountWidth <= bar + HexSearchRowFlow.FitTolerance, $"The count is cut at {bar}");
            Assert.True(count.Width >= CountWidth, $"The count's slot is narrower than its text at {bar}");
            for (var index = 1; index < slots.Count; index++)
            {
                var (left, top, _, _) = slots[index];
                var before = slots[index - 1];
                Assert.True(top > before.Top || left >= before.Left + before.Width,
                    $"Part {index} overlaps part {index - 1} at {bar}");
            }

            if (bar >= FullWidth)
            {
                Assert.Equal(HexSearchRowFlow.QueryWidth, queryWidth);
                Assert.All(slots, slot => Assert.Equal(0d, slot.Top));
            }
        }
    }

    /// <summary>
    ///     Catches the box changing width, or the row wrapping, as the count appears or changes: an empty count and a
    ///     short one are planned at the same reserve, since every search step empties the count before it shows the
    ///     next one (HexSearchRunner.Start), and F3 would otherwise reflow the bar, and the rows, twice a step.
    /// </summary>
    [Fact]
    public void ShortAndEmptyCountsKeepTheBoxAndTheLines()
    {
        Assert.Equal(QueryWidth(450), HexSearchRowFlow.QueryWidthFor(Chrome, SearchWidth, 24, CancelWidth, 450));
        Assert.Equal(QueryWidth(450), HexSearchRowFlow.QueryWidthFor(Chrome, SearchWidth, 90, CancelWidth, 450));

        (double Width, double Height)[] empty = [(202, 30), (SearchWidth, 28), (24, 16), (CancelWidth, 28)];
        Assert.Equal(HexSearchRowFlow.Arrange(Parts(143), 450), HexSearchRowFlow.Arrange(empty, 450));
    }

    /// <summary>
    ///     Catches an unbounded measure (a host that sizes the view to its content, NaN) wrapping or shrinking.
    /// </summary>
    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void AnUnboundedBarKeepsOneLineAtBmtsWidth(double bar)
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 279, 30),
            (279, 0, 78, 30),
            (357, 0, 96, 30),
            (453, 0, 74, 30)
        ];

        Assert.Equal(HexSearchRowFlow.QueryWidth, QueryWidth(bar));
        Assert.Equal(expected, HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.QueryWidth), bar));
        Assert.Equal((FullWidth, 30d), HexSearchRowFlow.Measure(Parts(HexSearchRowFlow.QueryWidth), bar));
    }

    /// <summary>
    ///     Catches a row arranged at its rounded measured width wrapping the line it measured as one, and a width short
    ///     by more than the tolerance kept on one line.
    /// </summary>
    [Fact]
    public void RoundingWithinHalfAPixelKeepsOneLine()
    {
        var parts = Parts(HexSearchRowFlow.QueryWidth);

        Assert.All(HexSearchRowFlow.Arrange(parts, FullWidth - (HexSearchRowFlow.FitTolerance - 0.1)),
            slot => Assert.Equal(0d, slot.Top));
        Assert.Equal(36d, HexSearchRowFlow.Arrange(parts, FullWidth - (HexSearchRowFlow.FitTolerance + 0.1))[2].Top);
    }

    /// <summary>
    ///     Catches a wide bar whose progress bar moved away from the count, where BMT's grid put it (in the count's
    ///     column on the options line), and options wider than the field and Search that the progress bar covers.
    /// </summary>
    [Fact]
    public void TheProgressBarSitsUnderTheCount()
    {
        var wide = HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.QueryWidth), 800);
        var narrower = HexSearchRowFlow.Arrange(Parts(143), 450);

        Assert.Equal(357d, HexSearchRowFlow.ProgressLeft(wide, OptionsWidth));
        Assert.Equal(280d, HexSearchRowFlow.ProgressLeft(narrower, OptionsWidth));
        Assert.Equal(400d, HexSearchRowFlow.ProgressLeft(wide, 400));
    }

    /// <summary>
    ///     Catches a wrapped row's progress bar placed under the count on its own line, where the options already are:
    ///     it follows the options instead.
    /// </summary>
    [Fact]
    public void AWrappedRowsProgressBarFollowsTheOptions()
    {
        var wrapped = HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.OneLineQueryWidth), 400);

        Assert.Equal(OptionsWidth, HexSearchRowFlow.ProgressLeft(wrapped, OptionsWidth));
    }

    /// <summary>Catches a row that is not the bar's four parts, or a size the rule cannot lay out, accepted.</summary>
    [Fact]
    public void BadArgumentsAreRefused()
    {
        (double Width, double Height)[] three = [(279, 30), (SearchWidth, 28), (CountWidth, 16)];
        (double Width, double Height)[] negative = [(279, 30), (-1, 28), (CountWidth, 16), (CancelWidth, 28)];
        (double Width, double Height)[] unknown = [(279, 30), (SearchWidth, double.NaN), (CountWidth, 16), (74, 28)];

        Assert.Throws<ArgumentNullException>(() => HexSearchRowFlow.Arrange(null!, 400));
        Assert.Throws<ArgumentNullException>(() => HexSearchRowFlow.Measure(null!, 400));
        Assert.Throws<ArgumentException>(() => HexSearchRowFlow.Arrange(three, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSearchRowFlow.Arrange(negative, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSearchRowFlow.Measure(unknown, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexSearchRowFlow.QueryWidthFor(-1, SearchWidth, CountWidth, CancelWidth, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexSearchRowFlow.QueryWidthFor(Chrome, double.NaN, CountWidth, CancelWidth, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexSearchRowFlow.QueryWidthFor(Chrome, SearchWidth, double.PositiveInfinity, CancelWidth, 400));
        var slots = HexSearchRowFlow.Arrange(Parts(HexSearchRowFlow.QueryWidth), 800);
        Assert.Throws<ArgumentNullException>(() => HexSearchRowFlow.ProgressLeft(null!, OptionsWidth));
        Assert.Throws<ArgumentException>(() => HexSearchRowFlow.ProgressLeft(slots.Take(3).ToList(), OptionsWidth));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSearchRowFlow.ProgressLeft(slots, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSearchRowFlow.ProgressLeft(slots, double.NaN));
    }

    /// <summary>The box's width for a bar width, with the bar's own parts.</summary>
    private static double QueryWidth(double bar) =>
        HexSearchRowFlow.QueryWidthFor(Chrome, SearchWidth, CountWidth, CancelWidth, bar);

    /// <summary>The four parts with the field at a box width.</summary>
    private static (double Width, double Height)[] Parts(double queryWidth) =>
        [(Chrome + queryWidth, 30), (SearchWidth, 28), (CountWidth, 16), (CancelWidth, 28)];
}
