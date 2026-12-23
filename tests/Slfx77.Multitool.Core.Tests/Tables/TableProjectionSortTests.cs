// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks the table sort: unknown values last in both directions, numbers as numbers, children under parents.</summary>
public sealed class TableProjectionSortTests
{
    /// <summary>
    ///     A null value and blank text in a number column are unknown: they follow every known value ascending AND
    ///     descending, keeping their source order, as BMT's Details sort does.
    /// </summary>
    [Fact]
    public void UnknownValuesSortLastInBothDirections()
    {
        var rows = new TableTestRows(new TableTestRow("a", 30L), new TableTestRow("b"), new TableTestRow("c", 10L),
            new TableTestRow("d", " "), new TableTestRow("e", 20L));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());
        Assert.Equal(new[] { "a", "b", "c", "d", "e" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("size", true));
        Assert.Equal(new[] { "c", "e", "a", "b", "d" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("size", false));
        Assert.Equal(new[] { "a", "e", "c", "b", "d" }, TableTestRows.Names(projection));

        Assert.Equal(new TableSort("size", true), projection.ToggleSort("size"));
        Assert.Equal(new[] { "c", "e", "a", "b", "d" }, TableTestRows.Names(projection));
    }

    /// <summary>
    ///     Numbers shown as text compare by value, including signs, decimals and group separators that natural text
    ///     order gets wrong, and numbers of different types compare with them.
    /// </summary>
    [Fact]
    public void NumbersShownAsTextSortByValue()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var rows = new TableTestRows(new TableTestRow("thousand", "1,000"), new TableTestRow("minus-ten", "-10"),
                new TableTestRow("one-and-a-half", "1.5"), new TableTestRow("two", 2),
                new TableTestRow("minus-five", "-5"), new TableTestRow("hundred", 100L),
                new TableTestRow("one-and-a-quarter", "1.25"));
            using var projection =
                new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());

            projection.SetSort(new TableSort("size", true));
            Assert.Equal(
                new[] { "minus-ten", "minus-five", "one-and-a-quarter", "one-and-a-half", "two", "hundred", "thousand" },
                TableTestRows.Names(projection));

