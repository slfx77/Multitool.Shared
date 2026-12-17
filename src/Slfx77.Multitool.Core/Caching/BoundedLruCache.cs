using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>A synchronized entry-and-byte-bounded cache supporting null as a cached negative result.</summary>
/// <typeparam name="TKey">The complete source, asset, and rendering-parameter identity.</typeparam>
/// <typeparam name="TValue">A managed value whose ownership is not transferred on eviction.</typeparam>
public sealed class BoundedLruCache<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<Entry>> _entries;
    private readonly Lock _gate = new();
    private readonly long _maximumBytes;
    private readonly int _maximumEntries;
    private readonly LinkedList<Entry> _order = new();
    private readonly Func<TValue, long> _sizeOf;
    private long _bytes;
    private int _count;
    private long _evictions;
    private long _hits;
    private long _misses;

    /// <summary>Creates a cache with strict positive entry and byte limits.</summary>
    /// <param name="maximumEntries">Maximum resident entries, including negative results.</param>
    /// <param name="maximumBytes">Maximum estimated resident bytes.</param>
    /// <param name="sizeOf">Reports managed payload size; zero-byte or negative results are charged one byte.</param>
    /// <param name="comparer">An optional source-appropriate key comparer.</param>
    public BoundedLruCache(int maximumEntries, long maximumBytes, Func<TValue, long> sizeOf,
        IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEntries);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentNullException.ThrowIfNull(sizeOf);
        _maximumEntries = maximumEntries;
        _maximumBytes = maximumBytes;
        _sizeOf = sizeOf;
        _entries = new Dictionary<TKey, LinkedListNode<Entry>>(comparer);
    }

    /// <summary>Returns individually atomic counters without taking the cache lock.</summary>
    public CacheStatistics Statistics => new(Volatile.Read(ref _count), Interlocked.Read(ref _bytes),
        Interlocked.Read(ref _hits), Interlocked.Read(ref _misses), Interlocked.Read(ref _evictions));

    /// <summary>Looks up a value and makes a hit most recently used; true with null is a negative-result hit.</summary>
    /// <param name="key">The complete cache identity.</param>
    /// <param name="value">The cached value, or the default on a miss.</param>
    /// <returns>Whether an entry is present.</returns>
    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                value = node.Value.Value;
                _hits++;
                return true;
            }

            _misses++;
            value = default;
            return false;
        }
    }

    /// <summary>Checks presence without changing recency or lookup counters.</summary>
    /// <param name="key">The complete cache identity.</param>
    /// <returns>Whether a positive or negative result is cached.</returns>
    public bool Contains(TKey key)
    {
        lock (_gate)
        {
            return _entries.ContainsKey(key);
        }
    }

    /// <summary>Stores a value and evicts least-recent entries until both limits hold.</summary>
    /// <param name="key">The complete cache identity.</param>
    /// <param name="value">The managed payload or a negative-result sentinel such as null.</param>
    /// <returns>False when a single value exceeds the byte budget and was not retained.</returns>
    public bool Set(TKey key, TValue value)
    {
        var size = Math.Max(1, _sizeOf(value));
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                Remove(existing);
            }

            if (size > _maximumBytes)
            {
                return false;
            }

            while (_order.Last is { } last && (_count >= _maximumEntries || _bytes > _maximumBytes - size))
            {
                Remove(last);
            }

            var node = _order.AddFirst(new Entry(key, value, size));
            _entries.Add(key, node);
            _bytes += size;
            _count++;
            return true;
        }
    }

    /// <summary>Removes least-recent entries until the requested byte limit is reached.</summary>
    /// <param name="targetBytes">Nonnegative target resident size.</param>
    /// <returns>Estimated bytes released.</returns>
    public long TrimToBytes(long targetBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(targetBytes);
        lock (_gate)
        {
            var before = _bytes;
            while (_order.Last is { } last && _bytes > targetBytes)
            {
                Remove(last);
            }

            return before - _bytes;
        }
    }

    /// <summary>Invalidates all entries while retaining cumulative diagnostic counters.</summary>
    public void Clear()
    {
        TrimToBytes(0);
    }

    /// <summary>Removes one node while the caller holds the cache lock.</summary>
    private void Remove(LinkedListNode<Entry> node)
    {
        _order.Remove(node);
        _entries.Remove(node.Value.Key);
        _bytes -= node.Value.Size;
        _count--;
        _evictions++;
    }

    /// <summary>Stores the key, value, and measured size for constant-time eviction.</summary>
    private sealed record Entry(TKey Key, TValue Value, long Size);
}
