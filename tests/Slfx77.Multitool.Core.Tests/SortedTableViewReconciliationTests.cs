using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks identity reconciliation and retirement of superseded publication through the public table API.</summary>
public sealed class SortedTableViewReconciliationTests
{
    /// <summary>Replays mixed changes while retaining duplicate references, null occurrences and value-equal identities.</summary>
    [Fact]
    public void MixedChangesReplayExactIdentitiesAndMultiplicity()
    {
        var selected = new SortedTableTestRow("selected");
        var removed = new SortedTableTestRow("removed");
        var repeated = new SortedTableTestRow("repeated");
        var firstEqual = new ValueEqualSortedTableTestRow("equal", "first");
        var secondEqual = new ValueEqualSortedTableTestRow("equal", "second");
        var equalityProbe = new ValueEqualSortedTableTestRow("equal", "not in source");
        var added = new SortedTableTestRow("added");
        var source = new ObservableCollection<object?>
            { selected, removed, null, repeated, firstEqual, null, repeated, secondEqual };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => selected);
        var list = view;
        var replay = source.ToList();
        var events = new List<NotifyCollectionChangedEventArgs>();
        var completions = 0;
        object?[] expected = [null, secondEqual, selected, added, repeated, firstEqual, repeated, repeated];
        view.CollectionChanged += (_, change) =>
        {
            Assert.True(view.IsUpdating);
            events.Add(change);
            ReplayChange(replay, change);
            AssertReferences(replay, view.Cast<object?>());
            Assert.Contains(view.Cast<object?>(), item => ReferenceEquals(item, selected));
            Assert.Equal(replay.Count, list.Count);
            for (var index = 0; index < replay.Count; index++)
            {
                Assert.Same(replay[index], list[index]);
            }

            Assert.True(list.Contains(equalityProbe));
            Assert.Equal(replay.IndexOf(equalityProbe), list.IndexOf(equalityProbe));
            Assert.True(list.Contains(null));
            Assert.Equal(replay.IndexOf(null), list.IndexOf(null));
            Assert.False(list.Contains(removed));
            Assert.Equal(-1, list.IndexOf(removed));
            var boundary = new object();
            var copied = Enumerable.Repeat<object?>(boundary, replay.Count + 2).ToArray();
            list.CopyTo(copied, 1);
            Assert.Same(boundary, copied[0]);
            Assert.Same(boundary, copied[^1]);
            AssertReferences(replay, copied.Skip(1).Take(replay.Count));
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            AssertReferences(expected, view.Cast<object?>());
            completions++;
        };

        source.Clear();
        foreach (var item in expected)
        {
            source.Add(item);
        }

        queue.Drain();

