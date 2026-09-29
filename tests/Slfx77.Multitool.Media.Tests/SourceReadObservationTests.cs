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
            observer.ReadExactly(new byte[3]);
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
            Assert.Equal(length, observer.Read(new byte[length]));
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
            Assert.Throws<OperationCanceledException>(() => observer.Read(new byte[200000]));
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
        using (var observer = ordered.ObserveReads("second", new MemoryStream([2]))) observer.ReadByte();
        using (var observer = ordered.ObserveReads("first", new MemoryStream([1]))) observer.ReadByte();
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
        if (leaveOpen) source.Dispose();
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

    /// <summary>Creation and disposal IO failures release owned input and retain the primary exception.</summary>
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

        var closeFailure = new IOException("Close failed");
        var closingSource = new FingerprintSourceTestStream { DisposeFailure = closeFailure };
        using var closingFingerprint = new SourceReadFingerprint();
        var observer = closingFingerprint.ObserveReads("source", closingSource);
        observer.ReadByte();
        Assert.Same(closeFailure, Assert.Throws<IOException>(observer.Dispose));
        observer.Dispose();
        Assert.Equal(1, closingSource.Disposals);
        Assert.Null(closingFingerprint.Complete());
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
        if (leaveOpen) source.Dispose();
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
            for (var index = 0; index < SourceReadFingerprint.MaximumReads; index++)
                fingerprint.Record("existing", []);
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
            for (var index = 1; index < SourceReadFingerprint.MaximumReads; index++) admitted.Record("entry", []);
            observer.ReadByte();
        }

        Assert.Equal(SourceReadFingerprint.MaximumReads, admitted.Count);
        Assert.NotNull(admitted.Complete());
        using var exceeded = new SourceReadFingerprint();
        using (var observer = exceeded.ObserveReads("source", new MemoryStream([1])))
        {
            for (var index = 0; index < SourceReadFingerprint.MaximumReads; index++) exceeded.Record("entry", []);
            observer.ReadByte();
        }

        Assert.Null(exceeded.Complete());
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
            if (observeEof) Assert.Equal(-1, observer.ReadByte());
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
