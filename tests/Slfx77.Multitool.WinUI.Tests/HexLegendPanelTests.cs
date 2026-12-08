// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the legend panel's wrapping rule (HexLegendFlow), which replaces BMT's toolkit WrapPanel with 12 px between
///     items and 4 px between rows, without XAML or a window.
/// </summary>
public sealed class HexLegendPanelTests
{
    private const double Across = 12;
    private const double Down = 4;

    private static readonly (double Width, double Height)[] ThreeEntries = [(40, 16), (60, 16), (30, 16)];

    /// <summary>Catches a legend that wraps with room to spare, or a gap missing or doubled between items.</summary>
    [Fact]
    public void WidePaneKeepsOneRowWithGaps()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 40, 16),
            (52, 0, 60, 16),
            (124, 0, 30, 16)
        ];

        Assert.Equal(expected, HexLegendFlow.Arrange(ThreeEntries, 1000, Across, Down));
        Assert.Equal((154d, 16d), HexLegendFlow.Measure(ThreeEntries, 1000, Across, Down));
    }

    /// <summary>Catches an item that passes the pane's edge instead of starting a row, or a row gap left out.</summary>
    [Fact]
    public void NarrowPaneWrapsBelowWithRowGap()
    {
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 40, 16),
            (52, 0, 60, 16),
            (0, 20, 30, 16)
        ];

        Assert.Equal(expected, HexLegendFlow.Arrange(ThreeEntries, 120, Across, Down));
        Assert.Equal((112d, 36d), HexLegendFlow.Measure(ThreeEntries, 120, Across, Down));
    }

    /// <summary>Catches an unbounded measure (a horizontal scroller, a NaN width) wrapping at zero.</summary>
    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void UnboundedWidthKeepsOneRow(double availableWidth)
    {
        Assert.Equal((154d, 16d), HexLegendFlow.Measure(ThreeEntries, availableWidth, Across, Down));
        Assert.All(HexLegendFlow.Arrange(ThreeEntries, availableWidth, Across, Down),
            slot => Assert.Equal(0d, slot.Top));
    }

    /// <summary>Catches an item wider than the pane dropped, shrunk, or sharing its row with a neighbor.</summary>
    [Fact]
    public void ItemWiderThanThePaneTakesItsOwnRow()
    {
        (double Width, double Height)[] items = [(30, 16), (200, 16), (30, 16)];
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 30, 16),
            (0, 20, 200, 16),
            (0, 40, 30, 16)
        ];

        Assert.Equal(expected, HexLegendFlow.Arrange(items, 100, Across, Down));
        Assert.Equal((200d, 56d), HexLegendFlow.Measure(items, 100, Across, Down));
    }

    /// <summary>Catches a row shorter than its tallest item, or items of one row given different heights.</summary>
    [Fact]
    public void TallestItemSetsTheRowHeight()
    {
        (double Width, double Height)[] items = [(40, 16), (40, 24), (40, 16)];
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 40, 24),
            (52, 0, 40, 24),
            (0, 28, 40, 16)
        ];

        Assert.Equal(expected, HexLegendFlow.Arrange(items, 100, Across, Down));
        Assert.Equal((92d, 44d), HexLegendFlow.Measure(items, 100, Across, Down));
    }

    /// <summary>Catches a collapsed item taking a gap or a slot, so the items after it move right.</summary>
    [Fact]
    public void EmptyItemTakesNoPlaceAndNoGap()
    {
        (double Width, double Height)[] items = [(40, 16), (0, 0), (60, 16)];
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 40, 16),
            (0, 0, 0, 0),
            (52, 0, 60, 16)
        ];

        Assert.Equal(expected, HexLegendFlow.Arrange(items, 1000, Across, Down));
        Assert.Equal((112d, 16d), HexLegendFlow.Measure(items, 1000, Across, Down));
    }

    /// <summary>
    ///     Catches a pane arranged at its rounded measured width wrapping rows it measured as one, and a width short by
    ///     more than the tolerance kept on one row.
    /// </summary>
    [Fact]
    public void RoundingWithinHalfAPixelKeepsTheRows()
    {
        Assert.Equal(HexLegendFlow.Arrange(ThreeEntries, 120, Across, Down),
            HexLegendFlow.Arrange(ThreeEntries, 112 - (HexLegendFlow.FitTolerance - 0.1), Across, Down));

        (double Left, double Top, double Width, double Height)[] wrapped =
        [
            (0, 0, 40, 16),
            (0, 20, 60, 16),
            (72, 20, 30, 16)
        ];

        Assert.Equal(wrapped, HexLegendFlow.Arrange(ThreeEntries, 112 - (HexLegendFlow.FitTolerance + 0.1), Across,
            Down));
    }

    /// <summary>Catches a negative width (a pane squeezed past zero) hiding items instead of stacking them.</summary>
    [Fact]
    public void NegativeWidthStacksEveryItem()
    {
        (double Width, double Height)[] items = [(40, 16), (60, 16)];
        (double Left, double Top, double Width, double Height)[] expected =
        [
            (0, 0, 40, 16),
            (0, 20, 60, 16)
        ];

        Assert.Equal(expected, HexLegendFlow.Arrange(items, -10, Across, Down));
    }

    /// <summary>Catches an empty legend (a source without regions) measuring a row gap or a stray height.</summary>
    [Fact]
    public void NoItemsMeasureNothing()
    {
        Assert.Equal((0d, 0d), HexLegendFlow.Measure([], 100, Across, Down));
        Assert.Empty(HexLegendFlow.Arrange([], 100, Across, Down));
        Assert.Equal((0d, 0d), HexLegendFlow.Measure([(0, 0), (0, 0)], 100, Across, Down));
    }

    /// <summary>Catches a spacing the rule cannot lay out accepted, or a null item list read.</summary>
    [Fact]
    public void BadArgumentsAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HexLegendFlow.Arrange(ThreeEntries, 100, -1, Down));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexLegendFlow.Arrange(ThreeEntries, 100, Across, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexLegendFlow.Measure(ThreeEntries, 100, double.PositiveInfinity, Down));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexLegendFlow.RequireSpacing(-0.5, "spacing"));
        Assert.Throws<ArgumentNullException>(() => HexLegendFlow.Arrange(null!, 100, Across, Down));
        Assert.Throws<ArgumentNullException>(() => HexLegendFlow.Measure(null!, 100, Across, Down));
        HexLegendFlow.RequireSpacing(0, "spacing");
    }
}