        Assert.Equal(7, events.Count);
        AssertChange(events[0], NotifyCollectionChangedAction.Remove, removed, 1, -1);
        AssertChange(events[1], NotifyCollectionChangedAction.Move, null, 1, 0);
        AssertChange(events[2], NotifyCollectionChangedAction.Move, secondEqual, 6, 1);
        AssertChange(events[3], NotifyCollectionChangedAction.Add, added, -1, 3);
        AssertChange(events[4], NotifyCollectionChangedAction.Move, repeated, 7, 6);
        AssertChange(events[5], NotifyCollectionChangedAction.Add, repeated, -1, 7);
        AssertChange(events[6], NotifyCollectionChangedAction.Remove, null, 8, -1);
        AssertReferences(expected, view.Cast<object?>());
        AssertReferences(expected, source);
        Assert.Equal(1, completions);
        Assert.False(view.IsUpdating);
    }

    /// <summary>Repeated shuffled subsets retain exact occurrences and replay correctly through every intermediate change.</summary>
    [Fact]
    public void RepeatedSubsetChangesReplayEveryPublishedSequence()
    {
        var rows = Enumerable.Range(0, 128).Select(_ => new SortedTableTestRow("row")).ToArray();
        var selected = rows[0];
        var source = new ObservableCollection<object?>(rows);
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => selected);
        var replay = source.ToList();
        var expected = source.ToArray();
        var actions = new HashSet<NotifyCollectionChangedAction>();
        var completions = 0;
        var shuffle = new Random(7193);
        view.CollectionChanged += (_, change) =>
        {
            Assert.True(view.IsUpdating);
            actions.Add(change.Action);
            ReplayChange(replay, change);
            AssertReferences(replay, view.Cast<object?>());
            Assert.Contains(view.Cast<object?>(), item => ReferenceEquals(item, selected));
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            AssertReferences(expected, view.Cast<object?>());
            completions++;
        };

        for (var iteration = 0; iteration < 12; iteration++)
        {
            var desired = rows.Where((_, index) => index == 0 || (index + iteration) % 4 != 0)
                .Cast<object?>().ToList();
            desired.Add(rows[iteration * 11 % rows.Length]);
            desired.Add(selected);
            desired.Add(null);
            if (iteration % 2 == 0)
            {
                desired.Add(selected);
                desired.Add(null);
            }

            for (var index = desired.Count - 1; index > 0; index--)
            {
                var otherIndex = shuffle.Next(index + 1);
                (desired[index], desired[otherIndex]) = (desired[otherIndex], desired[index]);
            }

            expected = desired.ToArray();
            source.Clear();
            foreach (var item in expected)
            {
                source.Add(item);
            }

            queue.Drain();

            AssertReferences(expected, replay);
            AssertReferences(expected, view.Cast<object?>());
            AssertReferences(expected, source);
            Assert.Equal(iteration + 1, completions);
            Assert.False(view.IsUpdating);
        }

        Assert.Contains(NotifyCollectionChangedAction.Add, actions);
        Assert.Contains(NotifyCollectionChangedAction.Remove, actions);
        Assert.Contains(NotifyCollectionChangedAction.Move, actions);
    }

    /// <summary>A nested sort or filter replaces the remaining moves of the notifying outer sort.</summary>
    /// <param name="replaceFilter">Whether the nested request removes a row instead of reversing the sort.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollectionCallbackPublishesOnlyTheLatestProjection(bool replaceFilter)
    {
        var selected = new SortedTableTestRow("c");
        var first = new SortedTableTestRow("a");
        var middle = new SortedTableTestRow("b");
        var queue = new SortedTableTestQueue();
        using var view =
            new SortedTableView(new object[] { selected, first, middle }, queue.TryEnqueue, () => selected);
        var replay = view.Cast<object?>().ToList();
        var events = new List<NotifyCollectionChangedEventArgs>();
        var completions = new List<object?[]>();
        var replaced = false;
        view.CollectionChanged += (_, change) =>
        {
            Assert.True(view.IsUpdating);
            events.Add(change);
            ReplayChange(replay, change);
            AssertReferences(replay, view.Cast<object?>());
            if (replaced)
            {
                return;
            }

            replaced = true;
            if (replaceFilter)
            {
                view.SetRowFilter(item => !ReferenceEquals(item, first));
            }
            else
            {
                view.SetSort(nameof(SortedTableTestRow.Name), false);
            }

            Assert.True(view.IsUpdating);
            Assert.Empty(completions);
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            completions.Add(view.Cast<object?>().ToArray());
        };

        view.SetSort(nameof(SortedTableTestRow.Name), true);

        object?[] expected = replaceFilter ? [middle, selected] : [selected, middle, first];
        AssertReferences(expected, view.Cast<object?>());
        AssertReferences(expected, Assert.Single(completions));
        Assert.Equal(3, events.Count);
        AssertChange(events[0], NotifyCollectionChangedAction.Move, first, 1, 0);
        if (replaceFilter)
        {
            AssertChange(events[1], NotifyCollectionChangedAction.Remove, first, 0, -1);
            AssertChange(events[2], NotifyCollectionChangedAction.Move, middle, 1, 0);
        }
        else
        {
            AssertChange(events[1], NotifyCollectionChangedAction.Move, selected, 1, 0);
            AssertChange(events[2], NotifyCollectionChangedAction.Move, middle, 2, 1);
        }

        Assert.False(view.IsUpdating);
    }

    /// <summary>A predicate that starts a newer rebuild cannot publish its obsolete partial filtering result.</summary>
    /// <param name="replaceFilter">Whether the predicate replaces itself instead of changing the sort.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FilterCallbackCannotOverwriteItsNestedProjection(bool replaceFilter)
    {
        var selected = new SortedTableTestRow("c");
        var first = new SortedTableTestRow("a");
        var middle = new SortedTableTestRow("b");
        var queue = new SortedTableTestQueue();
        using var view =
            new SortedTableView(new object[] { selected, first, middle }, queue.TryEnqueue, () => selected);
        var events = new List<NotifyCollectionChangedEventArgs>();
        var completions = new List<object?[]>();
        var replaced = false;
        view.CollectionChanged += (_, change) =>
        {
            Assert.True(view.IsUpdating);
            events.Add(change);
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            completions.Add(view.Cast<object?>().ToArray());
        };

        view.SetRowFilter(_ =>
        {
            Assert.True(view.IsUpdating);
            if (replaced)
            {
                return true;
            }

            replaced = true;
            if (replaceFilter)
            {
                view.SetRowFilter(item => !ReferenceEquals(item, first));
            }
            else
            {
                view.SetSort(nameof(SortedTableTestRow.Name), false);
            }

            Assert.Empty(completions);
            return false;
        });

        object?[] expected = replaceFilter ? [selected, middle] : [selected, middle, first];
        AssertReferences(expected, view.Cast<object?>());
        AssertReferences(expected, Assert.Single(completions));
        var change = Assert.Single(events);
        if (replaceFilter)
        {
            AssertChange(change, NotifyCollectionChangedAction.Remove, first, 1, -1);
        }
        else
        {
            AssertChange(change, NotifyCollectionChangedAction.Move, middle, 2, 1);
        }

        Assert.False(view.IsUpdating);
    }

    /// <summary>Disposal during the first selected-row move prevents any further mutation or notification.</summary>
    [Fact]
    public void DisposalDuringMoveRetiresRemainingPublication()
    {
        var selected = new SortedTableTestRow("c");
        var middle = new SortedTableTestRow("b");
        var first = new SortedTableTestRow("a");
        var queue = new SortedTableTestQueue();
        using var view =
            new SortedTableView(new object[] { selected, middle, first }, queue.TryEnqueue, () => selected);
        var events = new List<NotifyCollectionChangedEventArgs>();
        var completions = 0;
        view.CollectionChanged += (_, change) =>
        {
            Assert.True(view.IsUpdating);
            events.Add(change);
            view.Dispose();
        };
        view.ProjectionChanged += (_, _) => completions++;

        view.SetSort(nameof(SortedTableTestRow.Name), true);

        AssertChange(Assert.Single(events), NotifyCollectionChangedAction.Move, first, 2, 0);
        AssertReferences([first, selected, middle], view.Cast<object?>());
        Assert.Equal(0, completions);
        Assert.Equal(0, selected.ObserverCount);
        Assert.Equal(0, middle.ObserverCount);
        Assert.Equal(0, first.ObserverCount);
        Assert.False(view.IsUpdating);
    }

    /// <summary>Checks single-item notification payloads and both indices without using row value equality.</summary>
    private static void AssertChange(NotifyCollectionChangedEventArgs change, NotifyCollectionChangedAction action,
        object? item, int oldIndex, int newIndex)
    {
        Assert.Equal(action, change.Action);
        Assert.Equal(oldIndex, change.OldStartingIndex);
        Assert.Equal(newIndex, change.NewStartingIndex);
        if (oldIndex >= 0)
        {
            Assert.Same(item, Assert.Single(change.OldItems!.Cast<object?>()));
        }
        else
        {
            Assert.Null(change.OldItems);
        }

        if (newIndex >= 0)
        {
            Assert.Same(item, Assert.Single(change.NewItems!.Cast<object?>()));
        }
        else
        {
            Assert.Null(change.NewItems);
        }
    }

    /// <summary>Applies the public notification contract to an independent consumer-side list.</summary>
    private static void ReplayChange(List<object?> replay, NotifyCollectionChangedEventArgs change)
    {
        Assert.True(change.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Remove or
            NotifyCollectionChangedAction.Move);
        if (change.OldStartingIndex >= 0)
        {
            Assert.Same(replay[change.OldStartingIndex], Assert.Single(change.OldItems!.Cast<object?>()));
            replay.RemoveAt(change.OldStartingIndex);
        }

        if (change.NewStartingIndex >= 0)
        {
            replay.Insert(change.NewStartingIndex, Assert.Single(change.NewItems!.Cast<object?>()));
        }
    }

    /// <summary>Checks count, position and exact reference identity, including repeated null entries.</summary>
    private static void AssertReferences(IEnumerable<object?> expected, IEnumerable<object?> actual)
    {
        var expectedItems = expected.ToArray();
        var actualItems = actual.ToArray();
        Assert.Equal(expectedItems.Length, actualItems.Length);
        for (var index = 0; index < expectedItems.Length; index++)
        {
            Assert.Same(expectedItems[index], actualItems[index]);
        }
    }
}
