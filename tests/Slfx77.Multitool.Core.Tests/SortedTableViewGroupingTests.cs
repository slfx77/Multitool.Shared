using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks inherited row markers, parent-only filtering and original child order in the actual projection.</summary>
public sealed class SortedTableViewGroupingTests
{
    /// <summary>Checks that sorting and filtering act on parents while all children retain their source order.</summary>
    [Fact]
    public void ParentFilterRetainsWholeGroupAndOriginalChildOrder()
    {
        var later = new SortedTableTestGroupRow("file10", false);
        var laterChild = new SortedTableTestGroupRow("child0", true);
        var first = new SortedTableTestGroupRow("file2", false);
        var firstChild = new SortedTableTestGroupRow("child20", true);
        var secondChild = new SortedTableTestGroupRow("child1", true);
        object[] source = [later, laterChild, first, firstChild, secondChild];
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => first);

        view.SetSort(nameof(SortedTableTestRow.Name), true);
        Assert.Equal([first, firstChild, secondChild, later, laterChild], view.Cast<object?>());

        var evaluated = new List<object?>();
        view.SetRowFilter(item =>
        {
            evaluated.Add(item);
            return ReferenceEquals(item, first);
        });
        Assert.Equal([later, first], evaluated);
        Assert.Equal([first, firstChild, secondChild], view.Cast<object?>());

        view.SetRowFilter(null);
        Assert.Equal([first, firstChild, secondChild, later, laterChild], view.Cast<object?>());
        Assert.Equal([later, laterChild, first, firstChild, secondChild], source);
    }

    /// <summary>Checks the donor rule that an ordinary row starts a group and following child markers attach to it.</summary>
    [Fact]
    public void OrdinaryRowsAndLeadingOrphansStartIndependentGroups()
    {
        var orphan = new SortedTableTestGroupRow("file3", true);
        var parent = new SortedTableTestGroupRow("file10", false);
        var child = new SortedTableTestGroupRow("child0", true);
        var ordinary = new SortedTableTestRow("file2");
        var ordinaryChild = new SortedTableTestGroupRow("child99", true);
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(
            new object[] { orphan, parent, child, ordinary, ordinaryChild }, queue.TryEnqueue, static () => null);

        view.SetSort(nameof(SortedTableTestRow.Name), true);

        Assert.Equal([ordinary, ordinaryChild, orphan, parent, child], view.Cast<object?>());
    }

    /// <summary>Checks that a list containing only child markers remains a flat independently sortable list.</summary>
    [Fact]
    public void ChildOnlyListSortsEachRowIndependently()
    {
        var later = new SortedTableTestGroupRow("child10", true);
        var first = new SortedTableTestGroupRow("child2", true);
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { later, first }, queue.TryEnqueue, static () => null);

        view.SetSort(nameof(SortedTableTestRow.Name), true);

        Assert.Equal([first, later], view.Cast<object?>());
    }
}
