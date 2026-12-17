using Microsoft.Win32.SafeHandles;
using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks actual file-range boundaries, borrowed ownership, cancellation and independent cursors.</summary>
public sealed class ReadOnlyFileRangeStreamTests
{
    /// <summary>Reads only the declared bytes and leaves neighboring destination bytes and the owner cursor intact.</summary>
    [Fact]
    public void ReadsRespectRangeAndDestinationBoundaries()
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        using var range = new ReadOnlyFileRangeStream(fixture.Handle, 7, 5);
        var ownerPosition = fixture.OwnerPosition;
        var destination = Enumerable.Repeat((byte)255, 12).ToArray();

        Assert.Equal(5, range.Read(destination, 2, 8));
        Assert.Equal(fixture.Bytes[7..12], destination[2..7]);
        Assert.All(destination[..2], value => Assert.Equal(255, value));
        Assert.All(destination[7..], value => Assert.Equal(255, value));
        Assert.Equal(5, range.Position);
        Assert.Equal(0, range.Read(destination));
        Assert.Equal(-1, range.ReadByte());
        Assert.Equal(ownerPosition, fixture.OwnerPosition);
        Assert.True(range.CanRead);
        Assert.True(range.CanSeek);
        Assert.False(range.CanWrite);
        Assert.Throws<NotSupportedException>(() => range.SetLength(1));
        Assert.Throws<NotSupportedException>(() => range.Write(destination, 0, 1));
    }

    /// <summary>Supports all bounded seek origins while invalid and overflowing seeks leave the cursor unchanged.</summary>
    [Fact]
    public void SeekIsRelativeToTheRangeAndRejectsInvalidResults()
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        using var range = new ReadOnlyFileRangeStream(fixture.Handle, 4, 9);
        Assert.Equal(2, range.Seek(2, SeekOrigin.Begin));
        Assert.Equal(fixture.Bytes[6], range.ReadByte());
        Assert.Equal(1, range.Seek(-2, SeekOrigin.Current));
        Assert.Equal(8, range.Seek(-1, SeekOrigin.End));
        Assert.Equal(fixture.Bytes[12], range.ReadByte());
        Assert.Equal(9, range.Seek(0, SeekOrigin.End));
        Assert.Throws<IOException>(() => range.Seek(1, SeekOrigin.End));
        Assert.Throws<IOException>(() => range.Seek(-10, SeekOrigin.End));
        Assert.Throws<IOException>(() => range.Seek(long.MaxValue, SeekOrigin.Current));
        Assert.Throws<ArgumentException>(() => range.Seek(0, (SeekOrigin)17));
        Assert.Throws<ArgumentOutOfRangeException>(() => range.Position = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => range.Position = 10);
        Assert.Equal(9, range.Position);
        range.Position = 0;
        Assert.Equal(fixture.Bytes[4], range.ReadByte());
    }

    /// <summary>Rejects negative, outside-file and overflow-shaped ranges without closing the borrowed owner.</summary>
    /// <param name="offset">The invalid range start.</param>
    /// <param name="length">The invalid range length.</param>
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(33, 0)]
    [InlineData(32, 1)]
    [InlineData(1, long.MaxValue)]
    [InlineData(long.MaxValue, long.MaxValue)]
    public void InvalidRangesLeaveTheOwnerAvailable(long offset, long length)
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReadOnlyFileRangeStream(fixture.Handle, offset, length));
        Assert.False(fixture.Handle.IsClosed);
        using var valid = new ReadOnlyFileRangeStream(fixture.Handle, 0, 1);
        Assert.Equal(fixture.Bytes[0], valid.ReadByte());
    }

    /// <summary>Overlapping asynchronous streams keep independent positions and do not disturb their file owner.</summary>
    [Fact]
    public async Task ConcurrentStreamsHaveIndependentCursors()
    {
        using var fixture = new ReadOnlyFileRangeFixture(131072);
        await using var first = new ReadOnlyFileRangeStream(fixture.Handle, 17, 90000);
        await using var second = new ReadOnlyFileRangeStream(fixture.Handle, 1000, 60000);
        var ownerPosition = fixture.OwnerPosition;
        var firstBytes = new byte[90000];
        var secondBytes = new byte[60000];

        await Task.WhenAll(first.ReadExactlyAsync(firstBytes, TestContext.Current.CancellationToken).AsTask(),
            second.ReadExactlyAsync(secondBytes, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(fixture.Bytes[17..90017], firstBytes);
        Assert.Equal(fixture.Bytes[1000..61000], secondBytes);
        Assert.Equal(90000, first.Position);
        Assert.Equal(60000, second.Position);
        second.Position = 2;
        Assert.Equal(fixture.Bytes[1002], second.ReadByte());
        Assert.Equal(90000, first.Position);
        Assert.Equal(ownerPosition, fixture.OwnerPosition);
    }

    /// <summary>Canceled array and memory reads preserve the exact token, destination and cursor, and permit later reads.</summary>
    /// <param name="arrayOverload">Whether to exercise the compatibility array overload.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CanceledReadsPreserveTokenAndCursor(bool arrayOverload)
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        await using var range = new ReadOnlyFileRangeStream(fixture.Handle, 3, 4);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var bytes = new byte[] { 255, 255 };
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            if (arrayOverload)
            {
                // This case intentionally verifies the compatibility array overload.
#pragma warning disable CA1835
                _ = await range.ReadAsync(bytes, 0, bytes.Length, cancellation.Token);
#pragma warning restore CA1835
            }
            else
            {
                _ = await range.ReadAsync(bytes.AsMemory(), cancellation.Token);
            }
        });
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(new byte[] { 255, 255 }, bytes);
        Assert.Equal(0, range.Position);
        Assert.Equal(2, await range.ReadAsync(bytes.AsMemory(), TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Bytes[3..5], bytes);
    }

    /// <summary>Allows an empty range at physical EOF and zero-byte reads before logical EOF.</summary>
    [Fact]
    public async Task EmptyRangeAndEmptyDestinationsDoNotReadOutsideTheirBounds()
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        await using var empty = new ReadOnlyFileRangeStream(fixture.Handle, 32, 0);
        await using var nonempty = new ReadOnlyFileRangeStream(fixture.Handle, 2, 3);
        Assert.Equal(0, empty.Read(new byte[1]));
        Assert.Equal(0, await empty.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
        Assert.Equal(0, nonempty.Read(Span<byte>.Empty));
        Assert.Equal(0, await nonempty.ReadAsync(Memory<byte>.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(0, nonempty.Position);
        Assert.Equal(fixture.Bytes[2], nonempty.ReadByte());
    }

    /// <summary>
    ///     Reports premature physical EOF after returning valid surviving bytes, rather than silently shortening the
    ///     range.
    /// </summary>
    /// <param name="asynchronous">Whether to exercise the cancellable file-read path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TruncatedBackingFileFailsBeforeDeclaredEof(bool asynchronous)
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        await using var range = new ReadOnlyFileRangeStream(fixture.Handle, 4, 8);
        fixture.Truncate(6);
        var bytes = new byte[8];
        var read = asynchronous
            ? await range.ReadAsync(bytes.AsMemory(), TestContext.Current.CancellationToken)
            : range.Read(bytes);
        Assert.Equal(2, read);
        Assert.Equal(fixture.Bytes[4..6], bytes[..2]);
        if (asynchronous)
        {
            await Assert.ThrowsAsync<EndOfStreamException>(async () =>
                _ = await range.ReadAsync(bytes.AsMemory(), TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Throws<EndOfStreamException>(() => range.Read(bytes));
        }

        Assert.Equal(2, range.Position);
        range.Position = range.Length;
        Assert.Equal(-1, range.ReadByte());
    }

    /// <summary>Disposing a cursor twice leaves its borrowed handle and sibling range available.</summary>
    [Fact]
    public async Task DisposalDoesNotCloseTheBorrowedOwner()
    {
        using var fixture = new ReadOnlyFileRangeFixture();
        var first = new ReadOnlyFileRangeStream(fixture.Handle, 2, 4);
        await using var sibling = new ReadOnlyFileRangeStream(fixture.Handle, 5, 3);
        first.Dispose();
        await first.DisposeAsync();
        Assert.False(first.CanRead);
        Assert.False(first.CanSeek);
        Assert.False(fixture.Handle.IsClosed);
        Assert.Throws<ObjectDisposedException>(() => first.ReadByte());
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            _ = await first.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Bytes[5], sibling.ReadByte());
        var direct = new byte[1];
        Assert.Equal(1, RandomAccess.Read(fixture.Handle, direct, 8));
        Assert.Equal(fixture.Bytes[8], direct[0]);
    }

    /// <summary>Rejects absent, invalid and closed handles before retaining a cursor.</summary>
    [Fact]
    public void InvalidHandleStatesAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ReadOnlyFileRangeStream(null!, 0, 0));
        using var invalid = new SafeFileHandle(new IntPtr(-1), false);
        Assert.Throws<ArgumentException>(() => new ReadOnlyFileRangeStream(invalid, 0, 0));
        using var fixture = new ReadOnlyFileRangeFixture();
        fixture.Handle.Dispose();
        Assert.Throws<ObjectDisposedException>(() => new ReadOnlyFileRangeStream(fixture.Handle, 0, 0));
    }
}
