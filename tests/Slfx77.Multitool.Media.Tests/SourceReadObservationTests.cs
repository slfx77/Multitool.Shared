using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies exact bounded decoder observations, ordering, failure invalidation, and ownership.</summary>
public sealed class SourceReadObservationTests
{
    /// <summary>Independent framing agrees for sparse reads, seeks, EOF, metadata, and a nonzero initial position.</summary>
    [Fact]
    public void StreamTranscriptMatchesIndependentFraming()
    {
        using var fingerprint = new SourceReadFingerprint();
        using (var source = new FingerprintSourceTestStream { Position = 2 })
        using (var observer = fingerprint.ObserveReads("source", source, true))
        {
            Assert.Equal(8, observer.Length);
            Assert.Equal(2, observer.Position);
            var buffer = new byte[3];
            Assert.Equal(3, observer.Read(buffer));
            Assert.Equal(new byte[] { 2, 3, 4 }, buffer);
            Assert.Equal(7, observer.Seek(7, SeekOrigin.Begin));
            Assert.Equal(1, observer.Read(buffer, 1, 2));
            Assert.Equal(7, buffer[1]);
            Assert.Equal(-1, observer.ReadByte());
        }

        using var observed = new MemoryStream();
        using (var writer = new BinaryWriter(observed, Encoding.UTF8, true))
        {
            writer.Write(Encoding.UTF8.GetBytes("Multitool.SourceReadObservation.v1\0"));
            writer.Write(8L);
            writer.Write(2L);
            WriteMetadata(writer, 1, 8);
            WriteMetadata(writer, 2, 2);
            WriteRead(writer, 2, [2, 3, 4]);
            WriteMetadata(writer, 3, 7);
            WriteRead(writer, 7, [7]);
            WriteRead(writer, 8, []);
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
        Assert.Equal(1, fingerprint.Count);
    }

    /// <summary>Observations hash the exact consumed version of each read rather than reopening or hashing later mutations.</summary>
    [Fact]
    public void MutationBetweenRepeatedReadsRecordsTheConsumedVersions()
    {
        using var actual = new SourceReadFingerprint();
        using var expected = new SourceReadFingerprint();
        var source = new FingerprintSourceTestStream { DeclaredLength = 2 };
        using (var observer = actual.ObserveReads("source", source))
        {
            var destination = new byte[2];
            observer.ReadExactly(destination);
            source.Adjustment = 10;
            observer.Position = 0;
            observer.ReadExactly(destination);
            source.Adjustment = 100;
            destination.AsSpan().Fill(200);
        }

        var reference = new FingerprintSourceTestStream { DeclaredLength = 2 };
        using (var observer = expected.ObserveReads("source", reference))
        {
            observer.ReadExactly(new byte[2]);
            reference.Adjustment = 10;
            observer.Position = 0;
            observer.ReadExactly(new byte[2]);
        }

        Assert.Equal(expected.Complete(), actual.Complete());
        Assert.Equal(2, source.Reads);
        Assert.Equal(4, source.BytesRead);
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>A sparse multi-terabyte source needs only the decoder's small buffers and successful reads.</summary>
    [Fact]
    public void SparseLargeSourcesAreNotCopiedOrReread()
    {
        const long extent = 4L * 1024 * 1024 * 1024 * 1024;
        var source = new FingerprintSourceTestStream { DeclaredLength = extent };
        using var fingerprint = new SourceReadFingerprint();
        using (var observer = fingerprint.ObserveReads("large", source))
        {
            Assert.Equal(0, source.Reads);
            Assert.Equal(0, observer.ReadByte());
            observer.Seek(extent - 1, SeekOrigin.Begin);
            Assert.Equal((extent - 1) % 251, observer.ReadByte());
        }

        Assert.Equal(2, source.Reads);
        Assert.Equal(2, source.BytesRead);
        Assert.NotNull(fingerprint.Complete());
    }

    /// <summary>Fragmentation is deterministic for the same parser and cannot accidentally alias a full read.</summary>
    [Fact]
    public void FragmentBoundariesAndEmptyReadsRemainSignificant()
    {
        Assert.Equal(ReadFragmented(2, false), ReadFragmented(2, false));
        Assert.NotEqual(ReadFragmented(2, false), ReadFragmented(8, false));
        Assert.NotEqual(ReadFragmented(2, false), ReadFragmented(2, true));
    }

    /// <summary>Stream framing cannot collide with the established ordinary byte-buffer entry.</summary>
    [Fact]
    public void StreamAndSpanDomainsAreDistinct()
    {
        using var streamed = new SourceReadFingerprint();
        using (var observer = streamed.ObserveReads("source", new MemoryStream([1, 2, 3])))
        {
            observer.ReadExactly(new byte[3]);
        }

        using var buffered = new SourceReadFingerprint();
        buffered.Record("source", [1, 2, 3]);
        Assert.NotEqual(buffered.Complete(), streamed.Complete());
    }

    /// <summary>Initial source extent and cursor distinguish otherwise identical empty observations.</summary>
    [Fact]
    public void InitialGeometryIsSignificant()
    {
        Assert.NotEqual(ObserveWithoutReading(8, 0), ObserveWithoutReading(9, 0));
        Assert.NotEqual(ObserveWithoutReading(8, 0), ObserveWithoutReading(8, 1));
    }

    /// <summary>Changes outside the parser's observed ranges cannot influence the key, while consumed changes do.</summary>
    [Fact]
    public void OnlyConsumedRangesContributePayloadIdentity()
    {
        Assert.Equal(ReadSparseBytes([1, 2, 3, 4]), ReadSparseBytes([1, 9, 8, 4]));
        Assert.NotEqual(ReadSparseBytes([1, 2, 3, 4]), ReadSparseBytes([7, 2, 3, 4]));
    }

    /// <summary>Successful asynchronous and synchronous reads hash the same returned bytes across several hash chunks.</summary>
    [Fact]
    public async Task SuccessfulAsynchronousReadsMatchSynchronousObservations()
    {
        const int length = 2 * 65536 + 17;
        using var asynchronous = new SourceReadFingerprint();
        using var synchronous = new SourceReadFingerprint();
        await using (var observer =
                     asynchronous.ObserveReads("source", new FingerprintSourceTestStream { DeclaredLength = length }))
        {
#pragma warning disable CA1835 // Exercises the array overload's delegation to the observed memory read.
            Assert.Equal(length,
                await observer.ReadAsync(new byte[length], 0, length, TestContext.Current.CancellationToken));
#pragma warning restore CA1835
        }

        using (var observer =
               synchronous.ObserveReads("source", new FingerprintSourceTestStream { DeclaredLength = length }))
        {
            Assert.Equal(length, observer.Read(new byte[length]));
        }

        Assert.Equal(synchronous.Complete(), asynchronous.Complete());
    }

    /// <summary>Read, seek, and metadata failures preserve the actual exception and prohibit partial keys.</summary>
    [Theory]
    [InlineData("read")]
    [InlineData("seek")]
    [InlineData("length")]
    [InlineData("position")]
    public void SourceFailuresDisableCompletion(string operation)
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = new FingerprintSourceTestStream();
        var failure = new IOException("Exact source failure");
        using (var observer = fingerprint.ObserveReads("source", source))
        {
            Assert.Equal(0, observer.ReadByte());
            switch (operation)
            {
                case "read":
                    source.ReadFailure = failure;
                    Assert.Same(failure, Assert.Throws<IOException>(() => observer.ReadByte()));
                    break;
                case "seek":
                    source.SeekFailure = failure;
                    Assert.Same(failure, Assert.Throws<IOException>(() => observer.Seek(0, SeekOrigin.Begin)));
                    break;
                case "length":
                    source.LengthFailure = failure;
                    Assert.Same(failure, Assert.Throws<IOException>(() => observer.Length));
                    break;
                case "position":
                    source.PositionFailure = failure;
                    Assert.Same(failure, Assert.Throws<IOException>(() => observer.Position));
                    break;
            }
        }

        Assert.Null(fingerprint.Complete());
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>Per-read cancellation after bytes arrive invalidates the full key without blocking ownership cleanup.</summary>
    [Fact]
    public async Task CanceledAsynchronousReadCannotPublishAPartialKey()
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint();
        var source = new FingerprintSourceTestStream { CancelAfterRead = cancellation };
        await using (var observer = fingerprint.ObserveReads("source", source))
        {
            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                Assert.Equal(8, await observer.ReadAsync(new byte[8].AsMemory(), cancellation.Token)));
        }

        Assert.Equal(8, source.BytesRead);
        Assert.Equal(1, source.Disposals);
        Assert.Null(fingerprint.Complete());
    }

