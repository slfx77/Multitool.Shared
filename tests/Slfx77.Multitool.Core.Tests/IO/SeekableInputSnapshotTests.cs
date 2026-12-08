// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Checks bounded snapshot reads, exact identity, borrowed ownership, and temporary-file retirement.</summary>
public sealed class SeekableInputSnapshotTests
{
    /// <summary>Forward-only partial reads produce a seekable, read-only copy without requesting large buffers.</summary>
    [Fact]
    public void ForwardOnlyInputIsCopiedInBoundedReads()
    {
        var bytes = Payload(200_003);
        using var input = new SnapshotInputTestStream(bytes, 701);
        using var tracker = new SnapshotTemporaryFileTracker();
        input.BeforeRead = tracker.Observe;
        var snapshot = SeekableInputSnapshot.Create(input, bytes.Length, tracker.Directory,
            TestContext.Current.CancellationToken);
        try
        {
            Assert.True(snapshot.Stream.CanSeek);
            Assert.True(snapshot.Stream.CanRead);
            Assert.False(snapshot.Stream.CanWrite);
            Assert.Equal(0, snapshot.Stream.Position);
            Assert.Equal(bytes.Length, snapshot.Length);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), snapshot.Sha256);
            Assert.InRange(input.MaximumRequested, 1, 64 * 1024);
            Assert.Equal(bytes.Length, input.Consumed);
            var copy = new byte[bytes.Length];
            snapshot.Stream.ReadExactly(copy);
            Assert.Equal(bytes, copy);
            snapshot.Stream.Position = 123;
            Assert.Equal(bytes[123], snapshot.Stream.ReadByte());
            Assert.Throws<NotSupportedException>(() => snapshot.Stream.WriteByte(1));
        }
        finally
        {
            snapshot.Dispose();
        }

        snapshot.Dispose();
        Assert.False(snapshot.Stream.CanRead);
        Assert.False(input.IsDisposed);
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>A seekable input copies only its remaining bytes and retains the original cursor advancement.</summary>
    [Fact]
    public void NonzeroInputOriginDefinesTheHashAndSnapshotExtent()
    {
        var bytes = Payload(97);
        using var input = new MemoryStream(bytes, false) { Position = 13 };
        using (var snapshot =
               SeekableInputSnapshot.Create(input, bytes.Length - 13, TestContext.Current.CancellationToken))
        {
            Assert.Equal(bytes.Length - 13, snapshot.Length);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes.AsSpan(13))), snapshot.Sha256);
            Assert.Equal(0, snapshot.Stream.Position);
            var copy = new byte[snapshot.Length];
            snapshot.Stream.ReadExactly(copy);
            Assert.Equal(bytes[13..], copy);
        }

        Assert.True(input.CanRead);
        Assert.Equal(bytes.Length, input.Position);
    }

    /// <summary>Advertised lengths never truncate or preallocate the snapshot.</summary>
    /// <param name="reportedLength">The invented input length.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(long.MaxValue)]
    public void InventedInputLengthIsIgnored(long reportedLength)
    {
        var bytes = Payload(503);
        using var input = new SnapshotInputTestStream(bytes, reportedLength: reportedLength);
        using var snapshot = SeekableInputSnapshot.Create(input, bytes.Length, TestContext.Current.CancellationToken);
        Assert.Equal(bytes.Length, snapshot.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), snapshot.Sha256);
        Assert.Equal(bytes.Length, input.Consumed);
    }

    /// <summary>The cap is enforced from actual reads, including a zero-byte cap and a misleading declared length.</summary>
    /// <param name="limit">The permitted byte extent.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(65_536)]
    public void OverflowConsumesAtMostOneExtraByteAndDeletesTemporaryFile(int limit)
    {
        using var input = new SnapshotInputTestStream(Payload(limit + 100), reportedLength: 0);
        using var tracker = new SnapshotTemporaryFileTracker();
        input.BeforeRead = tracker.Observe;
        Assert.Throws<NotSupportedException>(() =>
            SeekableInputSnapshot.Create(input, limit, tracker.Directory, TestContext.Current.CancellationToken));
        Assert.Equal(limit + 1, input.Consumed);
        Assert.InRange(input.MaximumRequested, 1, 64 * 1024);
        Assert.False(input.IsDisposed);
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>An empty remainder is valid at a zero cap and has the standard empty SHA-256.</summary>
    [Fact]
    public void EmptyInputIsAdmittedAtZeroLimit()
    {
        using var input = new SnapshotInputTestStream([]);
        using var snapshot = SeekableInputSnapshot.Create(input, 0, TestContext.Current.CancellationToken);
        Assert.Equal(0, snapshot.Length);
        Assert.Equal(0, snapshot.Stream.Position);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", snapshot.Sha256);
        Assert.Equal(-1, snapshot.Stream.ReadByte());
        Assert.False(input.IsDisposed);
    }

    /// <summary>Cancellation after an input read releases the temporary file and leaves the borrowed cursor advanced.</summary>
    [Fact]
    public void CancellationDuringCopyDeletesTemporaryFileWithoutClosingInput()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var input = new SnapshotInputTestStream(Payload(100_000), 4096);
        using var tracker = new SnapshotTemporaryFileTracker();
        input.BeforeRead = tracker.Observe;
        input.AfterRead = () =>
        {
            if (input.ReadCalls == 2)
            {
                cancellation.Cancel();
            }
        };
        Assert.ThrowsAny<OperationCanceledException>(() =>
            SeekableInputSnapshot.Create(input, 100_000, tracker.Directory, cancellation.Token));
        Assert.Equal(8192, input.Consumed);
        Assert.False(input.IsDisposed);
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>A source exception after partial copying propagates unchanged and retires the temporary file.</summary>
    [Fact]
    public void ReadFailureDeletesTemporaryFileWithoutClosingInput()
    {
        using var input = new SnapshotInputTestStream(Payload(100_000), 4096);
        using var tracker = new SnapshotTemporaryFileTracker();
        var failure = new IOException("controlled source read failure");
        input.BeforeRead = () =>
        {
            tracker.Observe();
            if (input.ReadCalls == 2)
            {
                throw failure;
            }
        };
        Assert.Same(failure, Assert.Throws<IOException>(() => SeekableInputSnapshot.Create(input, 100_000,
            tracker.Directory, TestContext.Current.CancellationToken)));
        Assert.Equal(4096, input.Consumed);
        Assert.False(input.IsDisposed);
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>Invalid inputs and canceled admission do not consume input bytes or create a temporary file.</summary>
    [Fact]
    public void ArgumentsAndCancellationAreValidatedBeforeCreation()
    {
        using var input = new SnapshotInputTestStream([1]);
        using var unreadable = new MemoryStream();
        unreadable.Dispose();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var tracker = new SnapshotTemporaryFileTracker();
        Assert.Throws<ArgumentNullException>(() =>
            SeekableInputSnapshot.Create(null!, 1, tracker.Directory, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SeekableInputSnapshot.Create(input, -1, tracker.Directory, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            SeekableInputSnapshot.Create(unreadable, 1, tracker.Directory, TestContext.Current.CancellationToken));
        Assert.ThrowsAny<OperationCanceledException>(() =>
            SeekableInputSnapshot.Create(input, 1, tracker.Directory, cancellation.Token));
        tracker.Observe();
        Assert.Empty(tracker.Observed);
        Assert.Equal(0, input.ReadCalls);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Constructs deterministic bytes without accessing corpora or external files.</summary>
    /// <param name="length">The small fixture extent.</param>
    /// <returns>The generated byte pattern.</returns>
    private static byte[] Payload(int length)
    {
        var bytes = new byte[length];
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)(index * 31 + 17);
        }

        return bytes;
    }
}
