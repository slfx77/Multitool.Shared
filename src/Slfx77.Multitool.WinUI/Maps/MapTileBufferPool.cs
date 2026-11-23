// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>One streamer's exact-sized source and conversion arrays, with bounded idle retention.</summary>
internal sealed class MapTileBufferPool : MemoryPool<byte>
{
    private readonly object _gate = new();
    private readonly Dictionary<int, Stack<byte[]>> _idle = [];
    private readonly HashSet<byte[]> _live = new(ReferenceEqualityComparer.Instance);
    private bool _active = true;
    private long _allocatedArrays;
    private long _allocatedBytes;
    private long _borrowedLogicalBytes;
    private bool _disposed;
    private long _epoch;
    private long _externalOwnedLogicalBytes;
    private int _idleArrays;
    private long _idleBytes;
    private int _liveArrays;
    private long _liveBytes;
    private int _maximumArrays;
    private long _maximumBytes;
    private long _releaseFailures;
    private long _reuses;
    private long _scratchRents;
    private long _sourceRents;
    private long _uiConversions;
    private long _workerConversions;

    /// <summary>Creates an empty pool; these caps bound idle capacity, not active or process memory.</summary>
    internal MapTileBufferPool(long maximumBytes, int maximumArrays)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumArrays);
        _maximumBytes = maximumBytes;
        _maximumArrays = maximumArrays;
    }

    /// <inheritdoc />
    /// <summary>Gets the maximum byte length of one rented array, independent of the idle-retention caps.</summary>
    public override int MaxBufferSize => Array.MaxLength;

    /// <summary>Gets lifetime allocation counters and current actual array capacities.</summary>
    internal Snapshot Diagnostics
    {
        get
        {
            lock (_gate)
            {
                return new Snapshot(_idleBytes, _idleArrays, _liveBytes, _liveArrays,
                    _allocatedBytes, _allocatedArrays, _reuses, _sourceRents, _scratchRents, _releaseFailures,
                    _workerConversions, _uiConversions, _borrowedLogicalBytes, _externalOwnedLogicalBytes);
            }
        }
    }

    /// <inheritdoc />
    /// <summary>Rents an exact-sized scratch array from the current active retention epoch.</summary>
    /// <param name="minBufferSize">The exact byte length, or -1 for 4,096 bytes.</param>
    /// <returns>An owner the caller must dispose after its last use; reused contents are not cleared.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The requested size is negative other than -1, or exceeds the maximum
    ///     array length.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The pool is disposed or inactive.</exception>
    public override IMemoryOwner<byte> Rent(int minBufferSize = -1)
    {
        return RentCore(minBufferSize, false, null);
    }

    /// <summary>Opens a producer's borrowed allocator capability in the current retention epoch.</summary>
    internal RequestBuffers OpenRequest()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed || !_active, this);
            return new RequestBuffers(this, _epoch);
        }
    }

    /// <summary>Clears idle storage and retires old rent capabilities without invalidating live owners.</summary>
    internal void Reset(bool active, long maximumBytes, int maximumArrays, bool resetConversions = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumArrays);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _epoch++;
            _active = active;
            _maximumBytes = maximumBytes;
            _maximumArrays = maximumArrays;
            _idle.Clear();
            _idleBytes = 0;
            _idleArrays = 0;
            if (resetConversions)
            {
                _workerConversions = 0;
                _uiConversions = 0;
            }
        }
    }

    /// <summary>Counts an external release that threw; never reset away an unsettled ownership outcome.</summary>
    internal void RecordReleaseFailure()
    {
        lock (_gate)
        {
            _releaseFailures++;
        }
    }

    /// <summary>Records logical source traffic separately from actual capacities allocated by this pool.</summary>
    internal void RecordSource(ReadOnlyMemory<byte> pixels, bool owned)
    {
        lock (_gate)
        {
            if (!owned)
            {
                _borrowedLogicalBytes += pixels.Length;
            }
            else if (!MemoryMarshal.TryGetArray(pixels, out var segment) || segment.Array is null ||
                     !_live.Contains(segment.Array))
            {
                _externalOwnedLogicalBytes += pixels.Length;
            }
        }
    }

    /// <summary>Attempts external release outside pool locks and retains failures in diagnostics.</summary>
    internal void Release(IDisposable? owner)
    {
        try
        {
            owner?.Dispose();
        }
        catch (Exception)
        {
            RecordReleaseFailure();
        }
    }

    /// <inheritdoc />
    /// <summary>Stops new rents and drops idle storage while leaving outstanding owners valid until returned.</summary>
    /// <param name="disposing">True to retire managed pool state; false leaves it unchanged.</param>
    /// <remarks>Returned live arrays are discarded after retirement. This does not dispose their owners or wait for them.</remarks>
    protected override void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        lock (_gate)
        {
            _disposed = true;
            _active = false;
            _epoch++;
            _idle.Clear();
            _idleBytes = 0;
            _idleArrays = 0;
        }
    }

    /// <summary>Admits and tracks one exact-sized array rent, reusing an idle array when available.</summary>
    /// <param name="size">The exact byte length, or -1 for 4,096 bytes.</param>
    /// <param name="source">True to count a source rent; false to count a scratch rent.</param>
    /// <param name="epoch">The required request epoch, or null to use the pool's current epoch.</param>
    /// <returns>An owner that returns the array once; the caller must dispose it after its last use.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested size is outside the supported array range.</exception>
    /// <exception cref="ObjectDisposedException">The pool is inactive or disposed, or the supplied epoch has retired.</exception>
    /// <remarks>Allocation and accounting are synchronized. Reused array contents are not cleared.</remarks>
    private Owner RentCore(int size, bool source, long? epoch)
    {
        if (size == -1)
        {
            size = 4096;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(size);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, MaxBufferSize);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed || !_active || (epoch.HasValue && epoch.Value != _epoch), this);
            byte[] array;
            var reused = _idle.TryGetValue(size, out var bucket) && bucket.Count > 0;
            if (reused)
            {
                array = bucket!.Peek();
            }
            else
            {
                array = new byte[size];
            }

            var owner = new Owner(this, array, _epoch);
            _live.Add(array); // Allocate tracking capacity before removing idle state or publishing counters.
            if (reused)
            {
                bucket!.Pop();
                if (bucket.Count == 0)
                {
                    _idle.Remove(size);
                }

                _idleBytes -= array.Length;
                _idleArrays--;
                _reuses++;
            }
            else
            {
                _allocatedBytes += array.Length;
                _allocatedArrays++;
            }

            _liveBytes += array.Length;
            _liveArrays++;
            if (source)
            {
                _sourceRents++;
            }
            else
            {
                _scratchRents++;
            }

            return owner;
        }
    }

    /// <summary>Ends a live rent and retains its array only when the current epoch and idle caps permit reuse.</summary>
    /// <param name="array">The array relinquished exactly once by its owner; it must no longer be used by the renter.</param>
    /// <param name="epoch">The epoch in which the array was rented.</param>
    /// <remarks>
    ///     Retired, oversized or excess arrays are discarded; failure to allocate idle bookkeeping does not prevent
    ///     release.
    /// </remarks>
    private void Return(byte[] array, long epoch)
    {
        lock (_gate)
        {
            _live.Remove(array);
            _liveBytes -= array.Length;
            _liveArrays--;
            if (_disposed || !_active || epoch != _epoch || _idleArrays >= _maximumArrays ||
                array.LongLength > _maximumBytes - _idleBytes)
            {
                return;
            }

            // Allocation failure while retaining must never prevent release of a live owner.
            try
            {
                if (!_idle.TryGetValue(array.Length, out var bucket))
                {
                    bucket = new Stack<byte[]>();
                    _idle.Add(array.Length, bucket);
                }

                bucket.Push(array);
                _idleBytes += array.Length;
                _idleArrays++;
            }
            catch (OutOfMemoryException)
            {
                if (_idle.TryGetValue(array.Length, out var empty) && empty.Count == 0)
                {
                    _idle.Remove(array.Length);
                }
            }
        }
    }

    /// <summary>Pool allocation totals are actual owned capacities; external owner capacity is unknown.</summary>
    internal readonly record struct Snapshot(
        long IdleBytes,
        int IdleArrays,
        long LiveBytes,
        int LiveArrays,
        long AllocatedBytes,
        long AllocatedArrays,
        long Reuses,
        long SourceRents,
        long ScratchRents,
        long ReleaseFailures,
        long WorkerConversions,
        long UiConversions,
        long BorrowedLogicalBytes,
        long ExternalOwnedLogicalBytes);

    /// <summary>A source/scratch capability pair captured atomically at dispatch, before a reset can retire it.</summary>
    internal sealed class RequestBuffers : IDisposable
    {
        private readonly long _epoch;
        private readonly MapTileBufferPool _pool;

        /// <summary>Creates separate source and scratch rent capabilities for one captured pool epoch.</summary>
        /// <param name="pool">The borrowed shared pool, whose lifetime is not owned by these capabilities.</param>
        /// <param name="epoch">The dispatch epoch required by every rent through either capability.</param>
        internal RequestBuffers(MapTileBufferPool pool, long epoch)
        {
            _pool = pool;
            _epoch = epoch;
            Source = new RequestPool(pool, epoch, true);
            Scratch = new RequestPool(pool, epoch, false);
        }

        internal MemoryPool<byte> Source { get; }
        internal MemoryPool<byte> Scratch { get; }

        /// <summary>Closes both rent capabilities without disposing the shared pool or any outstanding array owners.</summary>
        /// <remarks>Already-rented owners remain the caller's responsibility; closing a capability does not cancel its producer.</remarks>
        public void Dispose()
        {
            Source.Dispose();
            Scratch.Dispose();
        }

        /// <summary>Counts one conversion only while this request's epoch still belongs to the undisposed pool.</summary>
        /// <param name="uiThread">True for a UI-thread conversion; false for a worker conversion.</param>
        internal void RecordConversion(bool uiThread)
        {
            lock (_pool._gate)
            {
                if (_epoch != _pool._epoch || _pool._disposed)
                {
                    return;
                }

                if (uiThread)
                {
                    _pool._uiConversions++;
                }
                else
                {
                    _pool._workerConversions++;
                }
            }
        }
    }

    /// <summary>Owns one rented array until an atomic, idempotent return to its originating pool.</summary>
    /// <param name="pool">The borrowed pool receiving the returned array and updating its accounting.</param>
    /// <param name="array">The exclusively rented array exposed until this owner is disposed.</param>
    /// <param name="epoch">The rent epoch used to decide whether the returned array may be retained.</param>
    private sealed class Owner(MapTileBufferPool pool, byte[] array, long epoch) : IMemoryOwner<byte>
    {
        private byte[]? _array = array;

        /// <summary>Gets the complete rented array for use only until this owner is disposed.</summary>
        /// <exception cref="ObjectDisposedException">The array has already been returned.</exception>
        public Memory<byte> Memory => Volatile.Read(ref _array) ?? throw new ObjectDisposedException(nameof(Owner));

        /// <summary>Atomically relinquishes the array and returns it once; subsequent calls do nothing.</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _array, null) is { } returned)
            {
                pool.Return(returned, epoch);
            }
        }
    }

    /// <summary>Provides a closeable rent capability tied to one shared-pool epoch and accounting category.</summary>
    /// <param name="pool">The borrowed pool; closing this capability never disposes it.</param>
    /// <param name="epoch">The epoch required for each rent.</param>
    /// <param name="source">True to classify rents as source buffers; false for scratch buffers.</param>
    private sealed class RequestPool(MapTileBufferPool pool, long epoch, bool source) : MemoryPool<byte>
    {
        private readonly object _gate = new();
        private bool _closed;

        /// <summary>Gets the shared pool's maximum array length without renting or transferring ownership.</summary>
        public override int MaxBufferSize => pool.MaxBufferSize;

        /// <summary>Rents an exact-sized array only while this capability and its captured pool epoch remain active.</summary>
        /// <param name="minBufferSize">The exact byte length, or -1 for 4,096 bytes.</param>
        /// <returns>An owner the caller must dispose after its last use; reused contents are not cleared.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The requested size is outside the supported array range.</exception>
        /// <exception cref="ObjectDisposedException">The capability is closed or the shared pool or captured epoch has retired.</exception>
        public override IMemoryOwner<byte> Rent(int minBufferSize = -1)
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_closed, this);
                return pool.RentCore(minBufferSize, source, epoch);
            }
        }

        /// <summary>Closes this rent capability while preserving the shared pool and all outstanding owners.</summary>
        /// <param name="disposing">True to close the capability; false leaves it unchanged.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                lock (_gate)
                {
                    _closed = true;
                }
            }
        }
    }
}
