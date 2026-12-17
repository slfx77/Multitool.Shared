using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the projection publication boundary used to retain logical selection across native collection changes.</summary>
public sealed class SortedTableViewPublicationTests
{
    /// <summary>Publishes selected-row moves while updating, then reports one complete projection with the flag cleared.</summary>
    [Fact]
    public void SelectedRowMovesFinishBeforeProjectionChanged()
    {
        var selected = new SortedTableTestRow("clip10");
        var first = new SortedTableTestRow("clip2");
        var second = new SortedTableTestRow("clip3");
        var source = new ObservableCollection<object?> { selected, first, second };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => selected);
        var order = new List<string>();
        Assert.False(view.IsUpdating);
        view.CollectionChanged += (sender, change) =>
        {
            Assert.Same(view, sender);
            Assert.True(view.IsUpdating);
            Assert.Equal(NotifyCollectionChangedAction.Move, change.Action);
            Assert.Contains(view.Cast<object?>(), item => ReferenceEquals(item, selected));
            order.Add("move");
        };
        view.ProjectionChanged += (sender, _) =>
        {
            Assert.Same(view, sender);
            Assert.False(view.IsUpdating);
            Assert.Equal([first, second, selected], view.Cast<object?>());
            order.Add("complete");
        };

        view.SetSort(nameof(SortedTableTestRow.Name), true);

