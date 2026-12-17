// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the hex scroll bar's arithmetic between long rows and the slider's double values, without XAML or a
///     window.
/// </summary>
public sealed class HexScrollRangeTests
{
    /// <summary>Catches a row count past int.MaxValue cut short, or a row the slider value cannot give back.</summary>
    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(3_000_000_000L)]
    [InlineData(HexScrollRange.ExactRows - 1)]
    [InlineData(HexScrollRange.ExactRows)]
    public void LongRowsRoundTripExactly(long row)
    {
        const long last = HexScrollRange.ExactRows;

        Assert.Equal(row, HexScrollRange.Maximum(row));
        Assert.Equal(row, HexScrollRange.RowFor(HexScrollRange.ValueFor(row, last), last));
    }

    /// <summary>
    ///     Catches a thumb between rows truncated instead of rounded, or a value outside the rows passed on.
    /// </summary>
    [Fact]
    public void ValuesRoundToTheNearestRowWithinRange()
    {
        Assert.Equal(2L, HexScrollRange.RowFor(2.4, 10));
        Assert.Equal(3L, HexScrollRange.RowFor(2.5, 10));
        Assert.Equal(0L, HexScrollRange.RowFor(-3, 10));
        Assert.Equal(0L, HexScrollRange.RowFor(double.NaN, 10));
        Assert.Equal(10L, HexScrollRange.RowFor(10.4, 10));
        Assert.Equal(10L, HexScrollRange.RowFor(double.PositiveInfinity, 10));
        Assert.Equal(0L, HexScrollRange.RowFor(5, 0));
    }

    /// <summary>Catches a row before the start or past the end sent to the slider, or a negative range taken.</summary>
    [Fact]
    public void ValuesStayWithinTheRows()
    {
        Assert.Equal(0d, HexScrollRange.ValueFor(-1, 10));
        Assert.Equal(10d, HexScrollRange.ValueFor(11, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexScrollRange.Maximum(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexScrollRange.ValueFor(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexScrollRange.RowFor(1, -1));
    }

    /// <summary>
    ///     Catches Page Up and Page Down on the focused slider stepping other than one screen, or not at all.
    /// </summary>
    [Fact]
    public void PageStepIsOneScreen()
    {
        Assert.Equal(25d, HexScrollRange.PageStep(25));
        Assert.Equal(1d, HexScrollRange.PageStep(0));
    }
}
