// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Exercises actual rental capacity, retirement and cross-request retention, without a renderer.</summary>
public sealed class MapTileBufferPoolTests
{
    /// <summary>
    ///     Checks live rentals never share an array and an exact-length returned array is reused with its dirty bytes
    ///     intact.
    /// </summary>
    [Fact]
    public void ExactLengthReturnsReuseDirtyBytesOnlyAfterOwnerRelease()
    {
        using var pool = new MapTileBufferPool(100, 4);
        var first = pool.Rent(17);
        first.Memory.Span.Fill(81);
        var identity = Array(first.Memory);
        using (var second = pool.Rent(17))
        {
            Assert.NotSame(identity, Array(second.Memory));
        }

        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.Memory);
        using var reused = pool.Rent(17);
        Assert.Same(identity, Array(reused.Memory));
        Assert.Equal(17, reused.Memory.Length);
        Assert.All(reused.Memory.ToArray(), b => Assert.Equal((byte)81, b));
        Assert.Equal(2, pool.Diagnostics.AllocatedArrays);
        Assert.Equal(1, pool.Diagnostics.Reuses);
    }

    /// <summary>
    ///     Checks source and scratch returns from separate requests share both idle-byte and idle-array caps and retain
    ///     separate rent counters.
    /// </summary>
    [Fact]
    public void AllSourcesAndScratchShareBothIdleCaps()
    {
        using var pool = new MapTileBufferPool(12, 2);
        using var a = pool.OpenRequest();
        using var b = pool.OpenRequest();
        var x = a.Source.Rent(4);
        var y = b.Source.Rent(8);
        var z = a.Scratch.Rent(4);
        Assert.Equal(16, pool.Diagnostics.LiveBytes);
        x.Dispose();
        y.Dispose();
        z.Dispose();
        Assert.Equal(12, pool.Diagnostics.IdleBytes);
        Assert.Equal(2, pool.Diagnostics.IdleArrays);
        Assert.Equal(2, pool.Diagnostics.SourceRents);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
    }

    /// <summary>Checks a rental larger than the idle-byte cap is usable at its requested length but is not cached on return.</summary>
    [Fact]
    public void OversizedRentalIsUsableButNotRetained()
    {
        using var pool = new MapTileBufferPool(8, 2);
        using (var owner = pool.Rent(9))
        {
            Assert.Equal(9, owner.Memory.Length);
        }

        Assert.Equal(9, pool.Diagnostics.AllocatedBytes);
        Assert.Equal(0, pool.Diagnostics.IdleBytes);
    }

    /// <summary>Checks either a zero idle-byte cap or zero idle-array cap prevents returned arrays from being retained.</summary>
    /// <param name="bytes">The idle-byte cap.</param>
    /// <param name="arrays">The idle-array cap.</param>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(32, 0)]
    public void EitherZeroCapDisablesRetention(long bytes, int arrays)
    {
        using var pool = new MapTileBufferPool(bytes, arrays);
        pool.Rent(8).Dispose();
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
    }

    /// <summary>
    ///     Checks closing a source rental capability rejects new source rents while preserving transferred memory and the
    ///     separate scratch capability.
    /// </summary>
    [Fact]
    public void ClosedProducerCapabilityDoesNotReleaseTransferredMemoryOrCloseScratch()
    {
        using var pool = new MapTileBufferPool(100, 5);
        using var request = pool.OpenRequest();
        using var owner = request.Source.Rent(4);
        owner.Memory.Span[0] = 17;
        request.Source.Dispose();
        Assert.Throws<ObjectDisposedException>(() => request.Source.Rent(4));
        Assert.Equal((byte)17, owner.Memory.Span[0]);
        using var scratch = request.Scratch.Rent(4);
        Assert.Equal(2, pool.Diagnostics.LiveArrays);
    }

    /// <summary>
    ///     Checks a pool reset rejects delayed source and scratch rents from an older request before allocation while a
    ///     new request can rent.
    /// </summary>
    [Fact]
    public void DispatchEpochRejectsDelayedOldSourceAndScratchRentsAfterReset()
    {
        using var pool = new MapTileBufferPool(100, 5);
        using var delayed = pool.OpenRequest();
        pool.Reset(true, 100, 5);
        Assert.Throws<ObjectDisposedException>(() => delayed.Source.Rent(4));
        Assert.Throws<ObjectDisposedException>(() => delayed.Scratch.Rent(4));
        Assert.Equal(0, pool.Diagnostics.AllocatedArrays);
        using var current = pool.OpenRequest();
        using var owner = current.Source.Rent(4);
        Assert.Equal(1, pool.Diagnostics.SourceRents);
    }

    /// <summary>
    ///     Checks reset preserves outstanding pixel contents and a late return from the old epoch cannot populate the new
    ///     idle cache.
    /// </summary>
    [Fact]
    public void LateOldReturnCannotRefillNewEpochAndCannotInvalidateLivePixels()
    {
        using var pool = new MapTileBufferPool(100, 5);
        using var request = pool.OpenRequest();
        var owner = request.Source.Rent(4);
        owner.Memory.Span.Fill(73);
        pool.Reset(false, 100, 5);
        Assert.All(owner.Memory.ToArray(), b => Assert.Equal((byte)73, b));
        pool.Reset(true, 100, 5);
        owner.Dispose();
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
    }

    /// <summary>
    ///     Checks old requests cannot add worker or UI conversion counts after an epoch reset, while a current request
    ///     can.
    /// </summary>
    [Fact]
    public void OldConversionCannotContaminateNewEpochCounters()
    {
        using var pool = new MapTileBufferPool(100, 5);
        using var old = pool.OpenRequest();
        old.RecordConversion(false);
        Assert.Equal(1, pool.Diagnostics.WorkerConversions);
        pool.Reset(true, 100, 5, true);
        old.RecordConversion(false);
        old.RecordConversion(true);
        Assert.Equal(0, pool.Diagnostics.WorkerConversions);
        Assert.Equal(0, pool.Diagnostics.UiConversions);
        using var current = pool.OpenRequest();
        current.RecordConversion(false);
        Assert.Equal(1, pool.Diagnostics.WorkerConversions);
    }

    /// <summary>
    ///     Checks pool disposal rejects new rents without invalidating outstanding memory and repeated owner disposal
    ///     leaves no live or idle bytes.
    /// </summary>
    [Fact]
    public void PoolDisposalRejectsRentsButOutstandingMemoryLivesUntilReturn()
    {
        var pool = new MapTileBufferPool(100, 5);
        using var request = pool.OpenRequest();
        var owner = request.Source.Rent(4);
        pool.Dispose();
        owner.Memory.Span[3] = 255;
        Assert.Throws<ObjectDisposedException>(() => pool.Rent(4));
        Assert.Throws<ObjectDisposedException>(() => request.Source.Rent(4));
        owner.Dispose();
        owner.Dispose();
        Assert.Equal(0, pool.Diagnostics.LiveBytes);
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
    }

    /// <summary>
    ///     Checks sixteen concurrent source rentals have distinct live arrays and duplicate disposal returns each array
    ///     once.
    /// </summary>
    /// <returns>Completion after concurrent rental and disposal tasks have finished.</returns>
    [Fact]
    public async Task ConcurrentSourcesNeverShareALiveArrayAndReturnOnce()
    {
        using var pool = new MapTileBufferPool(256, 32);
        using var request = pool.OpenRequest();
        var owners = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() => request.Source.Rent(8), TestContext.Current.CancellationToken)));
        Assert.Equal(16, owners.Select(o => Array(o.Memory)).Distinct(ReferenceEqualityComparer.Instance).Count());
        await Task.WhenAll(owners.Select(o => Task.Run(() =>
        {
            o.Dispose();
            o.Dispose();
        }, TestContext.Current.CancellationToken)));
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(16, pool.Diagnostics.IdleArrays);
    }

    /// <summary>Checks two streamers retain their own allowed idle bytes rather than sharing an implicit process-wide cap.</summary>
    [Fact]
    public void SeparateStreamersHaveSeparateBudgetsRatherThanAClaimedProcessCap()
    {
        using var a = new MapTileBufferPool(8, 1);
        using var b = new MapTileBufferPool(8, 1);
        a.Rent(8).Dispose();
        b.Rent(8).Dispose();
        Assert.Equal(16, a.Diagnostics.IdleBytes + b.Diagnostics.IdleBytes);
    }

    /// <summary>Checks a negative byte or array cap is refused when constructing the pool.</summary>
    /// <param name="bytes">The candidate idle-byte cap.</param>
    /// <param name="count">The candidate idle-array cap.</param>
    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void InvalidCapsAreRejected(long bytes, int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapTileBufferPool(bytes, count));
    }

    /// <summary>Extracts the backing array only after asserting that the rental occupies its entire array from offset zero.</summary>
    /// <param name="memory">The exact-size rental to inspect.</param>
    /// <returns>The original array used for identity comparisons.</returns>
    private static byte[] Array(Memory<byte> memory)
    {
        Assert.True(MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)memory, out var segment));
        Assert.Equal(0, segment.Offset);
        Assert.Equal(memory.Length, segment.Array!.Length);
        return segment.Array;
    }
}
