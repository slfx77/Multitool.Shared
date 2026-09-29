using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Publishes a fully evaluated filter result in one reset without exposing per-item intermediate states.</summary>
/// <remarks>Only its controller mutates this collection; consumers receive its read-only wrapper.</remarks>
/// <typeparam name="TItem">The adapter's borrowed reference type.</typeparam>
internal sealed class BrowserFilterCollection<TItem> : ObservableCollection<TItem> where TItem : class
{
    /// <summary>Replaces contents before raising standard count, indexer and collection notifications.</summary>
    /// <remarks>
    ///     Call only after evaluation and while the controller rejects reentrant mutations. Subscriber exceptions
    ///     propagate after contents change and may interrupt remaining notifications; rollback is not attempted.
    /// </remarks>
    /// <param name="replacement">The evaluated items in their final display order.</param>
    internal void ReplaceContents(IReadOnlyList<TItem> replacement)
    {
        var countChanged = Count != replacement.Count;
        Items.Clear();
        foreach (var item in replacement) Items.Add(item);
        if (countChanged) OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
