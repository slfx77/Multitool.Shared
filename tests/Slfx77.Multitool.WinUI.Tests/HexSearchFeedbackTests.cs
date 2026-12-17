// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using System.Globalization;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the search bar's result line (BMT's "N of M", the capped plus, No results and Invalid hex) and its
///     progress, without XAML or a window.
/// </summary>
public sealed class HexSearchFeedbackTests
{
    /// <summary>Catches a capped count shown without its plus, or a complete count shown with one.</summary>
    [Fact]
    public void CappedCountsUseThePlusKey()
    {
        Assert.Equal("HexView.ResultsCapped", HexSearchFeedback.ResultKey(true));
        Assert.Equal("HexView.Results", HexSearchFeedback.ResultKey(false));
        Assert.Equal("HexView.NoResults", HexSearchFeedback.NoResultsKey);
        Assert.Equal("HexView.InvalidHex", HexSearchFeedback.InvalidHexKey);
    }

    /// <summary>
    ///     Catches the number and the count swapped, or printed without the display culture's group separator.
    /// </summary>
    [Fact]
    public void ValuesAreGroupedInTheDisplayCulture()
    {
        Assert.Equal(new object[] { "1,234", "10,000" },
            HexSearchFeedback.ResultArguments(1234, 10_000, CultureInfo.GetCultureInfo("en-US")));
        Assert.Equal(new object[] { "1.234", "10.000" },
            HexSearchFeedback.ResultArguments(1234, 10_000, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal(new object[] { "1", "1" }, HexSearchFeedback.ResultArguments(1, 1, CultureInfo.InvariantCulture));
    }

    /// <summary>Catches a match number of zero, or one past the count, shown instead of refused.</summary>
    [Fact]
    public void ImpossibleResultsAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexSearchFeedback.ResultArguments(0, 5, CultureInfo.InvariantCulture));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HexSearchFeedback.ResultArguments(6, 5, CultureInfo.InvariantCulture));
        Assert.Throws<ArgumentNullException>(() => HexSearchFeedback.ResultArguments(1, 5, null!));
    }

    /// <summary>Catches progress past 100 at the source's end, or a division by an empty source's length.</summary>
    [Theory]
    [InlineData(0L, 200L, 0d)]
    [InlineData(50L, 200L, 25d)]
    [InlineData(200L, 200L, 100d)]
    [InlineData(300L, 200L, 100d)]
    [InlineData(5L, 0L, 0d)]
    public void ProgressIsAPercentOfTheSource(long offset, long length, double expected)
    {
        Assert.Equal(expected, HexSearchFeedback.ProgressPercent(offset, length));
    }

    /// <summary>Catches a negative offset or length turned into a negative bar.</summary>
    [Fact]
    public void NegativeProgressIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSearchFeedback.ProgressPercent(-1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => HexSearchFeedback.ProgressPercent(0, -1));
    }
}
