// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks the sort menu's entries and that each entry chooses the sort the projection then applies.</summary>
public sealed class TableSortMenuTests
{
    /// <summary>
    ///     The menu offers the shown sortable columns in display order, then Ascending and Descending; a hidden column,
    ///     a column that does not sort and an icon column are left out, and the directions are disabled while nothing
    ///     is sorted.
    /// </summary>
    [Fact]
    public void UnsortedMenuOffersShownSortableColumnsAndDisabledDirections()
    {
        var choices = TableSortMenu.Choices(MenuColumns(), TableSort.None);

        Assert.Equal(new[] { "name", "size", null, null }, choices.Select(choice => choice.ColumnId));
        Assert.Equal(new[] { "Table.Name", "Table.Size", TableSortMenu.AscendingKey, TableSortMenu.DescendingKey },
            choices.Select(choice => choice.CaptionKey));
        Assert.Equal(new bool?[] { null, null, true, false }, choices.Select(choice => choice.Ascending));
        Assert.All(choices, choice => Assert.False(choice.IsChecked));
        Assert.Equal(new[] { true, true, false, false }, choices.Select(choice => choice.IsEnabled));
    }

    /// <summary>A list without a table offers its own columns under the same rules as a table.</summary>
    [Fact]
    public void PlainColumnsFollowTheTablesRules()
    {
        var choices = TableSortMenu.Choices([("name", "List.Name"), ("type", "List.Type")], new TableSort("type", false));

        Assert.Equal(new[] { "List.Name", "List.Type", TableSortMenu.AscendingKey, TableSortMenu.DescendingKey },
            choices.Select(choice => choice.CaptionKey));
        Assert.Equal(new[] { false, true, false, true }, choices.Select(choice => choice.IsChecked));
        Assert.Equal(new TableSort("name", false), TableSortMenu.Choose(choices[0], new TableSort("type", false)));
    }

    /// <summary>While a column is sorted descending, its entry and Descending are checked and both directions are enabled.</summary>
    [Fact]
    public void SortedMenuChecksTheColumnAndTheDirection()
    {
        var choices = TableSortMenu.Choices(MenuColumns(), new TableSort("size", false));

        Assert.Equal(new[] { false, true, false, true }, choices.Select(choice => choice.IsChecked));
        Assert.All(choices, choice => Assert.True(choice.IsEnabled));
    }

    /// <summary>
    ///     Choosing a column sorts ascending when nothing is sorted and keeps the direction otherwise; choosing a
    ///     direction keeps the column; the projection then orders the rows with unknown sizes last in both directions.
    /// </summary>
    [Fact]
    public void ChoicesMapToTheSortTheProjectionApplies()
    {
        var rows = new TableTestRows(new TableTestRow("a", 30L), new TableTestRow("b"), new TableTestRow("c", 10L),
            new TableTestRow("d", 20L));
        using var projection = new TableProjection<TableTestRow>(MenuColumns(), rows, new TableOptions());

        var size = TableSortMenu.Choices(projection.Columns, projection.EffectiveSort)[1];
        projection.SetSort(TableSortMenu.Choose(size, projection.EffectiveSort));
        Assert.Equal(new TableSort("size", true), projection.EffectiveSort);
        Assert.Equal(new[] { "c", "d", "a", "b" }, TableTestRows.Names(projection));

        var descending = TableSortMenu.Choices(projection.Columns, projection.EffectiveSort)[3];
        projection.SetSort(TableSortMenu.Choose(descending, projection.EffectiveSort));
        Assert.Equal(new TableSort("size", false), projection.EffectiveSort);
        Assert.Equal(new[] { "a", "d", "c", "b" }, TableTestRows.Names(projection));

        var name = TableSortMenu.Choices(projection.Columns, projection.EffectiveSort)[0];
        projection.SetSort(TableSortMenu.Choose(name, projection.EffectiveSort));
        Assert.Equal(new TableSort("name", false), projection.EffectiveSort);
        Assert.Equal(new[] { "d", "c", "b", "a" }, TableTestRows.Names(projection));
    }

    /// <summary>A direction chosen while nothing is sorted leaves the source order; an entry naming nothing is rejected.</summary>
    [Fact]
    public void DirectionWithoutASortedColumnChangesNothing()
    {
        var ascending = TableSortMenu.Choices(MenuColumns(), TableSort.None)[2];

        Assert.Equal(TableSort.None, TableSortMenu.Choose(ascending, TableSort.None));
        Assert.Throws<ArgumentException>(() =>
            TableSortMenu.Choose(new TableSortChoice(null, null, "Table.Name", false, true), TableSort.None));
    }

    /// <summary>
    ///     A name and a size column that sort, a hidden type column, a folder column that does not sort and an icon
    ///     column.
    /// </summary>
    /// <returns>The columns in display order.</returns>
    private static TableColumn<TableTestRow>[] MenuColumns() =>
    [
        new TableColumn<TableTestRow>("icon", "Table.Icon", TableColumnKind.Icon, row => row.Type),
        new TableColumn<TableTestRow>("name", "Table.Name", TableColumnKind.Text, row => row.Name),
        new TableColumn<TableTestRow>("type", "Table.Type", TableColumnKind.Text, row => row.Type) { Visible = false },
        new TableColumn<TableTestRow>("size", "Table.Size", TableColumnKind.Number, row => row.Size),
        new TableColumn<TableTestRow>("folder", "Table.Folder", TableColumnKind.Text, row => row.Identity)
        {
            Sortable = false
        }
    ];
}
