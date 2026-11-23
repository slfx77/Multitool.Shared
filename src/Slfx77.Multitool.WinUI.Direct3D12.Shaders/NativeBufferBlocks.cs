// SPDX-License-Identifier: 0BSD
// Adapted from owned BethesdaMultitool GpuGeometryArena12 and GpuGeometryBlock12 at a4fd3803.
// Native ownership is shared; application allocation policy, copy ordering and retirement proof remain with callers.

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Owns bounded committed buffer blocks in stable slots, retaining every physical charge until release succeeds.</summary>
/// <remarks>
///     No queue, fence, eviction policy or GPU-completion proof is created here. The caller must prove that all
///     ranges, copies and draws using a block have retired before releasing it or disposing this owner. UPLOAD
///     blocks remain mapped in GENERIC_READ; DEFAULT blocks begin in COMMON and require caller-owned transitions.
///     The borrowed device must outlive this owner. Slots are stable and retain their first admitted usable extent
///     until disposal; an empty slot may be backed again only at that same extent. Native operations belong to the
///     creating thread. Aggregate diagnostic counters are independently readable on other threads.
/// </remarks>
public sealed class NativeBufferBlocks : IDisposable
{
    private readonly List<ResourceResidencyEntry<int, NativeBufferBlock>?> _blocks = [];
    private readonly ID3D12Device _device;
    private readonly HeapType _heapType;
    private readonly int _maximumBlocks;
    private readonly ResourceResidencyCache<int, NativeBufferBlock> _residency;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly List<long> _usableSizes = [];
    private int _allocatedBlockCount;
    private long _allocatedBytes;
    private int _blockCount;
    private bool _stopping;

    /// <summary>Creates fixed physical-byte and slot limits without allocating native resources.</summary>
    /// <param name="device">Borrowed device retained until all block cleanup succeeds.</param>
    /// <param name="heapType">UPLOAD for persistent CPU mapping or DEFAULT for caller-recorded copies.</param>
    /// <param name="maximumBytes">Positive physical ceiling including aligned, reserved and retiring allocations.</param>
    /// <param name="maximumBlocks">Positive maximum stable slot count and concurrently charged block entries.</param>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit is not positive or the heap type is unsupported.</exception>
    public NativeBufferBlocks(ID3D12Device device, HeapType heapType, long maximumBytes,
        int maximumBlocks = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (heapType is not (HeapType.Upload or HeapType.Default))
        {
            throw new ArgumentOutOfRangeException(nameof(heapType),
                "Only UPLOAD and DEFAULT buffer heaps are supported.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBlocks);
        _device = device;
        _heapType = heapType;
        MaximumBytes = maximumBytes;
        _maximumBlocks = maximumBlocks;
        _residency = new ResourceResidencyCache<int, NativeBufferBlock>(maximumBytes, maximumBlocks);
    }

    /// <summary>Gets stable slots created so far, including holes; successful disposal clears the slot count.</summary>
    public int BlockCount => Volatile.Read(ref _blockCount);

    /// <summary>Gets complete charged physical bytes, including failed initialization or release retained for retry.</summary>
    public long AllocatedBytes => Volatile.Read(ref _allocatedBytes);

    /// <summary>Gets charged block entries, including those not yet published or awaiting successful release.</summary>
    public int AllocatedBlockCount => Volatile.Read(ref _allocatedBlockCount);

    /// <summary>Gets the immutable physical-byte ceiling, including after disposal.</summary>
    public long MaximumBytes { get; }

    /// <summary>Stops new access and retries every retained block release after caller-proven retirement of all native users.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <exception cref="AggregateException">One or more releases failed and remain owned with their complete charges.</exception>
    /// <remarks>
    ///     Same-thread repeated calls are safe. Failed disposal keeps slots reachable; successful disposal clears
    ///     them. This method neither submits work nor waits for GPU completion, and never disposes the borrowed device.
    /// </remarks>
    public void Dispose()
    {
        VerifyAccess();
        _stopping = true;
        try
        {
            _residency.Dispose();
            _blocks.Clear();
            _usableSizes.Clear();
            Volatile.Write(ref _blockCount, 0);
        }
        finally
        {
            UpdateStats();
        }
    }

    /// <summary>Queries the device's complete aligned committed allocation size without reserving bytes or changing slots.</summary>
    /// <param name="usableBytes">Positive logical buffer extent.</param>
    /// <returns>Positive measured native allocation bytes, including adapter-required alignment.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The usable extent is not positive.</exception>
    /// <exception cref="OverflowException">The reported physical allocation exceeds Int64.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The adapter rejects the description or access is outside the creating
    ///     thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    public long GetAllocationSize(long usableBytes)
    {
        VerifyOpen();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usableBytes);
        var description = ResourceDescription.Buffer(checked((ulong)usableBytes));
        var bytes = _device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (bytes is 0 or ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the native buffer allocation description.");
        }

        return checked((long)bytes);
    }

    /// <summary>Returns the existing exact resident block or admits and initializes new backing at the requested stable slot.</summary>
    /// <param name="blockIndex">Nonnegative stable slot below maximumBlocks.</param>
    /// <param name="usableBytes">Positive logical extent, identical to any earlier admitted extent for this slot.</param>
    /// <returns>A borrowed initialized block owned by this instance.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index or usable extent is invalid.</exception>
    /// <exception cref="ArgumentException">The slot was previously admitted at a different usable extent.</exception>
    /// <exception cref="NativeBufferBudgetExceededException">The measured block cannot fit the remaining physical budget.</exception>
    /// <exception cref="OverflowException">Slot or physical-size arithmetic exceeds its representable domain.</exception>
    /// <exception cref="AggregateException">Initialization failed and native cleanup also failed; ownership remains retained.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Access is outside the creating thread or the adapter rejects the
    ///     allocation.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <remarks>
    ///     Retries cleanup of a previously failed initialization or caller-proven retirement before rebacking.
    ///     It never retires a live resident block, evicts another slot, or infers GPU completion.
    /// </remarks>
    public NativeBufferBlock EnsureBlock(int blockIndex, long usableBytes)
    {
        VerifyOpen();
        ValidateIndex(blockIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usableBytes);
        var count = checked(blockIndex + 1);
        if (blockIndex < _usableSizes.Count && _usableSizes[blockIndex] != 0 &&
            _usableSizes[blockIndex] != usableBytes)
        {
            throw new ArgumentException("A stable buffer slot cannot change its admitted usable extent.",
                nameof(usableBytes));
        }

        var previous = blockIndex < _blocks.Count ? _blocks[blockIndex] : null;
        if (previous is { State: ResourceResidencyState.Resident })
        {
            return previous.Resource;
        }

        var allocationBytes = GetAllocationSize(usableBytes);
        if (previous is not null)
        {
            try
            {
                previous.ReleaseAfterRetirement();
            }
            finally
            {
                UpdateStats();
            }

            _blocks[blockIndex] = null;
        }

        if (allocationBytes > MaximumBytes - _residency.TotalBytes)
        {
            throw new NativeBufferBudgetExceededException(allocationBytes, MaximumBytes);
        }

        // Complete fallible slot growth before taking a reservation or creating a native child.
        _blocks.EnsureCapacity(count);
        _usableSizes.EnsureCapacity(count);
        while (_blocks.Count < count)
        {
            _blocks.Add(null);
            _usableSizes.Add(0);
        }

        Volatile.Write(ref _blockCount, _blocks.Count);
        var block = new NativeBufferBlock(this);
        var entry = _residency.Reserve(blockIndex, allocationBytes);
        _blocks[blockIndex] = entry;
        _usableSizes[blockIndex] = usableBytes;
        UpdateStats();
        try
        {
            entry.Attach(block);
            block.Initialize(_device, ResourceDescription.Buffer(checked((ulong)usableBytes)), _heapType);
            entry.MarkPrepared();
            entry.PublishPrepared();
            return block;
        }
        catch (Exception failure)
        {
            try
            {
                entry.ReleaseAfterRetirement();
                _blocks[blockIndex] = null;
            }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException("Native buffer initialization and retained cleanup both failed.",
                    failure, cleanupFailure);
            }

            throw;
        }
        finally
        {
            UpdateStats();
        }
    }

