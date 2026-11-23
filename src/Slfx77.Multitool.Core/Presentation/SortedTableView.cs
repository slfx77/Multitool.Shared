using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Maintains a grouped, sortable and filterable table projection without mutating its source.</summary>
/// <remarks>
///     Call on one presentation thread. The scheduler must enqueue callbacks on that same thread; selected rows
///     retain identity Move notifications.
/// </remarks>
[SuppressMessage("Design", "CA1010:Generic interface should also be implemented",
    Justification =
        "WinUI item controls bind this non-generic IList with INotifyCollectionChanged; adding a generic list interface would change the projected collection contract.")]
public sealed class SortedTableView : IList, INotifyCollectionChanged, IDisposable
{
    private readonly Func<object?> _getSelectedItem;

    private readonly HashSet<INotifyPropertyChanged> _observedItems =
        new(ReferenceEqualityComparer.Instance);

    private readonly IList _source;
    private readonly Func<Action, bool> _tryEnqueue;
    private TableRowSequence? _activeRows;
    private bool _ascending = true;

    [SuppressMessage("Major Code Smell",
        "S1450:Private fields only used as local variables in methods should become local variables",
        Justification =
            "Nested reentrant rebuilds share the latest successful completion until the outermost publication unwinds.")]
    private bool _completionPending;

    private bool _disposed;
    private Predicate<object?>? _filter;
    private List<object?> _items = [];
    private string _property = "";
    private long _publicationVersion;
    private bool _rebuildQueued;
    private int _updating;

    /// <summary>
    ///     Borrows a source and presentation-thread scheduler, observes its changes and constructs the initial
    ///     projection.
    /// </summary>
    /// <param name="source">The borrowed source collection or native event source.</param>
    /// <param name="tryEnqueue">
    ///     Queues a callback on the serialized presentation thread; false reports refusal without running
    ///     it.
    /// </param>
    /// <param name="getSelectedItem">Returns the current preview-focused row, or null.</param>
    /// <remarks>
    ///     The scheduler must defer callbacks rather than invoke them reentrantly. The view owns subscriptions, not
    ///     source items.
    /// </remarks>
    public SortedTableView(
        IList source,
        Func<Action, bool> tryEnqueue,
        Func<object?> getSelectedItem)
    {
        _source = source;
        _tryEnqueue = tryEnqueue;
        _getSelectedItem = getSelectedItem;
        if (source is INotifyCollectionChanged observable)
        {
            observable.CollectionChanged += Source_CollectionChanged;
        }

        Rebuild(false, false);
    }

    /// <summary>Whether projection preparation or collection notifications are in progress on the presentation thread.</summary>
    /// <remarks>
    ///     A native selection change during this interval can be a consequence of filtering or sorting,
    ///     rather than a deliberate preview-selection change. The source and logical selection remain caller-owned.
    /// </remarks>
    public bool IsUpdating => _updating != 0;

    /// <summary>The currently displayed references, including every intermediate selected-row notification.</summary>
    private IEnumerable<object?> CurrentItems => _activeRows is { } rows ? rows : _items;

    /// <summary>The number of rows in the current displayed projection.</summary>
    public int Count => _activeRows?.Count ?? _items.Count;

    /// <summary>Indicates that callers cannot mutate source or projection through this IList.</summary>
    public bool IsReadOnly => true;

    /// <summary>Indicates that IList mutation is unsupported even when the borrowed source later changes.</summary>
    public bool IsFixedSize => true;

    /// <summary>Indicates that callers must serialize access on their presentation thread.</summary>
    public bool IsSynchronized => false;

    /// <summary>The retained compatibility synchronization token; this view does not perform external locking.</summary>
    public object SyncRoot { get; } = new();

    /// <summary>Reads the current projected row at an index; assigning through IList is unsupported.</summary>
    /// <param name="index">The zero-based destination or projected row index.</param>
    /// <exception cref="NotSupportedException">The caller requests mutation through this read-only view.</exception>
    public object? this[int index]
    {
        get => _activeRows is { } rows ? rows[index] : _items[index];
        set => throw new NotSupportedException();
    }

