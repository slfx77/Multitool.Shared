using System.Text;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents;

/// <summary>Exercises bounded original-byte access, complete identities and asynchronous source ownership.</summary>
public sealed class AssetContentReaderTests
{
    /// <summary>
    ///     Constructor rejection retains the caller's lease; a successful reader opens only the exact occurrence and
    ///     seeks a virtual multi-gigabyte input.
    /// </summary>
    [Fact]
    public async Task LazyExactOccurrenceReadDoesNotMaterializeInterveningBytes()
    {
        const long length = 6L * 1024 * 1024 * 1024;
        var reference = new AssetReference("large", "same.bin", "original-record:19");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(length, ByteAt, true, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var lease = session.AcquireCurrent()!;
        Assert.Throws<ArgumentException>(() =>
            new AssetContentReader(lease, new AssetReference("foreign", "same.bin"), length));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AssetContentReader(lease, reference, -1));
        Assert.Empty(source.Streams);
        await using var reader = new AssetContentReader(lease, reference, length);
        Assert.Equal(lease.Snapshot.CancellationToken, reader.SourceCancellation);
        Assert.Same(reference, reader.Reference);
        Assert.Empty((await reader.ReadAsync(length, 8, TestContext.Current.CancellationToken)).Bytes.ToArray());
        Assert.Empty(source.Streams);

        var page = await reader.ReadAsync(length - 3, 17, TestContext.Current.CancellationToken);
        Assert.Equal(length - 3, page.Offset);
        Assert.Equal(length, page.TotalLength);
        Assert.Equal(new[] { ByteAt(length - 3), ByteAt(length - 2), ByteAt(length - 1) }, page.Bytes.ToArray());
        Assert.Same(reference, Assert.Single(source.OpenedReferences));
        Assert.Equal(3, Assert.Single(source.Streams).BytesRead);
        Assert.Equal(0, source.Disposals);
        await session.DisposeAsync();
        Assert.Equal(0, source.Disposals);
        await reader.DisposeAsync();
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>
    ///     Forward-only positioning uses bounded short reads, reuses forward progress and reopens only for backward
    ///     movement.
    /// </summary>
    [Fact]
    public async Task ForwardOnlyReplayKeepsOwnedPagesAndBoundedRequests()
    {
        const long length = 200_000;
        var reference = new AssetReference("forward", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(length, ByteAt, false, token) { MaximumReturned = 1024 });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, length);
        var retained = await reader.ReadAsync(130_000, 5, TestContext.Current.CancellationToken);
        var original = retained.Bytes.ToArray();
        var first = Assert.Single(source.Streams);
        Assert.Equal(130_005, first.BytesRead);
        await reader.ReadAsync(130_010, 4, TestContext.Current.CancellationToken);
        Assert.Equal(130_014, first.BytesRead);
        Assert.Single(source.Streams);
        var earlier = await reader.ReadAsync(17, 2, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { ByteAt(17), ByteAt(18) }, earlier.Bytes.ToArray());
        Assert.Equal(2, source.Streams.Count);
        Assert.Equal(1, first.Disposals);
        Assert.Equal(19, source.Streams[1].BytesRead);
        Assert.All(source.Streams,
            stream => Assert.InRange(stream.MaximumRequested, 1, AssetContentReader.MaximumReadBytes));
        Assert.Equal(original, retained.Bytes.ToArray());
    }

