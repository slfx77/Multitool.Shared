// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the asset tree's second status line, worded as BMT's asset tree words it.</summary>
public sealed class BrowserTreeStatusTests
{
    /// <summary>One file is worded on its own, any other count as a number of files.</summary>
    [Fact]
    public void LineCountsTheSourcesFiles()
    {
        var catalog = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("1 file", BrowserTreeStatus.Line(catalog, 1, 1));
        Assert.Equal("0 files", BrowserTreeStatus.Line(catalog, 0, 0));
        Assert.Equal("1,234 files", BrowserTreeStatus.Line(catalog, 1234, 1234));
    }

    /// <summary>While the filter hides files the line reads shown of total, even for one shown file.</summary>
    [Fact]
    public void LineReadsShownOfTotalWhileTheFilterHidesFiles()
    {
        var catalog = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("3 of 1,234 files match the type filter", BrowserTreeStatus.Line(catalog, 1234, 3));
        Assert.Equal("1 of 2 files match the type filter", BrowserTreeStatus.Line(catalog, 2, 1));
    }

    /// <summary>Before a source is bound the line says so; a negative count is refused.</summary>
    [Fact]
    public void NoSourceLineAndNegativeCounts()
    {
        var catalog = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("No source opened.", BrowserTreeStatus.NoSource(catalog));
        Assert.Throws<ArgumentOutOfRangeException>(() => BrowserTreeStatus.Line(catalog, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BrowserTreeStatus.Line(catalog, 1, -1));
    }
}
