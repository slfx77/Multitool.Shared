// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>
///     Checks best-fit byte placement, stable blocks, exact ownership and arithmetic rejection without a native
///     device.
/// </summary>
public sealed class ByteArenaAllocatorTests
{
    /// <summary>Invalid standard extents and non-power-of-two alignments never create usable allocators.</summary>
    /// <param name="blockSize">Invalid standard extent or extent smaller than the alignment.</param>
    /// <param name="alignment">Requested alignment.</param>
    [Theory]
    [InlineData(0L, 16)]
    [InlineData(-1L, 16)]
    [InlineData(15L, 16)]
    [InlineData(256L, 0)]
    [InlineData(256L, -16)]
    [InlineData(256L, 3)]
    public void InvalidConstructionIsRejected(long blockSize, int alignment)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteArenaAllocator(blockSize, alignment));
    }

    /// <summary>Offsets and accounting retain requested sizes separately from aligned range lengths.</summary>
    [Fact]
    public void AllocationRetainsAlignmentSizeIdentityAndStatistics()
    {
        var arena = new ByteArenaAllocator(271);
        Assert.Equal(256, arena.BlockSize);
        Assert.Equal(0, arena.BlockCount);
        var first = arena.Allocate(1);
        var second = arena.Allocate(17);

        Assert.Equal(0, first.BlockIndex);
        Assert.Equal(0, first.Offset);
        Assert.Equal(1, first.Size);
        Assert.Equal(16, first.AlignedSize);
        Assert.Equal(16, second.Offset);
        Assert.Equal(17, second.Size);
        Assert.Equal(32, second.AlignedSize);
        Assert.True(second.AllocationId > first.AllocationId);
        Assert.Equal(48, arena.AllocatedBytes);
        Assert.Equal(2, arena.AllocationCount);
        Assert.Equal(48, arena.PeakAllocatedBytes);
        Assert.Equal(208, arena.FreeBytesInBlock(0));
        arena.Free(first);
        arena.Free(second);
        Assert.Equal(0, arena.AllocatedBytes);
        Assert.Equal(0, arena.AllocationCount);
        Assert.Equal(48, arena.PeakAllocatedBytes);
        Assert.True(arena.IsBlockEmpty(0));
    }

    /// <summary>An oversized query cannot leave a virtual slot, peak or identity that changes a later small allocation.</summary>
    [Fact]
    public void ColdPlanDoesNotPublishAnOversizedSlot()
    {
        var arena = new ByteArenaAllocator(256);
        Assert.Equal((0, 528L), arena.PlanAllocation(513));
        Assert.Equal((0, 256L), arena.PlanAllocation(16));
        Assert.Equal(0, arena.BlockCount);
        Assert.Equal(0, arena.AllocationCount);
        Assert.Equal(0L, arena.AllocatedBytes);
        Assert.Equal(0L, arena.PeakAllocatedBytes);

        var allocation = arena.Allocate(16);
        Assert.Equal(0, allocation.BlockIndex);
        Assert.Equal(256L, arena.BlockSizeOf(0));
        Assert.Equal(0L, allocation.Offset);
        Assert.Equal(1UL, allocation.AllocationId);
        Assert.Equal(16L, arena.PeakAllocatedBytes);
    }

    /// <summary>A nonmutating plan uses the same global best fit while preserving the larger empty slot.</summary>
    [Fact]
    public void PlanSelectsTheTightestExistingSpanWithoutConsumingIt()
    {
        var arena = new ByteArenaAllocator(256);
        var whole = arena.Allocate(256);
        var partial = arena.Allocate(200);
        arena.Free(whole);

        Assert.Equal((1, 256L), arena.PlanAllocation(33));
        Assert.Equal((1, 256L), arena.PlanAllocation(48));
        Assert.Equal(2, arena.BlockCount);
        Assert.Equal(1, arena.AllocationCount);
        Assert.Equal(208L, arena.AllocatedBytes);
        Assert.Equal(464L, arena.PeakAllocatedBytes);
        Assert.Equal(48L, arena.FreeBytesInBlock(1));
        Assert.True(arena.IsBlockEmpty(0));
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(partial));

        var actual = arena.Allocate(33);
        Assert.Equal(1, actual.BlockIndex);
        Assert.Equal(208L, actual.Offset);
        Assert.Equal(partial.AllocationId + 1, actual.AllocationId);
        Assert.True(arena.IsBlockEmpty(0));
    }

    /// <summary>Queries retain dedicated slot extents and reject malformed sizes without changing placement.</summary>
    [Fact]
    public void PlanRetainsDedicatedExtentAndRejectsInvalidSizesWithoutMutation()
    {
        var arena = new ByteArenaAllocator(256);
        var dedicated = arena.Allocate(513);
        arena.Free(dedicated);
        Assert.Equal((0, 528L), arena.PlanAllocation(16));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.PlanAllocation(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.PlanAllocation(-1));
        Assert.Throws<OverflowException>(() => arena.PlanAllocation(long.MaxValue));
        Assert.Equal(1, arena.BlockCount);
        Assert.Equal(0, arena.AllocationCount);
        Assert.Equal(0L, arena.AllocatedBytes);
        Assert.Equal(528L, arena.PeakAllocatedBytes);
        Assert.Equal(528L, arena.FreeBytesInBlock(0));

        var next = arena.Allocate(16);
        Assert.Equal(0, next.BlockIndex);
        Assert.Equal(dedicated.AllocationId + 1, next.AllocationId);
    }

    /// <summary>Both neighbors coalesce regardless of return order, allowing one full-block allocation at the old slot.</summary>
    /// <param name="firstIndex">First returned quarter.</param>
    /// <param name="secondIndex">Second returned quarter.</param>
    /// <param name="thirdIndex">Third returned quarter.</param>
    /// <param name="fourthIndex">Last returned quarter.</param>
    [Theory]
    [InlineData(0, 2, 1, 3)]
    [InlineData(3, 1, 2, 0)]
    [InlineData(0, 1, 2, 3)]
    [InlineData(3, 2, 1, 0)]
    public void ReturnedNeighborsCoalesce(int firstIndex, int secondIndex, int thirdIndex, int fourthIndex)
    {
        var arena = new ByteArenaAllocator(256);
        var quarters = Enumerable.Range(0, 4).Select(_ => arena.Allocate(64)).ToArray();
        foreach (var index in new[] { firstIndex, secondIndex, thirdIndex, fourthIndex })
        {
            arena.Free(quarters[index]);
        }

        Assert.True(arena.IsBlockEmpty(0));
        var whole = arena.Allocate(256);
        Assert.Equal(0, whole.BlockIndex);
        Assert.Equal(0, whole.Offset);
        Assert.Equal(1, arena.BlockCount);
        Assert.Equal(256, arena.AllocatedBytes);
    }

    /// <summary>The tightest interval across all blocks preserves a fully drained block for native backing reclamation.</summary>
    [Fact]
    public void GlobalBestFitPreservesEmptyBlocks()
    {
        var arena = new ByteArenaAllocator(256);
        var firstBlock = arena.Allocate(256);
        var secondBlock = arena.Allocate(200);
        arena.Free(firstBlock);

        var exactTail = arena.Allocate(48);

        Assert.Equal(1, secondBlock.BlockIndex);
        Assert.Equal(1, exactTail.BlockIndex);
        Assert.Equal(208, exactTail.Offset);
        Assert.True(arena.IsBlockEmpty(0));
        Assert.Equal(2, arena.BlockCount);
    }

    /// <summary>Best fit chooses a tighter non-exact interval, with stable block/offset ordering for equal candidates.</summary>
    [Fact]
    public void NonExactFitsAndTiesUseDeterministicPlacement()
    {
        var arena = new ByteArenaAllocator(256);
        var firstHole = arena.Allocate(64);
        arena.Allocate(64);
        var equalHole = arena.Allocate(64);
        arena.Allocate(64);
        var secondBlock = arena.Allocate(160);
        arena.Free(firstHole);
        arena.Free(equalHole);

        var selected = arena.Allocate(48);
        var next = arena.Allocate(48);

        Assert.Equal(1, secondBlock.BlockIndex);
        Assert.Equal(0, selected.BlockIndex);
        Assert.Equal(0, selected.Offset);
        Assert.Equal(0, next.BlockIndex);
        Assert.Equal(128, next.Offset);
        Assert.Equal(2, arena.BlockCount);
    }

    /// <summary>Oversized blocks preserve their original extent and remain reusable after their entire contents retire.</summary>
    [Fact]
    public void DedicatedBlocksReuseStableSlotsAndAcceptSmallerRanges()
    {
        var arena = new ByteArenaAllocator(256);
        var oversized = arena.Allocate(513);
        var standard = arena.Allocate(256);
        Assert.Equal(528, arena.BlockSizeOf(oversized.BlockIndex));
        Assert.Equal(256, arena.BlockSizeOf(standard.BlockIndex));
        arena.Free(oversized);
        var prefix = arena.Allocate(320);
        var tail = arena.Allocate(208);
        Assert.Equal(oversized.BlockIndex, prefix.BlockIndex);
        Assert.Equal(oversized.BlockIndex, tail.BlockIndex);
        Assert.Equal(320, tail.Offset);
        Assert.Equal(2, arena.BlockCount);
        arena.Free(prefix);
        arena.Free(tail);
        Assert.True(arena.IsBlockEmpty(oversized.BlockIndex));
        Assert.Equal(528, arena.BlockSizeOf(oversized.BlockIndex));
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(standard));
    }

    /// <summary>Default, foreign, duplicate and recycled tokens cannot alter live ranges in either diagnostic mode.</summary>
    /// <param name="strictValidation">Whether optional overlap scanning is enabled.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OwnershipIsAlwaysChecked(bool strictValidation)
    {
        var arena = new ByteArenaAllocator(256) { StrictValidation = strictValidation };
        var other = new ByteArenaAllocator(256);
        var own = arena.Allocate(64);
        var foreign = other.Allocate(64);
        Assert.Equal(own.AllocationId, foreign.AllocationId);
        Assert.NotEqual(own, foreign);
        Assert.Equal(ByteArenaLiveness.Untracked, arena.QueryLiveness(default));
        Assert.Throws<ArgumentException>(() => arena.Free(default));
        Assert.Throws<ArgumentException>(() => arena.Free(foreign));
        Assert.Throws<ArgumentException>(() => arena.QueryLiveness(foreign));
        Assert.Equal(64, arena.AllocatedBytes);
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(own));
        arena.Free(own);
        Assert.Equal(ByteArenaLiveness.NotLive, arena.QueryLiveness(own));
        Assert.Throws<InvalidOperationException>(() => arena.Free(own));
        var replacement = arena.Allocate(64);
        Assert.Equal(own.Offset, replacement.Offset);
        Assert.Equal(ByteArenaLiveness.Recycled, arena.QueryLiveness(own));
        Assert.Throws<InvalidOperationException>(() => arena.Free(own));
        Assert.Equal(64, arena.AllocatedBytes);
        Assert.Equal(1, arena.AllocationCount);
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(replacement));
        Assert.Equal(ByteArenaLiveness.Live, other.QueryLiveness(foreign));
        arena.Free(replacement);
        Assert.True(arena.IsBlockEmpty(0));
    }

    /// <summary>Changing optional diagnostics never loses ownership of ranges issued before or after the change.</summary>
    [Fact]
    public void DiagnosticToggleDoesNotInvalidatePriorAllocations()
    {
        var arena = new ByteArenaAllocator(256);
        var before = arena.Allocate(64);
        arena.StrictValidation = true;
        var during = arena.Allocate(64);
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(before));
        arena.Free(before);
        arena.StrictValidation = false;
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(during));
        arena.Free(during);
        Assert.True(arena.IsBlockEmpty(0));
    }

    /// <summary>
    ///     Alignment and aggregate-byte overflow leave block metadata, counters and the next allocation identity
    ///     unchanged.
    /// </summary>
    [Fact]
    public void RejectedRequestsCannotPartiallyMutateTheAllocator()
    {
        var arena = new ByteArenaAllocator(256);
        var first = arena.Allocate(32);
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.Allocate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.Allocate(-1));
        Assert.Throws<OverflowException>(() => arena.Allocate(long.MaxValue));
        Assert.Throws<OverflowException>(() => arena.Allocate(long.MaxValue - 15));
        Assert.Equal(1, arena.BlockCount);
        Assert.Equal(1, arena.AllocationCount);
        Assert.Equal(32, arena.AllocatedBytes);
        Assert.Equal(224, arena.FreeBytesInBlock(0));
        var next = arena.Allocate(16);
        Assert.Equal(first.AllocationId + 1, next.AllocationId);
        Assert.Equal(32, next.Offset);
        Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(first));
    }

    /// <summary>The full Int64 extent is representable at unit alignment and remains eligible for best-fit reuse.</summary>
    [Fact]
    public void FullLongExtentDoesNotOverflowOrDisappearFromBestFit()
    {
        var arena = new ByteArenaAllocator(long.MaxValue, 1);
        var whole = arena.Allocate(long.MaxValue);
        Assert.Equal(long.MaxValue, arena.AllocatedBytes);
        Assert.Throws<OverflowException>(() => arena.Allocate(1));
        Assert.Equal(1, arena.BlockCount);
        arena.Free(whole);
        Assert.Equal(long.MaxValue, arena.FreeBytesInBlock(0));

        var prefix = arena.Allocate(long.MaxValue - 1);
        var lastByte = arena.Allocate(1);
        Assert.Equal(0, prefix.BlockIndex);
        Assert.Equal(0, lastByte.BlockIndex);
        Assert.Equal(long.MaxValue - 1, lastByte.Offset);
        Assert.Equal(1, arena.BlockCount);
        arena.Free(lastByte);
        arena.Free(prefix);
        Assert.True(arena.IsBlockEmpty(0));
        Assert.Equal(long.MaxValue, arena.PeakAllocatedBytes);
    }

    /// <summary>The largest already-aligned request remains valid without an unnecessary intermediate alignment overflow.</summary>
    [Fact]
    public void LargestSixteenByteAlignedRangeRemainsValid()
    {
        const long largestAligned = long.MaxValue - 15;
        var arena = new ByteArenaAllocator(long.MaxValue);
        var whole = arena.Allocate(largestAligned);
        Assert.Equal(largestAligned, whole.AlignedSize);
        Assert.Equal(largestAligned, arena.BlockSize);
        Assert.Equal(largestAligned, arena.AllocatedBytes);
        Assert.Throws<OverflowException>(() => arena.Allocate(16));
        Assert.Equal(1, arena.BlockCount);
        arena.Free(whole);
        var reused = arena.Allocate(largestAligned);
        Assert.Equal(whole.BlockIndex, reused.BlockIndex);
        Assert.Equal(0, reused.Offset);
        Assert.Equal(1, arena.BlockCount);
    }

    /// <summary>Invalid slot queries cannot be mistaken for drained backing, while ordinary queries reject missing slots.</summary>
    [Fact]
    public void MissingBlockQueriesAreExplicit()
    {
        var arena = new ByteArenaAllocator(256);
        Assert.False(arena.IsBlockEmpty(-1));
        Assert.False(arena.IsBlockEmpty(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.BlockSizeOf(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.FreeBytesInBlock(-1));
        arena.Allocate(16);
        Assert.False(arena.IsBlockEmpty(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.FreeBytesInBlock(1));
    }

    /// <summary>Foreign-thread mutation is rejected while aggregate diagnostic reads remain safe and leave the owner usable.</summary>
    [Fact]
    public void CreatingThreadOwnsMutationAndLiveness()
    {
        var arena = new ByteArenaAllocator(256);
        var allocation = arena.Allocate(64);
        Exception? allocateFailure = null, freeFailure = null, queryFailure = null, diagnosticFailure = null;
        Exception? planFailure = null;
        long observedBytes = -1;
        var thread = new Thread(() =>
        {
            planFailure = Record.Exception(() => arena.PlanAllocation(16));
            allocateFailure = Record.Exception(() => arena.Allocate(16));
            freeFailure = Record.Exception(() => arena.Free(allocation));
            queryFailure = Record.Exception(() => arena.QueryLiveness(allocation));
            diagnosticFailure = Record.Exception(() => arena.StrictValidation = true);
            observedBytes = arena.AllocatedBytes;
        });
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(planFailure);
        Assert.IsType<InvalidOperationException>(allocateFailure);
        Assert.IsType<InvalidOperationException>(freeFailure);
        Assert.IsType<InvalidOperationException>(queryFailure);
        Assert.IsType<InvalidOperationException>(diagnosticFailure);
        Assert.Equal(64, observedBytes);
        Assert.False(arena.StrictValidation);
        arena.Free(allocation);
        Assert.True(arena.IsBlockEmpty(0));
    }

    /// <summary>A deterministic mixed workload preserves a complete, nonoverlapping partition through fragmentation and reuse.</summary>
    [Fact]
    public void ChurnPreservesEveryLiveRangeAndBlockPartition()
    {
        var random = new Random(0x5A17);
        var arena = new ByteArenaAllocator(256) { StrictValidation = true };
        var live = new List<ByteArenaAllocation>();
        for (var operation = 0; operation < 1200; operation++)
        {
            if (live.Count == 0 || random.Next(100) < 55)
            {
                live.Add(arena.Allocate(random.Next(1, 769)));
            }
            else
            {
                var index = random.Next(live.Count);
                arena.Free(live[index]);
                live.RemoveAt(index);
            }

            if (operation % 16 == 0)
            {
                AssertPartition(arena, live);
            }
        }

        AssertPartition(arena, live);
        foreach (var allocation in live)
        {
            arena.Free(allocation);
        }

        live.Clear();
        AssertPartition(arena, live);
        for (var block = 0; block < arena.BlockCount; block++)
        {
            Assert.True(arena.IsBlockEmpty(block));
        }
    }

    /// <summary>
    ///     Checks range identity, bounds, overlap and per-block conservation independently of the allocator's free-list
    ///     layout.
    /// </summary>
    /// <param name="arena">Allocator under test.</param>
    /// <param name="live">Only ranges not yet returned by the test workload.</param>
    private static void AssertPartition(ByteArenaAllocator arena, List<ByteArenaAllocation> live)
    {
        Assert.Equal(live.Count, arena.AllocationCount);
        Assert.Equal(live.Sum(static allocation => allocation.AlignedSize), arena.AllocatedBytes);
        for (var block = 0; block < arena.BlockCount; block++)
        {
            var ordered = live.Where(allocation => allocation.BlockIndex == block)
                .OrderBy(static allocation => allocation.Offset).ToArray();
            long previousEnd = 0;
            foreach (var allocation in ordered)
            {
                Assert.Equal(ByteArenaLiveness.Live, arena.QueryLiveness(allocation));
                Assert.Equal(0, allocation.Offset % 16);
                Assert.Equal(0, allocation.AlignedSize % 16);
                Assert.True(allocation.Size > 0 && allocation.Size <= allocation.AlignedSize);
                Assert.True(allocation.Offset >= previousEnd);
                previousEnd = checked(allocation.Offset + allocation.AlignedSize);
                Assert.True(previousEnd <= arena.BlockSizeOf(block));
            }

            Assert.Equal(arena.BlockSizeOf(block),
                ordered.Sum(static allocation => allocation.AlignedSize) + arena.FreeBytesInBlock(block));
            Assert.Equal(ordered.Length == 0, arena.IsBlockEmpty(block));
        }
    }
}