    /// <summary>Looks up only a published resident block; empty or retained failed entries are unavailable.</summary>
    /// <param name="index">Nonnegative slot below maximumBlocks; the slot need not have been created yet.</param>
    /// <param name="block">Borrowed exact resident block, or null when absent.</param>
    /// <returns>Whether the slot currently contains a published native block.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the configured slot domain.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    public bool TryGetBlock(int index, [NotNullWhen(true)] out NativeBufferBlock? block)
    {
        VerifyOpen();
        ValidateIndex(index);
        block = null;
        if (index >= _blocks.Count || _blocks[index] is not { State: ResourceResidencyState.Resident } entry)
        {
            return false;
        }

        block = entry.Resource;
        return true;
    }

    /// <summary>Releases an exact slot only after the caller proves all native users have retired.</summary>
    /// <param name="index">Nonnegative slot below maximumBlocks; missing or already empty slots are harmless.</param>
    /// <returns>The measured physical bytes returned, or zero for an absent block.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the configured slot domain.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <remarks>
    ///     A failed native release keeps its slot and full charge for retry. LRU eviction, recording abandonment
    ///     or an empty range allocator alone does not prove that all copies and draws have retired.
    /// </remarks>
    public long ReleaseBlockAfterRetirement(int index)
    {
        VerifyOpen();
        ValidateIndex(index);
        if (index >= _blocks.Count || _blocks[index] is not { } entry)
        {
            return 0;
        }

        try
        {
            entry.ReleaseAfterRetirement();
            _blocks[index] = null;
            return entry.AllocationBytes;
        }
        finally
        {
            UpdateStats();
        }
    }

    /// <summary>Rejects new native access after disposal begins, including access through a previously borrowed block.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    internal void VerifyOpen()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
    }

    /// <summary>Enforces the single thread responsible for native admission, mapping and retirement.</summary>
    /// <exception cref="InvalidOperationException">The current thread did not create this owner.</exception>
    internal void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Native buffer blocks belong to their creating thread.");
        }
    }

    /// <summary>Bounds stable slot metadata before any allocation, resize or native operation.</summary>
    /// <param name="index">Requested stable slot.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative or reaches the configured slot limit.</exception>
    private void ValidateIndex(int index)
    {
        if ((uint)index >= (uint)_maximumBlocks)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    /// <summary>Copies ledger counters on their owning thread so diagnostic readers never cross its ownership boundary.</summary>
    private void UpdateStats()
    {
        Volatile.Write(ref _allocatedBytes, _residency.TotalBytes);
        Volatile.Write(ref _allocatedBlockCount, _residency.EntryCount);
    }
}
