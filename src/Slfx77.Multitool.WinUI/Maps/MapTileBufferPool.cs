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
    private long _maximumBytes;
    private int _maximumArrays;
    private long _epoch;
    private bool _active = true;
    private bool _disposed;
    private long _idleBytes;
    private int _idleArrays;
    private long _liveBytes;
    private int _liveArrays;
    private long _allocatedBytes;
    private long _allocatedArrays;
    private long _reuses;
    private long _sourceRents;
    private long _scratchRents;
    private long _releaseFailures;
    private long _workerConversions;
    private long _uiConversions;
    private long _borrowedLogicalBytes;
    private long _externalOwnedLogicalBytes;

    /// <summary>Creates an empty pool; these caps bound idle capacity, not active or process memory.</summary>
    internal MapTileBufferPool(long maximumBytes, int maximumArrays)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumArrays);
        _maximumBytes = maximumBytes;
        _maximumArrays = maximumArrays;
    }

    /// <inheritdoc />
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
    public override IMemoryOwner<byte> Rent(int minBufferSize = -1) => RentCore(minBufferSize, false, null);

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
    internal void RecordReleaseFailure() { lock (_gate) _releaseFailures++; }

    /// <summary>Records logical source traffic separately from actual capacities allocated by this pool.</summary>
    internal void RecordSource(ReadOnlyMemory<byte> pixels, bool owned)
    {
        lock (_gate)
        {
            if (!owned) _borrowedLogicalBytes += pixels.Length;
            else if (!MemoryMarshal.TryGetArray(pixels, out var segment) || segment.Array is null || !_live.Contains(segment.Array))
                _externalOwnedLogicalBytes += pixels.Length;
        }
    }

    /// <summary>Attempts external release outside pool locks and retains failures in diagnostics.</summary>
    internal void Release(IDisposable? owner)
    {
        try { owner?.Dispose(); }
        catch (Exception) { RecordReleaseFailure(); }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (!disposing) return;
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

    private Owner RentCore(int size, bool source, long? epoch)
    {
        if (size == -1) size = 4096;
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, MaxBufferSize);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed || !_active || epoch.HasValue && epoch.Value != _epoch, this);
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
                if (bucket.Count == 0) _idle.Remove(size);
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
            if (source) _sourceRents++; else _scratchRents++;
            return owner;
        }
    }

    private void Return(byte[] array, long epoch)
    {
        lock (_gate)
        {
            _live.Remove(array);
            _liveBytes -= array.Length;
            _liveArrays--;
            if (_disposed || !_active || epoch != _epoch || _idleArrays >= _maximumArrays ||
                array.LongLength > _maximumBytes - _idleBytes) return;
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
                if (_idle.TryGetValue(array.Length, out var empty) && empty.Count == 0) _idle.Remove(array.Length);
            }
        }
    }

    /// <summary>Pool allocation totals are actual owned capacities; external owner capacity is unknown.</summary>
    internal readonly record struct Snapshot(long IdleBytes, int IdleArrays, long LiveBytes, int LiveArrays,
        long AllocatedBytes, long AllocatedArrays, long Reuses, long SourceRents, long ScratchRents, long ReleaseFailures,
        long WorkerConversions, long UiConversions, long BorrowedLogicalBytes, long ExternalOwnedLogicalBytes);

    /// <summary>A source/scratch capability pair captured atomically at dispatch, before a reset can retire it.</summary>
    internal sealed class RequestBuffers : IDisposable
    {
        private readonly MapTileBufferPool _pool;
        private readonly long _epoch;
        internal RequestBuffers(MapTileBufferPool pool, long epoch)
        {
            _pool = pool;
            _epoch = epoch;
            Source = new RequestPool(pool, epoch, true);
            Scratch = new RequestPool(pool, epoch, false);
        }
        internal MemoryPool<byte> Source { get; }
        internal MemoryPool<byte> Scratch { get; }
        internal void RecordConversion(bool uiThread)
        {
            lock (_pool._gate)
            {
                if (_epoch != _pool._epoch || _pool._disposed) return;
                if (uiThread) _pool._uiConversions++; else _pool._workerConversions++;
            }
        }
        public void Dispose() { Source.Dispose(); Scratch.Dispose(); }
    }

    private sealed class Owner(MapTileBufferPool pool, byte[] array, long epoch) : IMemoryOwner<byte>
    {
        private byte[]? _array = array;
        public Memory<byte> Memory => Volatile.Read(ref _array) ?? throw new ObjectDisposedException(nameof(Owner));
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _array, null) is { } returned) pool.Return(returned, epoch);
        }
    }

    private sealed class RequestPool(MapTileBufferPool pool, long epoch, bool source) : MemoryPool<byte>
    {
        private readonly object _gate = new();
        private bool _closed;
        public override int MaxBufferSize => pool.MaxBufferSize;
        public override IMemoryOwner<byte> Rent(int minBufferSize = -1)
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_closed, this);
                return pool.RentCore(minBufferSize, source, epoch);
            }
        }
        protected override void Dispose(bool disposing) { if (disposing) lock (_gate) _closed = true; }
    }
}
