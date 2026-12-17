using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Publishes fully evaluated browser results without exposing partially committed contents.</summary>
/// <remarks>Only its controller mutates this collection; consumers receive its read-only wrapper.</remarks>
/// <typeparam name="TItem">The adapter's borrowed reference type.</typeparam>
internal sealed class BrowserFilterCollection<TItem> : ObservableCollection<TItem> where TItem : class
{
    /// <summary>Commits contents before raising indexed replacements or a structural reset.</summary>
    /// <remarks>
    ///     Call only after evaluation and while the controller rejects reentrant mutations. Subscriber exceptions
    ///     propagate after contents change and may interrupt remaining notifications; rollback is not attempted.
    /// </remarks>
    /// <param name="replacement">The evaluated items in their final display order.</param>
    internal void ReplaceContents(IReadOnlyList<TItem> replacement)
    {
        if (TryReplaceSlots(replacement))
        {
            return;
        }

        var countChanged = Count != replacement.Count;
        Items.Clear();
        foreach (var item in replacement)
        {
            Items.Add(item);
        }

        if (countChanged)
        {
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        }

        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    /// <summary>Replaces immutable presentation items without resetting unchanged positions or their native scroll anchors.</summary>
    /// <param name="replacement">The fully evaluated final sequence.</param>
    /// <returns>Whether equal-sized contents were published without moving a retained object reference.</returns>
    /// <remarks>
    ///     Moved or duplicated retained references conservatively require a reset. All changed slots commit
    ///     before the first notification. Observer failures leave that complete result committed and may interrupt
    ///     subsequent notifications, matching the structural publication contract.
    /// </remarks>
    private bool TryReplaceSlots(IReadOnlyList<TItem> replacement)
    {
        if (Count != replacement.Count)
        {
            return false;
        }

        var previousItems = new HashSet<TItem>(Items, ReferenceEqualityComparer.Instance);
        var changes = new List<(int Index, TItem Previous, TItem Next)>();
        for (var index = 0; index < replacement.Count; index++)
        {
            var previous = Items[index];
            var next = replacement[index];
            if (ReferenceEquals(previous, next))
            {
                continue;
            }

            if (previousItems.Contains(next))
            {
                return false;
            }

            changes.Add((index, previous, next));
        }

        if (changes.Count == 0)
        {
            return true;
        }

        foreach (var change in changes)
        {
            Items[change.Index] = change.Next;
        }

        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        foreach (var change in changes)
        {
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace,
                change.Next, change.Previous, change.Index));
        }

        return true;
    }
}
