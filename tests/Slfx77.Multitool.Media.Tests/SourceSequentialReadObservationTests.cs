using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks bounded forward-only observation without source position queries, payload buffering or implicit
///     draining.
/// </summary>
public sealed class SourceSequentialReadObservationTests
{
    /// <summary>Logical offsets, empty requests, metadata and EOF agree with independently framed bytes.</summary>
    [Fact]
    public async Task SequentialTranscriptMatchesIndependentFraming()
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(6);
        await using (var observer = fingerprint.ObserveReads("source", source, 6))
        {
            Assert.False(observer.CanSeek);
            Assert.Equal(6, observer.Length);
            Assert.Equal(0, observer.Position);
            var bytes = new byte[3];
            Assert.Equal(3, observer.Read(bytes, 0, 3));
            Assert.Equal(new byte[] { 0, 1, 2 }, bytes);
            Assert.Equal(0, observer.Read(Span<byte>.Empty));
            Assert.Equal(2, await observer.ReadAsync(bytes.AsMemory(0, 2), TestContext.Current.CancellationToken));
            Assert.Equal(5, observer.Position);
            Assert.Equal(5, observer.ReadByte());
            Assert.Equal(-1, observer.ReadByte());
        }

        using var observed = new MemoryStream();
        using (var writer = new BinaryWriter(observed, Encoding.UTF8, true))
        {
            writer.Write(Encoding.UTF8.GetBytes("Multitool.SourceSequentialReadObservation.v1\0"));
            writer.Write(6L);
            writer.Write(0L);
            writer.Write((byte)1);
            writer.Write(6L);
            writer.Write((byte)2);
            writer.Write(0L);
            ReadFrame(writer, 0, [0, 1, 2]);
            ReadFrame(writer, 3, []);
            ReadFrame(writer, 3, [3, 4]);
            writer.Write((byte)2);
            writer.Write(5L);
            ReadFrame(writer, 5, [5]);
            ReadFrame(writer, 6, []);
        }

        using var transcript = new MemoryStream();
        using (var writer = new BinaryWriter(transcript, Encoding.UTF8, true))
        {
            writer.Write(Encoding.UTF8.GetBytes("Multitool.SourceReadFingerprint.v1\0"));
            writer.Write(uint.MaxValue);
            writer.Write(6U);
            writer.Write(Encoding.UTF8.GetBytes("source"));
            writer.Write(SHA256.HashData(observed.ToArray()));
        }

