// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks complete remaining-range reads through the public borrowed-stream fingerprint boundary.</summary>
public sealed class SourceRemainingReadTests
{
    /// <summary>A nonzero cursor records exactly the returned suffix under the caller's identity and retains stream ownership.</summary>
    [Fact]
    public void RemainingRangeMatchesTheExistingCompletePayloadTranscript()
    {
        using var input = new SourceReadBoundedTestStream([9, 8, 1, 2, 3], 2);
        input.Position = 2;
        using var actual = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var expected = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        const string identity = "retained/source.png";

        var bytes = SourceFileRead.ReadRemainingBytes(input, identity, 3, actual,
            TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
        expected.Record(identity, bytes);
        Assert.Equal(1, actual.Count);
        Assert.Equal(expected.Complete(), actual.Complete());
        Assert.Equal(5, input.Position);
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
        input.Position = 0;
        Assert.Equal(9, input.ReadByte());
    }

    /// <summary>
    ///     Cancellation of the independent transcript lifetime stops a partial read before publication without closing
    ///     input.
    /// </summary>
    [Fact]
    public void SeparateFingerprintCancellationPreventsRemainingReadsAndRecording()
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        using var input = new SourceReadBoundedTestStream([1, 2, 3, 4], 2,
            cancelAfterFirstRead: cancellation);
        var operationToken = TestContext.Current.CancellationToken;

        var failure = Assert.ThrowsAny<OperationCanceledException>(() => SourceFileRead.ReadRemainingBytes(
            input, "retained/source.png", 4, fingerprint, operationToken));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.False(operationToken.IsCancellationRequested);
        Assert.Single(input.ReadRequests);
        Assert.Equal(2, input.Position);
        Assert.Equal(0, input.EofProbeCount);
        Assert.Equal(0, fingerprint.Count);
        Assert.False(input.IsDisposed);
        Assert.True(input.CanRead);
    }

    /// <summary>An encoded-input budget rejects an oversized remaining extent before any payload read or transcript entry.</summary>
    [Fact]
    public void BudgetIsCheckedBeforeReadingTheBorrowedSource()
    {
        using var input = new SourceReadBoundedTestStream([9, 1, 2, 3]);
        input.Position = 1;
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);

        Assert.Throws<NotSupportedException>(() => SourceFileRead.ReadRemainingBytes(
            input, "retained/source.png", 2, fingerprint, TestContext.Current.CancellationToken));

        Assert.Empty(input.ReadRequests);
        Assert.Equal(0, input.EofProbeCount);
        Assert.Equal(1, input.Position);
        Assert.Equal(0, fingerprint.Count);
        Assert.False(input.IsDisposed);
    }

    /// <summary>A truncated or changing source cannot publish a successful complete-payload fingerprint.</summary>
    /// <param name="truncated">True ends before the declared range; false changes its reported length after reading starts.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnstableExtentDoesNotRecordPartialContent(bool truncated)
    {
        using var input = new SourceReadBoundedTestStream([1, 2],
            declaredLength: truncated ? 3 : null, lengthAfterFirstRead: truncated ? null : 3);
        using var fingerprint = new SourceReadFingerprint(TestContext.Current.CancellationToken);
        using var empty = new SourceReadFingerprint(TestContext.Current.CancellationToken);

        Assert.ThrowsAny<IOException>(() => SourceFileRead.ReadRemainingBytes(
            input, "retained/source.png", 3, fingerprint, TestContext.Current.CancellationToken));

        Assert.Equal(0, fingerprint.Count);
        Assert.Equal(empty.Complete(), fingerprint.Complete());
        Assert.False(input.IsDisposed);
        Assert.True(input.CanRead);
    }
}
