namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Owns bounded contiguous ranges until their exact leases are returned on the creating thread.</summary>
/// <remarks>
///     No execution or completion proof is inferred. A lease used by submitted work must remain
///     owned until the caller proves retirement, for example through SubmissionResourceRetirement.
///     Metadata grows with peak concurrent allocations and free intervals, remains bounded by capacity,
///     and does not grow with the total number of historical allocations.
///     With F free intervals, first-fit lookup is O(log F) for one unit and O(F + log F) for larger ranges;
///     returning a range coalesces adjacent intervals in O(log F), with amortized hash-table growth.
/// </remarks>
public sealed class ResourceRangePool : IDisposable
{
    private readonly HashSet<ResourceRangeLease> _allocations = new(ReferenceEqualityComparer.Instance);
    private readonly int _capacity;
    private readonly Dictionary<int, int> _freeEnds = [];
    private readonly SortedDictionary<int, int> _freeRanges = [];
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private int _allocatedCount;
    private bool _disposed;
    private long _generation;
    private int _peakAllocatedCount;

    /// <summary>Creates an initially free range pool on the current managed thread.</summary>
    /// <param name="capacity">Positive number of addressable units, indexed from zero.</param>
    /// <exception cref="ArgumentOutOfRangeException">Capacity is not positive.</exception>
    public ResourceRangePool(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _capacity = capacity;
        _freeRanges.Add(0, capacity);
        _freeEnds.Add(capacity, 0);
    }

    /// <summary>Gets the fixed number of addressable units, including after the pool closes.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public int Capacity
    {
        get
        {
            VerifyAccess();
            return _capacity;
        }
    }

    /// <summary>Gets the number of units held by live leases; closing the pool resets this count to zero.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public int AllocatedCount
    {
        get
        {
            VerifyAccess();
            return _allocatedCount;
        }
    }

    /// <summary>Gets the number of live leases; closing the pool resets this count to zero.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public int AllocationCount
    {
        get
        {
            VerifyAccess();
            return _allocations.Count;
        }
    }

    /// <summary>Gets the highest simultaneously allocated unit count, retained after the pool closes.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public int PeakAllocatedCount
    {
        get
        {
            VerifyAccess();
            return _peakAllocatedCount;
        }
    }

