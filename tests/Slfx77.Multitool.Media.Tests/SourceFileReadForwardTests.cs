using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies bounded reads across unknown archive extents without changing borrowed ownership.</summary>
public sealed class SourceFileReadForwardTests
{
    /// <summary>Short fragments reconstruct exact bytes without seeking or allocating a chunk per fragment.</summary>
    /// <param name="maximumRead">Maximum fragment the forward-only producer returns.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(997)]
    [InlineData(int.MaxValue)]
    public void ForwardOnlyShortReadsPreserveBytes(int maximumRead)
    {
        var payload = new byte[2 * 64 * 1024 + 7];
        for (var index = 0; index < payload.Length; index++)
        {
            payload[index] = (byte)(index % 251);
        }

        using var input = new SourceReadForwardTestStream(payload, maximumRead);

        var result = SourceFileRead.ReadToEndBytes(input, payload.Length + 1024,
            TestContext.Current.CancellationToken);

        Assert.Equal(payload, result);
        Assert.NotSame(payload, result);
        Assert.Equal(payload.Length, input.BytesRead);
        Assert.InRange(input.MaximumRequest, 1, 64 * 1024);
        Assert.False(input.IsDisposed);
    }

    /// <summary>The exact limit succeeds; overflow consumes just one excess byte, including with a zero limit.</summary>
    /// <param name="length">The actual payload length.</param>
    /// <param name="budget">The allowed encoded byte count.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 5)]
    [InlineData(4, 4)]
    [InlineData(65536, 65536)]
    [InlineData(3, 0)]
    [InlineData(8, 4)]
    [InlineData(65538, 65536)]
    public void ForwardOnlyBudgetLimitsConsumption(int length, int budget)
    {
        var payload = new byte[length];
        using var input = new SourceReadForwardTestStream(payload);
        if (length <= budget)
        {
            Assert.Equal(payload, SourceFileRead.ReadToEndBytes(input, budget, TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Throws<NotSupportedException>(() =>
                SourceFileRead.ReadToEndBytes(input, budget, TestContext.Current.CancellationToken));
        }

        Assert.Equal(Math.Min(length, budget + 1), input.BytesRead);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Cancellation during a fragment, final payload, or EOF cannot publish a completed buffer.</summary>
    /// <param name="cancelOnRead">The read hook that cancels the operation.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CancellationDuringPayloadOrEofDoesNotReturn(int cancelOnRead)
    {
        using var cancellation = new CancellationTokenSource();
        var reads = 0;
        using var input = new SourceReadForwardTestStream([1, 2, 3, 4], 2, () =>
        {
            if (++reads == cancelOnRead)
            {
                cancellation.Cancel();
            }
        });
        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadToEndBytes(input, 4, cancellation.Token));
        Assert.Equal(cancelOnRead, reads);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Read errors propagate as the original exception without disposing the borrowed archive entry.</summary>
    [Fact]
    public void ReadFailurePreservesOriginalExceptionAndOwnership()
    {
        var expected = new IOException("fixture failure");
        using var input = new SourceReadForwardTestStream([1, 2], afterRead: () => throw expected);
        var actual = Assert.Throws<IOException>(() =>
            SourceFileRead.ReadToEndBytes(input, 2, TestContext.Current.CancellationToken));
        Assert.Same(expected, actual);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Invalid budgets and pre-canceled requests do not read any bytes.</summary>
    [Fact]
    public void ValidationAndCancellationPrecedeInputConsumption()
    {
        using var input = new SourceReadForwardTestStream([1]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SourceFileRead.ReadToEndBytes(input, -1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SourceFileRead.ReadToEndBytes(input, int.MaxValue, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadToEndBytes(input, 1, cancellation.Token));
        Assert.Equal(0, input.BytesRead);
        Assert.False(input.IsDisposed);
    }

    /// <summary>The seekable branch respects an existing cursor and rejects oversized extents before a read.</summary>
    [Fact]
    public void SeekableInputUsesKnownRemainingExtent()
    {
        using var input = new SourceReadBoundedTestStream([9, 8, 1, 2, 3]);
        input.Position = 2;
        Assert.Throws<NotSupportedException>(() =>
            SourceFileRead.ReadToEndBytes(input, 2, TestContext.Current.CancellationToken));
        Assert.Empty(input.ReadRequests);
        Assert.Equal(new byte[] { 1, 2, 3 },
            SourceFileRead.ReadToEndBytes(input, 3, TestContext.Current.CancellationToken));
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
    }

    /// <summary>A payload just over a growth boundary does not incur a doubling buffer plus a full final copy.</summary>
    /// <param name="seekable">True measures the known-extent path; false measures bounded chunk accumulation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedInputAllocationAvoidsGrowingBufferCopies(bool seekable)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using (var warmup = new SourceReadForwardTestStream([1]))
        {
            SourceFileRead.ReadToEndBytes(warmup, 1, cancellationToken);
        }

        using (var warmup = new MemoryStream([1]))
        {
            SourceFileRead.ReadToEndBytes(warmup, 1, cancellationToken);
        }

        var payload = new byte[4 * 1024 * 1024 + 1];
        using Stream input = seekable ? new MemoryStream(payload, false) : new SourceReadForwardTestStream(payload);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = SourceFileRead.ReadToEndBytes(input, payload.Length, cancellationToken);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(payload, result);
        Assert.InRange(allocated, payload.Length, (seekable ? 1L : 2L) * payload.Length + 128 * 1024);
    }
}
