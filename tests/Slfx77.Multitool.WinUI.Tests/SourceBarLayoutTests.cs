// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class SourceBarLayoutTests
{
    [Theory]
    [InlineData(1280, 896)]
    [InlineData(853, 469)]
    [InlineData(564, 180)]
    [InlineData(563, 563)]
    [InlineData(390, 390)]
    [InlineData(210, 210)]
    public void SourceFieldReservesRoomOrTakesItsOwnLine(double width, double expected)
    {
        // Path, Open file, Open folder, refresh, load order, cancel.
        (double Width, double Height)[] items = [(2000, 28), (80, 30), (104, 30), (30, 30), (110, 30), (30, 30)];
        items[0].Width = WrappingRowSizing.LeadingWidth(items, width, 6, 180);
        Assert.Equal(expected, items[0].Width);
        var slots = HexLegendFlow.Arrange(items, width, 6, 4);
        Assert.Equal(expected == width ? 32 : 0, slots[1].Top);
        Assert.All(slots, slot => Assert.True(slot.Left + slot.Width <= width));
        Assert.Equal(width, HexLegendFlow.Measure(items, width, 6, 4).Width);
    }

    [Fact]
    public void CollapsingACommandReclaimsItsGapAndRestoresTheInlineRow()
    {
        (double Width, double Height)[] items = [(0, 28), (150, 30), (180, 30), (160, 30)];
        Assert.Equal(600, WrappingRowSizing.LeadingWidth(items, 600, 6, 180));
        items[1] = default;
        Assert.Equal(248, WrappingRowSizing.LeadingWidth(items, 600, 6, 180));
        Assert.Equal(180, WrappingRowSizing.LeadingWidth(items, double.PositiveInfinity, 6, 180));
    }

    [Fact]
    public void PlatformAndMetadataMoveBelowALongGameNameInReadingOrder()
    {
        (double Width, double Height)[] items = [(245, 18), (54, 22), (134, 18)];
        var slots = HexLegendFlow.Arrange(items, 280, 6, 4);
        Assert.Equal((0d, 22d, 54d, 22d), slots[1]);
        Assert.Equal((60d, 22d, 134d, 22d), slots[2]);
    }
}
