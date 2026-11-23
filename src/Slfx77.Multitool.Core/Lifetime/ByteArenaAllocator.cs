// SPDX-License-Identifier: 0BSD
// Adapted from owned BethesdaMultitool GeometryArenaAllocator.cs at 2eda79590be618aa23ea7ee726c7aa03b74546e5:
// src/BethesdaMultitool/Core/Formats/Nif/Rendering/Gpu/D3D12/GeometryArenaAllocator.cs
// SHA-256: 9cdadabe8ee801f33aa06da48ecbcf556babcd08fbcf721b4090d6c4964c9b36.
// Uses the owner's approved 0BSD disposition; no third-party algorithm implementation is imported.

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Allocates aligned byte ranges using global best-fit within stable, reusable block slots.</summary>
/// <remarks>
///     This is portable address-space bookkeeping, not a native allocator or a physical-memory budget.
///     Callers supply backing and retain each allocation until all of its users have retired. Returning
///     every range makes a block empty but does not prove that independently recorded copies have retired.
///     Standard blocks grow on demand; oversized requests receive larger blocks that remain reusable.
///     With B historical block slots and F total free spans, placement search takes O(B + F + 1) time,
///     including full blocks. Allocation additionally pays live-map lookup and occasional metadata growth.
///     Retained metadata uses O(C_free + C_live + B) space for aggregate free-list and live-map capacities.
///     Free takes expected O(F_b + 1) time for one block's F_b spans, including lookup and list movement;
///     pathological live-map collisions add O(L) time for L live allocations. See docs/byte-arena-allocation.md.
///     Exact ownership is always checked. Optional diagnostics add a full free-span scan on return.
///     Mutation and block/liveness queries belong to the creating thread. Aggregate counters may be read
///     from other threads for diagnostics; multiple counter reads are not a coherent snapshot.
/// </remarks>
public sealed class ByteArenaAllocator
{
    private readonly int _alignment;
    private readonly List<long> _blockSizes = [];
    private readonly List<List<ByteArenaFreeSpan>> _blocks = [];
    private readonly Dictionary<(int Block, long Offset), ulong> _liveAllocations = [];
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private long _allocatedBytes;
    private int _allocationCount;
    private int _blockCount;
    private ulong _lastAllocationId;
    private long _peakAllocatedBytes;
    private bool _strictValidation;