        Assert.Equal(["move", "move", "complete"], order);
        Assert.Equal([selected, first, second], source);
        Assert.Same(selected, view[2]);
        Assert.False(view.IsUpdating);
    }

    /// <summary>
    ///     A silent sort changes the projection without either notification, while a later no-op public rebuild completes
    ///     once.
    /// </summary>
    [Fact]
    public void SilentRebuildDoesNotPublishCompletion()
    {
        var first = new SortedTableTestRow("clip2");
        var second = new SortedTableTestRow("clip10");
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { second, first }, queue.TryEnqueue, () => first);
        var collections = 0;
        var completions = 0;
        view.CollectionChanged += (_, _) => collections++;
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            completions++;
        };

        view.SetSort(nameof(SortedTableTestRow.Name), true, false);
        Assert.Equal([first, second], view.Cast<object?>());
        Assert.Equal(0, collections);
        Assert.Equal(0, completions);
        Assert.False(view.IsUpdating);

        view.SetSort(nameof(SortedTableTestRow.Name), true);
        Assert.Equal(0, collections);
        Assert.Equal(1, completions);
    }

    /// <summary>
    ///     A consumer retains hidden logical focus through reset and restores the exact row only after the filter exposes
    ///     it.
    /// </summary>
    [Fact]
    public void CompletionRestoresHiddenLogicalSelectionByReference()
    {
        var selected = new SortedTableTestRow("clip10");
        var other = new SortedTableTestRow("clip2");
        object? logicalSelection = selected;
        object? visibleSelection = selected;
        var source = new ObservableCollection<object?> { selected, other };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, () => visibleSelection);
        var completions = 0;
        view.CollectionChanged += (_, change) =>
        {
            Assert.True(view.IsUpdating);
            Assert.Equal(NotifyCollectionChangedAction.Reset, change.Action);
            // Model the native control clearing SelectedItem during Reset. Only user changes retire logical focus.
            visibleSelection = null;
            if (!view.IsUpdating)
            {
                logicalSelection = visibleSelection;
            }
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            visibleSelection = view.Cast<object?>().FirstOrDefault(item => ReferenceEquals(item, logicalSelection));
            completions++;
        };

        view.SetRowFilter(item =>
        {
            Assert.True(view.IsUpdating);
            return !ReferenceEquals(item, selected);
        });
        Assert.Null(visibleSelection);
        Assert.Same(selected, logicalSelection);
        Assert.Same(other, Assert.Single(view.Cast<object?>()));

        view.SetSort(nameof(SortedTableTestRow.Name), true);
        Assert.Null(visibleSelection);
        Assert.Same(selected, logicalSelection);
        view.SetRowFilter(null);

        Assert.Equal(3, completions);
        Assert.Same(selected, visibleSelection);
        Assert.Same(selected, logicalSelection);
        Assert.Equal([other, selected], view.Cast<object?>());
        Assert.Equal([selected, other], source);
    }

    /// <summary>Coalesces source/property changes and gives a change raised during notification its own later completion.</summary>
    [Fact]
    public void DeferredChangesPublishEachCompletedSnapshot()
    {
        var moving = new SortedTableTestRow("clip3");
        var other = new SortedTableTestRow("clip2");
        var added = new SortedTableTestRow("clip1");
        var later = new SortedTableTestRow("clip4");
        var source = new ObservableCollection<object?> { moving, other };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);
        view.SetSort(nameof(SortedTableTestRow.Name), true, false);
        var laterQueued = false;
        var snapshots = new List<object?[]>();
        view.CollectionChanged += (_, _) =>
        {
            Assert.True(view.IsUpdating);
            if (laterQueued)
            {
                return;
            }

            laterQueued = true;
            source.Add(later);
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            snapshots.Add(view.Cast<object?>().ToArray());
        };

        source.Add(added);
        moving.Rename("clip0");
        Assert.Equal(1, queue.PendingCount);
        Assert.False(view.IsUpdating);
        Assert.Empty(snapshots);
        Assert.Equal([other, moving], view.Cast<object?>());

        queue.Drain();
        Assert.Equal([moving, added, other], Assert.Single(snapshots));
        Assert.Equal(1, queue.PendingCount);
        Assert.False(view.IsUpdating);

        queue.Drain();
        Assert.Equal(2, snapshots.Count);
        Assert.Equal([moving, added, other, later], snapshots[1]);
        Assert.Equal(0, queue.PendingCount);
        Assert.False(view.IsUpdating);
    }

    /// <summary>Disposal before a deferred callback suppresses both collection and completion notifications.</summary>
    [Fact]
    public void DisposalBeforeQueuedCallbackPublishesNothing()
    {
        var row = new SortedTableTestRow("clip1");
        var source = new ObservableCollection<object?> { row };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);
        var notifications = 0;
        view.CollectionChanged += (_, _) => notifications++;
        view.ProjectionChanged += (_, _) => notifications++;
        source.Add(new SortedTableTestRow("clip2"));
        Assert.Equal(1, queue.PendingCount);

        view.Dispose();
        queue.Drain();
        view.SetRowFilter(static _ => true);
        view.SetSort(nameof(SortedTableTestRow.Name), true);

        Assert.Equal(0, notifications);
        Assert.False(view.IsUpdating);
        Assert.Same(row, Assert.Single(view.Cast<object?>()));
        Assert.Equal(0, row.ObserverCount);
    }

    /// <summary>Disposal from a collection observer prevents completion from notifying a retired consumer.</summary>
    [Fact]
    public void DisposalDuringNotificationSuppressesCompletion()
    {
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { new SortedTableTestRow("clip1") },
            queue.TryEnqueue, static () => null);
        var collections = 0;
        var completions = 0;
        view.CollectionChanged += (_, _) =>
        {
            Assert.True(view.IsUpdating);
            collections++;
            view.Dispose();
        };
        view.ProjectionChanged += (_, _) => completions++;

        view.SetRowFilter(static _ => true);

        Assert.Equal(1, collections);
        Assert.Equal(0, completions);
        Assert.False(view.IsUpdating);
    }

    /// <summary>A failed filter clears the update flag without publishing completion and leaves later updates usable.</summary>
    /// <param name="deferred">Whether the throwing predicate runs in a queued source-change rebuild.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedFilterDoesNotPublishOrStrandUpdating(bool deferred)
    {
        var first = new SortedTableTestRow("clip1");
        var second = new SortedTableTestRow("clip2");
        var source = new ObservableCollection<object?> { first };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);
        var fail = false;
        var failure = new InvalidOperationException("Synthetic filter failure.");
        Predicate<object?> filter = _ =>
        {
            Assert.True(view.IsUpdating);
            if (fail)
            {
                throw failure;
            }

            return true;
        };
        if (deferred)
        {
            view.SetRowFilter(filter);
        }

        var collections = 0;
        var completions = 0;
        view.CollectionChanged += (_, _) =>
        {
            Assert.True(view.IsUpdating);
            collections++;
        };
        view.ProjectionChanged += (_, _) =>
        {
            Assert.False(view.IsUpdating);
            completions++;
        };
        fail = true;
        if (deferred)
        {
            source.Add(second);
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(queue.Drain));
        }
        else
        {
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => view.SetRowFilter(filter)));
        }

        Assert.False(view.IsUpdating);
        Assert.Equal(0, collections);
        Assert.Equal(0, completions);
        Assert.Same(first, Assert.Single(view.Cast<object?>()));

        fail = false;
        if (deferred)
        {
            source.Remove(second);
            queue.Drain();
        }
        else
        {
            view.SetRowFilter(null);
        }

        Assert.False(view.IsUpdating);
        Assert.Equal(1, collections);
        Assert.Equal(1, completions);
    }
}
