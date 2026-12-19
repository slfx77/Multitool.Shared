// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Records;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Checks the arithmetic and wording of the cap on the rows drawn under one expandable record row.</summary>
public sealed class RecordChildCapTests
{
    /// <summary>Lists up to the cap are drawn whole; longer lists are cut at exactly 1,000 rows.</summary>
    /// <param name="total">The number of children the row has.</param>
    /// <param name="rendered">The number of child rows drawn.</param>
    /// <param name="remaining">The number of children the final row accounts for.</param>
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(999, 999, 0)]
    [InlineData(1000, 1000, 0)]
    [InlineData(1001, 1000, 1)]
    [InlineData(2500, 1000, 1500)]
    [InlineData(int.MaxValue, 1000, int.MaxValue - 1000)]
    public void TheFirstThousandChildrenAreDrawn(int total, int rendered, int remaining)
    {
        Assert.Equal(rendered, RecordChildCap.Rendered(total));
        Assert.Equal(remaining, RecordChildCap.Remaining(total));
        Assert.Equal(total, RecordChildCap.Rendered(total) + RecordChildCap.Remaining(total));
    }

    /// <summary>The cap is the stated 1,000 rows.</summary>
    [Fact]
    public void TheCapIsOneThousandRows()
    {
        Assert.Equal(1000, RecordChildCap.MaximumRendered);
    }

    /// <summary>A negative child count is a caller error for every calculation, not a silently empty list.</summary>
    [Fact]
    public void NegativeTotalsAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RecordChildCap.Rendered(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RecordChildCap.Remaining(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RecordChildCap.Describe(new TemplateCatalog("{0} {1}", CultureInfo.InvariantCulture), -1));
    }

    /// <summary>The final row reads Shared's catalog key, with the rows not drawn as {0} and the rows drawn as {1}.</summary>
    [Fact]
    public void TheFinalRowReadsTheCatalogKeyWithRemainingThenRendered()
    {
        var catalog = new TemplateCatalog("left {0:N0}, shown {1:N0}", CultureInfo.InvariantCulture);

        Assert.Equal("left 1,500, shown 1,000", RecordChildCap.Describe(catalog, 2500));
        Assert.Equal([RecordChildCap.MoreRowsKey], catalog.Keys);
        Assert.Equal("Records.MoreRows", RecordChildCap.MoreRowsKey);
    }

    /// <summary>Each page draws up to the cap more, and the final row counts what is still left.</summary>
    [Theory]
    [InlineData(2500, 1000, 1000, "left 1,500, shown 1,000")]
    [InlineData(2500, 2000, 500, "left 500, shown 2,000")]
    [InlineData(1001, 1000, 1, "left 1, shown 1,000")]
    public void EveryPageDrawsUpToTheCapMore(int total, int shown, int next, string text)
    {
        var catalog = new TemplateCatalog("left {0:N0}, shown {1:N0}", CultureInfo.InvariantCulture);

        Assert.Equal(next, RecordChildCap.NextPage(total, shown));
        Assert.Equal(text, RecordChildCap.Describe(catalog, total, shown));
    }

    /// <summary>A page past the end, or a negative count, is a caller error.</summary>
    [Fact]
    public void PagesPastTheEndAreRefused()
    {
        var catalog = new TemplateCatalog("{0} {1}", CultureInfo.InvariantCulture);

        Assert.Throws<ArgumentOutOfRangeException>(() => RecordChildCap.NextPage(10, 11));
        Assert.Throws<ArgumentOutOfRangeException>(() => RecordChildCap.NextPage(10, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RecordChildCap.Describe(catalog, 10, 11));
        Assert.Equal(0, RecordChildCap.NextPage(10, 10));
    }

    /// <summary>The new texts are Shared's catalog keys, and a list gets its filter from 100 rows.</summary>
    [Fact]
    public void TheKeysAndTheFilterThresholdAreStated()
    {
        Assert.Equal("Records.ShowMoreRows", RecordChildCap.ShowMoreKey);
        Assert.Equal("Records.FilterRows", RecordChildCap.FilterKey);
        Assert.Equal("Records.NoRowsMatch", RecordChildCap.NoMatchKey);
        Assert.Equal(100, RecordChildCap.FilterFrom);
    }

    /// <summary>The numbers take the catalog's culture, which is the display language's.</summary>
    [Fact]
    public void TheNumbersTakeTheCatalogsCulture()
    {
        var swiss = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        swiss.NumberFormat.NumberGroupSeparator = "'";

        Assert.Equal("left 1'500, shown 1'000",
            RecordChildCap.Describe(new TemplateCatalog("left {0:N0}, shown {1:N0}", swiss), 2500));
    }

    /// <summary>A catalog that formats every key with one template, and records the keys it was asked for.</summary>
    /// <param name="template">The composite format returned for every key.</param>
    /// <param name="culture">The culture that formats the arguments.</param>
    private sealed class TemplateCatalog(string template, CultureInfo culture) : IStringCatalog
    {
        /// <summary>Gets the keys asked for, in order.</summary>
        public List<string> Keys { get; } = [];

        /// <inheritdoc />
        public CultureInfo Culture => culture;

        /// <inheritdoc />
        public string GetString(string key)
        {
            Keys.Add(key);
            return template;
        }

        /// <inheritdoc />
        public string Format(string key, params object?[] arguments)
        {
            Keys.Add(key);
            return string.Format(culture, template, arguments);
        }
    }
}
