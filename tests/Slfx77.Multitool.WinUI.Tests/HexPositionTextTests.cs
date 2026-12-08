// SPDX-License-Identifier: 0BSD
// Owned BMT and AWE adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using System.Globalization;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the position line's values: shown offsets in hex as wide as the offset column and in the display culture's
///     decimal, and the source's own length, without XAML or a window.
/// </summary>
public sealed class HexPositionTextTests
{
    /// <summary>Catches BMT's range lost, or the length or decimal values formatted without group separators.</summary>
    [Fact]
    public void NarrowSourceShowsEightDigitsAndGroupedDecimals()
    {
        var layout = new HexRowLayout(10_000);

        var values = HexPositionText.Arguments(layout, 0x100, 0x1100, CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal(new object[] { "00000100", "00001100", "256", "4,352", "10,000" }, values);
    }

    /// <summary>
    ///     Catches the offset base left out of the shown range, or the hex width not following the column.
    /// </summary>
    [Fact]
    public void OffsetBaseShiftsTheRangeAndWidensTheHex()
    {
        var layout = new HexRowLayout(0x20, 0xFFFF_FFF0);

        var values = HexPositionText.Arguments(layout, 0x10, 0x20, CultureInfo.InvariantCulture);

        Assert.Equal("0000000100000000", values[0]);
        Assert.Equal("0000000100000010", values[1]);
        Assert.Equal("4,294,967,296", values[2]);
        Assert.Equal("32", values[4]);
    }

    /// <summary>Catches decimals formatted in a fixed culture rather than the window's.</summary>
    [Fact]
    public void DecimalsFollowTheDisplayCulture()
    {
        var layout = new HexRowLayout(4096);

        var values = HexPositionText.Arguments(layout, 0, 4096, CultureInfo.GetCultureInfo("de-DE"));

        Assert.Equal("4.096", values[3]);
        Assert.Equal("4.096", values[4]);
    }

    /// <summary>Catches an empty source refused, or a range outside the source accepted.</summary>
    [Fact]
    public void RangeMustLieInsideTheSource()
    {
        var empty = HexPositionText.Arguments(new HexRowLayout(0), 0, 0, CultureInfo.InvariantCulture);
        var layout = new HexRowLayout(16);

        Assert.Equal("0", empty[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexPositionText.Arguments(layout, -1, 0, CultureInfo.InvariantCulture));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexPositionText.Arguments(layout, 8, 4, CultureInfo.InvariantCulture));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexPositionText.Arguments(layout, 0, 17, CultureInfo.InvariantCulture));
    }
}
