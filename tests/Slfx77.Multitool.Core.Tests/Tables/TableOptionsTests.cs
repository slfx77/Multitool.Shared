// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks the table options' defaults, that only defined values are taken, and the sort a table starts with.</summary>
public sealed class TableOptionsTests
{
    /// <summary>
    ///     A table starts as an unsorted flat list without checks or check-all, with one selectable row, shown as a list
    ///     on one page.
    /// </summary>
    [Fact]
    public void DefaultsAreAFlatOneRowSelectionListWithoutChecks()
    {
        var options = new TableOptions();

        Assert.Equal(TableCheckMode.None, options.Checks);
        Assert.Equal(TableCheckAll.None, options.CheckAll);
        Assert.Equal(TableExpansion.None, options.Expansion);
        Assert.Equal(TableSelection.One, options.Selection);
        Assert.Equal(TableSort.None, options.DefaultSort);
        Assert.Null(options.TieBreakColumnId);
        Assert.Null(options.SettingsKey);
        Assert.Equal(TableViews.List, options.Views);
        Assert.Equal(0, options.PageSize);
    }

    /// <summary>Thumbnails and a page size are kept; a negative page size and an undefined view are rejected.</summary>
    [Fact]
    public void ViewsAndPageSizeKeepTheirValues()
    {
        var options = new TableOptions { Views = TableViews.ListAndThumbnails, PageSize = 10 };

        Assert.Equal(TableViews.ListAndThumbnails, options.Views);
        Assert.Equal(10, options.PageSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { PageSize = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { Views = (TableViews)7 });
    }

    /// <summary>A default sort is kept and the projection starts in it; a sort naming a blank column is rejected.</summary>
    [Fact]
    public void DefaultSortIsKeptAndStartsTheProjection()
    {
        var options = new TableOptions { DefaultSort = new TableSort("name", false) };
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(),
            new TableTestRows(new TableTestRow("alpha"), new TableTestRow("zebra")), options);

        Assert.Equal(new TableSort("name", false), options.DefaultSort);
        Assert.Equal(new TableSort("name", false), projection.EffectiveSort);
        Assert.Equal(new[] { "zebra", "alpha" }, TableTestRows.Names(projection));
        Assert.Throws<ArgumentException>(() => new TableOptions { DefaultSort = new TableSort(" ", true) });
    }

    /// <summary>A list in sections and a settings key are kept; a key a setting name cannot hold is rejected.</summary>
    [Fact]
    public void SectionsAndSettingsKeyKeepTheirValues()
    {
        var options = new TableOptions { Expansion = TableExpansion.Groups, SettingsKey = "Assets.Images" };

        Assert.Equal(TableExpansion.Groups, options.Expansion);
        Assert.Equal("Assets.Images", options.SettingsKey);
        Assert.Throws<ArgumentException>(() => new TableOptions { SettingsKey = "Assets Images" });
        Assert.Throws<ArgumentException>(() => new TableOptions { SettingsKey = " " });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { Expansion = (TableExpansion)7 });
    }

    /// <summary>The check-all and selection options keep the values they are given.</summary>
    [Fact]
    public void CheckAllAndSelectionKeepTheirValues()
    {
        var options = new TableOptions
        {
            Checks = TableCheckMode.Rows,
            CheckAll = TableCheckAll.Header,
            Selection = TableSelection.None
        };

        Assert.Equal(TableCheckAll.Header, options.CheckAll);
        Assert.Equal(TableSelection.None, options.Selection);
    }

    /// <summary>A value outside an option's enumeration is rejected where it is set.</summary>
    [Fact]
    public void UndefinedValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { CheckAll = (TableCheckAll)7 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { Selection = (TableSelection)7 });
    }
}
