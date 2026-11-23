using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Checks bounded interleaved cursors, original-source lifetime, cancellation and restoration failures.</summary>
public sealed class BorrowedReadOnlyRangeStreamTests
{
    /// <summary>Overlapping cursors share original bytes without disturbing their parent or each other's positions.</summary>
    [Fact]
    public async Task IndependentRangesRestoreParentAndLeaveItOpen()
    {
        byte[] original = [10, 11, 12, 13, 14, 15, 16, 17];
        using var source = new MemoryStream(original);
        source.Position = 7;
        var first = new BorrowedReadOnlyRangeStream(source, 2, 4);
        using var second = new BorrowedReadOnlyRangeStream(source, 3, 2);
        byte[] target = [255, 255, 255, 255, 255, 255];

        Assert.Equal(12, first.ReadByte());
        Assert.Equal(13, second.ReadByte());
        Assert.Equal(7, source.Position);
        Assert.Equal(1, first.Position);
#pragma warning disable CA1835 // Exercise the overridden array-segment API as well as Memory<byte> reads below.
        Assert.Equal(3, await first.ReadAsync(target, 1, 5, TestContext.Current.CancellationToken));
#pragma warning restore CA1835
        Assert.Equal(new byte[] { 255, 13, 14, 15, 255, 255 }, target);
        Assert.Equal(7, source.Position);
        Assert.Equal(-1, first.ReadByte());
        Assert.Equal(14, second.ReadByte());
        Assert.Equal(2, first.Seek(-2, SeekOrigin.End));
        original[4] = 90;
        Assert.Equal(90, first.ReadByte());
        Assert.Equal(7, source.Position);

        await first.DisposeAsync();
#pragma warning disable S6966 // Verify synchronous disposal remains idempotent after asynchronous disposal.
        first.Dispose();
#pragma warning restore S6966
        Assert.True(source.CanRead);
        Assert.False(first.CanRead);
        Assert.Throws<ObjectDisposedException>(() => first.ReadByte());
        second.Position = 1;
        Assert.Equal(90, second.ReadByte());
        Assert.Equal(7, source.Position);
    }

    /// <summary>Escaping seeks, writes and ranges cannot change the original cursor or bytes.</summary>
    [Fact]
    public void RejectsInvalidRangesAndMutation()
    {
        using var source = new MemoryStream(new byte[8]);
        source.Position = 5;
        using var range = new BorrowedReadOnlyRangeStream(source, 2, 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => new BorrowedReadOnlyRangeStream(source, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BorrowedReadOnlyRangeStream(source, 7, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BorrowedReadOnlyRangeStream(source, 1, long.MaxValue));
        Assert.Throws<IOException>(() => range.Seek(long.MaxValue, SeekOrigin.End));
        Assert.Throws<IOException>(() => range.Seek(-1, SeekOrigin.Begin));
        Assert.Throws<ArgumentException>(() => range.Seek(0, (SeekOrigin)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => range.Position = 5);
        Assert.Throws<NotSupportedException>(() => range.SetLength(0));
        Assert.Throws<NotSupportedException>(() => range.WriteByte(1));
        Assert.Equal(0, range.Position);
        Assert.Equal(5, source.Position);
        Assert.All(source.ToArray(), value => Assert.Equal(0, value));
    }

    /// <summary>A truncated source is a read failure, not successful early end of the retained logical range.</summary>
    [Fact]
    public void TruncatedSourcePreservesCursorAndParentPosition()
    {
        using var source = new MemoryStream(new byte[8]);
        using var range = new BorrowedReadOnlyRangeStream(source, 3, 4);
        source.SetLength(2);
        source.Position = 1;
        Assert.Throws<EndOfStreamException>(() => range.ReadByte());
        Assert.Equal(0, range.Position);
        Assert.Equal(1, source.Position);
        Assert.True(source.CanRead);
    }

    /// <summary>Both original read and restoration failures remain observable without advancing the range.</summary>
    /// <param name="restoreFails">Whether restoring the original parent position also fails.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadFailuresRetainOriginalExceptions(bool restoreFails)
    {
        using var source = new BorrowedRangeTestStream();
        source.Position = 7;
        using var range = new BorrowedReadOnlyRangeStream(source, 2, 4);
        source.ReadFailure = new IOException("read failed");
        if (restoreFails)
        {
            source.FailingPosition = 7;
        }

        var failure = Record.Exception(() => range.ReadByte());
        if (restoreFails)
        {
            var both = Assert.IsType<AggregateException>(failure);
            Assert.Equal(2, both.InnerExceptions.Count);
            Assert.Same(source.ReadFailure, both.InnerExceptions[0]);
            Assert.Same(source.RestoreFailure, both.InnerExceptions[1]);
        }
        else
        {
            Assert.Same(source.ReadFailure, failure);
            Assert.Equal(7, source.Position);
        }

        Assert.Equal(0, range.Position);
        Assert.True(source.CanRead);
    }

    /// <summary>Source-lifetime and per-read cancellation each reach pending I/O and restore the borrowed cursor.</summary>
    /// <param name="cancelLifetime">Whether cancellation belongs to the lifetime or this individual read.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingReadCancellationRestoresParent(bool cancelLifetime)
    {
        using var lifetime = new CancellationTokenSource();
        using var request = new CancellationTokenSource();
        using var source = new BorrowedRangeTestStream { DelayReads = true };
        source.Position = 7;
        using var range = new BorrowedReadOnlyRangeStream(source, 2, 4, lifetime.Token);
        var pending = range.ReadAsync(new byte[5], request.Token).AsTask();
        await source.ReadStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        await (cancelLifetime ? lifetime : request).CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(7, source.Position);
        Assert.True(source.CanRead);
        if (!cancelLifetime)
        {
            Assert.Equal(0, range.Position);
        }
    }

    /// <summary>
    ///     Nested cursor cleanup preserves lifetime cancellation instead of masking it with a second cancellation
    ///     failure.
    /// </summary>
    /// <param name="asynchronous">Whether the read uses the asynchronous bounded path.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedReadCancellationPreservesOriginalFailure(bool asynchronous)
    {
        using var lifetime = new CancellationTokenSource();
        using var source = new BorrowedRangeTestStream { AfterRead = lifetime.Cancel };
        source.Position = 7;
        using var parent = new BorrowedReadOnlyRangeStream(source, 1, 6, lifetime.Token);
        parent.Position = 4;
        using var nested = new BorrowedReadOnlyRangeStream(parent, 1, 3, lifetime.Token);

        OperationCanceledException failure;
        if (asynchronous)
        {
            failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                nested.ReadAsync(new byte[1], lifetime.Token).AsTask());
        }
        else
        {
            failure = Assert.ThrowsAny<OperationCanceledException>(() => nested.ReadByte());
        }

        Assert.Equal(lifetime.Token, failure.CancellationToken);
        Assert.Equal(7, source.Position);
        Assert.True(source.CanRead);
        Assert.ThrowsAny<OperationCanceledException>(() => parent.Position);
    }
}
