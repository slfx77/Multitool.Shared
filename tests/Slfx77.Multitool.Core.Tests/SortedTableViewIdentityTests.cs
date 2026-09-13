using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks object identity, collection notifications and duplicate multiplicity in the actual projection.</summary>
public sealed class SortedTableViewIdentityTests
{
    /// <summary>Checks that sorting a retained selected object emits moves and never resets or replaces its source.</summary>
    [Fact]
    public void RetainedSelectedObjectUsesMovesWithoutReset()
    {
        var selected = new SortedTableTestRow("clip10");
        var first = new SortedTableTestRow("clip2");
        var second = new SortedTableTestRow("clip3");
        var source = new ObservableCollection<object?> { selected, first, second };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => selected);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) =>
        {
            events.Add(change);
            Assert.Contains(view.Cast<object?>(), item => ReferenceEquals(item, selected));
        };

        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);

        Assert.Equal([first, second, selected], view.Cast<object?>());
        Assert.Equal([selected, first, second], source);
        Assert.Equal(2, events.Count);
        Assert.All(events, change => Assert.Equal(NotifyCollectionChangedAction.Move, change.Action));
        Assert.Same(first, events[0].NewItems![0]);
        Assert.Equal(1, events[0].OldStartingIndex);
        Assert.Equal(0, events[0].NewStartingIndex);
        Assert.Same(second, events[1].NewItems![0]);
        Assert.Same(selected, view[2]);
    }

    /// <summary>Checks that an unselected table uses one reset after sorting.</summary>
    [Fact]
    public void SortingWithoutSelectionUsesOneReset()
    {
        var first = new SortedTableTestRow("clip2");
        var second = new SortedTableTestRow("clip10");
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { second, first }, queue.TryEnqueue, static () => null);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) => events.Add(change);

        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);

        Assert.Equal([first, second], view.Cast<object?>());
        Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(events).Action);
    }

    /// <summary>Checks that an asynchronously published sort-property change keeps its selected row through a move.</summary>
    [Fact]
    public void SelectedRowPropertyChangeKeepsIdentityThroughQueuedMove()
    {
        var selected = new SortedTableTestRow("clip2");
        var other = new SortedTableTestRow("clip10");
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { selected, other }, queue.TryEnqueue, () => selected);
        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) => events.Add(change);

        selected.Rename("clip20");
        Assert.Same(selected, view[0]);
        queue.Drain();

        Assert.Equal([other, selected], view.Cast<object?>());
        var move = Assert.Single(events);
        Assert.Equal(NotifyCollectionChangedAction.Move, move.Action);
        Assert.Same(other, move.NewItems![0]);
        Assert.Same(selected, view[1]);
    }

    /// <summary>Checks stable equal-name ordering while repeated references retain their original multiplicity.</summary>
    [Fact]
    public void DuplicateNamesAndReferencesRemainDistinctOccurrences()
    {
        var repeated = new SortedTableTestRow("clip2");
        var sameName = new SortedTableTestRow("clip2");
        var later = new SortedTableTestRow("clip10");
        var source = new ObservableCollection<object?> { repeated, later, repeated, sameName };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => repeated);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) => events.Add(change);

        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);
        Assert.Equal([repeated, repeated, sameName, later], view.Cast<object?>());
        Assert.Equal(1, repeated.ObserverCount);

        source.RemoveAt(0);
        queue.Drain();
        Assert.Equal([repeated, sameName, later], view.Cast<object?>());
        Assert.Equal(1, repeated.ObserverCount);
        Assert.DoesNotContain(events, change => change.Action == NotifyCollectionChangedAction.Reset);

        source.Remove(repeated);
        queue.Drain();
        Assert.Equal([sameName, later], view.Cast<object?>());
        Assert.Equal(0, repeated.ObserverCount);
        Assert.Equal(NotifyCollectionChangedAction.Reset, events[^1].Action);
    }

    /// <summary>Checks the exact move and surplus-removal sequence when one repeated selected occurrence disappears.</summary>
    [Fact]
    public void RemovingOneRepeatedOccurrencePreservesRemainingIdentity()
    {
        var repeated = new SortedTableTestRow("a");
        var other = new SortedTableTestRow("b");
        var source = new ObservableCollection<object?> { repeated, repeated, other };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => repeated);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) => events.Add(change);

        source.RemoveAt(0);
        queue.Drain();

        Assert.Equal([repeated, other], view.Cast<object?>());
        Assert.Equal(2, events.Count);
        Assert.Equal(NotifyCollectionChangedAction.Move, events[0].Action);
        Assert.Same(other, events[0].NewItems![0]);
        Assert.Equal(2, events[0].OldStartingIndex);
        Assert.Equal(1, events[0].NewStartingIndex);
        Assert.Equal(NotifyCollectionChangedAction.Remove, events[1].Action);
        Assert.Same(repeated, events[1].OldItems![0]);
        Assert.Equal(2, events[1].OldStartingIndex);
    }
}
