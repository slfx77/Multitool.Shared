// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained backing identity, independent admitted cursors and source retirement.</summary>
public sealed class RetainedReadOnlySourceTests
{
    /// <summary>Retirement rejects new reads immediately and waits for the final independently owned cursor.</summary>
    /// <param name="fileBacked">Whether the source retains a file handle or borrows memory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetirementWaitsForEveryCursorAndRepeatedDisposalIsHarmless(bool fileBacked)
    {
        using var fixture = new RetainedReadOnlySourceFixture(fileBacked);
        using var source = fixture.OpenSource();
        using var first = source.OpenRead(3, 5, TestContext.Current.CancellationToken);
        using var second = source.OpenRead(11, 7, TestContext.Current.CancellationToken);
        Assert.Equal(fixture.Bytes.Length, source.Length);

        source.Dispose();
        source.Dispose();
        var retirement = source.DisposeAsync().AsTask();
        var repeatedRetirement = source.DisposeAsync().AsTask();
        Assert.False(retirement.IsCompleted);
        Assert.False(repeatedRetirement.IsCompleted);
        Assert.Throws<ObjectDisposedException>(() => source.OpenRead(0, 1, TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Bytes[3], first.ReadByte());

        first.Dispose();
        await first.DisposeAsync();
        first.Dispose();
        Assert.False(retirement.IsCompleted);
        var bytes = new byte[7];
        await second.ReadExactlyAsync(bytes, TestContext.Current.CancellationToken);
        Assert.Equal(fixture.Bytes[11..18], bytes);
        Assert.Equal(-1, second.ReadByte());

        await second.DisposeAsync();
        second.Dispose();
        await Task.WhenAll(retirement, repeatedRetirement)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await source.DisposeAsync();
        Assert.Throws<ObjectDisposedException>(() => source.OpenRead(0, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Releasing an active owner's last cursor permits another range and never retires the source.</summary>
    /// <param name="fileBacked">Whether the source retains a file handle or borrows memory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReleasingCursorsLeavesAnActiveSourceAvailable(bool fileBacked)
    {
        using var fixture = new RetainedReadOnlySourceFixture(fileBacked);
        using var source = fixture.OpenSource();
        using (var first = source.OpenRead(1, 1, TestContext.Current.CancellationToken))
        {
            Assert.Equal(fixture.Bytes[1], first.ReadByte());
        }

        using (var second = source.OpenRead(8, 2, TestContext.Current.CancellationToken))
        {
            Assert.Equal(fixture.Bytes[8], second.ReadByte());
        }

        using (var empty = source.OpenRead(source.Length, 0, TestContext.Current.CancellationToken))
        {
            Assert.Equal(0, empty.Length);
            Assert.Equal(-1, empty.ReadByte());
        }

        await source.DisposeAsync();
        Assert.Throws<ObjectDisposedException>(() => source.OpenRead(0, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid and canceled range requests never retain a cursor or prevent immediate retirement.</summary>
    /// <param name="fileBacked">Whether the source retains a file handle or borrows memory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectedAdmissionsDoNotLeakSourceOwnership(bool fileBacked)
    {
        using var fixture = new RetainedReadOnlySourceFixture(fileBacked);
        using var source = fixture.OpenSource();
        (long Offset, long Length)[] invalidRanges =
            [(-1, 0), (0, -1), (33, 0), (32, 1), (1, long.MaxValue), (long.MaxValue, long.MaxValue)];
        foreach (var (offset, length) in invalidRanges)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                source.OpenRead(offset, length, TestContext.Current.CancellationToken));
        }

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var failure = Assert.ThrowsAny<OperationCanceledException>(() => source.OpenRead(2, 4, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        using (var valid = source.OpenRead(2, 4, TestContext.Current.CancellationToken))
        {
            Assert.Equal(fixture.Bytes[2], valid.ReadByte());
        }

        var retirement = source.DisposeAsync();
        Assert.True(retirement.IsCompletedSuccessfully);
        await retirement;
    }

    /// <summary>Replacing the pathname preserves original bytes for both existing and later admitted ranges.</summary>
    [Fact]
    public async Task ReplacingThePathDoesNotReplaceTheRetainedSource()
    {
        using var fixture = new RetainedReadOnlySourceFixture(true);
        using var source = fixture.OpenSource();
        using var existing = source.OpenRead(4, 8, TestContext.Current.CancellationToken);
        byte[] replacement = [201, 202, 203];
        fixture.ReplacePath(replacement);

        using var freshSource = fixture.OpenSource();
        using var freshRange = freshSource.OpenRead(0, freshSource.Length, TestContext.Current.CancellationToken);
        Assert.Equal(replacement.Length, freshSource.Length);
        var freshBytes = new byte[replacement.Length];
        await freshRange.ReadExactlyAsync(freshBytes, TestContext.Current.CancellationToken);
        Assert.Equal(replacement, freshBytes);
        Assert.Equal(fixture.Bytes.Length, source.Length);

        using var later = source.OpenRead(20, 6, TestContext.Current.CancellationToken);
        var existingBytes = new byte[8];
        var laterBytes = new byte[6];
        await existing.ReadExactlyAsync(existingBytes, TestContext.Current.CancellationToken);
        await later.ReadExactlyAsync(laterBytes, TestContext.Current.CancellationToken);
        Assert.Equal(fixture.Bytes[4..12], existingBytes);
        Assert.Equal(fixture.Bytes[20..26], laterBytes);
    }

    /// <summary>Memory ranges borrow their payload without copying it and expose a read-only MemoryStream cursor.</summary>
    [Fact]
    public void MemoryRangesAreReadOnlyAndDoNotCopyTheirPayload()
    {
        var bytes = new byte[1024 * 1024];
        bytes[11] = 71;
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        using var source = new RetainedReadOnlySource(bytes);
        using var range = source.OpenRead(11, bytes.Length - 11, TestContext.Current.CancellationToken);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        Assert.True(allocated < 64 * 1024, $"Opening borrowed memory allocated {allocated} bytes.");
        var memory = Assert.IsAssignableFrom<MemoryStream>(range);
        Assert.True(memory.CanRead);
        Assert.True(memory.CanSeek);
        Assert.False(memory.CanWrite);
        Assert.Equal(bytes.Length - 11, memory.Length);
        Assert.Equal(0, memory.Position);
        Assert.Equal(71, memory.ReadByte());
        Assert.False(memory.TryGetBuffer(out _));
        Assert.Throws<UnauthorizedAccessException>(() => memory.GetBuffer());
        Assert.Throws<NotSupportedException>(() => memory.WriteByte(3));
        Assert.Throws<NotSupportedException>(() => memory.Write(new byte[] { 4 }, 0, 1));
        Assert.Throws<NotSupportedException>(() => memory.SetLength(1));
        Assert.Equal(71, bytes[11]);
    }

    /// <summary>Nonzero-origin memory and file cursors seek relative to their ranges and cannot read neighboring bytes.</summary>
    /// <param name="fileBacked">Whether the source retains a file handle or borrows memory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RangedCursorsHaveBoundedRelativeSeekingAndReading(bool fileBacked)
    {
        using var fixture = new RetainedReadOnlySourceFixture(fileBacked);
        using var source = fixture.OpenSource();
        using var range = source.OpenRead(7, 5, TestContext.Current.CancellationToken);
        Assert.Equal(2, range.Seek(2, SeekOrigin.Begin));
        Assert.Equal(fixture.Bytes[9], range.ReadByte());
        Assert.Equal(1, range.Seek(-2, SeekOrigin.Current));
        Assert.Equal(4, range.Seek(-1, SeekOrigin.End));
        Assert.Equal(fixture.Bytes[11], range.ReadByte());
        Assert.Equal(5, range.Seek(0, SeekOrigin.End));
        Assert.Equal(-1, range.ReadByte());
        Assert.Throws<IOException>(() => range.Seek(1, SeekOrigin.End));
        Assert.Throws<IOException>(() => range.Seek(-6, SeekOrigin.End));
        Assert.Throws<IOException>(() => range.Seek(long.MaxValue, SeekOrigin.Current));
        Assert.Throws<ArgumentException>(() => range.Seek(0, (SeekOrigin)17));
        Assert.Throws<ArgumentOutOfRangeException>(() => range.Position = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => range.Position = 6);
        Assert.Equal(5, range.Position);

        range.Position = 0;
        var destination = Enumerable.Repeat((byte)255, 10).ToArray();
        Assert.Equal(5, await range.ReadAsync(destination.AsMemory(2, 7), TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Bytes[7..12], destination[2..7]);
        Assert.All(destination[..2], value => Assert.Equal(255, value));
        Assert.All(destination[7..], value => Assert.Equal(255, value));
        Assert.Equal(0, range.Read(destination));
        Assert.Equal(0, await range.ReadAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal(5, range.Position);
    }

    /// <summary>Dedicated concurrent readers seek and read distinct ranges without sharing cursor positions.</summary>
    /// <param name="fileBacked">Whether the source retains a file handle or borrows memory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentCursorsReadTheirOwnRanges(bool fileBacked)
    {
        using var fixture = new RetainedReadOnlySourceFixture(fileBacked, 131072);
        using var source = fixture.OpenSource();
        using var first = source.OpenRead(17, 90000, TestContext.Current.CancellationToken);
        using var second = source.OpenRead(1000, 60000, TestContext.Current.CancellationToken);
        using var start = new Barrier(2);
        var token = TestContext.Current.CancellationToken;
        var firstBytes = new byte[16 * 2048];
        var secondBytes = new byte[16 * 2048];
        var firstRead = Task.Factory.StartNew(() => ReadConcurrentRounds(first, firstBytes, start, token),
            token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var secondRead = Task.Factory.StartNew(() => ReadConcurrentRounds(second, secondBytes, start, token),
            token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        // Settle both workers before their shared rendezvous and cursors leave scope.
        await Task.WhenAll(firstRead, secondRead);

        Assert.Equal(fixture.Bytes[17..(17 + firstBytes.Length)], firstBytes);
        Assert.Equal(fixture.Bytes[1000..(1000 + secondBytes.Length)], secondBytes);
        Assert.Equal(firstBytes.Length, first.Position);
        Assert.Equal(secondBytes.Length, second.Position);
        first.Position = 4;
        Assert.Equal(fixture.Bytes[21], first.ReadByte());
        Assert.Equal(secondBytes.Length, second.Position);
    }

    /// <summary>A simultaneous open either retains usable bytes until release or fails as a retired admission.</summary>
    /// <param name="fileBacked">Whether the source retains a file handle or borrows memory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpeningWhileRetiringHasOnlyValidOwnershipOutcomes(bool fileBacked)
    {
        using var fixture = new RetainedReadOnlySourceFixture(fileBacked);
        var token = TestContext.Current.CancellationToken;
        for (var attempt = 0; attempt < 16; attempt++)
        {
            using var source = fixture.OpenSource();
            using var start = new Barrier(2);
            Stream? cursor = null;
            Task? retirement = null;
            var opening = Task.Factory.StartNew(() =>
            {
                Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(10), token));
                try
                {
                    cursor = source.OpenRead(5, 4, token);
                }
                catch (ObjectDisposedException)
                {
                }
            }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            var retiring = Task.Factory.StartNew(() =>
            {
                Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(10), token));
                retirement = source.DisposeAsync().AsTask();
            }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            try
            {
                await Task.WhenAll(opening, retiring);
                Assert.NotNull(retirement);
                Assert.Throws<ObjectDisposedException>(() => source.OpenRead(0, 1, token));
                if (cursor is not null)
                {
                    Assert.False(retirement.IsCompleted);
                    var bytes = new byte[4];
                    await cursor.ReadExactlyAsync(bytes, token);
                    Assert.Equal(fixture.Bytes[5..9], bytes);
                    cursor.Dispose();
                    await cursor.DisposeAsync();
                }

                await retirement.WaitAsync(TimeSpan.FromSeconds(10), token);
                await source.DisposeAsync();
            }
            finally
            {
                cursor?.Dispose();
            }
        }
    }

    /// <summary>Uses separate worker threads with a bounded rendezvous before every independent read.</summary>
    /// <param name="cursor">The cursor used only by this worker.</param>
    /// <param name="destination">The worker's separate destination.</param>
    /// <param name="start">The two-worker rendezvous, which avoids timing sleeps.</param>
    /// <param name="cancellationToken">The test cancellation token.</param>
    private static void ReadConcurrentRounds(Stream cursor, byte[] destination, Barrier start,
        CancellationToken cancellationToken)
    {
        for (var offset = 0; offset < destination.Length; offset += 2048)
        {
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(10), cancellationToken));
            cursor.Position = offset;
            cursor.ReadExactly(destination.AsSpan(offset, 2048));
        }
    }
}
