using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises bounded decoder input reads, source ownership and complete-read fingerprint compatibility.</summary>
public sealed class SourceFileReadBoundedTests
{
    /// <summary>The bounded file overload keeps the existing full-path transcript and independently owned bytes.</summary>
    [Fact]
    public void CompleteFilePreservesLegacyFingerprintAndReleasesOwnedHandle()
    {
        byte[] payload = [0, 0xff, 0x80, 4, 5];
        using var file = new SourceReadTestFile(payload);
        using var legacy = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var bounded = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        var relativePath = Path.GetRelativePath(Environment.CurrentDirectory, file.Path);
        var legacyBytes = SourceFileRead.ReadAllBytes(relativePath, legacy);
        var boundedBytes = SourceFileRead.ReadAllBytes(relativePath, payload.Length, bounded,
            TestContext.Current.CancellationToken);

        Assert.Equal(payload, boundedBytes);
        Assert.NotSame(legacyBytes, boundedBytes);
        Assert.Equal(legacy.Complete(), bounded.Complete());
        Assert.Equal(1, bounded.Count);
        boundedBytes[0] = 99;
        Assert.Equal(payload, legacyBytes);

        using var exclusive = new FileStream(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(payload.Length, exclusive.Length);
    }

    /// <summary>File read failures close the opened file and do not append an incomplete transcript entry.</summary>
    [Fact]
    public void OversizedFileReleasesOwnedHandleWithoutChangingFingerprint()
    {
        using var file = new SourceReadTestFile([1, 2, 3]);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        fingerprint.Record("prior", [7]);
        expected.Record("prior", [7]);

        Assert.Throws<NotSupportedException>(() =>
            SourceFileRead.ReadAllBytes(file.Path, 2, fingerprint, TestContext.Current.CancellationToken));
        Assert.Equal(1, fingerprint.Count);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
        using var exclusive = new FileStream(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(3, exclusive.Length);
    }

    /// <summary>A fingerprint publication failure also retires the file owned by the bounded overload.</summary>
    [Fact]
    public void CompletedFingerprintFailureReleasesOwnedFile()
    {
        using var file = new SourceReadTestFile([1]);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        fingerprint.Complete();

        Assert.Throws<InvalidOperationException>(() =>
            SourceFileRead.ReadAllBytes(file.Path, 1, fingerprint, TestContext.Current.CancellationToken));
        using var exclusive = new FileStream(file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(1, exclusive.Length);
    }

    /// <summary>A zero budget permits an empty file and records the same empty payload as the legacy overload.</summary>
    [Fact]
    public void ZeroBudgetAcceptsEmptyFile()
    {
        using var file = new SourceReadTestFile([]);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        expected.Record(file.Path, []);

        Assert.Empty(SourceFileRead.ReadAllBytes(file.Path, 0, fingerprint, TestContext.Current.CancellationToken));
        Assert.Equal(expected.Complete(), fingerprint.Complete());
        Assert.Equal(1, fingerprint.Count);
    }

    /// <summary>
    ///     Positive extents over the budget are rejected before any payload or EOF read, including large declared
    ///     extents.
    /// </summary>
    /// <param name="declaredLength">The stream's claimed extent; no buffer of this size is allocated.</param>
    /// <param name="budget">The permitted retained payload size.</param>
    [Theory]
    [InlineData(1L, 0)]
    [InlineData(4L, 3)]
    [InlineData((long)int.MaxValue + 1, 4)]
    public void OversizedExtentIsRejectedBeforePayloadRead(long declaredLength, int budget)
    {
        using var input = new SourceReadBoundedTestStream([1], declaredLength: declaredLength);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);

        Assert.Throws<NotSupportedException>(() =>
            SourceFileRead.ReadBoundedBytes(input, budget, fingerprint, TestContext.Current.CancellationToken));
        Assert.Empty(input.ReadRequests);
        Assert.Equal(0, input.EofProbeCount);
        Assert.Equal(0, input.Position);
        Assert.False(input.IsDisposed);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
    }

    /// <summary>Invalid allocation budgets fail before touching the supplied stream or a missing file.</summary>
    /// <param name="budget">A negative budget or a budget exceeding the runtime array ceiling.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void InvalidBudgetFailsBeforeReading(int budget)
    {
        using var input = new SourceReadBoundedTestStream([1]);
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SourceFileRead.ReadBoundedBytes(input, budget, null, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SourceFileRead.ReadAllBytes(missing, budget, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(input.ReadRequests);
        Assert.Equal(0, input.EofProbeCount);
    }

    /// <summary>Exact remaining extents are accepted without rereading their prefix or taking ownership of the input.</summary>
    [Fact]
    public void RemainingPositionControlsBudgetAndBorrowedStreamStaysOpen()
    {
        using var input = new SourceReadBoundedTestStream([9, 8, 1, 2, 3]);
        input.Position = 2;
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 1, 2, 3 },
            SourceFileRead.ReadBoundedBytes(input, 3, fingerprint, TestContext.Current.CancellationToken));
        Assert.Equal(5, input.Position);
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
        input.Position = 0;
        Assert.Equal(9, input.ReadByte());
    }

    /// <summary>An empty remaining range performs only the EOF probe, even when the underlying stream has a prefix.</summary>
    [Fact]
    public void ZeroBudgetAcceptsAlreadyConsumedStream()
    {
        using var input = new SourceReadBoundedTestStream([1, 2]);
        input.Position = 2;

        Assert.Empty(SourceFileRead.ReadBoundedBytes(input, 0, null, TestContext.Current.CancellationToken));
        Assert.Empty(input.ReadRequests);
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Repeated short reads reconstruct the exact payload while every request stays within the cancellation quantum.</summary>
    /// <param name="maximumRead">The maximum bytes the instrumented input actually returns per request.</param>
    [Theory]
    [InlineData(997)]
    [InlineData(int.MaxValue)]
    public void ShortReadsReconstructPayloadWithBoundedRequests(int maximumRead)
    {
        var payload = new byte[2 * 64 * 1024 + 7];
        for (var i = 0; i < payload.Length; i++)
        {
            payload[i] = (byte)(i % 251);
        }

        using var input = new SourceReadBoundedTestStream(payload, maximumRead);

        var actual =
            SourceFileRead.ReadBoundedBytes(input, payload.Length, null, TestContext.Current.CancellationToken);

        Assert.Equal(payload, actual);
        Assert.NotSame(payload, actual);
        Assert.True(input.ReadRequests.Count >= 3);
        Assert.All(input.ReadRequests, request => Assert.InRange(request, 1, 64 * 1024));
        Assert.Equal(payload.Length, input.Position);
        Assert.Equal(1, input.EofProbeCount);
    }

    /// <summary>
    ///     Operation and source-lifetime cancellation both stop after the first partial read without publishing a
    ///     fingerprint.
    /// </summary>
    /// <param name="cancelFingerprint">True cancels the transcript lifetime; false cancels only the read operation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAfterFirstReadStopsBeforeRemainingPayload(bool cancelFingerprint)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancelFingerprint ? cancellation.Token : default);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        fingerprint.Record("prior", [7]);
        expected.Record("prior", [7]);
        using var input = new SourceReadBoundedTestStream([1, 2, 3, 4], 2,
            cancelAfterFirstRead: cancellation);

        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadBoundedBytes(input, 4,
            fingerprint, cancelFingerprint ? CancellationToken.None : cancellation.Token));

        Assert.Single(input.ReadRequests);
        Assert.Equal(2, input.Position);
        Assert.Equal(0, input.EofProbeCount);
        Assert.Equal(1, fingerprint.Count);
        Assert.False(input.IsDisposed);
        if (cancelFingerprint)
        {
            Assert.Throws<OperationCanceledException>(() => fingerprint.Complete());
        }
        else
        {
            Assert.Equal(expected.Complete(), fingerprint.Complete());
        }
    }

    /// <summary>Cancellation after the final payload read still prevents EOF probing and successful result publication.</summary>
    [Fact]
    public void CancellationAfterCompletePayloadDoesNotReturnBytes()
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new SourceReadBoundedTestStream([1, 2], cancelAfterFirstRead: cancellation);

        Assert.Throws<OperationCanceledException>(() =>
            SourceFileRead.ReadBoundedBytes(input, 2, null, cancellation.Token));
        Assert.Single(input.ReadRequests);
        Assert.Equal(2, input.Position);
        Assert.Equal(0, input.EofProbeCount);
    }

