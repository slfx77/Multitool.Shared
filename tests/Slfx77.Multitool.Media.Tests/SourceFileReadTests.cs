using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies that file fingerprints describe the bytes returned to decoders, including text encoding bytes.</summary>
public sealed class SourceFileReadTests
{
    /// <summary>Bounded copying advances both borrowed cursors and reproduces a complete fragmented suffix.</summary>
    /// <param name="seekable">Whether input provides a captured remaining extent.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyToEndPreservesCompleteSuffixAndBorrowedOwnership(bool seekable)
    {
        var payload = Enumerable.Range(0, 70003).Select(index => (byte)(index % 251)).ToArray();
        using Stream input = seekable
            ? new SourceReadBoundedTestStream(payload, maximumRead: 17)
            : new SourceReadForwardTestStream(payload[2..], maximumRead: 17);
        if (seekable) input.Position = 2;
        using var output = new MemoryStream();
        output.Write(new byte[] { 99, 98 });

        var copied = SourceFileRead.CopyToEnd(input, output, payload.Length - 2,
            TestContext.Current.CancellationToken);

        Assert.Equal(payload.Length - 2, copied);
        Assert.Equal(new byte[] { 99, 98 }.Concat(payload[2..]).ToArray(), output.ToArray());
        Assert.True(input.CanRead);
        Assert.True(output.CanWrite);
        if (input is SourceReadBoundedTestStream bounded)
        {
            Assert.Equal(payload.Length, bounded.Position);
            Assert.Equal(1, bounded.EofProbeCount);
            Assert.All(bounded.ReadRequests, count => Assert.InRange(count, 1, 64 * 1024));
            Assert.False(bounded.IsDisposed);
        }
        else
        {
            var forward = Assert.IsType<SourceReadForwardTestStream>(input);
            Assert.Equal(copied, forward.BytesRead);
            Assert.InRange(forward.MaximumRequest, 1, 64 * 1024);
            Assert.False(forward.IsDisposed);
        }
    }

