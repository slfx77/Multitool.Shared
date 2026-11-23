// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Identifies one immutable aligned byte range in one exact allocator.</summary>
/// <remarks>
///     Copying this value does not create another allocation. Coordinates remain readable after return for
///     diagnostics, but only the owning allocator can establish liveness. A default value owns no range.
///     The token provides no native resource, execution ordering or GPU-retirement proof.
/// </remarks>
public readonly record struct ByteArenaAllocation
{
    private readonly ByteArenaAllocator? _owner;

    /// <summary>Creates an allocation identity only after the allocator has checked its complete request.</summary>
    /// <param name="owner">Exact allocator admitting the range.</param>
    /// <param name="blockIndex">Stable block slot retained for the allocator's lifetime.</param>
    /// <param name="offset">Aligned byte offset within the block.</param>
    /// <param name="size">Original positive requested byte count.</param>
    /// <param name="alignedSize">Actual range length including trailing alignment padding.</param>
    /// <param name="allocationId">Nonzero identity never reused within this allocator.</param>
    internal ByteArenaAllocation(ByteArenaAllocator owner, int blockIndex, long offset,
        long size, long alignedSize, ulong allocationId)
    {
        _owner = owner;
        BlockIndex = blockIndex;
        Offset = offset;
        Size = size;
        AlignedSize = alignedSize;
        AllocationId = allocationId;
    }

    /// <summary>Gets the stable slot of the containing block.</summary>
    public int BlockIndex { get; }

    /// <summary>Gets the aligned byte offset within the block.</summary>
    public long Offset { get; }

    /// <summary>Gets the original requested byte count before alignment.</summary>
    public long Size { get; }

    /// <summary>Gets the complete byte range returned by Free, including alignment padding.</summary>
    public long AlignedSize { get; }

    /// <summary>Gets a nonzero monotonic identity within its exact allocator, or zero for a default value.</summary>
    public ulong AllocationId { get; }

    /// <summary>Checks allocator identity without granting ownership or modifying liveness.</summary>
    /// <param name="owner">Allocator checking an incoming value.</param>
    /// <returns>Whether this value was issued by that exact allocator.</returns>
    internal bool BelongsTo(ByteArenaAllocator owner)
    {
        return ReferenceEquals(_owner, owner);
    }
}
