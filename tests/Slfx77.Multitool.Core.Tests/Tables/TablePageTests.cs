// SPDX-License-Identifier: 0BSD

using System.Collections.Specialized;
using System.Globalization;
using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks page arithmetic in NMT's hash-candidate rules and the page view that follows a projection.</summary>
public sealed class TablePageTests
{
    /// <summary>
    ///     47 rows in pages of ten make five pages: the first shows rows 1 to 10 and can only move on, the last shows rows
    ///     41 to 47 and can only move back, and a move past either end keeps the page.
    /// </summary>
    [Fact]
    public void PagesOfTenOverFortySevenRows()
    {
        var first = new TablePage(0, 10, 47);

        Assert.Equal(5, first.PageCount);
        Assert.Equal((0, 10, 10), (first.First, first.Count, first.End));
        Assert.False(first.CanMovePrevious);
        Assert.True(first.CanMoveNext);
        Assert.Same(first, first.Previous());

        var last = first.Next().Next().Next().Next();
        Assert.Equal(4, last.Index);
        Assert.Equal((40, 7, 47), (last.First, last.Count, last.End));
        Assert.True(last.CanMovePrevious);
        Assert.False(last.CanMoveNext);
        Assert.Same(last, last.Next());
        Assert.Equal(first, last.FirstPage());
    }

    /// <summary>
    ///     With an exact multiple of the page size the last page is full and Next stops there (NMT: the page's first row
    ///     plus the size must be less than the rows); with no rows there is no page and no move.
    /// </summary>
    [Fact]
    public void ExactMultipleAndNoRows()
    {
        var second = new TablePage(1, 10, 20);
        Assert.Equal(2, second.PageCount);
        Assert.Equal(10, second.Count);
        Assert.False(second.CanMoveNext);

        var empty = new TablePage(0, 10, 0);
        Assert.Equal((0, 0, 0, 0), (empty.PageCount, empty.First, empty.Count, empty.End));
        Assert.False(empty.CanMovePrevious);
        Assert.False(empty.CanMoveNext);
    }

    /// <summary>
    ///     An index past the rows is clamped to the last page, also when fewer rows remain; the same rows return the same
    ///     page; a page size below one, a negative index and a negative number of rows are rejected.
    /// </summary>
    [Fact]
    public void IndexIsClampedAndArgumentsAreChecked()
    {
        Assert.Equal(2, new TablePage(9, 10, 25).Index);

        var fourth = new TablePage(3, 10, 40);
        Assert.Equal(1, fourth.WithTotal(12).Index);
        Assert.Equal(0, fourth.WithTotal(0).Index);
        Assert.Same(fourth, fourth.WithTotal(40));

        Assert.Throws<ArgumentOutOfRangeException>(() => new TablePage(0, 0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TablePage(-1, 10, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TablePage(0, 10, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { PageSize = -1 });
    }

    /// <summary>
    ///     The page view shows the projection's rows ten at a time in display order, moves with one reset each, follows a
    ///     sort, and moves back to the last page a narrowing filter still reaches.
    /// </summary>
    [Fact]
    public void PageViewFollowsTheProjection()
    {
        var rows = NumberedRows(23);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());
        using var pages = new TablePageView<TableTestRow>(projection, rows, 10);
        var resets = 0;
        pages.CollectionChanged += (_, args) =>
        {
            Assert.Equal(NotifyCollectionChangedAction.Reset, args.Action);
            resets++;
        };

        Assert.Equal(10, pages.Count);
        Assert.Equal("row 01", Name(pages, 0));
        Assert.False(pages.MovePrevious());
        Assert.True(pages.MoveNext());
        Assert.True(pages.MoveNext());
        Assert.Equal(2, resets);
        Assert.Equal((3, 3), (pages.Count, pages.Page.Index + 1));
        Assert.Equal(new[] { "row 21", "row 22", "row 23" }, Names(pages));
        Assert.False(pages.MoveNext());

        projection.SetSort(new TableSort("name", false));
        Assert.Equal(new[] { "row 03", "row 02", "row 01" }, Names(pages));

        projection.SetPredicate(row => string.CompareOrdinal(row.Name, "row 15") <= 0);
        Assert.Equal((1, 15), (pages.Page.Index, pages.Page.Total));
        Assert.Equal("row 05", Name(pages, 0));
        Assert.Equal(5, pages.Count);
        Assert.Contains(projection.RowAt(10), pages.Cast<TableRow<TableTestRow>>());
    }

    /// <summary>New rows from the application start again at the first page; after disposal the page stops following.</summary>
    [Fact]
    public void NewRowsStartAtTheFirstPageUntilDisposed()
    {
        var rows = NumberedRows(30);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());
        using var pages = new TablePageView<TableTestRow>(projection, rows, 10);
        Assert.True(pages.MoveNext());
        Assert.True(pages.MoveNext());
        var changes = 0;
        pages.PageChanged += (_, _) => changes++;

        rows.Roots = NumberedRows(25).Roots;
        rows.RaiseRowsChanged();
        Assert.Equal(0, pages.Page.Index);
        Assert.Equal(25, pages.Page.Total);
        Assert.Equal("row 01", Name(pages, 0));
        Assert.True(changes >= 1);

        pages.Dispose();
        var after = changes;
        projection.SetSearch("row 2");
        Assert.Equal(after, changes);
        Assert.Throws<ObjectDisposedException>(() => pages.MoveNext());
    }

    /// <summary>Rows named "row 01" up to the given count, in source order.</summary>
    /// <param name="count">The number of rows.</param>
    /// <returns>The rows adapter.</returns>
    private static TableTestRows NumberedRows(int count) =>
        new(Enumerable.Range(1, count)
            .Select(number => new TableTestRow("row " + number.ToString("00", CultureInfo.InvariantCulture)))
            .ToArray());

    /// <summary>The name of the row at an index of the page.</summary>
    /// <param name="pages">The page.</param>
    /// <param name="index">An index within the page.</param>
    private static string Name(TablePageView<TableTestRow> pages, int index) =>
        ((TableRow<TableTestRow>)pages[index]!).Item.Name;

    /// <summary>The names of the page's rows in order.</summary>
    /// <param name="pages">The page.</param>
    private static string[] Names(TablePageView<TableTestRow> pages) =>
        pages.Cast<TableRow<TableTestRow>>().Select(row => row.Item.Name).ToArray();
}
