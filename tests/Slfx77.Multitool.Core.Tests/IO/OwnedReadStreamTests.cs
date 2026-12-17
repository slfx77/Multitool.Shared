// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Checks independently positioned snapshot readers and retryable ownership at the read-stream boundary.</summary>
public sealed class OwnedReadStreamTests
{
    private static readonly byte[] SnapshotBytes = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];

    /// <summary>Overlapping snapshot ranges read independently without moving the existing cursor or closing sibling readers.</summary>
    [Fact]
    public async Task SnapshotRangesKeepIndependentReadOnlyCursors()
    {
        var token = TestContext.Current.CancellationToken;
        using var input = new MemoryStream(SnapshotBytes, false);
        using var snapshot = SeekableInputSnapshot.Create(input, SnapshotBytes.Length, token);
        snapshot.Stream.Position = 11;
        using var first = snapshot.OpenRead(2, 6, token);
        using var second = snapshot.OpenRead(5, 4, token);
        Assert.False(first.CanWrite);
        Assert.Equal(6, first.Length);
        Assert.Equal(2, first.ReadByte());
        Assert.Equal(5, second.ReadByte());
        var bytes = new byte[3];
        await first.ReadExactlyAsync(bytes, token);
        Assert.Equal([3, 4, 5], bytes);
        Assert.Equal(1, second.Position);
        Assert.Equal(11, snapshot.Stream.Position);
        Assert.Equal(5, first.Seek(-1, SeekOrigin.End));
        Assert.Equal(7, first.ReadByte());
        Assert.Equal(-1, first.ReadByte());
        Assert.Throws<NotSupportedException>(() => first.WriteByte(1));
        Assert.Throws<NotSupportedException>(() => first.SetLength(0));
        await first.DisposeAsync();
        second.Position = 0;
        Assert.Equal(5, second.ReadByte());
        Assert.True(input.CanRead);
    }

    /// <summary>Canceled admission and individual reads retain the exact token without canceling already admitted cursors.</summary>
    [Fact]
    public async Task SnapshotCancellationStaysWithAdmissionOrRead()
    {
        var token = TestContext.Current.CancellationToken;
        using var input = new MemoryStream(SnapshotBytes, false);
        using var snapshot = SeekableInputSnapshot.Create(input, SnapshotBytes.Length, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var admitted = snapshot.OpenRead(0, 4, cancellation.Token);
        using var sibling = snapshot.OpenRead(4, 4, token);
        Assert.Equal(0, admitted.ReadByte());
        await cancellation.CancelAsync();
        var admissionFailure =
            Assert.ThrowsAny<OperationCanceledException>(() => snapshot.OpenRead(0, 4, cancellation.Token));
        Assert.Equal(cancellation.Token, admissionFailure.CancellationToken);
        Assert.Equal(1, admitted.ReadByte());
        var buffer = new byte[2];
        var readFailure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            sibling.ReadAsync(buffer.AsMemory(), cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, readFailure.CancellationToken);
        Assert.Equal(0, sibling.Position);
        Assert.Equal(4, sibling.ReadByte());
        Assert.Equal(0, snapshot.Stream.ReadByte());
    }

    /// <summary>
    ///     The owning wrapper delegates cursor and per-read token behavior while closing cursor before owner exactly
    ///     once.
    /// </summary>
    [Fact]
    public async Task OwnedCursorDelegatesReadsAndRetiresInOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var events = new List<string>();
        var cursor = new OwnedReadTestStream("cursor", events);
        var owner = new OwnedReadTestStream("owner", events);
        await using (var stream = new OwnedReadStream(cursor, owner))
        {
            Assert.False(stream.CanWrite);
            Assert.Equal(4, stream.Length);
            Assert.Equal(10, stream.ReadByte());
            Assert.Equal(2, stream.Seek(2, SeekOrigin.Begin));
            var bytes = new byte[1];
            Assert.Equal(1, await stream.ReadAsync(bytes.AsMemory(), token));
            Assert.Equal(12, bytes[0]);
            Assert.Equal(token, cursor.LastReadToken);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            await cancellation.CancelAsync();
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                stream.ReadAsync(bytes.AsMemory(), cancellation.Token).AsTask());
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Equal(cancellation.Token, cursor.LastReadToken);
            Assert.Equal(3, stream.Position);
            Assert.Throws<NotSupportedException>(() => stream.WriteByte(1));
            Assert.Throws<NotSupportedException>(() => stream.SetLength(0));
        }

        Assert.Equal("cursor,owner", string.Join(',', events));
        Assert.Equal(1, cursor.DisposalAttempts);
        Assert.Equal(1, owner.DisposalAttempts);
    }

    /// <summary>A failed cleanup retains ownership and retries only the unfinished cursor or owner before closing permanently.</summary>
    /// <param name="failCursor">Whether the cursor, rather than its owner, fails the first cleanup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedRetirementRetriesOnlyUnfinishedResources(bool failCursor)
    {
        var events = new List<string>();
        var cursor = new OwnedReadTestStream("cursor", events) { FailuresRemaining = failCursor ? 1 : 0 };
        var owner = new OwnedReadTestStream("owner", events) { FailuresRemaining = failCursor ? 0 : 1 };
        using var stream = new OwnedReadStream(cursor, owner);

        var failure = Assert.Throws<IOException>(stream.Dispose);

        Assert.Same(failCursor ? cursor.Failure : owner.Failure, failure);
        Assert.False(stream.CanRead);
        Assert.Equal(1, cursor.DisposalAttempts);
        Assert.Equal(failCursor ? 0 : 1, owner.DisposalAttempts);
        await stream.DisposeAsync();
        await stream.DisposeAsync();
        Assert.Equal(failCursor ? "cursor,cursor,owner" : "cursor,owner,owner", string.Join(',', events));
        Assert.Equal(failCursor ? 2 : 1, cursor.DisposalAttempts);
        Assert.Equal(failCursor ? 1 : 2, owner.DisposalAttempts);
    }
}
