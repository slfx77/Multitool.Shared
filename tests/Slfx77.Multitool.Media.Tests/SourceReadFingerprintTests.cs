using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies bounded ordered exact-read identities without retaining caller-owned buffers.</summary>
public sealed class SourceReadFingerprintTests
{
    /// <summary>Independent framing and hashing agree across several internal payload chunks and an empty read.</summary>
    [Fact]
    public void TranscriptMatchesIndependentlyFramedHash()
    {
        var bytes = Enumerable.Range(0, 2 * 65536 + 17).Select(value => (byte)(value % 251)).ToArray();
        using var fingerprint = new SourceReadFingerprint();
        fingerprint.Record("primary/é.bin", bytes);
        fingerprint.Record("companion/empty", []);

        using var transcript = new MemoryStream();
        using (var writer = new BinaryWriter(transcript, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.UTF8.GetBytes("Multitool.SourceReadFingerprint.v1\0"));
            WriteExpectedEntry(writer, "primary/é.bin", bytes);
            WriteExpectedEntry(writer, "companion/empty", []);
        }
        Assert.Equal(SHA256.HashData(transcript.ToArray()), fingerprint.Complete());
        Assert.Equal(2, fingerprint.Count);
    }

    /// <summary>Read order and repeated reads are significant even when the dependency set is unchanged.</summary>
    [Fact]
    public void OrderAndRepeatedReadsRemainDistinct()
    {
        using var original = new SourceReadFingerprint();
        original.Record("a", [1]);
        original.Record("b", [2]);
        using var reversed = new SourceReadFingerprint();
        reversed.Record("b", [2]);
        reversed.Record("a", [1]);
        using var repeated = new SourceReadFingerprint();
        repeated.Record("a", [1]);
        repeated.Record("b", [2]);
        repeated.Record("a", [1]);
        Assert.NotEqual(original.Complete(), reversed.Complete());
        Assert.NotEqual(original.Complete(), repeated.Complete());
        Assert.Equal(3, repeated.Count);
    }

    /// <summary>Payload and identity boundaries cannot collide through concatenation or zero-byte entries.</summary>
    [Fact]
    public void EmptyReadsAndFramedIdentityBoundariesAreSignificant()
    {
        using var empty = new SourceReadFingerprint();
        using var emptyRead = new SourceReadFingerprint();
        emptyRead.Record("", []);
        Assert.NotEqual(empty.Complete(), emptyRead.Complete());

        using var first = new SourceReadFingerprint();
        first.Record("a", Encoding.UTF8.GetBytes("bc"));
        using var second = new SourceReadFingerprint();
        second.Record("ab", Encoding.UTF8.GetBytes("c"));
        Assert.NotEqual(first.Complete(), second.Complete());
    }

    /// <summary>Caller mutations after recording or after completion do not alter the finalized identity.</summary>
    [Fact]
    public void BorrowedPayloadAndReturnedDigestAreNotRetained()
    {
        byte[] bytes = [10, 20, 30];
        using var fingerprint = new SourceReadFingerprint();
        fingerprint.Record("source", bytes);
        bytes[0] = 99;
        using var expected = new SourceReadFingerprint();
        expected.Record("source", [10, 20, 30]);
        var digest = Assert.IsType<byte[]>(fingerprint.Complete());
        Assert.Equal(expected.Complete(), digest);
        digest[0] ^= 255;
        Assert.Equal(expected.Complete(), fingerprint.Complete());
        Assert.Throws<InvalidOperationException>(() => fingerprint.Record("later", []));
    }

    /// <summary>The inclusive read limit produces a digest; an additional read disables only persistence.</summary>
    [Fact]
    public void ReadLimitDoesNotPublishAPartialTranscript()
    {
        using var admitted = new SourceReadFingerprint();
        using var exceeded = new SourceReadFingerprint();
        for (var index = 0; index < SourceReadFingerprint.MaximumReads; index++)
        {
            admitted.Record("repeated", []);
            exceeded.Record("repeated", []);
        }
        Assert.Equal(SourceReadFingerprint.MaximumReads, admitted.Count);
        Assert.Equal(32, Assert.IsType<byte[]>(admitted.Complete()).Length);
        exceeded.Record("one too many", []);
        exceeded.Record("decoding continues", [1, 2]);
        Assert.Equal(SourceReadFingerprint.MaximumReads, exceeded.Count);
        Assert.Null(exceeded.Complete());
        Assert.Null(exceeded.Complete());
        Assert.Throws<InvalidOperationException>(() => exceeded.Record("after completion", []));
    }

    /// <summary>The identity budget is measured in encoded bytes, including multibyte UTF-8 characters.</summary>
    [Fact]
    public void IdentityLimitUsesEncodedBytes()
    {
        var exact = new string('é', SourceReadFingerprint.MaximumIdentityBytes / 2);
        using var admitted = new SourceReadFingerprint();
        admitted.Record(exact, [1]);
        Assert.Equal(1, admitted.Count);
        Assert.NotNull(admitted.Complete());
        using var exceeded = new SourceReadFingerprint();
        exceeded.Record(exact + "é", [1]);
        Assert.Equal(0, exceeded.Count);
        Assert.Null(exceeded.Complete());
    }

    /// <summary>Oversized strings and invalid surrogate identities disable caching without replacement collisions.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnrepresentableIdentityMakesFingerprintUnavailable(bool oversized)
    {
        using var fingerprint = new SourceReadFingerprint();
        fingerprint.Record("valid", [1]);
        fingerprint.Record(oversized ? new string('a', SourceReadFingerprint.MaximumIdentityBytes + 1) : "\ud800", [2]);
        fingerprint.Record("later decoder input", [3]);
        Assert.Equal(1, fingerprint.Count);
        Assert.Null(fingerprint.Complete());
    }

    /// <summary>Cancellation remains effective even when a limit has already disabled persistence.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAlwaysPropagates(bool unavailable)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        fingerprint.Record(unavailable ? "\ud800" : "source", [1]);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => fingerprint.Record("next", [2]));
        Assert.Throws<OperationCanceledException>(() => fingerprint.Complete());
        Assert.Throws<OperationCanceledException>(fingerprint.ThrowIfCancellationRequested);
        Assert.Throws<OperationCanceledException>(() => new SourceReadFingerprint(cancellation.Token));
    }

    /// <summary>Completed digests still respect cancellation and disposed hashes cannot be reused.</summary>
    [Fact]
    public void CompletionAndDisposalHaveExplicitLifetimes()
    {
        using var cancellation = new CancellationTokenSource();
        using var completed = new SourceReadFingerprint(cancellation.Token);
        Assert.NotNull(completed.Complete());
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => completed.Complete());

        var disposed = new SourceReadFingerprint();
        disposed.Dispose();
        disposed.Dispose();
        Assert.Throws<ObjectDisposedException>(() => disposed.Record("source", []));
        Assert.Throws<ObjectDisposedException>(() => disposed.Complete());
    }

    /// <summary>Writes the documented transcript format using an independent stream-based framing implementation.</summary>
    private static void WriteExpectedEntry(BinaryWriter writer, string identity, byte[] bytes)
    {
        var encodedIdentity = Encoding.UTF8.GetBytes(identity);
        writer.Write((uint)encodedIdentity.Length);
        writer.Write(encodedIdentity);
        writer.Write((ulong)bytes.Length);
        writer.Write(SHA256.HashData(bytes));
    }
}
