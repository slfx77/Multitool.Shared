using System.Security.Cryptography;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the real bounded hash/copy loop without allocating a policy-sized payload.</summary>
public sealed class VideoPosterContentHashTests
{
    /// <summary>Seekable hashing ignores the starting cursor, accepts short reads and rewinds both borrowed streams.</summary>
    [Fact]
    public async Task SeekableShortReadsHashEntireInputAndRewind()
    {
        byte[] bytes = [1, 2, 3, 4, 5];
        using var input = new VideoPosterHashTestStream(bytes, maximumRead: 2) { Position = 3 };
        using var snapshot = new MemoryStream();
        var digest = await VideoPosterContentHash.ReadAsync(input, snapshot, TestContext.Current.CancellationToken);
        Assert.Equal(SHA256.HashData(bytes), digest);
        Assert.Equal(bytes, snapshot.ToArray());
        Assert.Equal(0, input.Position);
        Assert.Equal(0, snapshot.Position);
        Assert.False(input.Disposed);
        Assert.True(snapshot.CanWrite);
    }

    /// <summary>An unknown-length input at the exact cap requires one final EOF probe but never exceeds that cap on disk.</summary>
    [Fact]
    public async Task NonseekableExactCapReadsEofAndRewindsSnapshotOnly()
    {
        byte[] bytes = [1, 2, 3, 4, 5, 6, 7, 8];
        using var input = new VideoPosterHashTestStream(bytes, seekable: false, maximumRead: 4);
        using var snapshot = new MemoryStream();
        var digest = await VideoPosterContentHash.ReadAsync(input, snapshot, 8, TestContext.Current.CancellationToken);
        Assert.Equal(SHA256.HashData(bytes), digest);
        Assert.Equal(bytes, snapshot.ToArray());
        Assert.Equal(3, input.ReadCalls);
        Assert.Equal(8, input.BytesRead);
        Assert.Equal(0, snapshot.Position);
        Assert.False(input.Disposed);
    }

    /// <summary>An empty nonseekable stream hashes the empty sequence and leaves an empty rewindable snapshot.</summary>
    [Fact]
    public async Task EmptyNonseekableInputIsValid()
    {
        using var input = new VideoPosterHashTestStream([], seekable: false);
        using var snapshot = new MemoryStream();
        var digest = await VideoPosterContentHash.ReadAsync(input, snapshot, TestContext.Current.CancellationToken);
        Assert.Equal(SHA256.HashData(Array.Empty<byte>()), digest);
        Assert.Equal(0, snapshot.Length);
        Assert.Equal(1, input.ReadCalls);
    }

    /// <summary>Unknown-length overflow consumes exactly the first excess byte and does not hash or write it.</summary>
    [Fact]
    public async Task NonseekableOverflowIsRejectedWithoutWritingExcess()
    {
        byte[] bytes = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        using var input = new VideoPosterHashTestStream(bytes, seekable: false, maximumRead: 4);
        using var snapshot = new MemoryStream();
        await Assert.ThrowsAsync<NotSupportedException>(() => VideoPosterContentHash.ReadAsync(
            input, snapshot, 8, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(9, input.BytesRead);
        Assert.Equal(bytes[..8], snapshot.ToArray());
        Assert.False(input.Disposed);
    }

    /// <summary>The fixed public cap rejects a known oversize source before reading any payload.</summary>
    [Fact]
    public async Task KnownOversizeLengthDeclinesWithoutReading()
    {
        Assert.Equal(512L * 1024 * 1024, VideoPosterContentHash.MaximumSnapshotBytes);
        using var input = new VideoPosterHashTestStream([1], reportedLength: VideoPosterContentHash.MaximumSnapshotBytes + 1);
        using var snapshot = new MemoryStream();
        await Assert.ThrowsAsync<NotSupportedException>(() => VideoPosterContentHash.ReadAsync(
            input, snapshot, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, input.ReadCalls);
        Assert.Equal(0, snapshot.Length);
    }

    /// <summary>Nonseekable inputs are refused unless the decoder will receive a seekable protected copy.</summary>
    [Fact]
    public async Task NonseekableInputRequiresSnapshot()
    {
        using var input = new VideoPosterHashTestStream([1], seekable: false);
        await Assert.ThrowsAsync<ArgumentException>(() => VideoPosterContentHash.ReadAsync(
            input, null, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, input.ReadCalls);
    }

    /// <summary>Declared seekable length remains a truncation guard rather than accepting a shorter digest.</summary>
    [Fact]
    public async Task TruncatedSeekableInputDoesNotReturnPartialHash()
    {
        using var input = new VideoPosterHashTestStream([1, 2], reportedLength: 3);
        using var snapshot = new MemoryStream();
        await Assert.ThrowsAsync<EndOfStreamException>(() => VideoPosterContentHash.ReadAsync(
            input, snapshot, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(2, snapshot.Length);
        Assert.Equal(2, input.Position);
    }

    /// <summary>Changing seekable length during the final read cannot silently identify a partial source.</summary>
    [Fact]
    public async Task ChangedSeekableLengthIsRejected()
    {
        using var input = new VideoPosterHashTestStream([1, 2]);
        input.AfterRead = () => input.ReportedLength = 3;
        using var snapshot = new MemoryStream();
        await Assert.ThrowsAsync<IOException>(() => VideoPosterContentHash.ReadAsync(
            input, snapshot, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(2, input.Position);
    }

    /// <summary>Cancellation immediately after an underlying read prevents its bytes reaching the snapshot.</summary>
    [Fact]
    public async Task CancellationAfterReadPreservesCallerTokenAndBorrowedOwners()
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new VideoPosterHashTestStream([1, 2, 3], seekable: false, maximumRead: 1)
        {
            AfterRead = cancellation.Cancel
        };
        using var snapshot = new MemoryStream();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => VideoPosterContentHash.ReadAsync(
            input, snapshot, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(1, input.BytesRead);
        Assert.Equal(0, snapshot.Length);
        Assert.False(input.Disposed);
    }

    /// <summary>Payloads larger than a copy block never cause larger underlying requests or whole-payload scratch copies.</summary>
    [Fact]
    public async Task UnknownLengthRequestsRemainBounded()
    {
        var bytes = new byte[VideoPosterContentHash.BufferBytes * 2 + 7];
        bytes[^1] = 91;
        using var input = new VideoPosterHashTestStream(bytes, seekable: false);
        using var snapshot = new MemoryStream();
        var digest = await VideoPosterContentHash.ReadAsync(input, snapshot, TestContext.Current.CancellationToken);
        Assert.Equal(SHA256.HashData(bytes), digest);
        Assert.Equal(VideoPosterContentHash.BufferBytes, input.LargestRequest);
        Assert.Equal(bytes, snapshot.ToArray());
    }

    /// <summary>The internal test seam cannot widen or disable the public temporary-disk policy.</summary>
    /// <param name="limit">An invalid test-only cap.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(536870913L)]
    public async Task InvalidTestCapsAreRefused(long limit)
    {
        using var input = new VideoPosterHashTestStream([]);
        using var snapshot = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => VideoPosterContentHash.ReadAsync(
            input, snapshot, limit, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, input.ReadCalls);
    }
}