    /// <summary>
    ///     Search copies a queued mutable pattern and finds the first overlapping match spanning the 64 KiB read
    ///     boundary.
    /// </summary>
    [Fact]
    public async Task QueuedSearchCopiesPatternAndPreservesCrossBufferOverlap()
    {
        var bytes = new byte[65_560];
        Encoding.ASCII.GetBytes("ABABABACABABAC").CopyTo(bytes, 65_530);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reference = new AssetReference("search", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(bytes.Length, position => bytes[(int)position], true, token)
                { ReadGate = gate.Task });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, bytes.Length);
        var initial = reader.ReadAsync(0, 1, TestContext.Current.CancellationToken);
        try
        {
            await Assert.Single(source.Streams).ReadStarted.Task
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var pattern = Encoding.ASCII.GetBytes("ABABAC");
            var search = reader.FindAsync(pattern, 0, TestContext.Current.CancellationToken);
            pattern.AsSpan().Fill((byte)'Z');
            gate.TrySetResult();
            await initial;
            Assert.Equal(65_532L, await search);
            Assert.Equal(65_538L,
                await reader.FindAsync(Encoding.ASCII.GetBytes("ABABAC"), 65_533,
                    TestContext.Current.CancellationToken));
            Assert.Null(await reader.FindAsync(pattern, 0, TestContext.Current.CancellationToken));
            Assert.InRange(Assert.Single(source.Streams).MaximumRequested, 1, AssetContentReader.MaximumReadBytes);
        }
        finally
        {
            gate.TrySetResult();
        }
    }

    /// <summary>
    ///     Replacement cancels queued work immediately but reader disposal waits for an admitted decoder-like read before
    ///     retiring its stream and source lease.
    /// </summary>
    [Fact]
    public async Task ReplacementAndDisposalDrainHeldReadBeforeReleasingSource()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reference = new AssetReference("retired", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteAt, false, token)
                { ReadGate = gate.Task, DrainGateAfterCancellation = true });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, 32);
        var pending = reader.ReadAsync(0, 1, TestContext.Current.CancellationToken);
        try
        {
            var stream = Assert.Single(source.Streams);
            await stream.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var queued = reader.ReadAsync(4, 1, TestContext.Current.CancellationToken);
            await session.ReplaceAsync(new TestAssetSource("replacement"), TestContext.Current.CancellationToken);
            Assert.True(reader.SourceCancellation.IsCancellationRequested);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
            var retirement = reader.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            Assert.False(pending.IsCompleted);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            gate.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            await retirement;
            Assert.Equal(1, stream.Disposals);
            Assert.False(stream.DisposedDuringRead);
            Assert.Equal(1, source.Disposals);
            Assert.True(reader.SourceCancellation.IsCancellationRequested);
        }
        finally
        {
            gate.TrySetResult();
        }
    }

    /// <summary>A canceled read invalidates the mutable cursor and the next caller receives a fresh independent stream.</summary>
    [Fact]
    public async Task IndividualCancellationReopensCursorWithoutRetiringReader()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var opens = 0;
        var reference = new AssetReference("cancel-call", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteAt, false, token)
                { ReadGate = ++opens == 1 ? gate.Task : null, DrainGateAfterCancellation = true });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, 32);
        using var call = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var pending = reader.ReadAsync(0, 1, call.Token);
        try
        {
            await Assert.Single(source.Streams).ReadStarted.Task
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await call.CancelAsync();
            gate.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            var result = await reader.ReadAsync(7, 2, TestContext.Current.CancellationToken);
            Assert.Equal(new[] { ByteAt(7), ByteAt(8) }, result.Bytes.ToArray());
            Assert.Equal(2, source.Streams.Count);
            Assert.Equal(1, source.Streams[0].Disposals);
            Assert.False(reader.SourceCancellation.IsCancellationRequested);
            Assert.Equal(0, source.Disposals);
        }
        finally
        {
            gate.TrySetResult();
        }
    }

    /// <summary>Canceling a completed call cannot cancel the opening token retained by the cached source stream.</summary>
    [Fact]
    public async Task LateSuccessfulCallCancellationDoesNotPoisonCachedStream()
    {
        var reference = new AssetReference("late-cancel", "payload");
        var source = new AssetContentReadTestSource(reference,
            token => new AssetContentReadTestStream(32, ByteAt, false, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, 32);
        using var call = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await reader.ReadAsync(0, 2, call.Token);
        await call.CancelAsync();
        var next = await reader.ReadAsync(2, 2, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { ByteAt(2), ByteAt(3) }, next.Bytes.ToArray());
        Assert.Equal(4, Assert.Single(source.Streams).BytesRead);
        Assert.Equal(0, source.Streams[0].Disposals);
    }

    /// <summary>A failed stream retirement retains the source lease, rejects new work and permits explicit cleanup retry.</summary>
    [Fact]
    public async Task FailedStreamDisposalRetainsLeaseUntilRetrySucceeds()
    {
        var reference = new AssetReference("cleanup", "payload");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteAt, true, token) { DisposalFailures = 1 });
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, 32);
        await reader.ReadAsync(0, 1, TestContext.Current.CancellationToken);
        await session.DisposeAsync();
        await Assert.ThrowsAsync<IOException>(() => reader.DisposeAsync().AsTask());
        Assert.Equal(0, source.Disposals);
        Assert.Equal(1, Assert.Single(source.Streams).Disposals);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            reader.ReadAsync(0, 1, TestContext.Current.CancellationToken));
        await reader.DisposeAsync();
        Assert.Equal(1, source.Disposals);
        Assert.Equal(2, source.Streams[0].Disposals);
        await reader.DisposeAsync();
        Assert.Equal(2, source.Streams[0].Disposals);
        Assert.True(reader.SourceCancellation.IsCancellationRequested);
    }

    /// <summary>Premature EOF is a failure, invalid requests never open payloads, and caller-owned page input is copied.</summary>
    [Fact]
    public async Task InvalidBoundsAndPrematureEndCannotProducePartialSuccess()
    {
        var reference = new AssetReference("short", "payload");
        var source =
            new AssetContentReadTestSource(reference, token => new AssetContentReadTestStream(3, ByteAt, true, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        await using var reader = new AssetContentReader(session.AcquireCurrent()!, reference, 8);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            reader.ReadAsync(-1, 1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            reader.ReadAsync(9, 1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            reader.ReadAsync(0, AssetContentReader.MaximumReadBytes + 1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            reader.FindAsync(ReadOnlyMemory<byte>.Empty, 0, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            reader.FindAsync(new byte[AssetContentReader.MaximumPatternBytes + 1], 0,
                TestContext.Current.CancellationToken));
        Assert.Empty(source.Streams);
        await Assert.ThrowsAsync<IOException>(() => reader.ReadAsync(0, 8, TestContext.Current.CancellationToken));
        var recovered = await reader.ReadAsync(0, 3, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { ByteAt(0), ByteAt(1), ByteAt(2) }, recovered.Bytes.ToArray());
        Assert.Equal(2, source.Streams.Count);
        Assert.Equal(1, source.Streams[0].Disposals);
        byte[] input = [1, 2];
        var owned = new AssetContentPage(1, 4, input);
        input[0] = 9;
        Assert.Equal(new byte[] { 1, 2 }, owned.Bytes.ToArray());
    }

    /// <summary>
    ///     An exact nested opener retains the existing dependency graph without opening the root source or losing
    ///     occurrence identity.
    /// </summary>
    [Fact]
    public async Task ExactOpenerReadsNestedOccurrenceUnderExistingInputLease()
    {
        var rootReference = new AssetReference("outer", "same.bin", "root:2");
        var rootSource = new AssetContentReadTestSource(rootReference,
            token => new AssetContentReadTestStream(32, _ => 255, true, token));
        var reference = new AssetReference("nested", "same.bin", "outer:2/child:19");
        var nestedSource = new AssetContentReadTestSource(reference,
            token => new AssetContentReadTestStream(32, ByteAt, true, token));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(rootSource, TestContext.Current.CancellationToken);
        var browserLease = session.AcquireCurrent()!;
        var sourceCancellation = browserLease.Snapshot.CancellationToken;
        await using var owner = new MediaInputOwner(nestedSource, browserLease);
        await using var reader = new AssetContentReader(token => nestedSource.OpenReadAsync(reference, token),
            owner.AcquireLease(), reference, 32, sourceCancellation);
        await owner.DisposeAsync();
        Assert.Empty(rootSource.Streams);
        Assert.Empty(nestedSource.Streams);
        Assert.Equal(sourceCancellation, reader.SourceCancellation);
        Assert.Same(reference, reader.Reference);

        var page = await reader.ReadAsync(17, 3, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { ByteAt(17), ByteAt(18), ByteAt(19) }, page.Bytes.ToArray());
        Assert.Same(reference, Assert.Single(nestedSource.OpenedReferences));
        Assert.Equal(3, Assert.Single(nestedSource.Streams).BytesRead);
        Assert.Empty(rootSource.OpenedReferences);
        await session.DisposeAsync();
        Assert.Equal(0, nestedSource.Disposals);
        Assert.Equal(0, rootSource.Disposals);
        await RetireAttemptAsync(reader);
        Assert.Equal(1, nestedSource.Streams[0].Disposals);
        Assert.Equal(1, nestedSource.Disposals);
        Assert.Equal(1, rootSource.Disposals);
    }

    /// <summary>
    ///     Captured source cancellation rejects queued reads while retirement drains an admitted read before releasing
    ///     its existing lease.
    /// </summary>
    [Fact]
    public async Task ExactOpenerSourceCancellationDrainsReadBeforeInputRetirement()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reference = new AssetReference("nested", "same.bin", "outer:2/child:20");
        var source = new AssetContentReadTestSource(reference, token =>
            new AssetContentReadTestStream(32, ByteAt, false, token)
                { ReadGate = gate.Task, DrainGateAfterCancellation = true });
        using var sourceCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var owner = new MediaInputOwner(source);
        await using var reader = new AssetContentReader(token => source.OpenReadAsync(reference, token),
            owner.AcquireLease(), reference, 32, sourceCancellation.Token);
        await owner.DisposeAsync();
        var pending = reader.ReadAsync(0, 1, TestContext.Current.CancellationToken);
        try
        {
            var stream = Assert.Single(source.Streams);
            await stream.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var queued = reader.ReadAsync(4, 1, TestContext.Current.CancellationToken);
            await sourceCancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
            var retirement = RetireAttemptAsync(reader);
            Assert.False(retirement.IsCompleted);
            Assert.False(pending.IsCompleted);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            gate.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            await retirement.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(1, stream.Disposals);
            Assert.False(stream.DisposedDuringRead);
            Assert.Equal(1, source.Disposals);
            Assert.True(reader.SourceCancellation.IsCancellationRequested);
        }
        finally
        {
            gate.TrySetResult();
        }
    }

    /// <summary>
    ///     Invalid exact-opener construction neither opens the input nor takes ownership of the caller's dependency
    ///     lease.
    /// </summary>
    [Fact]
    public async Task ExactOpenerConstructorRejectionLeavesLeaseWithCaller()
    {
        var reference = new AssetReference("nested", "same.bin", "outer:2/child:21");
        var source = new AssetContentReadTestSource(reference,
            token => new AssetContentReadTestStream(32, ByteAt, true, token));
        await using var owner = new MediaInputOwner(source);
        await using var lease = owner.AcquireLease();
        await owner.DisposeAsync();
        Func<CancellationToken, ValueTask<Stream>> openRead = token => source.OpenReadAsync(reference, token);
        var sourceToken = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => new AssetContentReader(null!, lease, reference, 32, sourceToken));
        Assert.Throws<ArgumentNullException>(() => new AssetContentReader(openRead, null!, reference, 32, sourceToken));
        Assert.Throws<ArgumentNullException>(() => new AssetContentReader(openRead, lease, null!, 32, sourceToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AssetContentReader(openRead, lease, reference, -1, sourceToken));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(sourceToken);
        await canceled.CancelAsync();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            new AssetContentReader(openRead, lease, reference, 32, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Empty(source.Streams);
        Assert.Equal(0, source.Disposals);
        await lease.DisposeAsync();
        Assert.Equal(1, source.Disposals);
    }

    /// <summary>
    ///     Failed final dependency retirement preserves the original error and retries that same lease without re-closing
    ///     its drained stream.
    /// </summary>
    [Fact]
    public async Task FailedExactOpenerLeaseRetirementRemainsRetryable()
    {
        var reference = new AssetReference("nested", "same.bin", "outer:2/child:22");
        var source = new AssetContentReadTestSource(reference,
            token => new AssetContentReadTestStream(32, ByteAt, true, token)) { DisposalFailures = 1 };
        await using var owner = new MediaInputOwner(source);
        await using var reader = new AssetContentReader(token => source.OpenReadAsync(reference, token),
            owner.AcquireLease(), reference, 32, TestContext.Current.CancellationToken);
        await owner.DisposeAsync();
        await reader.ReadAsync(0, 1, TestContext.Current.CancellationToken);
        var failedRetirement = RetireAttemptAsync(reader);
        Assert.Same(source.DisposalFailure, await Assert.ThrowsAsync<IOException>(() => failedRetirement));
        Assert.Equal(1, source.Disposals);
        Assert.Equal(1, Assert.Single(source.Streams).Disposals);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            reader.ReadAsync(0, 1, TestContext.Current.CancellationToken));

        var retry = RetireAttemptAsync(reader);
        Assert.NotSame(failedRetirement, retry);
        await retry;
        Assert.True(failedRetirement.IsFaulted);
        Assert.Same(source.DisposalFailure, await Assert.ThrowsAsync<IOException>(() => failedRetirement));
        Assert.Equal(2, source.Disposals);
        Assert.Equal(1, source.Streams[0].Disposals);
        await RetireAttemptAsync(reader);
        Assert.Equal(2, source.Disposals);
        Assert.Equal(1, source.Streams[0].Disposals);
    }

    /// <summary>Consumes the fresh value task from one explicit reader retirement attempt exactly once.</summary>
    /// <param name="reader">The same retained reader whose active, failed or completed retirement is being observed.</param>
    /// <returns>The task for this attempt, preserving any original failure for assertions after a later retry.</returns>
    private static Task RetireAttemptAsync(AssetContentReader reader)
    {
        return reader.DisposeAsync().AsTask();
    }

    /// <summary>Generates a deterministic byte using the full original offset without allocating an input.</summary>
    /// <param name="offset">The original virtual offset.</param>
    /// <returns>A repeating non-power-of-two byte sequence.</returns>
    private static byte ByteAt(long offset)
    {
        return (byte)(offset % 251);
    }
}
