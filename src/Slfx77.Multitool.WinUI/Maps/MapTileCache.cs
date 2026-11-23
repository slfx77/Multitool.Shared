// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>A least-recently-used cache of tile handles capped in bytes, with pinned entries and one content generation.</summary>
/// <typeparam name="TKey">The tile key.</typeparam>
/// <typeparam name="THandle">The handle type, such as a GPU bitmap; the release callback disposes it.</typeparam>
/// <remarks>
///     <para>
///         Every entry carries its handle's byte count, and <see cref="Bytes" /> is their sum. An entry may hold no handle
///         (a tile known to be empty) with zero bytes, so the view need not request it again. After an addition, entries
///         are evicted least recently used first, never a pinned entry and never the entry just added, while the bytes
///         exceed <see cref="CapacityBytes" /> or the entries exceed <see cref="MaximumEntries" />; the cache may
///         therefore
///         exceed its capacity only by the newest entry and the pins. Lowering the capacity evicts at once.
///         <see cref="TryGet" /> and <see cref="Touch" /> make an entry the most recent; <see cref="Contains" /> does not,
///         so a stand-in search can test coverage without reordering the cache.
///     </para>
///     <para>
///         The cache holds one content generation. <see cref="SetGeneration" /> with another value releases every entry,
///         pins included, because a stale tile must not stand in for current content. <see cref="TrimToPins" /> releases
///         every entry but the pins, as a deactivated view does. Every handle that leaves the cache is passed once to the
///         release callback. Use from one thread. This file names no Win2D, XAML or map type, so the portable WinUI tests
///         link it.
///     </para>
/// </remarks>
internal sealed class MapTileCache<TKey, THandle> where TKey : notnull where THandle : class
{
    private readonly Dictionary<TKey, Entry> _entries = [];
    private readonly LinkedList<TKey> _order = new();
    private readonly Action<THandle> _release;
    private long _capacityBytes;