    /// <summary>Releases owned subscriptions; borrowed source rows remain caller-owned.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _completionPending = false;
        if (_source is INotifyCollectionChanged observable)
        {
            observable.CollectionChanged -= Source_CollectionChanged;
        }

        foreach (var item in _observedItems)
        {
            item.PropertyChanged -= Item_PropertyChanged;
        }

        _observedItems.Clear();
    }

    /// <summary>Checks projected membership using the original list equality semantics.</summary>
    /// <param name="value">The existing row reference or display text.</param>
    public bool Contains(object? value)
    {
        return _activeRows is { } rows ? rows.IndexOf(value) >= 0 : _items.Contains(value);
    }

    /// <summary>Finds a projected row using the original list equality semantics.</summary>
    /// <param name="value">The existing row reference or display text.</param>
    public int IndexOf(object? value)
    {
        return _activeRows?.IndexOf(value) ?? _items.IndexOf(value);
    }

    /// <summary>Copies projected references into the caller array without cloning source rows.</summary>
    /// <param name="array">The caller-owned target array.</param>
    /// <param name="index">The zero-based destination or projected row index.</param>
    public void CopyTo(Array array, int index)
    {
        ((ICollection)(_activeRows?.ToList() ?? _items)).CopyTo(array, index);
    }

    /// <summary>Enumerates the current projected reference list without exposing mutation.</summary>
    public IEnumerator GetEnumerator()
    {
        return CurrentItems.GetEnumerator();
    }

    /// <summary>Rejects insertion through this read-only projection.</summary>
    /// <param name="value">The existing row reference or display text.</param>
    /// <exception cref="NotSupportedException">The caller requests mutation through this read-only view.</exception>
    public int Add(object? value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects clearing through this read-only projection.</summary>
    /// <exception cref="NotSupportedException">The caller requests mutation through this read-only view.</exception>
    public void Clear()
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects indexed insertion through this read-only projection.</summary>
    /// <param name="index">The zero-based destination or projected row index.</param>
    /// <param name="value">The existing row reference or display text.</param>
    /// <exception cref="NotSupportedException">The caller requests mutation through this read-only view.</exception>
    public void Insert(int index, object? value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects removal through this read-only projection.</summary>
    /// <param name="value">The existing row reference or display text.</param>
    /// <exception cref="NotSupportedException">The caller requests mutation through this read-only view.</exception>
    public void Remove(object? value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects indexed removal through this read-only projection.</summary>
    /// <param name="index">The zero-based destination or projected row index.</param>
    /// <exception cref="NotSupportedException">The caller requests mutation through this read-only view.</exception>
    public void RemoveAt(int index)
    {
        throw new NotSupportedException();
    }

    /// <summary>Raised on the presentation thread for a projection reset, identity move, insertion or removal.</summary>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>Raised after a successful notifying rebuild, once collection notifications finish and IsUpdating is false.</summary>
    /// <remarks>
    ///     Allows an owner to restore a retained logical selection when a filter reveals it again.
    ///     Construction, silent rebuilds, failed rebuilds and disposal do not raise this event.
    /// </remarks>
    public event EventHandler? ProjectionChanged;

    /// <summary>Changes the invariant sort path and uses identity moves when an existing selection survives.</summary>
    /// <param name="property">The invariant public-property path or changed dependency property.</param>
    /// <param name="ascending">Whether comparison order is ascending.</param>
    /// <param name="raiseChanged">Whether this pass publishes collection notifications.</param>
    public void SetSort(string property, bool ascending, bool raiseChanged = true)
    {
        _property = property;
        _ascending = ascending;
        // A Reset transiently clears ListView selection and triggers
        // tab preview teardown before TableState can restore it. Keep
        // a selected row alive with identity Move notifications; when
        // no row is selected Rebuild still uses one efficient Reset.
        Rebuild(raiseChanged, true);
    }

    /// <summary>Filters the displayed projection by whole parent groups without mutating source or export scope.</summary>
    /// <param name="filter">The parent-row predicate, or null to include every source group.</param>
    public void SetRowFilter(Predicate<object?>? filter)
    {
        _filter = filter;
        Rebuild(true, true);
    }

    /// <summary>Coalesces a source collection change onto the supplied presentation scheduler.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Source_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        QueueRebuild();
    }

    /// <summary>Queues a rebuild only when the current sort path root may have changed.</summary>
    /// <param name="sender">The existing object raising the notification.</param>
    /// <param name="e">The current native or collection notification.</param>
    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(_property))
        {
            return;
        }

        var rootProperty = TablePropertyValue.GetRootProperty(_property);
        if (!string.IsNullOrEmpty(e.PropertyName) &&
            !string.Equals(e.PropertyName, rootProperty, StringComparison.Ordinal))
        {
            return;
        }

        QueueRebuild();
    }

    /// <summary>Queues one rebuild, rejecting late callbacks after disposal and allowing retry if scheduling is refused.</summary>
    private void QueueRebuild()
    {
        if (_disposed || _rebuildQueued)
        {
            return;
        }

        _rebuildQueued = true;
        if (!_tryEnqueue(() =>
            {
                if (_disposed)
                {
                    return;
                }

                _rebuildQueued = false;
                Rebuild(true, true);
            }))
        {
            _rebuildQueued = false;
        }
    }

    /// <summary>
    ///     Builds source groups, filters and stably sorts them, then publishes identity moves or one reset as in the
    ///     donor.
    /// </summary>
    /// <param name="raiseChanged">Whether this pass publishes collection notifications.</param>
    /// <param name="preserveByMoves">Whether a surviving selected object should receive identity moves instead of a reset.</param>
    private void Rebuild(bool raiseChanged, bool preserveByMoves)
    {
        if (_disposed)
        {
            return;
        }

        var publicationVersion = ++_publicationVersion;
        _completionPending = false;
        _updating++;
        try
        {
            RebuildProjection(raiseChanged, preserveByMoves, publicationVersion);
            if (IsCurrentPublication(publicationVersion))
            {
                _completionPending = raiseChanged;
            }
        }
        finally
        {
            _updating--;
        }

        if (!_disposed && !IsUpdating && _completionPending)
        {
            _completionPending = false;
            ProjectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Rejects a publication after disposal or a newer synchronous sort/filter rebuild takes ownership.</summary>
    /// <param name="publicationVersion">The rebuild generation that is preparing or publishing rows.</param>
    private bool IsCurrentPublication(long publicationVersion)
    {
        return !_disposed && publicationVersion == _publicationVersion;
    }

    /// <summary>Computes the complete projection and emits collection changes inside the owner's publication interval.</summary>
    /// <param name="raiseChanged">Whether native consumers receive collection notifications.</param>
    /// <param name="preserveByMoves">Whether a surviving selected reference uses moves instead of a reset.</param>
    /// <param name="publicationVersion">The generation that owns this preparation and its notifications.</param>
    private void RebuildProjection(bool raiseChanged, bool preserveByMoves, long publicationVersion)
    {
        var filter = _filter;
        var property = _property;
        var ascending = _ascending;
        RefreshItemSubscriptions();
        var groups = BuildSortGroups(_source.Cast<object?>().ToList());
        if (!IsCurrentPublication(publicationVersion))
        {
            return;
        }

        // Filter whole groups on their parent row so children always
        // follow their parent; single-row tables filter per row since
        // every row is its own group.
        if (filter != null)
        {
            var filteredGroups = new List<SortGroup>(groups.Count);
            foreach (var group in groups)
            {
                var included = filter(group.SortItem);
                if (!IsCurrentPublication(publicationVersion))
                {
                    return;
                }

                if (included)
                {
                    filteredGroups.Add(group);
                }
            }

            groups = filteredGroups;
        }

        List<object?> newItems;
        if (!string.IsNullOrEmpty(property))
        {
            var keyedGroups = new List<KeyedSortGroup>(groups.Count);
            foreach (var group in groups)
            {
                var value = TablePropertyValue.Get(group.SortItem, property);
                if (!IsCurrentPublication(publicationVersion))
                {
                    return;
                }

                keyedGroups.Add(new KeyedSortGroup(group, value));
            }

            keyedGroups.Sort((left, right) =>
            {
                var comparison = DisplayValueComparer.Instance.Compare(left.Value, right.Value);
                if (!ascending)
                {
                    comparison = -comparison;
                }

                return comparison != 0
                    ? comparison
                    : left.Group.OriginalIndex.CompareTo(right.Group.OriginalIndex);
            });
            newItems = keyedGroups.SelectMany(group => group.Group.Items).ToList();
        }
        else
        {
            newItems = groups.SelectMany(group => group.Items).ToList();
        }

        if (!IsCurrentPublication(publicationVersion))
        {
            return;
        }

        if (!raiseChanged)
        {
            _activeRows = null;
            _items = newItems;
            return;
        }

        // A Reset can make WinUI clear SelectedItem even when the same
        // row still exists. That is especially disruptive when a
        // preview publishes TriangleCount and the active sort moves its
        // own row. Reconcile by identity while a retained row is
        // selected so ListView receives Move/Add/Remove notifications
        // and keeps selection; use one efficient Reset otherwise.
        var selected = _getSelectedItem();
        if (!IsCurrentPublication(publicationVersion))
        {
            return;
        }

        if (preserveByMoves &&
            selected != null &&
            CurrentItems.Any(item => ReferenceEquals(item, selected)) &&
            newItems.Any(item => ReferenceEquals(item, selected)))
        {
            ReconcileItems(newItems, publicationVersion);
        }
        else
        {
            _activeRows = null;
            _items = newItems;
            CollectionChanged?.Invoke(
                this,
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }

    /// <summary>
    ///     Removes absent occurrences and moves or inserts retained references to reproduce the desired order and
    ///     multiplicity.
    /// </summary>
    /// <param name="desired">The complete desired sequence, retaining source object identities and repeated occurrences.</param>
    /// <param name="publicationVersion">The generation that owns these intermediate row changes.</param>
    private void ReconcileItems(List<object?> desired, long publicationVersion)
    {
        if (CurrentItems.SequenceEqual(desired, ReferenceEqualityComparer.Instance))
        {
            return;
        }

        // Remove vanished rows first. Otherwise a single removal near
        // the top would be expressed as a Move for every following row.
        var desiredItems = desired
            .Where(static item => item != null)
            .ToHashSet(ReferenceEqualityComparer.Instance);
        var retainsNull = desired.Contains(null);
        var rows = new TableRowSequence(_activeRows?.ToList() ?? _items);
        _activeRows = rows;
        try
        {
            var backward = rows.Count == 0 ? null : rows.GetNode(rows.Count - 1);
            for (var index = rows.Count - 1; index >= 0; index--)
            {
                var node = backward!;
                backward = TableRowSequence.GetPrevious(node);
                var item = node.Item;
                if (item == null ? retainsNull : desiredItems.Contains(item))
                {
                    continue;
                }

                rows.Remove(node);
                CollectionChanged?.Invoke(
                    this,
                    new NotifyCollectionChangedEventArgs(
                        NotifyCollectionChangedAction.Remove,
                        item,
                        index));
                if (!IsCurrentPublication(publicationVersion))
                {
                    return;
                }
            }

            // Moving a consumed occurrence into the completed prefix never changes
            // the relative order of the remaining occurrences of any reference.
            // Occurrence chains therefore preserve the donor's first remaining match.
            var occurrences =
                new Dictionary<object, TableRowSequenceNode?>(rows.Count, ReferenceEqualityComparer.Instance);
            TableRowSequenceNode? nullHead = null;
            backward = rows.Count == 0 ? null : rows.GetNode(rows.Count - 1);
            for (var node = backward; node != null; node = TableRowSequence.GetPrevious(node))
            {
                if (node.Item is not { } item)
                {
                    node.NextOccurrence = nullHead;
                    nullHead = node;
                    continue;
                }

                node.NextOccurrence = occurrences.GetValueOrDefault(item);
                occurrences[item] = node;
            }

            for (var targetIndex = 0; targetIndex < desired.Count; targetIndex++)
            {
                var desiredItem = desired[targetIndex];
                var node = desiredItem == null ? nullHead : occurrences.GetValueOrDefault(desiredItem);
                if (node != null)
                {
                    if (desiredItem == null)
                    {
                        nullHead = node.NextOccurrence;
                    }
                    else
                    {
                        occurrences[desiredItem] = node.NextOccurrence;
                    }

                    node.NextOccurrence = null;
                    var currentIndex = TableRowSequence.GetIndex(node);
                    if (currentIndex == targetIndex)
                    {
                        continue;
                    }

                    rows.Remove(node);
                    rows.Insert(targetIndex, node);
                    CollectionChanged?.Invoke(
                        this,
                        new NotifyCollectionChangedEventArgs(
                            NotifyCollectionChangedAction.Move,
                            node.Item,
                            targetIndex,
                            currentIndex));
                }
                else
                {
                    rows.Insert(targetIndex, new TableRowSequenceNode(desiredItem));
                    CollectionChanged?.Invoke(
                        this,
                        new NotifyCollectionChangedEventArgs(
                            NotifyCollectionChangedAction.Add,
                            desiredItem,
                            targetIndex));
                }

                if (!IsCurrentPublication(publicationVersion))
                {
                    return;
                }
            }

            for (var index = rows.Count - 1; index >= desired.Count; index--)
            {
                var node = rows.GetNode(index);
                rows.Remove(node);
                CollectionChanged?.Invoke(
                    this,
                    new NotifyCollectionChangedEventArgs(
                        NotifyCollectionChangedAction.Remove,
                        node.Item,
                        index));
                if (!IsCurrentPublication(publicationVersion))
                {
                    return;
                }
            }
        }
        finally
        {
            // A nested rebuild may already have installed its own completed rows.
            // Materialize only the sequence that this publication still owns.
            if (ReferenceEquals(_activeRows, rows))
            {
                _items = rows.ToList();
                _activeRows = null;
            }
        }
    }

    /// <summary>Keeps marked child rows with their preceding parent; ungrouped input becomes single-row groups.</summary>
    /// <param name="items">The snapshot of source references in original order.</param>
    private static List<SortGroup> BuildSortGroups(List<object?> items)
    {
        var hasParentRows = items.Any(item => item is IGroupedListEntry { IsChildEntry: false });
        if (!hasParentRows)
        {
            return items.Select((item, index) => new SortGroup(item, [item], index)).ToList();
        }

        var groups = new List<SortGroup>();
        SortGroup? current = null;
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item is not IGroupedListEntry { IsChildEntry: true } || current == null)
            {
                current = new SortGroup(item, [], index);
                groups.Add(current);
            }

            current.Items.Add(item);
        }

        return groups;
    }

    /// <summary>Reconciles notifying source items by exact object identity, including distinct value-equal rows.</summary>
    private void RefreshItemSubscriptions()
    {
        var current = _source.Cast<object?>()
            .OfType<INotifyPropertyChanged>()
            .ToHashSet<INotifyPropertyChanged>(ReferenceEqualityComparer.Instance);

        foreach (var removed in _observedItems
                     .Except<INotifyPropertyChanged>(current, ReferenceEqualityComparer.Instance).ToList())
        {
            removed.PropertyChanged -= Item_PropertyChanged;
            _observedItems.Remove(removed);
        }

        foreach (var added in
                 current.Except<INotifyPropertyChanged>(_observedItems, ReferenceEqualityComparer.Instance))
        {
            added.PropertyChanged += Item_PropertyChanged;
            _observedItems.Add(added);
        }
    }
}
