// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Exercises the generated factory's actual files, ownership, bounded writes, cancellation, and retirement.</summary>
public sealed class GeneratedSeekableInputSnapshotTests
{
    /// <summary>Independent writes yield the exact digest and a read-only seekable snapshot without exposing its file owner.</summary>
    [Fact]
    public void GeneratedBytesHaveExactIdentityAndRetiredProducerAdmission()
    {
        var bytes = Enumerable.Range(0, 97).Select(value => (byte)value).ToArray();
        using var tracker = new SnapshotTemporaryFileTracker();
        Stream? borrowed = null;
        var snapshot = SeekableInputSnapshot.CreateGenerated((output, token) =>
        {
            tracker.Observe();
            borrowed = output;
            Assert.Equal(TestContext.Current.CancellationToken, token);
            Assert.IsNotType<FileStream>(output);
            Assert.False(output.CanRead);
            Assert.False(output.CanSeek);
            Assert.True(output.CanWrite);
            Assert.Throws<NotSupportedException>(() => output.ReadByte());
            Assert.Throws<NotSupportedException>(() => output.Seek(0, SeekOrigin.Begin));
            Assert.Throws<NotSupportedException>(() => output.SetLength(1));
            output.WriteByte(bytes[0]);
            output.Write(bytes, 1, 64);
            output.Write(bytes.AsSpan(65));
            Assert.Equal(bytes.Length, output.Length);
        }, bytes.Length, tracker.Directory, TestContext.Current.CancellationToken);
        try
        {
            Assert.NotNull(borrowed);
            Assert.False(borrowed.CanWrite);
            Assert.Throws<ObjectDisposedException>(() => borrowed.WriteByte(1));
            Assert.Throws<ObjectDisposedException>(borrowed.Flush);
            Assert.Equal(bytes.Length, snapshot.Length);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), snapshot.Sha256);
            Assert.Equal(0, snapshot.Stream.Position);
            Assert.True(snapshot.Stream.CanRead);
            Assert.True(snapshot.Stream.CanSeek);
            Assert.False(snapshot.Stream.CanWrite);
            var actual = new byte[bytes.Length];
            snapshot.Stream.ReadExactly(actual);
            Assert.Equal(bytes, actual);
            snapshot.Stream.Position = 13;
            Assert.Equal(bytes[13], snapshot.Stream.ReadByte());
        }
        finally
        {
            snapshot.Dispose();
        }

        snapshot.Dispose();
        Assert.False(snapshot.Stream.CanRead);
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>A rejected oversized write leaves the accepted extent and digest unchanged, including at an exact limit.</summary>
    [Fact]
    public void OverflowIsRejectedBeforeAnyOfThatWriteIsAppended()
    {
        byte[] bytes = [3, 7];
        using var snapshot = SeekableInputSnapshot.CreateGenerated((output, _) =>
        {
            output.WriteByte(bytes[0]);
            Assert.Throws<NotSupportedException>(() => output.Write(new byte[] { 9, 11 }));
            Assert.Equal(1, output.Length);
            output.WriteByte(bytes[1]);
            Assert.Throws<NotSupportedException>(() => output.WriteByte(13));
            output.Write(ReadOnlySpan<byte>.Empty);
            Assert.Equal(bytes.Length, output.Length);
        }, bytes.Length, TestContext.Current.CancellationToken);

        Assert.Equal(bytes.Length, snapshot.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), snapshot.Sha256);
        var actual = new byte[bytes.Length];
        snapshot.Stream.ReadExactly(actual);
        Assert.Equal(bytes, actual);
    }

    /// <summary>
    ///     A producer's original failure remains the thrown object while its private file and retained write admission
    ///     retire.
    /// </summary>
    [Fact]
    public void ProducerFailurePreservesItsIdentityAndDeletesItsPartialFile()
    {
        var expected = new IOException("Injected producer failure.");
        using var tracker = new SnapshotTemporaryFileTracker();
        Stream? borrowed = null;
        var actual = Assert.Throws<IOException>(() => SeekableInputSnapshot.CreateGenerated((output, _) =>
        {
            tracker.Observe();
            borrowed = output;
            output.WriteByte(17);
            throw expected;
        }, 10, tracker.Directory, TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.NotNull(borrowed);
        Assert.False(borrowed.CanWrite);
        Assert.Throws<ObjectDisposedException>(() => borrowed.WriteByte(19));
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>Cancellation after the producer returns prevents snapshot publication and retires completed generated bytes.</summary>
    [Fact]
    public void CancellationAtProducerCompletionRetiresTheFileAndKeepsTheToken()
    {
        using var canceled = new CancellationTokenSource();
        using var tracker = new SnapshotTemporaryFileTracker();
        Stream? borrowed = null;
        var failure = Assert.Throws<OperationCanceledException>(() => SeekableInputSnapshot.CreateGenerated(
            (output, _) =>
            {
                tracker.Observe();
                borrowed = output;
                output.WriteByte(23);
                canceled.Cancel();
            }, 1, tracker.Directory, canceled.Token));

        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.NotNull(borrowed);
        Assert.Throws<ObjectDisposedException>(() => borrowed.WriteByte(29));
        Assert.NotEmpty(tracker.Observed);
        Assert.All(tracker.Observed, path => Assert.False(File.Exists(path)));
    }

    /// <summary>Pre-cancellation and invalid arguments reject preparation before invoking a producer or creating storage.</summary>
    [Fact]
    public void RejectedAdmissionDoesNotInvokeTheProducerOrCreateAFile()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        using var tracker = new SnapshotTemporaryFileTracker();
        var invoked = false;
        var failure = Assert.Throws<OperationCanceledException>(() =>
            SeekableInputSnapshot.CreateGenerated((_, _) => { invoked = true; }, 1, tracker.Directory, canceled.Token));

        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Throws<ArgumentNullException>(() =>
            SeekableInputSnapshot.CreateGenerated(null!, 1, tracker.Directory, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SeekableInputSnapshot.CreateGenerated((_, _) => invoked = true, -1, tracker.Directory,
                TestContext.Current.CancellationToken));
        tracker.Observe();
        Assert.False(invoked);
        Assert.Empty(tracker.Observed);
    }

    /// <summary>Zero generated bytes form a valid empty snapshot with the standard empty-content digest.</summary>
    [Fact]
    public void EmptyGenerationSupportsAZeroLimit()
    {
        using var snapshot = SeekableInputSnapshot.CreateGenerated((output, _) =>
        {
            output.Write(ReadOnlySpan<byte>.Empty);
            Assert.Throws<NotSupportedException>(() => output.WriteByte(1));
        }, 0, TestContext.Current.CancellationToken);

        Assert.Equal(0, snapshot.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(ReadOnlySpan<byte>.Empty)), snapshot.Sha256);
        Assert.Equal(-1, snapshot.Stream.ReadByte());
    }

    /// <summary>Completed async-shaped writes cannot queue output beyond the synchronous producer's admission lifetime.</summary>
    [Fact]
    public async Task AsyncWriteShapesFinishBeforePublicationAndRejectRetainedAdmission()
    {
        byte[] bytes = [31, 37];
        Stream? borrowed = null;
        using var snapshot = SeekableInputSnapshot.CreateGenerated((output, _) =>
        {
            borrowed = output;
            var first = output.WriteAsync(bytes, 0, 1, TestContext.Current.CancellationToken);
            var second = output.WriteAsync(bytes.AsMemory(1), TestContext.Current.CancellationToken);
            Assert.True(first.IsCompletedSuccessfully);
            Assert.True(second.IsCompletedSuccessfully);
        }, bytes.Length, TestContext.Current.CancellationToken);

        Assert.NotNull(borrowed);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await borrowed.WriteAsync(bytes.AsMemory(), TestContext.Current.CancellationToken));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), snapshot.Sha256);
    }

    /// <summary>A partial underlying write closes admission and preserves the original error even after a producer catches it.</summary>
    [Fact]
    public void CaughtPartialWriteFailureRemainsIneligibleForPublication()
    {
        var expected = new IOException("Injected partial output write.");
        using var owner = new GeneratedSnapshotOutputTestStream(expected, writePrefixSize: 2);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var output = new SnapshotGeneratedWriteStream(owner, hash, 4, TestContext.Current.CancellationToken);
        var initial = Assert.Throws<IOException>(() => output.Write(new byte[] { 1, 2, 3, 4 }));
        Assert.Same(expected, initial);
        Assert.Equal(2, owner.Length);
        Assert.Equal(0, output.Length);
        Assert.False(output.CanWrite);
        output.Dispose();
        Assert.Same(expected, Assert.Throws<IOException>(output.ThrowIfFailed));
        Assert.Same(expected, Assert.Throws<IOException>(() => output.WriteByte(5)));
        Assert.True(owner.CanWrite);
    }

    /// <summary>A caught flush error remains sticky after producer retirement while the borrowed owner stays open.</summary>
    [Fact]
    public void CaughtFlushFailureRemainsIneligibleForPublication()
    {
        var expected = new IOException("Injected output flush failure.");
        using var owner = new GeneratedSnapshotOutputTestStream(flushFailure: expected);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var output = new SnapshotGeneratedWriteStream(owner, hash, 2, TestContext.Current.CancellationToken);
        output.Write(new byte[] { 7, 11 });
        Assert.Same(expected, Assert.Throws<IOException>(output.Flush));
        Assert.Equal(2, owner.Length);
        Assert.Equal(2, output.Length);
        Assert.False(output.CanWrite);
        output.Dispose();
        Assert.Same(expected, Assert.Throws<IOException>(output.ThrowIfFailed));
        Assert.True(owner.CanWrite);
    }
}
