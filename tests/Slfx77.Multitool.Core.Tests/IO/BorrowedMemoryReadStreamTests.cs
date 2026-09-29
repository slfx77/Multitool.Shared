using System.Buffers;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Checks borrowed-memory boundaries, independent cursors, lifetime and cancellation.</summary>
public sealed class BorrowedMemoryReadStreamTests
{
    /// <summary>Reads only a supplied slice and leaves neighboring destination bytes and sibling cursors untouched.</summary>
    [Fact]
    public void SlicesAreBorrowedWithoutCopyingAndHaveIndependentCursors()
    {
        byte[] bytes = [10, 11, 12, 13, 14, 15, 16, 17];
        using var first = new BorrowedMemoryReadStream(bytes.AsMemory(2, 4));
        using var second = new BorrowedMemoryReadStream(bytes.AsMemory(3, 2));
        byte[] destination = [255, 255, 255, 255, 255, 255, 255, 255];

        Assert.Equal(4, first.Length);
        Assert.Equal(4, first.Read(destination, 2, 6));
        Assert.Equal(new byte[] { 255, 255, 12, 13, 14, 15, 255, 255 }, destination);
        Assert.Equal(4, first.Position);
        Assert.Equal(0, first.Read(destination));
        Assert.Equal(-1, first.ReadByte());
        Assert.Equal(0, second.Position);
        Assert.Equal(13, second.ReadByte());

        // No read overlaps this caller-owned mutation; a borrowed cursor must not retain an earlier copy.
        bytes[2] = 90;
        first.Position = 0;
        Assert.Equal(90, first.ReadByte());
        Assert.Equal(1, second.Position);
        Assert.Equal(14, second.ReadByte());
    }

    /// <summary>Accepts non-array-backed memory and disposes only the cursor, preserving its manager and siblings.</summary>
    [Fact]
    public async Task MemoryManagerRangesRemainBorrowedAfterCursorDisposal()
    {
        using var manager = new TestMemoryManager([20, 21, 22, 23, 24]);
        ReadOnlyMemory<byte> memory = manager.Memory.Slice(1, 3);
        Assert.False(MemoryMarshal.TryGetArray(memory, out _));
        var first = new BorrowedMemoryReadStream(memory);
        await using var sibling = new BorrowedMemoryReadStream(memory);
        var destination = new byte[5];
        Assert.Equal(3, await first.ReadAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 21, 22, 23, 0, 0 }, destination);