    /// <summary>Creates an empty cache at generation zero.</summary>
    /// <param name="capacityBytes">The non-negative byte capacity.</param>
    /// <param name="maximumEntries">The positive most entries held, empty ones included.</param>
    /// <param name="release">Called once with every handle that leaves the cache.</param>
    /// <exception cref="ArgumentOutOfRangeException">A limit is out of range.</exception>
    internal MapTileCache(long capacityBytes, int maximumEntries, Action<THandle> release)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacityBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEntries);
        ArgumentNullException.ThrowIfNull(release);
        _capacityBytes = capacityBytes;
        MaximumEntries = maximumEntries;
        _release = release;
    }

    /// <summary>Gets or sets the byte capacity; lowering it evicts least recently used entries at once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    internal long CapacityBytes
    {
        get => _capacityBytes;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _capacityBytes = value;
            Evict(null);
        }
    }

    /// <summary>Gets the most entries held, empty ones included.</summary>
    internal int MaximumEntries { get; }

    /// <summary>Gets the sum of every entry's bytes.</summary>
    internal long Bytes { get; private set; }

    /// <summary>Gets the sum of the pinned entries' bytes.</summary>
    internal long PinnedBytes { get; private set; }

    /// <summary>Gets the number of entries, empty ones included.</summary>
    internal int Count => _entries.Count;

    /// <summary>Gets the content generation the entries belong to.</summary>
    internal long Generation { get; private set; }

    /// <summary>Moves the cache to a content generation, releasing every entry, pins included, when it differs.</summary>
    /// <param name="generation">The source's current generation.</param>
    /// <returns>True when the generation changed.</returns>
    internal bool SetGeneration(long generation)
    {
        if (generation == Generation)
        {
            return false;
        }

        Clear();
        Generation = generation;
        return true;
    }

    /// <summary>Consumes a handle, adds or replaces its entry as the most recent, then evicts while over a limit.</summary>
    /// <param name="key">The tile key.</param>
    /// <param name="handle">The transferred handle, or null for a tile known to be empty.</param>
    /// <param name="bytes">The handle's non-negative byte count; zero without a handle.</param>
    /// <param name="pinned">Whether the entry is never evicted.</param>
    /// <remarks>
    ///     Every path consumes the handle, including invalid arguments. Failure before insertion releases it;
    ///     failure during later eviction leaves it owned by the cache. Callers must not release it after an exception.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The byte count is negative, or positive without a handle.</exception>
    /// <exception cref="AggregateException">Admission and release of the rejected handle both failed.</exception>
    internal void AddOwned(TKey key, THandle? handle, long bytes, bool pinned)
    {
        var accepted = false;
        try
        {
            ArgumentOutOfRangeException.ThrowIfNegative(bytes);
            if (handle is null && bytes != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bytes), "An empty tile holds no bytes.");
            }

            Remove(key);
            // Keep the node detached until dictionary insertion succeeds, so a rejected entry leaves no LRU node.
            var node = pinned ? null : new LinkedListNode<TKey>(key);
            var entry = new Entry(handle, bytes, node);
            _entries.Add(key, entry);
            accepted = true;
            if (node is not null)
            {
                _order.AddLast(node);
            }

            Bytes += bytes;
            if (pinned)
            {
                PinnedBytes += bytes;
            }

            Evict(node);
        }
        catch (Exception admissionFailure) when (!accepted)
        {
            try
            {
                if (handle is not null)
                {
                    _release(handle);
                }
            }
            catch (Exception releaseFailure)
            {
                throw new AggregateException("Tile admission and release of its rejected handle failed.",
                    admissionFailure, releaseFailure);
            }

            throw;
        }
    }

    /// <summary>Finds an entry and makes it the most recent.</summary>
    /// <param name="key">The tile key.</param>
    /// <param name="handle">The handle, or null for an empty tile, when found.</param>
    /// <returns>True when the tile is cached, with content or empty.</returns>
    internal bool TryGet(TKey key, out THandle? handle)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            handle = null;
            return false;
        }

        MoveToEnd(entry);
        handle = entry.Handle;
        return true;
    }

    /// <summary>Tests whether a tile is cached, with content or empty, without changing its recency.</summary>
    /// <param name="key">The tile key.</param>
    /// <returns>True when cached.</returns>
    internal bool Contains(TKey key)
    {
        return _entries.ContainsKey(key);
    }

    /// <summary>Tests whether a tile is cached and pinned.</summary>
    /// <param name="key">The tile key.</param>
    /// <returns>True when pinned.</returns>
    internal bool IsPinned(TKey key)
    {
        return _entries.TryGetValue(key, out var entry) && entry.Node is null;
    }

    /// <summary>Makes a cached entry the most recent; does nothing for an absent key.</summary>
    /// <param name="key">The tile key.</param>
    internal void Touch(TKey key)
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            MoveToEnd(entry);
        }
    }

    /// <summary>Releases every entry but the pins.</summary>
    internal void TrimToPins()
    {
        while (_order.First is { } node)
        {
            Remove(node.Value);
        }
    }

    /// <summary>Releases every entry, pins included.</summary>
    /// <remarks>Attempts every release before reporting failures; removed handles are never retried by the cache.</remarks>
    /// <exception cref="AggregateException">More than one handle failed to release.</exception>
    internal void Clear()
    {
        var handles = _entries.Values.Select(static entry => entry.Handle).OfType<THandle>().ToArray();
        _entries.Clear();
        _order.Clear();
        Bytes = 0;
        PinnedBytes = 0;
        List<Exception>? failures = null;
        foreach (var handle in handles)
        {
            try
            {
                _release(handle);
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(exception);
            }
        }

        if (failures is { Count: 1 })
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        if (failures is { Count: > 1 })
        {
            throw new AggregateException("Multiple cached tile handles failed to release.", failures);
        }
    }

    /// <summary>Removes one entry and releases its handle.</summary>
    /// <param name="key">The tile key.</param>
    /// <returns>True when an entry was removed.</returns>
    internal bool Remove(TKey key)
    {
        if (!_entries.Remove(key, out var entry))
        {
            return false;
        }

        Bytes -= entry.Bytes;
        if (entry.Node is { } node)
        {
            _order.Remove(node);
        }
        else
        {
            PinnedBytes -= entry.Bytes;
        }

        if (entry.Handle is { } handle)
        {
            _release(handle);
        }

        return true;
    }

    /// <summary>Evicts least recently used unpinned entries while over a limit, sparing one node.</summary>
    /// <param name="spared">The entry just added, which is never evicted, or null.</param>
    private void Evict(LinkedListNode<TKey>? spared)
    {
        while ((Bytes > _capacityBytes || _entries.Count > MaximumEntries) && _order.First is { } oldest &&
               !ReferenceEquals(oldest, spared))
        {
            Remove(oldest.Value);
        }
    }

    /// <summary>Moves an unpinned entry to the most recent end of the order.</summary>
    /// <param name="entry">The entry.</param>
    private void MoveToEnd(Entry entry)
    {
        if (entry.Node is not { } node || ReferenceEquals(node, _order.Last))
        {
            return;
        }

        _order.Remove(node);
        _order.AddLast(node);
    }

    /// <summary>One cached tile.</summary>
    /// <param name="Handle">The handle, or null for an empty tile.</param>
    /// <param name="Bytes">The handle's bytes.</param>
    /// <param name="Node">The entry's place in the recency order, or null for a pinned entry.</param>
    private sealed record Entry(THandle? Handle, long Bytes, LinkedListNode<TKey>? Node);
}