    /// <summary>A stream ending before its original declared extent raises truncation without returning a partial buffer.</summary>
    [Fact]
    public void TruncatedExtentDoesNotReturnPartialBytesOrFingerprint()
    {
        using var input = new SourceReadBoundedTestStream([1, 2], declaredLength: 3);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);

        Assert.Throws<EndOfStreamException>(() =>
            SourceFileRead.ReadBoundedBytes(input, 3, fingerprint, TestContext.Current.CancellationToken));
        Assert.Equal(2, input.ReadRequests.Count);
        Assert.Equal(0, input.EofProbeCount);
        Assert.False(input.IsDisposed);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
    }

    /// <summary>Additional actual bytes beyond the original extent are detected by the final EOF probe.</summary>
    [Fact]
    public void GrowthBeyondDeclaredExtentIsRejected()
    {
        using var input = new SourceReadBoundedTestStream([1, 2, 3], declaredLength: 2);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);

        Assert.Throws<IOException>(() =>
            SourceFileRead.ReadBoundedBytes(input, 2, fingerprint, TestContext.Current.CancellationToken));
        Assert.Single(input.ReadRequests);
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
    }

    /// <summary>A changed reported extent is rejected even if the stream presents EOF at the original boundary.</summary>
    /// <param name="changedLength">The changed extent reported after the first payload read.</param>
    [Theory]
    [InlineData(1L)]
    [InlineData(3L)]
    public void ChangedLengthAtOriginalEofIsRejected(long changedLength)
    {
        using var input = new SourceReadBoundedTestStream([1, 2], lengthAfterFirstRead: changedLength);

        Assert.Throws<IOException>(() =>
            SourceFileRead.ReadBoundedBytes(input, 2, null, TestContext.Current.CancellationToken));
        Assert.Single(input.ReadRequests);
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
    }

    /// <summary>A cursor beyond the declared extent is rejected before allocating or requesting payload bytes.</summary>
    [Fact]
    public void CursorOutsideExtentFailsBeforeRead()
    {
        using var input = new SourceReadBoundedTestStream([1]);
        input.Position = 2;

        Assert.Throws<IOException>(() =>
            SourceFileRead.ReadBoundedBytes(input, 1, null, TestContext.Current.CancellationToken));
        Assert.Empty(input.ReadRequests);
        Assert.Equal(0, input.EofProbeCount);
    }

    /// <summary>Pre-canceled operation and fingerprint lifetimes take precedence over a missing file.</summary>
    /// <param name="cancelFingerprint">True cancels the transcript lifetime; false cancels only the operation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationPrecedesMissingFileAccess(bool cancelFingerprint)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancelFingerprint ? cancellation.Token : default);
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadAllBytes(missing, 1,
            fingerprint, cancelFingerprint ? CancellationToken.None : cancellation.Token));
        Assert.Equal(0, fingerprint.Count);
    }
}