    /// <summary>Captured extents reject actual truncation, excess bytes and changed Length without closing either cursor.</summary>
    /// <param name="mode">The independent extent mismatch supplied by the existing instrumented stream.</param>
    [Theory]
    [InlineData("truncated")]
    [InlineData("excess")]
    [InlineData("changed")]
    public void CopyToEndRejectsUnstableSeekableExtent(string mode)
    {
        using var input = new SourceReadBoundedTestStream(mode == "excess" ? [1, 2, 3] : [1, 2],
            maximumRead: 1, declaredLength: mode == "truncated" ? 3 : 2,
            lengthAfterFirstRead: mode == "changed" ? 3 : null);
        using var output = new MemoryStream();

        var failure = Assert.ThrowsAny<IOException>(() => SourceFileRead.CopyToEnd(input, output, 3,
            TestContext.Current.CancellationToken));

        if (mode == "truncated")
        {
            Assert.IsType<EndOfStreamException>(failure);
            Assert.Equal("The encoded source was truncated while reading.", failure.Message);
            Assert.Equal(0, input.EofProbeCount);
        }
        else
        {
            Assert.Equal("The encoded source changed length while reading.", failure.Message);
            Assert.Equal(1, input.EofProbeCount);
        }
        Assert.Equal(new byte[] { 1, 2 }, output.ToArray());
        Assert.False(input.IsDisposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>Forward-only overflow consumes exactly one unretained excess byte, including the zero-byte limit.</summary>
    /// <param name="maximumBytes">A budget below or exactly at the real three-byte extent.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void CopyToEndBoundsForwardOnlyOverflow(int maximumBytes)
    {
        byte[] payload = [1, 2, 3];
        using var input = new SourceReadForwardTestStream(payload, maximumRead: 1);
        using var output = new MemoryStream();

        if (maximumBytes == payload.Length)
            Assert.Equal(payload.Length, SourceFileRead.CopyToEnd(input, output, maximumBytes,
                TestContext.Current.CancellationToken));
        else
            Assert.Throws<NotSupportedException>(() => SourceFileRead.CopyToEnd(input, output, maximumBytes,
                TestContext.Current.CancellationToken));

        Assert.Equal(payload[..maximumBytes], output.ToArray());
        Assert.Equal(Math.Min(payload.Length, maximumBytes + 1), input.BytesRead);
        Assert.False(input.IsDisposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>An oversized sparse seekable extent is rejected before reads, writes or an EOF probe.</summary>
    [Fact]
    public void CopyToEndRejectsOversizedExtentBeforeCopying()
    {
        using var input = new SourceReadBoundedTestStream([], declaredLength: (long)Array.MaxLength + 1);
        using var output = new MemoryStream();

        Assert.Throws<NotSupportedException>(() => SourceFileRead.CopyToEnd(input, output, Array.MaxLength,
            TestContext.Current.CancellationToken));

        Assert.Empty(input.ReadRequests);
        Assert.Equal(0, input.EofProbeCount);
        Assert.Equal(0, output.Length);
        Assert.False(input.IsDisposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>Read-time cancellation retains its token, leaves both cursors open and prevents the canceled copy segment.</summary>
    /// <param name="seekable">Whether input reports its extent.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyToEndRetainsReadCancellationAndBorrowedStreams(bool seekable)
    {
        using var cancellation = new CancellationTokenSource();
        using Stream input = seekable
            ? new SourceReadBoundedTestStream([1, 2, 3], maximumRead: 1,
                cancelAfterFirstRead: cancellation)
            : new SourceReadForwardTestStream([1, 2, 3], maximumRead: 1, afterRead: cancellation.Cancel);
        using var output = new MemoryStream();

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            SourceFileRead.CopyToEnd(input, output, 3, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(0, output.Length);
        Assert.True(input.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>A same-length file mutation changes the next identity without changing the already observed read.</summary>
    [Fact]
    public void FileMutationAndCallerMutationDoNotRewritePriorRead()
    {
        using var file = new SourceReadTestFile([1, 2, 3]);
        var timestamp = File.GetLastWriteTimeUtc(file.Path);
        using var first = new SourceReadFingerprint();
        var bytes = SourceFileRead.ReadAllBytes(Path.GetRelativePath(Environment.CurrentDirectory, file.Path), first);
        Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
        File.WriteAllBytes(file.Path, [4, 5, 6]);
        File.SetLastWriteTimeUtc(file.Path, timestamp);
        bytes[0] = 99;
        using var expected = new SourceReadFingerprint();
        expected.Record(file.Path, [1, 2, 3]);
        Assert.Equal(expected.Complete(), first.Complete());

        using var next = new SourceReadFingerprint();
        Assert.Equal(new byte[] { 4, 5, 6 }, SourceFileRead.ReadAllBytes(file.Path, next));
        Assert.NotEqual(first.Complete(), next.Complete());
    }

    /// <summary>UTF-8 defaults, supported BOMs, empty text and invalid bytes match the platform file reader.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("41C3A9", "Aé")]
    [InlineData("EFBBBF41C3A9", "Aé")]
    [InlineData("FFFE4100E900", "Aé")]
    [InlineData("FEFF004100E9", "Aé")]
    [InlineData("FFFE000041000000E9000000", "Aé")]
    [InlineData("0000FEFF00000041000000E9", "Aé")]
    [InlineData("FF", "\ufffd")]
    public void TrackedTextPreservesEncodingAndRawFingerprint(string hex, string expectedText)
    {
        var bytes = Convert.FromHexString(hex);
        using var file = new SourceReadTestFile(bytes);
        using var fingerprint = new SourceReadFingerprint();
        Assert.Equal(expectedText, SourceFileRead.ReadAllText(file.Path, fingerprint));
        Assert.Equal(File.ReadAllText(file.Path), expectedText);
        using var expected = new SourceReadFingerprint();
        expected.Record(file.Path, bytes);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
        Assert.Equal(1, fingerprint.Count);
    }

    /// <summary>Encoding bytes remain significant even when two versions decode to identical text.</summary>
    [Fact]
    public void ByteOrderMarkIsPartOfSourceIdentity()
    {
        using var file = new SourceReadTestFile([0x41]);
        using var plain = new SourceReadFingerprint();
        var text = SourceFileRead.ReadAllText(file.Path, plain);
        File.WriteAllBytes(file.Path, [0xef, 0xbb, 0xbf, 0x41]);
        using var marked = new SourceReadFingerprint();
        Assert.Equal(text, SourceFileRead.ReadAllText(file.Path, marked));
        Assert.NotEqual(plain.Complete(), marked.Complete());
    }

    /// <summary>Unavailable fingerprints continue to return bytes and decoded text without publishing partial keys.</summary>
    [Fact]
    public void UnavailableFingerprintDoesNotPreventDecoding()
    {
        using var file = new SourceReadTestFile([0x41, 0xc3, 0xa9]);
        using var fingerprint = new SourceReadFingerprint();
        fingerprint.Record("\ud800", []);
        Assert.Equal(new byte[] { 0x41, 0xc3, 0xa9 }, SourceFileRead.ReadAllBytes(file.Path, fingerprint));
        Assert.Equal("Aé", SourceFileRead.ReadAllText(file.Path, fingerprint));
        Assert.Null(fingerprint.Complete());
    }

    /// <summary>Cancellation is checked before accessing even a missing file, including disabled transcripts.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanceledReadsDoNotAccessTheFilesystem(bool unavailable)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        if (unavailable) fingerprint.Record("\ud800", []);
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadAllBytes(missing, fingerprint));
        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadAllText(missing, fingerprint));
    }

    /// <summary>Untracked reads keep the existing file API results and missing-file exceptions.</summary>
    [Fact]
    public void NullFingerprintDelegatesExistingFileBehavior()
    {
        using var file = new SourceReadTestFile([0xef, 0xbb, 0xbf, 0x41]);
        Assert.Equal(File.ReadAllBytes(file.Path), SourceFileRead.ReadAllBytes(file.Path));
        Assert.Equal(File.ReadAllText(file.Path), SourceFileRead.ReadAllText(file.Path));
        File.Delete(file.Path);
        Assert.Throws<FileNotFoundException>(() => SourceFileRead.ReadAllBytes(file.Path));
        Assert.Throws<FileNotFoundException>(() => SourceFileRead.ReadAllText(file.Path));
    }
}
