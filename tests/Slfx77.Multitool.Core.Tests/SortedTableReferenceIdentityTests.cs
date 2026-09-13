using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks subscription ownership by object reference when independent source rows compare equal by value.</summary>
public sealed class SortedTableReferenceIdentityTests
{
    /// <summary>Checks that each value-equal row is observed once and can independently schedule a sort update.</summary>
    [Fact]
    public void DistinctValueEqualRowsEachOwnOneSubscriptionAndRebuildOnRename()
    {
        var first = new ValueEqualSortedTableTestRow("shared-key", "clip10");
        var second = new ValueEqualSortedTableTestRow("shared-key", "clip2");
        Assert.True(first.Equals(second));
        Assert.False(ReferenceEquals(first, second));
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { first, second }, queue.TryEnqueue, static () => null);

        Assert.Equal(1, first.ObserverCount);
        Assert.Equal(1, second.ObserverCount);
        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);
        Assert.Equal(2, view.Count);
        Assert.Same(second, view[0]);
        Assert.Same(first, view[1]);

        first.Rename("clip1");
        Assert.Equal(1, queue.EnqueueAttempts);
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Same(first, view[0]);
        Assert.Same(second, view[1]);

        second.Rename("clip0");
        Assert.Equal(2, queue.EnqueueAttempts);
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Same(second, view[0]);
        Assert.Same(first, view[1]);
        Assert.Equal(1, first.ObserverCount);
        Assert.Equal(1, second.ObserverCount);

        view.Dispose();
        Assert.Equal(0, first.ObserverCount);
        Assert.Equal(0, second.ObserverCount);
    }

    /// <summary>Checks that replacing a row by an equal value transfers observation to the replacement's exact identity.</summary>
    [Fact]
    public void EqualReplacementRetiresOldSubscriptionAndObservesNewSortChanges()
    {
        var removed = new ValueEqualSortedTableTestRow("replaced-key", "clip2");
        var replacement = new ValueEqualSortedTableTestRow("replaced-key", "clip20");
        var retained = new ValueEqualSortedTableTestRow("retained-key", "clip10");
        Assert.True(removed.Equals(replacement));
        Assert.False(ReferenceEquals(removed, replacement));
        var source = new ObservableCollection<object?> { removed, retained };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(source, queue.TryEnqueue, static () => null);
        view.SetSort(nameof(SortedTableTestRow.Name), ascending: true);
        Assert.Equal(1, removed.ObserverCount);
        Assert.Equal(0, replacement.ObserverCount);

        source[0] = replacement;
        Assert.Equal(1, queue.EnqueueAttempts);
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Equal(0, removed.ObserverCount);
        Assert.Equal(1, replacement.ObserverCount);
        Assert.Equal(1, retained.ObserverCount);
        Assert.Equal(2, view.Count);
        Assert.Same(retained, view[0]);
        Assert.Same(replacement, view[1]);
        Assert.Same(replacement, source[0]);
        Assert.Same(retained, source[1]);

        removed.Rename("clip0");
        Assert.Equal(1, queue.EnqueueAttempts);
        Assert.Equal(0, queue.PendingCount);
        Assert.Same(retained, view[0]);
        Assert.Same(replacement, view[1]);

        replacement.Rename("clip1");
        Assert.Equal(2, queue.EnqueueAttempts);
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Same(replacement, view[0]);
        Assert.Same(retained, view[1]);
        Assert.Equal(0, removed.ObserverCount);
        Assert.Equal(1, replacement.ObserverCount);
    }
}