    /// <summary>Creates empty address-space bookkeeping without allocating any native resources.</summary>
    /// <param name="blockSize">Positive standard block size, rounded down to an alignment multiple.</param>
    /// <param name="alignment">Positive power of two used for offsets and range lengths.</param>
    /// <exception cref="ArgumentOutOfRangeException">Alignment is invalid or no aligned bytes fit the block size.</exception>
    public ByteArenaAllocator(long blockSize, int alignment = 16)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockSize);
        if (alignment <= 0 || (alignment & (alignment - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(alignment), "Alignment must be a positive power of two.");
        }

        _alignment = alignment;
        BlockSize = blockSize & ~((long)alignment - 1);
        if (BlockSize == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(blockSize), "The block size is smaller than its alignment.");
        }
    }

    /// <summary>Gets or sets additional free-list overlap diagnostics; exact ownership validation is always enabled.</summary>
    /// <exception cref="InvalidOperationException">The setter is called outside the creating thread.</exception>
    public bool StrictValidation
    {
        get => _strictValidation;
        set
        {
            VerifyAccess();
            _strictValidation = value;
        }
    }

    /// <summary>Gets the immutable aligned standard block size; dedicated blocks may be larger.</summary>
    public long BlockSize { get; }

    /// <summary>Gets the number of stable block slots, including empty slots whose backing may have been released.</summary>
    public int BlockCount => Volatile.Read(ref _blockCount);

    /// <summary>Gets the current live aligned byte count; this excludes free holes and physical backing alignment.</summary>
    public long AllocatedBytes => Volatile.Read(ref _allocatedBytes);

    /// <summary>Gets the number of exact live allocation identities.</summary>
    public int AllocationCount => Volatile.Read(ref _allocationCount);

    /// <summary>Gets the largest simultaneous live aligned byte count observed by this allocator.</summary>
    public long PeakAllocatedBytes => Volatile.Read(ref _peakAllocatedBytes);

    /// <summary>Returns a block's usable extent, which remains stable after the block becomes empty.</summary>
    /// <param name="blockIndex">Previously created block slot.</param>
    /// <returns>Standard or dedicated usable byte count.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The slot does not exist.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public long BlockSizeOf(int blockIndex)
    {
        VerifyAccess();
        ValidateBlockIndex(blockIndex);
        return _blockSizes[blockIndex];
    }

    /// <summary>Inspects the next best-fit block without reserving a range or changing allocator metadata.</summary>
    /// <param name="size">Positive requested bytes before alignment.</param>
    /// <returns>The selected existing slot and its usable extent, or the next slot and required new extent.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested size is not positive.</exception>
    /// <exception cref="OverflowException">The aligned request would exceed Int64.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <remarks>
    ///     The result remains valid only until the next mutation. This query takes O(B + F + 1) time
    ///     for B historical block slots and F free spans, including visits to full blocks. It allocates no storage
    ///     and changes no slots, counters, peaks or identities.
    /// </remarks>
    public (int BlockIndex, long BlockSize) PlanAllocation(long size)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var alignedSize = AlignUp(size);
        FindBestSpan(alignedSize, out var blockIndex, out _);
        return blockIndex < 0
            ? (_blocks.Count, Math.Max(BlockSize, alignedSize))
            : (blockIndex, _blockSizes[blockIndex]);
    }

    /// <summary>Reserves the tightest free span across all blocks, appending a block only when no span fits.</summary>
    /// <param name="size">Positive requested bytes before alignment.</param>
    /// <returns>An immutable exact-owner token with a new monotonic identity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested size is not positive.</exception>
    /// <exception cref="OverflowException">Alignment, total live bytes, metadata counts or allocation identities overflow.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <remarks>
    ///     Equal-size spans prefer the earliest block and then its earliest offset. Rejected arithmetic
    ///     requests do not change counters, blocks, free spans or allocation identities.
    /// </remarks>
    public ByteArenaAllocation Allocate(long size)
    {
        VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var alignedSize = AlignUp(size);
        var allocatedBytes = checked(_allocatedBytes + alignedSize);
        var allocationId = checked(_lastAllocationId + 1);
        var allocationCount = checked(_liveAllocations.Count + 1);
        FindBestSpan(alignedSize, out var blockIndex, out var spanIndex);
        var appendBlock = blockIndex < 0;
        List<ByteArenaFreeSpan>? appendedSpans = null;
        var newBlockSize = Math.Max(BlockSize, alignedSize);
        if (appendBlock)
        {
            var blockCount = checked(_blocks.Count + 1);
            _blocks.EnsureCapacity(blockCount);
            _blockSizes.EnsureCapacity(blockCount);
            appendedSpans = new List<ByteArenaFreeSpan>(1) { new(0, newBlockSize) };
            blockIndex = _blocks.Count;
            spanIndex = 0;
        }

        _liveAllocations.EnsureCapacity(allocationCount);
        var spans = appendedSpans ?? _blocks[blockIndex];
        var offset = spans[spanIndex].Offset;
        var allocation = new ByteArenaAllocation(this, blockIndex, offset, size, alignedSize, allocationId);
        _liveAllocations.Add((blockIndex, offset), allocationId);
        if (appendBlock)
        {
            _blocks.Add(spans);
            _blockSizes.Add(newBlockSize);
        }

        TakeFromSpan(spans, spanIndex, alignedSize);
        _lastAllocationId = allocationId;
        Volatile.Write(ref _allocatedBytes, allocatedBytes);
        Volatile.Write(ref _allocationCount, allocationCount);
        Volatile.Write(ref _blockCount, _blocks.Count);
        Volatile.Write(ref _peakAllocatedBytes, Math.Max(_peakAllocatedBytes, allocatedBytes));
        return allocation;
    }

    /// <summary>Returns one exact live range and coalesces its immediately adjacent free spans.</summary>
    /// <param name="allocation">Unmodified token issued by this allocator, after all users have retired.</param>
    /// <exception cref="ArgumentException">The token is default or belongs to another allocator.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The range was already returned or recycled, diagnostics detect
    ///     overlapping free spans, or access is outside the creating thread.
    /// </exception>
    /// <remarks>
    ///     Invalid ownership is rejected without mutation regardless of StrictValidation. This method does
    ///     not establish GPU completion and does not release native backing.
    /// </remarks>
    public void Free(ByteArenaAllocation allocation)
    {
        VerifyAccess();
        ValidateOwner(allocation);
        var key = (allocation.BlockIndex, allocation.Offset);
        if (!_liveAllocations.TryGetValue(key, out var liveId) || liveId != allocation.AllocationId)
        {
            throw new InvalidOperationException("The exact byte-arena allocation is no longer live.");
        }

        var spans = _blocks[allocation.BlockIndex];
        var index = FindInsertionIndex(spans, allocation.Offset);
        var end = checked(allocation.Offset + allocation.AlignedSize);
        var allocatedBytes = checked(_allocatedBytes - allocation.AlignedSize);
        if (_strictValidation)
        {
            ValidateFreeSpans(spans, allocation.Offset, end);
        }

        var mergeLeft = index > 0 && checked(spans[index - 1].Offset + spans[index - 1].Length) == allocation.Offset;
        var mergeRight = index < spans.Count && spans[index].Offset == end;
        var mergedStart = mergeLeft ? spans[index - 1].Offset : allocation.Offset;
        var mergedEnd = mergeRight ? checked(spans[index].Offset + spans[index].Length) : end;
        var merged = new ByteArenaFreeSpan(mergedStart, checked(mergedEnd - mergedStart));
        if (!mergeLeft && !mergeRight)
        {
            spans.EnsureCapacity(checked(spans.Count + 1));
        }

        if (mergeLeft)
        {
            spans[index - 1] = merged;
            if (mergeRight)
            {
                spans.RemoveAt(index);
            }
        }
        else if (mergeRight)
        {
            spans[index] = merged;
        }
        else
        {
            spans.Insert(index, merged);
        }

        _liveAllocations.Remove(key);
        Volatile.Write(ref _allocatedBytes, allocatedBytes);
        Volatile.Write(ref _allocationCount, _liveAllocations.Count);
    }

    /// <summary>Distinguishes the exact live token from a returned range or a new allocation at its old start.</summary>
    /// <param name="allocation">An issued token, or default for an explicit untracked value.</param>
    /// <returns>Exact liveness; tracking is active regardless of StrictValidation.</returns>
    /// <exception cref="ArgumentException">A nondefault token belongs to another allocator.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public ByteArenaLiveness QueryLiveness(in ByteArenaAllocation allocation)
    {
        VerifyAccess();
        if (allocation == default)
        {
            return ByteArenaLiveness.Untracked;
        }

        ValidateOwner(allocation);
        if (!_liveAllocations.TryGetValue((allocation.BlockIndex, allocation.Offset), out var liveId))
        {
            return ByteArenaLiveness.NotLive;
        }

        return liveId == allocation.AllocationId ? ByteArenaLiveness.Live : ByteArenaLiveness.Recycled;
    }

    /// <summary>Counts currently free usable bytes in a block without making any native backing decision.</summary>
    /// <param name="blockIndex">Existing stable block slot.</param>
    /// <returns>The sum of coalesced free intervals.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The slot does not exist.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    public long FreeBytesInBlock(int blockIndex)
    {
        VerifyAccess();
        ValidateBlockIndex(blockIndex);
        long total = 0;
        foreach (var span in _blocks[blockIndex])
        {
            total = checked(total + span.Length);
        }

        return total;
    }

    /// <summary>Checks whether a stable slot contains no live ranges; nonexistent slots are never empty blocks.</summary>
    /// <param name="blockIndex">Block slot to inspect.</param>
    /// <returns>True only for one free interval covering the complete existing block.</returns>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <remarks>Other owners may still retain copy commands or staging. This result alone is not retirement proof.</remarks>
    public bool IsBlockEmpty(int blockIndex)
    {
        VerifyAccess();
        if ((uint)blockIndex >= (uint)_blocks.Count)
        {
            return false;
        }

        var spans = _blocks[blockIndex];
        return spans.Count == 1 && spans[0].Offset == 0 && spans[0].Length == _blockSizes[blockIndex];
    }

    /// <summary>Finds the smallest fitting interval, preferring the earliest slot and offset for ties.</summary>
    /// <param name="alignedSize">Checked positive aligned request.</param>
    /// <param name="blockIndex">Selected block, or minus one when no existing interval fits.</param>
    /// <param name="spanIndex">Selected interval index, or minus one when no interval fits.</param>
    private void FindBestSpan(long alignedSize, out int blockIndex, out int spanIndex)
    {
        blockIndex = -1;
        spanIndex = -1;
        var bestLength = long.MaxValue;
        for (var block = 0; block < _blocks.Count; block++)
        {
            var spans = _blocks[block];
            for (var span = 0; span < spans.Count; span++)
            {
                var length = spans[span].Length;
                if (length < alignedSize || (blockIndex >= 0 && length >= bestLength))
                {
                    continue;
                }

                blockIndex = block;
                spanIndex = span;
                bestLength = length;
                if (length == alignedSize)
                {
                    return;
                }
            }
        }
    }

    /// <summary>Removes the front of a known fitting interval without allocating additional metadata.</summary>
    /// <param name="spans">Block's sorted free intervals.</param>
    /// <param name="index">Known fitting interval index.</param>
    /// <param name="alignedSize">Positive length no greater than the interval.</param>
    private static void TakeFromSpan(List<ByteArenaFreeSpan> spans, int index, long alignedSize)
    {
        var span = spans[index];
        if (span.Length == alignedSize)
        {
            spans.RemoveAt(index);
        }
        else
        {
            spans[index] = new ByteArenaFreeSpan(span.Offset + alignedSize, span.Length - alignedSize);
        }
    }

    /// <summary>Finds the first free interval starting at or after an allocation's offset.</summary>
    /// <param name="spans">Sorted intervals in one block.</param>
    /// <param name="offset">Offset of the range being returned.</param>
    /// <returns>Insertion position between zero and the interval count.</returns>
    private static int FindInsertionIndex(List<ByteArenaFreeSpan> spans, long offset)
    {
        var first = 0;
        var end = spans.Count;
        while (first < end)
        {
            var middle = first + (end - first) / 2;
            if (spans[middle].Offset < offset)
            {
                first = middle + 1;
            }
            else
            {
                end = middle;
            }
        }

        return first;
    }

    /// <summary>Checks optional whole-block overlap diagnostics before returning an exact live range.</summary>
    /// <param name="spans">Current free intervals.</param>
    /// <param name="start">Start of the range being returned.</param>
    /// <param name="end">Checked exclusive end of the range.</param>
    /// <exception cref="InvalidOperationException">The range overlaps an existing free interval.</exception>
    private static void ValidateFreeSpans(List<ByteArenaFreeSpan> spans, long start, long end)
    {
        foreach (var span in spans)
        {
            if (start < checked(span.Offset + span.Length) && span.Offset < end)
            {
                throw new InvalidOperationException("The byte-arena range overlaps an existing free interval.");
            }
        }
    }

    /// <summary>Rounds a positive byte count up without permitting signed wraparound.</summary>
    /// <param name="value">Positive request already validated by Allocate.</param>
    /// <returns>The least alignment multiple at least as large as the request.</returns>
    /// <exception cref="OverflowException">The aligned range would exceed Int64.</exception>
    private long AlignUp(long value)
    {
        return checked(value + (_alignment - 1)) & ~((long)_alignment - 1);
    }

    /// <summary>Rejects default and foreign allocation tokens before touching the live map.</summary>
    /// <param name="allocation">Incoming immutable allocation token.</param>
    /// <exception cref="ArgumentException">The token was not issued by this allocator.</exception>
    private void ValidateOwner(in ByteArenaAllocation allocation)
    {
        if (!allocation.BelongsTo(this))
        {
            throw new ArgumentException("The byte-arena allocation belongs to another allocator or is default.",
                nameof(allocation));
        }
    }

    /// <summary>Rejects indexes outside the stable block table.</summary>
    /// <param name="blockIndex">Requested block slot.</param>
    /// <exception cref="ArgumentOutOfRangeException">The slot does not exist.</exception>
    private void ValidateBlockIndex(int blockIndex)
    {
        if ((uint)blockIndex >= (uint)_blocks.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(blockIndex));
        }
    }

    /// <summary>Prevents concurrent mutation and liveness inspection from outside the creating thread.</summary>
    /// <exception cref="InvalidOperationException">The current thread did not create the allocator.</exception>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Byte-arena ownership is restricted to its creating thread.");
        }
    }
}