        Assert.Equal(SHA256.HashData(transcript.ToArray()), fingerprint.Complete());
        Assert.Equal(1, source.Disposals);
        Assert.Equal(6, source.BytesRead);
    }

    /// <summary>The new captured-length overload leaves every existing seekable transcript byte unchanged.</summary>
    [Fact]
    public void SeekableOverloadPreservesExistingDigest()
    {
        using var original = new SourceReadFingerprint();
        using var captured = new SourceReadFingerprint();
        using (var observer = original.ObserveReads("same", new FingerprintSourceTestStream { Position = 2 }))
        {
            SparseReads(observer);
        }

        using (var observer = captured.ObserveReads("same", new FingerprintSourceTestStream { Position = 2 }, 8))
        {
            SparseReads(observer);
        }

        Assert.Equal(original.Complete(), captured.Complete());
    }

    /// <summary>Segment boundaries are deterministic and the forward-only framing cannot alias the legacy seekable mode.</summary>
    [Fact]
    public void FragmentBoundariesAndObservationModesRemainDistinct()
    {
        Assert.Equal(Fragmented(2), Fragmented(2));
        Assert.NotEqual(Fragmented(2), Fragmented(8));
        using var legacy = new SourceReadFingerprint();
        using (var observer = legacy.ObserveReads("source", new FingerprintSourceTestStream()))
        {
            observer.ReadExactly(new byte[8]);
        }

        Assert.NotEqual(legacy.Complete(), Fragmented(8));
    }

    /// <summary>Multi-chunk asynchronous reads preserve exact returned bytes without requesting a second source pass.</summary>
    [Fact]
    public async Task LargeAsynchronousReadMatchesSynchronousTranscript()
    {
        const int length = 2 * 65536 + 17;
        var source = ForwardOnly(length);
        using var asynchronous = new SourceReadFingerprint();
        using var synchronous = new SourceReadFingerprint();
        await using (var observer = asynchronous.ObserveReads("source", source, length))
        {
            Assert.Equal(length,
                await observer.ReadAsync(new byte[length].AsMemory(), TestContext.Current.CancellationToken));
        }

        using (var observer = synchronous.ObserveReads("source", ForwardOnly(length), length))
        {
            Assert.Equal(length, observer.Read(new byte[length]));
        }

        Assert.Equal(synchronous.Complete(), asynchronous.Complete());
        Assert.Equal(1, source.Reads);
        Assert.Equal(length, source.BytesRead);
    }

    /// <summary>A bounded prefix of an enormous declared stream is observed without copying or draining its unread tail.</summary>
    [Fact]
    public void PrefixObservationDoesNotDrainLargeSource()
    {
        const long extent = 4L * 1024 * 1024 * 1024 * 1024;
        var source = ForwardOnly(extent);
        using var fingerprint = new SourceReadFingerprint();
        using (var observer = fingerprint.ObserveReads("large", source, extent))
        {
            Assert.Equal(0, source.Reads);
            Assert.Equal(0, observer.ReadByte());
            Assert.Equal(1, observer.ReadByte());
        }

        Assert.Equal(2, source.Reads);
        Assert.Equal(2, source.BytesRead);
        Assert.NotNull(fingerprint.Complete());
    }

    /// <summary>Observed short or long source extents fail before an incomplete identity can be published.</summary>
    /// <param name="actualLength">Actual bytes produced by the decoder source, differing from captured eight.</param>
    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    public void ObservedLengthMismatchInvalidatesFingerprint(int actualLength)
    {
        var source = ForwardOnly(actualLength);
        using var fingerprint = new SourceReadFingerprint();
        using (var observer = fingerprint.ObserveReads("changed", source, 8))
        {
            var buffer = new byte[8];
            Assert.Equal(Math.Min(actualLength, 8), observer.Read(buffer));
            Assert.Throws<IOException>(() => observer.ReadByte());
        }

        Assert.Null(fingerprint.Complete());
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>Read and disposal failures preserve the source exception and disable complete transcript publication.</summary>
    /// <param name="duringDisposal">Whether the source fails during ownership cleanup instead of a later read.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceFailurePreservesExceptionAndDisablesKey(bool duringDisposal)
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(8);
        var failure = new IOException("exact sequential failure");
        var observer = fingerprint.ObserveReads("source", source, 8);
        Assert.Equal(0, observer.ReadByte());
        if (duringDisposal)
        {
            source.DisposeFailure = failure;
            Assert.Same(failure, Assert.Throws<IOException>(observer.Dispose));
        }
        else
        {
            source.ReadFailure = failure;
            Assert.Same(failure, Assert.Throws<IOException>(() => observer.ReadByte()));
        }

        if (duringDisposal)
        {
            Assert.Equal(0, source.SuccessfulDisposals);
            Assert.Throws<InvalidOperationException>(() => fingerprint.Complete());
            source.DisposeFailure = null;
        }

        observer.Dispose();
        Assert.Equal(duringDisposal ? 2 : 1, source.Disposals);
        Assert.Equal(1, source.SuccessfulDisposals);
        Assert.Null(fingerprint.Complete());
    }

    /// <summary>Source cancellation after an asynchronous read never publishes partial identity and still releases ownership.</summary>
    [Fact]
    public async Task CanceledReadClosesSourceWithoutPublishingKey()
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(8);
        source.CancelAfterRead = cancellation;
        await using (var observer = fingerprint.ObserveReads("source", source, 8))
        {
            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                Assert.Equal(8, await observer.ReadAsync(new byte[8].AsMemory(), cancellation.Token)));
        }

        Assert.Null(fingerprint.Complete());
        Assert.Equal(1, source.Disposals);
        Assert.Equal(8, source.BytesRead);
    }

    /// <summary>The parent token remains effective for synchronous reads without preventing cursor cleanup.</summary>
    [Fact]
    public void ParentCancellationPreservesSourceCleanup()
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        var source = ForwardOnly(8);
        source.CancelAfterRead = cancellation;
        using (var observer = fingerprint.ObserveReads("source", source, 8))
        {
            Assert.Throws<OperationCanceledException>(() => observer.ReadByte());
        }

        Assert.Equal(1, source.Disposals);
        Assert.Throws<OperationCanceledException>(() => fingerprint.Complete());
    }

    /// <summary>Retiring the transcript never steals explicitly borrowed source ownership.</summary>
    /// <param name="leaveOpen">Whether observation owns the underlying stream.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParentDisposalPreservesExplicitStreamOwnership(bool leaveOpen)
    {
        var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(8);
        var observer = fingerprint.ObserveReads("source", source, 8, leaveOpen);
        fingerprint.Dispose();
        Assert.Equal(0, source.Disposals);
        Assert.Throws<ObjectDisposedException>(() => observer.ReadByte());
        observer.Dispose();
        observer.Dispose();
        Assert.Equal(leaveOpen ? 0 : 1, source.Disposals);
        if (leaveOpen)
        {
            source.Dispose();
        }
    }

    /// <summary>An unavailable identity does not disable bounded sequential reads or their explicit ownership cleanup.</summary>
    [Fact]
    public void IdentityOverflowDisablesOnlyPersistence()
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(8);
        using (var observer =
               fingerprint.ObserveReads(new string('a', SourceReadFingerprint.MaximumIdentityBytes + 1), source, 8))
        {
            Assert.Equal(8, observer.Read(new byte[8]));
            Assert.Equal(8, observer.Position);
        }

        Assert.Null(fingerprint.Complete());
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>A forward-only observation refuses seeking without invoking a hidden source implementation.</summary>
    [Fact]
    public void ForwardOnlySeekFailsAndCannotPublishIdentity()
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(8);
        source.SeekFailure = new IOException("The observer must not call the source seek.");
        using (var observer = fingerprint.ObserveReads("source", source, 8))
        {
            Assert.Throws<NotSupportedException>(() => observer.Seek(0, SeekOrigin.Begin));
        }

        Assert.Null(fingerprint.Complete());
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>Invalid captured extents and seekable metadata disagreement release transferred inputs on admission failure.</summary>
    [Fact]
    public void InvalidCapturedExtentsRejectAndCloseInput()
    {
        using var negative = new SourceReadFingerprint();
        var forward = ForwardOnly(8);
        Assert.Throws<ArgumentOutOfRangeException>(() => negative.ObserveReads("source", forward, -1));
        Assert.Equal(1, forward.Disposals);
        Assert.Null(negative.Complete());
        using var mismatch = new SourceReadFingerprint();
        var seekable = new FingerprintSourceTestStream();
        Assert.Throws<IOException>(() => mismatch.ObserveReads("source", seekable, 9));
        Assert.Equal(1, seekable.Disposals);
        Assert.Null(mismatch.Complete());
    }

    /// <summary>Creates a source whose length and position throw if accidentally queried by the forward-only observer.</summary>
    /// <param name="length">Actual generated extent, independent of storage allocation.</param>
    /// <returns>A counted nonseekable fixture cursor.</returns>
    private static FingerprintSourceTestStream ForwardOnly(long length)
    {
        return new FingerprintSourceTestStream
        {
            Seekable = false, DeclaredLength = length,
            LengthFailure = new NotSupportedException("Forward-only length was queried."),
            PositionFailure = new NotSupportedException("Forward-only position was queried.")
        };
    }

    /// <summary>Exercises the established seekable observation recipe without depending on constructor overload.</summary>
    /// <param name="observer">The admitted seekable input.</param>
    private static void SparseReads(Stream observer)
    {
        Assert.True(observer.CanSeek);
        Assert.Equal(8, observer.Length);
        Assert.Equal(2, observer.Position);
        Assert.Equal(2, observer.ReadByte());
        observer.Seek(7, SeekOrigin.Begin);
        Assert.Equal(7, observer.ReadByte());
        Assert.Equal(-1, observer.ReadByte());
    }

    /// <summary>Completes one deterministic source through a chosen fragmentation profile.</summary>
    /// <param name="fragment">Maximum bytes returned by each underlying source read.</param>
    /// <returns>A complete sequential observation digest.</returns>
    private static byte[] Fragmented(int fragment)
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = ForwardOnly(8);
        source.FragmentBytes = fragment;
        using (var observer = fingerprint.ObserveReads("source", source, 8))
        {
            observer.ReadExactly(new byte[8]);
        }

        return Assert.IsType<byte[]>(fingerprint.Complete());
    }

    /// <summary>Writes the documented read framing independently of production observation.</summary>
    /// <param name="writer">The expected transcript.</param>
    /// <param name="offset">Logical source position before the read.</param>
    /// <param name="bytes">Literal successfully returned bytes.</param>
    private static void ReadFrame(BinaryWriter writer, long offset, byte[] bytes)
    {
        writer.Write((byte)0);
        writer.Write(offset);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }
}
