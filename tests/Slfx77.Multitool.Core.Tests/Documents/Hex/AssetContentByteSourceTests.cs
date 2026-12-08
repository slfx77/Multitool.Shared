// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tests.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The byte source over the unchanged asset content reader: reads above 64 KiB split into reader calls, backward
///     reads on a forward-only stream replayed, bounds and cancellation honored, and disposal draining the reader before
///     its stream and lease go. The fixture streams' byte i is i mod 251, so expected bytes are worked from offsets.
/// </summary>
public sealed class AssetContentByteSourceTests
{
    /// <summary>
    ///     A 150,000-byte read, which one reader call would reject, returns every byte while the stream never sees a
    ///     request above 64 KiB; a seekable stream reads only the requested bytes.
    /// </summary>
    [Fact]
    public async Task AReadAboveTheReaderLimitIsSplit()
    {
        const long length = 200_000;
        var reference = new AssetReference("split", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(length, ByteSourceProbe.ByteAt, true, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var bytes =
            new AssetContentByteSource(new AssetContentReader(session.AcquireCurrent()!, reference, length));
        var destination = new byte[150_000];

        var read = await bytes.ReadAsync(1_000, destination, TestContext.Current.CancellationToken);

        Assert.Equal(150_000, read);
        Assert.Equal(Expected(1_000, 150_000), destination);
        var stream = Assert.Single(source.Streams);
        Assert.InRange(stream.MaximumRequested, 1, AssetContentReader.MaximumReadBytes);
        Assert.Equal(150_000, stream.BytesRead);
    }

    /// <summary>
    ///     On a forward-only stream a later read continues the same stream, and an earlier read reopens it and replays
    ///     only up to the requested bytes.
    /// </summary>
    [Fact]
    public async Task BackwardReadsOnAForwardOnlyStreamReplay()
    {
        const long length = 200_000;
        var reference = new AssetReference("forward", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(length, ByteSourceProbe.ByteAt, false, token) { MaximumReturned = 1024 });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var bytes =
            new AssetContentByteSource(new AssetContentReader(session.AcquireCurrent()!, reference, length));
        var late = new byte[5];
        var later = new byte[4];
        var early = new byte[2];

        Assert.Equal(5, await bytes.ReadAsync(130_000, late, TestContext.Current.CancellationToken));
        var first = Assert.Single(source.Streams);
        Assert.Equal(130_005, first.BytesRead);
        Assert.Equal(4, await bytes.ReadAsync(130_010, later, TestContext.Current.CancellationToken));
        Assert.Single(source.Streams);
        Assert.Equal(130_014, first.BytesRead);
        Assert.Equal(2, await bytes.ReadAsync(17, early, TestContext.Current.CancellationToken));

        Assert.Equal(Expected(130_000, 5), late);
        Assert.Equal(Expected(130_010, 4), later);
        Assert.Equal(Expected(17, 2), early);
        Assert.Equal(2, source.Streams.Count);
        Assert.Equal(1, first.Disposals);
        Assert.Equal(19, source.Streams[1].BytesRead);
        Assert.Equal(ByteSourceAccess.ForwardReplay, bytes.Access);
    }

    /// <summary>
    ///     Length and the retirement token come from the reader; a read at the length or into an empty buffer returns zero
    ///     without opening the stream; offsets outside are rejected; a read past the end is short.
    /// </summary>
    [Fact]
    public async Task LengthBoundsAndShortReadsFollowTheReader()
    {
        var reference = new AssetReference("bounds", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteSourceProbe.ByteAt, true, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var lease = session.AcquireCurrent()!;
        var snapshotToken = lease.Snapshot.CancellationToken;
        await using var bytes = new AssetContentByteSource(new AssetContentReader(lease, reference, 32));
        var destination = new byte[8];

        Assert.Equal(32, bytes.Length);
        Assert.Equal(snapshotToken, bytes.SourceCancellation);
        Assert.Equal(0, await bytes.ReadAsync(32, destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, await bytes.ReadAsync(3, Memory<byte>.Empty, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await bytes.ReadAsync(-1, destination, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await bytes.ReadAsync(33, destination, TestContext.Current.CancellationToken));
        Assert.Empty(source.Streams);

        Assert.Equal(4, await bytes.ReadAsync(28, destination, TestContext.Current.CancellationToken));
        Assert.Equal(Expected(28, 4), destination[..4]);
        Assert.Throws<ArgumentNullException>(() => new AssetContentByteSource(null!));
    }

    /// <summary>A canceled call, or a source whose browser snapshot was replaced, gives a canceled read and opens nothing.</summary>
    [Fact]
    public async Task CanceledCallsAndRetiredSourcesReadNothing()
    {
        var reference = new AssetReference("cancel", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteSourceProbe.ByteAt, true, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var bytes =
            new AssetContentByteSource(new AssetContentReader(session.AcquireCurrent()!, reference, 32));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await canceled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await bytes.ReadAsync(0, new byte[4], canceled.Token));
        Assert.Empty(source.Streams);

        await session.ReplaceAsync(new TestAssetSource("replacement"), TestContext.Current.CancellationToken);
        Assert.True(bytes.SourceCancellation.IsCancellationRequested);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await bytes.ReadAsync(0, new byte[4], TestContext.Current.CancellationToken));
        Assert.Empty(source.Streams);
    }

    /// <summary>
    ///     Disposal rejects new reads at once but waits for a read already in the stream; only then are the stream and
    ///     the lease released, once, however often the source is disposed.
    /// </summary>
    [Fact]
    public async Task DisposalDrainsTheReaderBeforeReleasingIt()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reference = new AssetReference("drain", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteSourceProbe.ByteAt, false, token)
                { ReadGate = gate.Task, DrainGateAfterCancellation = true });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var bytes =
            new AssetContentByteSource(new AssetContentReader(session.AcquireCurrent()!, reference, 32));
        var pending = bytes.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken).AsTask();
        try
        {
            var stream = Assert.Single(source.Streams);
            await stream.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await session.DisposeAsync();

            var disposal = bytes.DisposeAsync().AsTask();

            Assert.False(disposal.IsCompleted);
            Assert.False(pending.IsCompleted);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
                await bytes.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken));

            gate.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            await disposal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(1, stream.Disposals);
            Assert.False(stream.DisposedDuringRead);
            Assert.Equal(1, source.Disposals);

            await bytes.DisposeAsync();
            Assert.Equal(1, stream.Disposals);
            Assert.Equal(1, source.Disposals);
        }
        finally
        {
            gate.TrySetResult();
        }
    }

    /// <summary>The fixture bytes for a range, worked from the offsets alone.</summary>
    /// <param name="offset">The first offset.</param>
    /// <param name="count">How many bytes.</param>
    /// <returns>Byte i is (offset + i) mod 251.</returns>
    private static byte[] Expected(long offset, int count)
    {
        var bytes = new byte[count];
        for (var index = 0; index < count; index++)
        {
            bytes[index] = (byte)((offset + index) % 251);
        }

        return bytes;
    }
}
