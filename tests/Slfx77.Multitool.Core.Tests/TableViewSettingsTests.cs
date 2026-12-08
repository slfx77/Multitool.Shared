// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks a table's kept view: BMT's sort spelling, forgiving reads and the store round trip.</summary>
public sealed class TableViewSettingsTests : IDisposable
{
    private const string Key = "Assets.Images";

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "multitool-table-view-" + Guid.NewGuid().ToString("N"));

    /// <summary>Removes only the unique directory owned by this test instance.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>
    ///     The sort uses BMT's key and spelling, so the key <c>Assets.Images</c> reads the sort BMT stored; no sort
    ///     removes the setting, as BMT's does.
    /// </summary>
    [Fact]
    public void SortReadsAndWritesBmtsDetailsSort()
    {
        var values = new Dictionary<string, string> { ["Browser.Assets.Images.Sort"] = "size:descending" };

        var view = TableViewSettings.Parse(values, Key);

        Assert.Equal(new TableSort("size", false), view.Sort);
        Assert.Equal("size:descending", view.Format(TableViewSettings.SortName));
        Assert.Equal("name:ascending", view.WithSort(new TableSort("name", true)).Format(TableViewSettings.SortName));
        Assert.Null(view.WithSort(TableSort.None).Format(TableViewSettings.SortName));
        Assert.Same(view, view.WithSort(new TableSort("size", false)));
        Assert.Equal("Browser.Assets.Images.Sort", TableViewSettings.SettingKey(Key, TableViewSettings.SortName));
    }

    /// <summary>Only the exact spellings read back as a sort; anything else is the source order, as in BMT.</summary>
    [Theory]
    [InlineData("size")]
    [InlineData(":ascending")]
    [InlineData("size:up")]
    [InlineData("size:Ascending")]
    [InlineData("bad id:ascending")]
    [InlineData("")]
    public void MalformedSortReadsAsNone(string stored)
    {
        var values = new Dictionary<string, string> { ["Browser.Assets.Images.Sort"] = stored };

        Assert.Equal(TableSort.None, TableViewSettings.Parse(values, Key).Sort);
    }

    /// <summary>
    ///     Widths read entry by entry, skipping a malformed, repeated or non-positive entry and clamping a huge one,
    ///     and are written in the invariant culture in identity order whatever the current culture.
    /// </summary>
    [Fact]
    public void WidthsSkipBadEntriesAndUseTheInvariantCulture()
    {
        var values = new Dictionary<string, string>
        {
            ["Browser.Assets.Images.ColumnWidths"] = "name=180.5;size=88;bad=x;=5;neg=-3;nan=NaN;huge=99999;size=50;;"
        };
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var view = TableViewSettings.Parse(values, Key);

            Assert.Equal(3, view.ColumnWidths.Count);
            Assert.Equal(180.5, view.ColumnWidths["name"]);
            Assert.Equal(88d, view.ColumnWidths["size"]);
            Assert.Equal(TableViewSettings.MaxColumnWidth, view.ColumnWidths["huge"]);
            Assert.Equal("huge=4096;name=180.5;size=88", view.Format(TableViewSettings.ColumnWidthsName));
            Assert.Equal("name=180.5;size=88",
                view.WithColumnWidth("huge", null).Format(TableViewSettings.ColumnWidthsName));
            Assert.Same(view, view.WithColumnWidth("size", 88d));
            Assert.Null(TableViewSettings.Default.Format(TableViewSettings.ColumnWidthsName));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>Hidden columns read as a set of valid identities and write in ordinal order.</summary>
    [Fact]
    public void HiddenColumnsReadAsASet()
    {
        var values = new Dictionary<string, string>
        {
            ["Browser.Assets.Images.HiddenColumns"] = "type;;folder;bad id;type"
        };

        var view = TableViewSettings.Parse(values, Key);

        Assert.Equal(new[] { "folder", "type" }, view.HiddenColumns);
        Assert.True(view.IsHidden("type"));
        Assert.Equal("folder;type", view.Format(TableViewSettings.HiddenColumnsName));
        Assert.Equal("folder", view.WithColumnHidden("type", false).Format(TableViewSettings.HiddenColumnsName));
        Assert.Same(view, view.WithColumnHidden("folder", true));
        Assert.Null(TableViewSettings.Default.Format(TableViewSettings.HiddenColumnsName));
    }

    /// <summary>Keys and identities follow the browser identifier rule; what no setting can hold is rejected.</summary>
    [Fact]
    public void InvalidKeysIdentitiesAndWidthsAreRejected()
    {
        Assert.True(TableViewSettings.IsValidKey(Key));
        Assert.False(TableViewSettings.IsValidKey("Assets Images"));
        Assert.False(TableViewSettings.IsValidColumnId(null));
        Assert.Throws<ArgumentException>(() => TableViewSettings.SettingKey("bad key", TableViewSettings.SortName));
        Assert.Throws<ArgumentException>(() => TableViewSettings.Default.WithColumnWidth("bad id", 10));
        Assert.Throws<ArgumentException>(() => TableViewSettings.Default.WithColumnHidden("", true));
        Assert.Throws<ArgumentException>(() => TableViewSettings.Default.WithSort(new TableSort("a:b", true)));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableViewSettings.Default.WithColumnWidth("name", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableViewSettings.Default.WithColumnWidth("name", 0));
        Assert.Throws<ArgumentException>(() => TableViewSettings.Default.Format("ViewMode"));
    }

    /// <summary>
    ///     A view written through the workflow store reads back equal after reopening, beside the other settings, and
    ///     writing the default removes its three settings.
    /// </summary>
    [Fact]
    public void ViewRoundTripsThroughTheWorkflowStore()
    {
        var path = Path.Combine(_directory, "workflow.json");
        var store = new WorkflowSettingsStore(path);
        store.Set("Browser.Assets.Images.ViewMode", "list");
        var view = TableViewSettings.Default.WithSort(new TableSort("modified", false))
            .WithColumnWidth("name", 212).WithColumnWidth("size", 90.25).WithColumnHidden("source", true);
        foreach (var (name, value) in view.ToSettings(Key))
        {
            store.Set(name, value);
        }

        var reopened = TableViewSettings.Parse(new WorkflowSettingsStore(path).Load(), Key);
        Assert.Equal(view.Sort, reopened.Sort);
        Assert.Equal(view.ColumnWidths, reopened.ColumnWidths);
        Assert.Equal(view.HiddenColumns, reopened.HiddenColumns);
        Assert.Equal(TableSort.None, TableViewSettings.Parse(store.Load(), "Assets.Audio").Sort);

        foreach (var (name, value) in TableViewSettings.Default.ToSettings(Key))
        {
            store.Set(name, value);
        }

        var cleared = new WorkflowSettingsStore(path).Load();
        Assert.Equal(new[] { "Browser.Assets.Images.ViewMode" }, cleared.Keys);
    }
}