            projection.SetSort(new TableSort("size", false));
            Assert.Equal(
                new[] { "thousand", "hundred", "two", "one-and-a-half", "one-and-a-quarter", "minus-five", "minus-ten" },
                TableTestRows.Names(projection));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>
    ///     A number column whose values mix numbers and words, as the Records page's Level holds fixed levels beside
    ///     BMT's player-relative words, such as 0.75 times the player's level: the fixed levels sort by value, the
    ///     relative ones stay words (never read as their multiplier) and sort after them by their decimals' values, and
    ///     blanks stay last in both directions.
    /// </summary>
    [Fact]
    public void MixedFixedAndPlayerRelativeLevelsSortApart()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var rows = new TableTestRows(new TableTestRow("fixed-20", "20"), new TableTestRow("half", "\u00D70.5 player"),
                new TableTestRow("blank", ""), new TableTestRow("fixed-5", "5"),
                new TableTestRow("one-and-a-quarter", "\u00D71.25 player"), new TableTestRow("quarter", "\u00D70.25 player"),
                new TableTestRow("fixed-1", "1"), new TableTestRow("one-and-a-half", "\u00D71.5 player"),
                new TableTestRow("same", "\u00D71 player"), new TableTestRow("fixed-10", "10"));
            using var projection =
                new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());

            projection.SetSort(new TableSort("size", true));
            Assert.Equal(
                new[]
                {
                    "fixed-1", "fixed-5", "fixed-10", "fixed-20", "quarter", "half", "same", "one-and-a-quarter",
                    "one-and-a-half", "blank"
                },
                TableTestRows.Names(projection));

            projection.SetSort(new TableSort("size", false));
            Assert.Equal(
                new[]
                {
                    "one-and-a-half", "one-and-a-quarter", "same", "half", "quarter", "fixed-20", "fixed-10", "fixed-5",
                    "fixed-1", "blank"
                },
                TableTestRows.Names(projection));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>Each sibling list sorts on its own, so children stay directly under their parent in both directions.</summary>
    [Fact]
    public async Task ChildrenFollowTheirParentUnderSort()
    {
        var a = new TableTestRow("a", 2L).With(new TableTestRow("a1", 5L), new TableTestRow("a2", 1L));
        var b = new TableTestRow("b", 1L).With(new TableTestRow("b1", 3L));
        var rows = new TableTestRows(a, b);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows });
        Assert.True(await projection.ExpandAsync(a));
        Assert.True(await projection.ExpandAsync(b));

        projection.SetSort(new TableSort("size", true));
        Assert.Equal(new[] { "b", "b1", "a", "a2", "a1" }, TableTestRows.Names(projection));
        Assert.Equal(new[] { 0, 1, 0, 1, 1 }, projection.Rows.Select(row => row.Depth));

        projection.SetSort(new TableSort("size", false));
        Assert.Equal(new[] { "a", "a1", "a2", "b", "b1" }, TableTestRows.Names(projection));
        Assert.Same(a, projection.ParentOf(projection.RowAt(1).Item));
    }

    /// <summary>Rows the sorted column ties order by the tie-break column ascending in both directions, then by source order.</summary>
    [Fact]
    public void TiesFallToTheTieBreakColumnAscending()
    {
        var rows = new TableTestRows(new TableTestRow("delta", 1L), new TableTestRow("bravo", 1L),
            new TableTestRow("charlie", 2L), new TableTestRow("alpha", 1L));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { TieBreakColumnId = "name" });

        projection.SetSort(new TableSort("size", true));
        Assert.Equal(new[] { "alpha", "bravo", "delta", "charlie" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("size", false));
        Assert.Equal(new[] { "charlie", "alpha", "bravo", "delta" }, TableTestRows.Names(projection));
    }

    /// <summary>
    ///     Text in a text column sorts naturally ignoring case, as BMT's names do, even when it reads like a size; the
    ///     table comparer would rank such names after plain text.
    /// </summary>
    [Fact]
    public void NamesSortNaturallyEvenWhenTheyReadLikeSizes()
    {
        var rows = new TableTestRows(new TableTestRow("abc"), new TableTestRow("10 B"), new TableTestRow("2 B"),
            new TableTestRow("Abd"));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());

        projection.SetSort(new TableSort("name", true));
        Assert.Equal(new[] { "2 B", "10 B", "abc", "Abd" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("name", false));
        Assert.Equal(new[] { "Abd", "abc", "10 B", "2 B" }, TableTestRows.Names(projection));
    }

    /// <summary>
    ///     An application's sibling group, such as OTV's folders before files, comes first in both directions and also
    ///     orders an unsorted list; rows of one group keep the sort, then the source order.
    /// </summary>
    [Fact]
    public void SiblingGroupsStayFirstInBothDirections()
    {
        var rows = new TableTestRows(new TableTestRow("small", 1L),
            new TableTestRow("folder", 3L).With(new TableTestRow("inside")), new TableTestRow("big", 9L),
            new TableTestRow("other-folder", 2L).With(new TableTestRow("inside-other")));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions(),
            siblingGroup: static row => row.Children.Count > 0 ? 0 : 1);
        Assert.Equal(new[] { "folder", "other-folder", "small", "big" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("size", true));
        Assert.Equal(new[] { "other-folder", "folder", "small", "big" }, TableTestRows.Names(projection));

        projection.SetSort(new TableSort("size", false));
        Assert.Equal(new[] { "folder", "other-folder", "big", "small" }, TableTestRows.Names(projection));
    }

    /// <summary>A sort whose column is not shown keeps the source order, and applies again when the column returns.</summary>
    [Fact]
    public void SortOnAHiddenColumnWaitsForTheColumn()
    {
        var rows = new TableTestRows(new TableTestRow("b", 2L), new TableTestRow("a", 1L));
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows, new TableOptions());
        projection.SetSort(new TableSort("size", true));
        Assert.Equal(new[] { "a", "b" }, TableTestRows.Names(projection));

        var columns = TableTestRows.Columns();
        projection.SetColumns([columns[0], columns[1] with { Visible = false }, columns[2]]);
        Assert.Equal(TableSort.None, projection.EffectiveSort);
        Assert.Equal(new TableSort("size", true), projection.Sort);
        Assert.Equal(new[] { "b", "a" }, TableTestRows.Names(projection));

        projection.SetColumns(columns);
        Assert.Equal(new[] { "a", "b" }, TableTestRows.Names(projection));
    }
}
