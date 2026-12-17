// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     A browser's items source: a display order of the application's nodes whose tiles are made on first read, so
///     a listing of hundreds of thousands of rows costs one reference per row until the item view realizes a row.
///     <para>
///         <see cref="Count" /> is the number of listed rows. The indexer makes the row's tile on its first read,
///         through the caller's cache, and returns that same instance on every later read. <see cref="Publish" />
///         replaces the whole order with one Reset and does nothing for an unchanged order.
///     </para>
///     <para>
///         The enumerator is complete: it yields every row's tile in display order, making the ones not yet made
///         through the same cache as the indexer. ENUMERATING MAKES EVERY TILE. Shared's own readers of a list
///         source do not enumerate it on the paths a gallery reaches: membership is <see cref="IndexOf(TTile)" />
///         plus one read of the returned row, removed rows are reconciled only on Remove or Replace, which this
///         collection never raises, and the table's column fit reads the source only for a header with a
///         SortProperty. A host therefore sorts and filters its nodes itself and publishes the result, gives its
///         header buttons no SortProperty, and sets the gallery's MeasuresUnrealizedRows to false.
///         <see cref="Enumerations" /> counts the enumerations, so a test or a log can tell one apart. A publication
///         during an enumeration, or after its last row, makes the next step throw
///         <see cref="InvalidOperationException" />, as List does, so an old order's node is never made into the
///         caller's cache after its scope was released. LINQ's list fast paths bypass the enumerator: ElementAt, and
///         Select followed by ToArray, ToList or Count, read Count and the indexer; a typed ToArray or ToList calls
///         CopyTo, which throws.
///     </para>
///     <para>
///         <see cref="IndexOf(TTile)" />, <see cref="Contains(TTile)" /> and <see cref="RowOf" /> make nothing. A
///         tile the indexer returned under the current order is found at the row it was read for, in constant time;
///         any other tile costs one reference scan of the order, and the result is -1 unless the order lists the
///         tile's node and the caller's cache holds this very instance for it. The remembered rows (one dictionary
///         entry per tile read) are dropped by every publication. Every mutator, and both CopyTo overloads, throw
///         <see cref="NotSupportedException" />.
///     </para>
///     <para>
///         Thread: the creating (UI) thread only. <see cref="Publish" />, the indexer, the row lookups and the
///         enumerator throw <see cref="InvalidOperationException" /> on any other thread.
///     </para>
/// </summary>
/// <typeparam name="TNode">The application's node type; rows are compared by reference.</typeparam>
/// <typeparam name="TTile">The tile type; one tile per node, owned by the caller's cache.</typeparam>
public sealed class LazyTileCollection<TNode, TTile> : IList<TTile>, IList, IReadOnlyList<TTile>,
    INotifyCollectionChanged, INotifyPropertyChanged
    where TNode : class
    where TTile : class
{
    private static readonly PropertyChangedEventArgs CountChangedArgs = new(nameof(Count));
    private static readonly PropertyChangedEventArgs IndexerChangedArgs = new("Item[]");
    private static readonly NotifyCollectionChangedEventArgs ResetArgs = new(NotifyCollectionChangedAction.Reset);
    private readonly Func<TNode, TTile?> _madeTile;
    private readonly Func<TTile, TNode> _nodeOf;
    private readonly int _ownerThreadId = Environment.CurrentManagedThreadId;
    private readonly Dictionary<TTile, int> _readRows = new(ReferenceEqualityComparer.Instance);
    private readonly Func<TNode, TTile> _tileFor;
    private TNode[] _order = [];
    private int _version;

    /// <summary>Borrows the caller's tile cache through three functions; the collection owns no tile.</summary>
    /// <param name="tileFor">The caller's get-or-make: the node's tile, made and cached on first call.</param>
    /// <param name="madeTile">The caller's cache read: the node's tile if made, else null; never makes one.</param>
    /// <param name="nodeOf">The node a tile shows.</param>
    /// <exception cref="ArgumentNullException">A function is null.</exception>
    public LazyTileCollection(Func<TNode, TTile> tileFor, Func<TNode, TTile?> madeTile, Func<TTile, TNode> nodeOf)
    {
        ArgumentNullException.ThrowIfNull(tileFor);
        ArgumentNullException.ThrowIfNull(madeTile);
        ArgumentNullException.ThrowIfNull(nodeOf);
        _tileFor = tileFor;
        _madeTile = madeTile;
        _nodeOf = nodeOf;
    }

    /// <summary>Raised once, as a Reset, for every publication that changes the order.</summary>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>Raised for Count (when it changed) and the indexer before each Reset.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The number of listed rows, made or not.</summary>
    public int Count => _order.Length;

    /// <summary>Always true: the order is published, never edited.</summary>
    public bool IsReadOnly => true;

    /// <summary>How often a row lookup scanned the order; its constant-time path never does.</summary>
    public int OrderScans { get; private set; }

    /// <summary>How many enumerations began (calls to GetEnumerator).</summary>
    public int Enumerations { get; private set; }

    bool IList.IsFixedSize => false;
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;

    /// <summary>The row's tile: made through the caller's cache on the first read, the same one afterwards.</summary>
    /// <param name="index">A row of the published order.</param>
    /// <returns>Its tile.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The row is outside the order.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread.</exception>
    public TTile this[int index]
    {
        get
        {
            VerifyThread();
            if ((uint)index >= (uint)_order.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "Not a row of the published order.");
            }

            var tile = _tileFor(_order[index]);
            _readRows[tile] = index;
            return tile;
        }
    }

    TTile IList<TTile>.this[int index]
    {
        get => this[index];
        set => throw ReadOnly();
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw ReadOnly();
    }

    /// <summary>Replaces the order; one Reset (and Count when it changed), nothing for the same references.</summary>
    /// <param name="order">The new display order; adopted, not copied, so the caller no longer changes it.</param>
    /// <returns>Whether anything was published.</returns>
    /// <exception cref="ArgumentNullException">The order is null.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread.</exception>
    public bool Publish(TNode[] order)
    {
        ArgumentNullException.ThrowIfNull(order);
        VerifyThread();
        if (SameOrder(order))
        {
            return false;
        }

        var countChanged = order.Length != _order.Length;
        _order = order;
        _version++;
        _readRows.Clear();
        if (countChanged)
        {
            PropertyChanged?.Invoke(this, CountChangedArgs);
        }

        PropertyChanged?.Invoke(this, IndexerChangedArgs);
        CollectionChanged?.Invoke(this, ResetArgs);
        return true;
    }

    /// <summary>The node listed at a row; makes nothing.</summary>
    /// <param name="index">A row of the published order.</param>
    /// <returns>The row's node.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The row is outside the order.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread.</exception>
    public TNode NodeAt(int index)
    {
        VerifyThread();
        if ((uint)index >= (uint)_order.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Not a row of the published order.");
        }

        return _order[index];
    }

    /// <summary>The row the order lists a node at, or -1; makes nothing and costs one reference scan.</summary>
    /// <param name="node">Any node.</param>
    /// <returns>The node's first row, or -1 when the order does not list it.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread.</exception>
    public int RowOf(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        VerifyThread();
        if (_madeTile(node) is { } tile && _readRows.TryGetValue(tile, out var row) && row < _order.Length &&
            ReferenceEquals(_order[row], node))
        {
            return row;
        }

        return Scan(node);
    }

    /// <summary>
    ///     The row of a tile of this order, or -1; makes nothing. The row the indexer last returned the tile for is
    ///     checked first (constant time); otherwise the order is scanned once for the tile's node. Either way the row
    ///     is returned only when the order lists the tile's node there and the caller's cache holds this very
    ///     instance; a tile of an earlier order whose node this order still lists, with the same instance cached, is
    ///     found at its new row.
    /// </summary>
    /// <param name="item">A tile.</param>
    /// <returns>
    ///     Its row, or -1 for a tile whose node this order does not list, a replaced instance, or a tile the caller's
    ///     cache never held.
    /// </returns>
    /// <exception cref="ArgumentNullException">The tile is null.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread.</exception>
    public int IndexOf(TTile item)
    {
        ArgumentNullException.ThrowIfNull(item);
        VerifyThread();
        var node = _nodeOf(item);
        if (!ReferenceEquals(_madeTile(node), item))
        {
            return -1;
        }

        if (_readRows.TryGetValue(item, out var row) && row < _order.Length && ReferenceEquals(_order[row], node))
        {
            return row;
        }

        row = Scan(node);
        if (row >= 0)
        {
            _readRows[item] = row;
        }

        return row;
    }

    int IList.IndexOf(object? value) => value is TTile tile ? IndexOf(tile) : -1;

    /// <summary>Whether a tile is a made tile of this order; <see cref="IndexOf(TTile)" />'s cost.</summary>
    /// <param name="item">A tile.</param>
    /// <returns>True for a tile this order lists with this very instance.</returns>
    public bool Contains(TTile item) => IndexOf(item) >= 0;

    bool IList.Contains(object? value) => value is TTile tile && Contains(tile);

    /// <summary>Every row's tile in display order, made as the enumeration reaches it (see the summary).</summary>
    /// <returns>The tiles.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Another thread, or (on a later step) a publication since the enumeration began.
    /// </exception>
    public IEnumerator<TTile> GetEnumerator()
    {
        VerifyThread();
        Enumerations++;
        return AllTiles(_order, _version);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    void ICollection<TTile>.Add(TTile item) => throw ReadOnly();

    int IList.Add(object? value) => throw ReadOnly();

    void ICollection<TTile>.Clear() => throw ReadOnly();

    void IList.Clear() => throw ReadOnly();

    void ICollection<TTile>.CopyTo(TTile[] array, int arrayIndex) => throw ReadOnly();

    void ICollection.CopyTo(Array array, int index) => throw ReadOnly();

    void IList<TTile>.Insert(int index, TTile item) => throw ReadOnly();

    void IList.Insert(int index, object? value) => throw ReadOnly();

    bool ICollection<TTile>.Remove(TTile item) => throw ReadOnly();

    void IList.Remove(object? value) => throw ReadOnly();

    void IList<TTile>.RemoveAt(int index) => throw ReadOnly();

    void IList.RemoveAt(int index) => throw ReadOnly();

    /// <summary>The refusal every mutator and both CopyTo overloads throw.</summary>
    /// <returns>The exception to throw.</returns>
    private static NotSupportedException ReadOnly() => new("The browser's items are published, not edited.");

    /// <summary>Every row's tile of the order published when the enumeration began, made as it advances.</summary>
    /// <param name="order">The published order.</param>
    /// <param name="version">The publication count when the enumeration began.</param>
    /// <returns>The tiles in display order; each row is remembered as the indexer remembers it.</returns>
    private IEnumerator<TTile> AllTiles(TNode[] order, int version)
    {
        for (var index = 0; index < order.Length; index++)
        {
            VerifyStep(version);
            var tile = _tileFor(order[index]);
            _readRows[tile] = index;
            yield return tile;
        }

        // The step after the last row (or the first step of an empty order) is checked too, as List's is.
        VerifyStep(version);
    }

    /// <summary>Refuses an enumeration step on another thread or after a publication since it began.</summary>
    /// <param name="version">The publication count when the enumeration began.</param>
    /// <exception cref="InvalidOperationException">Another thread, or the order was published again.</exception>
    private void VerifyStep(int version)
    {
        VerifyThread();
        if (version != _version)
        {
            throw new InvalidOperationException("The browser's order was published again during the enumeration.");
        }
    }

    /// <summary>Scans the order for a node by reference, counting the scan.</summary>
    /// <param name="node">Any node.</param>
    /// <returns>The node's first row, or -1.</returns>
    private int Scan(TNode node)
    {
        OrderScans++;
        var order = _order;
        for (var index = 0; index < order.Length; index++)
        {
            if (ReferenceEquals(order[index], node))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Whether an order holds the same node references in the same slots.</summary>
    /// <param name="order">The candidate order.</param>
    /// <returns>True when nothing would change.</returns>
    private bool SameOrder(TNode[] order)
    {
        if (order.Length != _order.Length)
        {
            return false;
        }

        for (var index = 0; index < order.Length; index++)
        {
            if (!ReferenceEquals(order[index], _order[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Refuses a call from any thread but the creating one.</summary>
    /// <exception cref="InvalidOperationException">The caller is on another thread.</exception>
    private void VerifyThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThreadId)
        {
            throw new InvalidOperationException("The browser's items source belongs to the thread that created it.");
        }
    }
}