    /// <summary>Closes the pool and invalidates every outstanding lease without establishing execution retirement.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <remarks>
    ///     The caller must first retire all work that can use these ranges. Same-thread disposal
    ///     is idempotent. Returned or outstanding leases may subsequently be disposed harmlessly, but their
    ///     range properties are invalid. Capacity and peak statistics remain readable.
    /// </remarks>
    public void Dispose()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _allocations.Clear();
        _freeRanges.Clear();
        _freeEnds.Clear();
        _allocatedCount = 0;
    }

    /// <summary>Owns the first contiguous free interval large enough for the requested number of units.</summary>
    /// <param name="count">Positive unit count no greater than Capacity.</param>
    /// <returns>A new, exact-identity lease with a monotonically increasing generation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Count is not positive or exceeds capacity.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Access is on another thread, no contiguous interval fits, or generation
    ///     identities are exhausted.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The pool is closed.</exception>
    /// <remarks>
    ///     Rejected requests do not change allocation counts, generations, or live leases. No range
    ///     is evicted to satisfy a request. Single-unit allocation takes the first free interval; larger
    ///     requests scan free intervals in ascending start order, not individual addressable units.
    /// </remarks>
    public ResourceRangeLease Allocate(int count)
    {
        VerifyOpen();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (count > _capacity)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "A range cannot exceed pool capacity.");
        }

        if (_generation == long.MaxValue)
        {
            throw new InvalidOperationException("Range allocation generations are exhausted.");
        }

        if (count > _capacity - _allocatedCount)
        {
            throw new InvalidOperationException("The pool does not have enough free units.");
        }

        var range = FindRange(count);
        var generation = _generation + 1;
        var lease = new ResourceRangeLease(this, range.Key, count, generation);
        _allocations.EnsureCapacity(checked(_allocations.Count + 1));
        var remaining = range.Value - count;
        var end = range.Key + range.Value;
        if (remaining > 0)
        {
            // Add the new tree node before changing existing ownership, so allocation failure leaves the old interval intact.
            var remainingStart = range.Key + count;
            _freeRanges.Add(remainingStart, remaining);
            _freeEnds[end] = remainingStart;
        }
        else
        {
            _freeEnds.Remove(end);
        }

        _freeRanges.Remove(range.Key);
        _allocations.Add(lease);
        _generation = generation;
        _allocatedCount += count;
        _peakAllocatedCount = Math.Max(_peakAllocatedCount, _allocatedCount);
        return lease;
    }

    /// <summary>Verifies that an exact lease still owns its allocation in this open pool.</summary>
    /// <param name="lease">Lease whose identity and owner must match this pool.</param>
    /// <exception cref="ArgumentNullException">The lease is null.</exception>
    /// <exception cref="ArgumentException">The lease belongs to a different pool.</exception>
    /// <exception cref="ObjectDisposedException">This pool is closed or the lease has been returned.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public void Validate(ResourceRangeLease lease)
    {
        VerifyOpen();
        ArgumentNullException.ThrowIfNull(lease);
        if (!lease.BelongsTo(this))
        {
            throw new ArgumentException("The range lease belongs to another pool.", nameof(lease));
        }

        if (!_allocations.Contains(lease))
        {
            throw new ObjectDisposedException(nameof(ResourceRangeLease), "The range lease has been returned.");
        }
    }

    /// <summary>Returns this pool's exact live lease and coalesces only its immediately adjacent free intervals.</summary>
    /// <param name="lease">Lease whose ownership is being returned; a previous return is harmless.</param>
    /// <exception cref="ArgumentException">The lease belongs to a different pool.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    internal void Return(ResourceRangeLease lease)
    {
        VerifyAccess();
        if (!lease.BelongsTo(this))
        {
            throw new ArgumentException("The range lease belongs to another pool.", nameof(lease));
        }

        if (_disposed || !_allocations.Contains(lease))
        {
            return;
        }

        var start = lease.Start;
        var count = lease.Count;
        var end = start + count;
        var hasLeft = _freeEnds.TryGetValue(start, out var leftStart);
        var hasRight = _freeRanges.TryGetValue(end, out var rightCount);
        var mergedStart = hasLeft ? leftStart : start;
        var mergedEnd = hasRight ? end + rightCount : end;
        var mergedCount = mergedEnd - mergedStart;

        // Reserve hash storage and any new tree node before removing neighbors or relinquishing the lease.
        _freeEnds.EnsureCapacity(checked(_freeEnds.Count + (hasLeft || hasRight ? 0 : 1)));
        if (hasLeft)
        {
            _freeRanges[leftStart] = mergedCount;
        }
        else
        {
            _freeRanges.Add(start, mergedCount);
        }

        if (hasRight)
        {
            _freeRanges.Remove(end);
        }

        if (hasLeft)
        {
            _freeEnds.Remove(start);
        }

        _freeEnds[mergedEnd] = mergedStart;
        _allocations.Remove(lease);
        _allocatedCount -= count;
    }

    /// <summary>Finds the earliest sufficiently large interval without scanning individual units.</summary>
    /// <param name="count">Validated positive request no greater than pool capacity.</param>
    /// <returns>The start and length of the first fitting free interval.</returns>
    /// <exception cref="InvalidOperationException">No contiguous interval can satisfy the request.</exception>
    private KeyValuePair<int, int> FindRange(int count)
    {
        foreach (var range in _freeRanges)
        {
            if (range.Value >= count)
            {
                return range;
            }
        }

        throw new InvalidOperationException("No contiguous free range is large enough for the request.");
    }

    /// <summary>Rejects foreign-thread access before checking whether the pool has closed.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <exception cref="ObjectDisposedException">The pool is closed.</exception>
    private void VerifyOpen()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Enforces creating-thread access even after the pool or a lease has been disposed.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Resource range ownership is restricted to its creating thread.");
        }
    }
}