        first.Dispose();
        await first.DisposeAsync();
        Assert.False(first.CanRead);
        Assert.False(first.CanSeek);
        Assert.False(manager.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => first.ReadByte());
        Assert.Throws<ObjectDisposedException>(() => first.Length);
        Assert.Throws<ObjectDisposedException>(() => first.Position = 0);
        Assert.Throws<ObjectDisposedException>(() => first.Seek(0, SeekOrigin.Begin));
        Assert.Throws<ObjectDisposedException>(() => first.Flush());
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            _ = await first.ReadAsync(destination, TestContext.Current.CancellationToken));
        Assert.Equal(21, sibling.ReadByte());
        Assert.Equal(24, manager.GetSpan()[4]);
    }

    /// <summary>All seek origins are relative to the slice, and invalid or overflowing requests preserve the cursor.</summary>
    [Fact]
    public void SeekAndPositionStayInsideTheBorrowedRange()
    {
        using var stream = new BorrowedMemoryReadStream(new byte[] { 30, 31, 32, 33, 34 }.AsMemory(1, 3));
        Assert.Equal(1, stream.Seek(1, SeekOrigin.Begin));
        Assert.Equal(32, stream.ReadByte());
        Assert.Equal(0, stream.Seek(-2, SeekOrigin.Current));
        Assert.Equal(2, stream.Seek(-1, SeekOrigin.End));
        Assert.Equal(33, stream.ReadByte());
        Assert.Equal(3, stream.Seek(0, SeekOrigin.End));
        Assert.Throws<IOException>(() => stream.Seek(1, SeekOrigin.End));
        Assert.Throws<IOException>(() => stream.Seek(-4, SeekOrigin.End));
        Assert.Throws<IOException>(() => stream.Seek(long.MaxValue, SeekOrigin.Current));
        Assert.Throws<ArgumentException>(() => stream.Seek(0, (SeekOrigin)17));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Position = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Position = 4);
        Assert.Equal(3, stream.Position);
        stream.Position = 0;
        Assert.Equal(31, stream.ReadByte());
    }

    /// <summary>Canceled reads preserve their exact token, destination and position, while later reads remain usable.</summary>
    /// <param name="arrayOverload">Whether to exercise the compatibility array overload.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationDoesNotConsumeBorrowedBytes(bool arrayOverload)
    {
        await using var stream = new BorrowedMemoryReadStream(new byte[] { 40, 41, 42 });
        var canceled = new CancellationToken(true);
        byte[] destination = [255, 255];
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            if (arrayOverload)
            {
                // Exercise the compatibility array overload rather than its preferred memory replacement.
#pragma warning disable CA1835
                _ = await stream.ReadAsync(destination, 0, destination.Length, canceled);
#pragma warning restore CA1835
            }
            else
            {
                _ = await stream.ReadAsync(destination.AsMemory(), canceled);
            }
        });
        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(new byte[] { 255, 255 }, destination);
        Assert.Equal(0, stream.Position);
        Assert.Equal(2, await stream.ReadAsync(destination.AsMemory(), TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 40, 41 }, destination);
        Assert.Equal(2, stream.Position);
    }

    /// <summary>Empty ranges and destinations return EOF without consuming any neighboring bytes.</summary>
    [Fact]
    public async Task EmptyRangesAndDestinationsPreserveBounds()
    {
        await using var empty = new BorrowedMemoryReadStream(ReadOnlyMemory<byte>.Empty);
        await using var nonempty = new BorrowedMemoryReadStream(new byte[] { 50, 51 });
        Assert.Equal(0, empty.Length);
        Assert.Equal(0, empty.Seek(0, SeekOrigin.End));
        Assert.Equal(-1, empty.ReadByte());
        Assert.Equal(0, empty.Read(new byte[1]));
        Assert.Equal(0, await empty.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
        Assert.Equal(0, nonempty.Read(Span<byte>.Empty));
        Assert.Equal(0, await nonempty.ReadAsync(Memory<byte>.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(0, nonempty.Position);
        Assert.Equal(50, nonempty.ReadByte());
    }

    /// <summary>Mutations are rejected and invalid destination segments never consume the borrowed source.</summary>
    [Fact]
    public void WritesAndInvalidDestinationsCannotChangeTheSource()
    {
        byte[] bytes = [60, 61];
        using var stream = new BorrowedMemoryReadStream(bytes);
        Assert.True(stream.CanRead);
        Assert.True(stream.CanSeek);
        Assert.False(stream.CanWrite);
        stream.Flush();
        Assert.Throws<NotSupportedException>(() => stream.SetLength(1));
        Assert.Throws<NotSupportedException>(() => stream.Write(bytes, 0, 1));
        Assert.Throws<NotSupportedException>(() => stream.WriteByte(0));
        Assert.Throws<ArgumentNullException>(() => stream.Read(null!, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Read(bytes, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => stream.Read(bytes, 1, 2));
        Assert.Equal(new byte[] { 60, 61 }, bytes);
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Exposes managed bytes through a memory manager whose memory does not expose an array segment.</summary>
    private sealed class TestMemoryManager : MemoryManager<byte>
    {
        private readonly byte[] _bytes;

        /// <summary>Accepts the caller's test bytes without copying.</summary>
        /// <param name="bytes">The storage presented by this manager.</param>
        public TestMemoryManager(byte[] bytes)
        {
            _bytes = bytes;
        }

        /// <summary>Whether the manager owner, rather than a borrowed cursor, requested disposal.</summary>
        public bool IsDisposed { get; private set; }

        /// <summary>Exposes the original bytes while their owner remains live.</summary>
        /// <returns>The manager's source span.</returns>
        public override Span<byte> GetSpan()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return _bytes;
        }

        /// <summary>Rejects pinning because cursor reads require only managed spans.</summary>
        /// <param name="elementIndex">The unsupported pin location.</param>
        /// <returns>No handle is produced.</returns>
        /// <exception cref="NotSupportedException">This test owner does not provide pins.</exception>
        public override MemoryHandle Pin(int elementIndex = 0)
        {
            throw new NotSupportedException();
        }

        /// <summary>Has no pin to release.</summary>
        public override void Unpin()
        {
        }

        /// <summary>Records disposal of the actual memory owner.</summary>
        /// <param name="disposing">Whether explicit managed disposal was requested.</param>
        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
        }
    }
}