    /// <summary>Parent cancellation around synchronous reads still releases the owning input.</summary>
    [Fact]
    public void ParentCancellationDoesNotPreventDisposal()
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        var source = new FingerprintSourceTestStream { CancelAfterRead = cancellation, DeclaredLength = 200000 };
        using (var observer = fingerprint.ObserveReads("source", source))
        {
            Assert.Throws<OperationCanceledException>(() => observer.Read(new byte[200000]));
        }

        Assert.Equal(1, source.Disposals);
        Assert.Throws<OperationCanceledException>(() => fingerprint.Complete());
    }

    /// <summary>Nested and repeated observers enter their parent in deterministic disposal order.</summary>
    [Fact]
    public void NestedObserversRequireClosureAndUseDisposalOrder()
    {
        using var nested = new SourceReadFingerprint();
        var first = nested.ObserveReads("first", new MemoryStream([1]));
        first.ReadByte();
        var second = nested.ObserveReads("second", new MemoryStream([2]));
        second.ReadByte();
        Assert.Throws<InvalidOperationException>(() => nested.Complete());
        second.Dispose();
        Assert.Equal(1, nested.Count);
        Assert.Throws<InvalidOperationException>(() => nested.Complete());
        first.Dispose();
        first.Dispose();
        using var ordered = new SourceReadFingerprint();
        using (var observer = ordered.ObserveReads("second", new MemoryStream([2])))
        {
            observer.ReadByte();
        }

        using (var observer = ordered.ObserveReads("first", new MemoryStream([1])))
        {
            observer.ReadByte();
        }

        Assert.Equal(ordered.Complete(), nested.Complete());
        Assert.Equal(2, nested.Count);
    }

    /// <summary>Parent disposal does not steal borrowed lifetimes, while observer disposal closes exactly once.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParentAndSourceOwnershipRemainExplicit(bool leaveOpen)
    {
        var fingerprint = new SourceReadFingerprint();
        var source = new FingerprintSourceTestStream();
        var observer = fingerprint.ObserveReads("source", source, leaveOpen);
        fingerprint.Dispose();
        Assert.Equal(0, source.Disposals);
        Assert.Throws<ObjectDisposedException>(() => observer.ReadByte());
        observer.Dispose();
        observer.Dispose();
        Assert.Equal(leaveOpen ? 0 : 1, source.Disposals);
        Assert.False(observer.CanRead);
        Assert.False(observer.CanSeek);
        if (leaveOpen)
        {
            source.Dispose();
        }
    }

    /// <summary>Invalid calls after completion preserve the immutable digest and still clean up newly owned inputs.</summary>
    [Fact]
    public void CompletedDigestSurvivesRejectedObserverCalls()
    {
        using var fingerprint = new SourceReadFingerprint();
        var observer = fingerprint.ObserveReads("source", new MemoryStream([1]));
        observer.ReadByte();
        observer.Dispose();
        var completed = Assert.IsType<byte[]>(fingerprint.Complete());
        Assert.Throws<ObjectDisposedException>(() => observer.ReadByte());
        var rejected = new FingerprintSourceTestStream();
        Assert.Throws<InvalidOperationException>(() => fingerprint.ObserveReads("later", rejected));
        Assert.Equal(1, rejected.Disposals);
        Assert.Equal(completed, fingerprint.Complete());
    }

    /// <summary>Creation preserves its primary failure, and an admitted observer retains failed cleanup for retry.</summary>
    [Fact]
    public void FailedCreationAndDisposalDoNotLeakOrPublish()
    {
        var failure = new IOException("Length unavailable");
        var source = new FingerprintSourceTestStream
        {
            LengthFailure = failure,
            DisposeFailure = new IOException("Secondary cleanup failure")
        };
        using var fingerprint = new SourceReadFingerprint();
        Assert.Same(failure, Assert.Throws<IOException>(() => fingerprint.ObserveReads("source", source)));
        Assert.Equal(1, source.Disposals);
        Assert.Null(fingerprint.Complete());
        source.DisposeFailure = null;
        source.Dispose();

        var closeFailure = new IOException("Close failed");
        var closingSource = new FingerprintSourceTestStream { DisposeFailure = closeFailure };
        using var closingFingerprint = new SourceReadFingerprint();
        var observer = closingFingerprint.ObserveReads("source", closingSource);
        observer.ReadByte();
        Assert.Same(closeFailure, Assert.Throws<IOException>(observer.Dispose));
        Assert.Equal(0, closingSource.SuccessfulDisposals);
        Assert.Throws<InvalidOperationException>(() => closingFingerprint.Complete());
        closingSource.DisposeFailure = null;
        observer.Dispose();
        Assert.Equal(2, closingSource.Disposals);
        Assert.Equal(1, closingSource.SuccessfulDisposals);
        Assert.Null(closingFingerprint.Complete());
    }

    /// <summary>Failed owning closes stop decoder access but reserve the parent entry until explicit retry succeeds.</summary>
    /// <param name="failures">The exact number of failed child-close attempts before allowing retirement.</param>
    /// <param name="firstAsync">Whether the first attempt enters through Stream.DisposeAsync.</param>
    /// <param name="retryAsync">Whether repeated failure and successful retry use Stream.DisposeAsync.</param>
    [Theory]
    [InlineData(1, false, false)]
    [InlineData(2, false, false)]
    [InlineData(1, true, true)]
    [InlineData(2, true, true)]
    [InlineData(1, false, true)]
    [InlineData(2, true, false)]
    public async Task FailedOwnedCloseRetainsSourceAndParentAdmissionUntilRetry(int failures,
        bool firstAsync, bool retryAsync)
    {
        using var fingerprint = new SourceReadFingerprint();
        var failure = new IOException("Exact pending source close");
        var source = new FingerprintSourceTestStream { DisposeFailure = failure };
        var observer = fingerprint.ObserveReads("source", source);
        try
        {
            Assert.Equal(0, observer.ReadByte());
            for (var attempt = 0; attempt < failures; attempt++)
            {
                Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
                    DisposeObserverAsync(observer, attempt == 0 ? firstAsync : retryAsync)));
                Assert.Equal(attempt + 1, source.Disposals);
                Assert.Equal(0, source.SuccessfulDisposals);
                Assert.True(source.CanRead);
                Assert.True(source.CanSeek);
                Assert.Equal(0, fingerprint.Count);
                Assert.Throws<InvalidOperationException>(() => fingerprint.Complete());
                await AssertObserverAccessStoppedAsync(observer, source);
            }

            source.DisposeFailure = null;
            await DisposeObserverAsync(observer, retryAsync);
            observer.Dispose();
            await observer.DisposeAsync();
            Assert.Equal(failures + 1, source.Disposals);
            Assert.Equal(1, source.SuccessfulDisposals);
            Assert.False(source.CanRead);
            Assert.False(source.CanSeek);
            Assert.Equal(0, fingerprint.Count);
            Assert.Null(fingerprint.Complete());
            Assert.Null(fingerprint.Complete());
        }
        finally
        {
            source.DisposeFailure = null;
            await observer.DisposeAsync();
            if (source.SuccessfulDisposals == 0)
            {
                source.Dispose();
            }
        }
    }

    /// <summary>A canceled or disposed parent cannot replace a pending source-close failure or block its retry.</summary>
    /// <param name="disposeParent">Whether the parent is disposed instead of canceled while cleanup remains pending.</param>
    /// <param name="firstAsync">Whether the first failed close enters through Stream.DisposeAsync.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ParentRetirementDoesNotPreventOwnedCloseRetry(bool disposeParent, bool firstAsync)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        var failure = new IOException("Exact close failure retained across parent retirement");
        var source = new FingerprintSourceTestStream { DisposeFailure = failure };
        var observer = fingerprint.ObserveReads("source", source);
        try
        {
            Assert.Equal(0, observer.ReadByte());
            Assert.Same(failure,
                await Assert.ThrowsAsync<IOException>(() => DisposeObserverAsync(observer, firstAsync)));
            Assert.Throws<InvalidOperationException>(() => fingerprint.Complete());
            if (disposeParent)
            {
                fingerprint.Dispose();
            }
            else
            {
                cancellation.Cancel();
            }

            await AssertObserverAccessStoppedAsync(observer, source);
            Assert.Same(failure,
                await Assert.ThrowsAsync<IOException>(() => DisposeObserverAsync(observer, !firstAsync)));
            Assert.Equal(2, source.Disposals);
            Assert.Equal(0, source.SuccessfulDisposals);
            Assert.True(source.CanRead);

            source.DisposeFailure = null;
            await DisposeObserverAsync(observer, !firstAsync);
            observer.Dispose();
            await observer.DisposeAsync();
            Assert.Equal(3, source.Disposals);
            Assert.Equal(1, source.SuccessfulDisposals);
            Assert.False(source.CanRead);
            Assert.Equal(0, fingerprint.Count);
            if (disposeParent)
            {
                Assert.Throws<ObjectDisposedException>(() => fingerprint.Complete());
            }
            else
            {
                Assert.Equal(cancellation.Token,
                    Assert.Throws<OperationCanceledException>(() => fingerprint.Complete()).CancellationToken);
            }
        }
        finally
        {
            source.DisposeFailure = null;
            await observer.DisposeAsync();
            if (source.SuccessfulDisposals == 0)
            {
                source.Dispose();
            }
        }
    }

    /// <summary>Borrowed inputs never enter child cleanup even when their own close would fail.</summary>
    /// <param name="asynchronous">Whether observer retirement uses Stream.DisposeAsync.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveOpenRetainsCallerOwnershipWithoutAttemptingChildClose(bool asynchronous)
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = new FingerprintSourceTestStream { DisposeFailure = new IOException("Caller-only close failure") };
        var observer = fingerprint.ObserveReads("source", source, true);
        try
        {
            Assert.Equal(0, observer.ReadByte());
            await DisposeObserverAsync(observer, asynchronous);
            observer.Dispose();
            await observer.DisposeAsync();
            Assert.Equal(0, source.Disposals);
            Assert.Equal(0, source.SuccessfulDisposals);
            Assert.True(source.CanRead);
            Assert.True(source.CanSeek);
            Assert.Equal(1, fingerprint.Count);
            Assert.NotNull(fingerprint.Complete());
            await AssertObserverAccessStoppedAsync(observer, source);
            Assert.NotNull(fingerprint.Complete());
        }
        finally
        {
            source.DisposeFailure = null;
            await observer.DisposeAsync();
            source.Dispose();
        }
    }

    /// <summary>Unsupported streams respect explicit ownership even before observation can begin.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonseekableSourcesAreRejectedWithExplicitOwnership(bool leaveOpen)
    {
        using var fingerprint = new SourceReadFingerprint();
        var source = new FingerprintSourceTestStream { Seekable = false };
        Assert.Throws<ArgumentException>(() => fingerprint.ObserveReads("source", source, leaveOpen));
        Assert.Equal(leaveOpen ? 0 : 1, source.Disposals);
        Assert.Null(fingerprint.Complete());
        if (leaveOpen)
        {
            source.Dispose();
        }
    }

    /// <summary>Identity and entry limits disable caching while keeping decoding and cleanup functional.</summary>
    [Theory]
    [InlineData("entries")]
    [InlineData("identity")]
    [InlineData("encoding")]
    public void LimitsNeverPublishPartialObservations(string limit)
    {
        using var fingerprint = new SourceReadFingerprint();
        if (limit == "entries")
        {
            for (var index = 0; index < SourceReadFingerprint.MaximumReads; index++)
            {
                fingerprint.Record("existing", []);
            }
        }

        var identity = limit switch
        {
            "identity" => new string('é', SourceReadFingerprint.MaximumIdentityBytes / 2 + 1),
            "encoding" => "\ud800",
            _ => "source"
        };
        var source = new FingerprintSourceTestStream();
        using (var observer = fingerprint.ObserveReads(identity, source))
        {
            Assert.Equal(0, observer.ReadByte());
            Assert.Throws<InvalidOperationException>(() => fingerprint.Complete());
        }

        Assert.Equal(1, source.Disposals);
        Assert.Null(fingerprint.Complete());
    }

    /// <summary>An open observation reserves a parent entry even when ordinary span records arrive first.</summary>
    [Fact]
    public void OpenObserversReserveTheInclusiveEntryBudget()
    {
        using var admitted = new SourceReadFingerprint();
        using (var observer = admitted.ObserveReads("source", new MemoryStream([1])))
        {
            for (var index = 1; index < SourceReadFingerprint.MaximumReads; index++)
            {
                admitted.Record("entry", []);
            }

            observer.ReadByte();
        }

        Assert.Equal(SourceReadFingerprint.MaximumReads, admitted.Count);
        Assert.NotNull(admitted.Complete());
        using var exceeded = new SourceReadFingerprint();
        using (var observer = exceeded.ObserveReads("source", new MemoryStream([1])))
        {
            for (var index = 0; index < SourceReadFingerprint.MaximumReads; index++)
            {
                exceeded.Record("entry", []);
            }

            observer.ReadByte();
        }

        Assert.Null(exceeded.Complete());
    }

    /// <summary>Checks public decoder entry points without allowing a retired observer to touch its retained input.</summary>
    /// <param name="observer">The observer whose first close attempt has already started.</param>
    /// <param name="source">The retained source configured to expose any accidental delegated access.</param>
    private static async Task AssertObserverAccessStoppedAsync(Stream observer, FingerprintSourceTestStream source)
    {
        var unexpected = new IOException("A retired observer reached its retained input");
        source.ReadFailure = unexpected;
        source.SeekFailure = unexpected;
        source.LengthFailure = unexpected;
        source.PositionFailure = unexpected;
        var reads = source.Reads;
        var buffer = new byte[1];
        Assert.False(observer.CanRead);
        Assert.False(observer.CanSeek);
        Assert.Throws<ObjectDisposedException>(() => observer.ReadByte());
        Assert.Throws<ObjectDisposedException>(() => observer.Read(buffer, 0, buffer.Length));
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            observer.ReadAsync(buffer.AsMemory(), TestContext.Current.CancellationToken).AsTask());
        Assert.Throws<ObjectDisposedException>(() => observer.Seek(0, SeekOrigin.Begin));
        Assert.Throws<ObjectDisposedException>(() => observer.Length);
        Assert.Throws<ObjectDisposedException>(() => observer.Position);
        Assert.Throws<ObjectDisposedException>(() => observer.Position = 0);
        Assert.Throws<ObjectDisposedException>(observer.Flush);
        Assert.Equal(reads, source.Reads);
    }

    /// <summary>Exercises the existing Stream async disposal bridge as well as its synchronous entry point.</summary>
    /// <param name="observer">The observer retaining the cleanup obligation.</param>
    /// <param name="asynchronous">Whether to enter through Stream.DisposeAsync.</param>
    private static async Task DisposeObserverAsync(Stream observer, bool asynchronous)
    {
        if (asynchronous)
        {
            await observer.DisposeAsync();
        }
        else
        {
            observer.Dispose();
        }
    }

    /// <summary>Completes a deterministic fixed-size source through a chosen fragment and optional EOF observation.</summary>
    /// <param name="fragment">Maximum bytes in each underlying source read.</param>
    /// <param name="observeEof">Whether to include one empty successful read at the end.</param>
    /// <returns>The complete fingerprint.</returns>
    private static byte[] ReadFragmented(int fragment, bool observeEof)
    {
        using var fingerprint = new SourceReadFingerprint();
        using (var observer =
               fingerprint.ObserveReads("source", new FingerprintSourceTestStream { FragmentBytes = fragment }))
        {
            observer.ReadExactly(new byte[8]);
            if (observeEof)
            {
                Assert.Equal(-1, observer.ReadByte());
            }
        }

        return Assert.IsType<byte[]>(fingerprint.Complete());
    }

    /// <summary>Creates an empty stream observation with independently controlled initial metadata.</summary>
    /// <param name="length">Declared source length.</param>
    /// <param name="position">Starting source cursor.</param>
    /// <returns>The completed empty observation fingerprint.</returns>
    private static byte[] ObserveWithoutReading(long length, long position)
    {
        using var fingerprint = new SourceReadFingerprint();
        fingerprint.ObserveReads("source",
            new FingerprintSourceTestStream { DeclaredLength = length, Position = position }).Dispose();
        return Assert.IsType<byte[]>(fingerprint.Complete());
    }

    /// <summary>Observes only the first and last bytes, leaving the middle source contents unread.</summary>
    /// <param name="bytes">Borrowed source storage.</param>
    /// <returns>The completed sparse-read fingerprint.</returns>
    private static byte[] ReadSparseBytes(byte[] bytes)
    {
        using var fingerprint = new SourceReadFingerprint();
        using (var observer = fingerprint.ObserveReads("source", new MemoryStream(bytes, false)))
        {
            observer.ReadByte();
            observer.Seek(-1, SeekOrigin.End);
            observer.ReadByte();
        }

        return Assert.IsType<byte[]>(fingerprint.Complete());
    }

    /// <summary>Writes independently framed read bytes for the documented stream transcript.</summary>
    /// <param name="writer">Expected transcript sink.</param>
    /// <param name="offset">Observed source position.</param>
    /// <param name="bytes">Exact returned payload.</param>
    private static void WriteRead(BinaryWriter writer, long offset, byte[] bytes)
    {
        writer.Write((byte)0);
        writer.Write(offset);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    /// <summary>Writes an independently framed successful metadata or seek result.</summary>
    /// <param name="writer">Expected transcript sink.</param>
    /// <param name="kind">Length, position, or seek operation tag.</param>
    /// <param name="value">Returned source value.</param>
    private static void WriteMetadata(BinaryWriter writer, byte kind, long value)
    {
        writer.Write(kind);
        writer.Write(value);
    }
}
