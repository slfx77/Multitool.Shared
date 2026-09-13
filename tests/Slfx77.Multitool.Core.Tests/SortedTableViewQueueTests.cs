using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks queued projection updates, scheduler refusal and subscription retirement without a native dispatcher.</summary>
public sealed class SortedTableViewQueueTests
{
    /// <summary>Checks that source and sort-property changes coalesce and the callback reads the latest source.</summary>
    [Fact]
    public void QueuedChangesCoalesceAndObserveLatestSource()
    {
        var moving = new SortedTableTestRow("clip3");
        var removed = new SortedTableTestRow("clip1");
        var added = new SortedTableTestRow("clip2");
        var source = new ObservableCollection<object?> { moving, removed };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);
        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) => events.Add(change);

        source.Add(added);
        moving.Rename("clip0");
        source.Remove(removed);
        Assert.Equal(1, queue.EnqueueAttempts);
        Assert.Equal(1, queue.PendingCount);
        Assert.Equal([removed, moving], view.Cast<object?>());

        queue.Drain();
        Assert.Equal([moving, added], view.Cast<object?>());
        Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(events).Action);
        Assert.Equal(0, removed.ObserverCount);
        Assert.Equal(1, added.ObserverCount);

        removed.Rename("clip9");
        Assert.Equal(1, queue.EnqueueAttempts);
        moving.Rename("clip4");
        queue.Drain();
        Assert.Equal([added, moving], view.Cast<object?>());
        Assert.Equal(2, queue.EnqueueAttempts);
    }

    /// <summary>Checks that disposal detaches rows and source events and makes an already queued callback inert.</summary>
    [Fact]
    public void DisposalRetiresQueuedCallbackAndSubscriptions()
    {
        var row = new SortedTableTestRow("clip1");
        var source = new ObservableCollection<object?> { row };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);
        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, change) => events.Add(change);
        row.Rename("clip2");
        Assert.Equal(1, queue.PendingCount);

        view.Dispose();
        view.Dispose();
        source.Add(new SortedTableTestRow("clip0"));
        row.Rename("clip3");
        queue.Drain();

        Assert.Equal(0, row.ObserverCount);
        Assert.Equal(1, queue.EnqueueAttempts);
        Assert.Equal(0, queue.PendingCount);
        Assert.Empty(events);
        Assert.Same(row, Assert.Single(view.Cast<object?>()));
    }

    /// <summary>Checks that refused scheduling leaves a stale view until another source event successfully retries.</summary>
    [Fact]
    public void SchedulerRefusalAllowsRetryOnLaterSourceChange()
    {
        var first = new SortedTableTestRow("clip1");
        var second = new SortedTableTestRow("clip2");
        var third = new SortedTableTestRow("clip3");
        var source = new ObservableCollection<object?> { first };
        var queue = new SortedTableTestQueue { Accept = false };
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);

        source.Add(second);
        Assert.Equal(1, queue.EnqueueAttempts);
        Assert.Equal(0, queue.PendingCount);
        Assert.Same(first, Assert.Single(view.Cast<object?>()));

        queue.Accept = true;
        source.Add(third);
        Assert.Equal(2, queue.EnqueueAttempts);
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Equal([first, second, third], view.Cast<object?>());
    }
}
