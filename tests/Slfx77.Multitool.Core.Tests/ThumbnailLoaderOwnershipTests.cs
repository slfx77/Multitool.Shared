using System.Collections.Concurrent;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises the production loader's worker, decoder and source retirement boundary.</summary>
public sealed class ThumbnailLoaderOwnershipTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>Disposal drains active decoding, then decoder cleanup, before source release; reentry observes one boundary.</summary>
    [Fact]
    public async Task DisposalWaitsForWorkerAndDecoderBeforeReleasingInput()
    {
        using var dispatcher = new DispatcherQueue();
        using var releaseWorker = new ManualResetEventSlim();
        var workerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellationReentry = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var decoderReentry = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDecoder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releases = new ConcurrentQueue<string>();
        ThumbnailLoader<int>? loader = null;
        var decoder = new ThumbnailOwnershipTestResource(async () =>
        {
            releases.Enqueue("decoder started");
            decoderReentry.TrySetResult(loader!.DisposeAsync().AsTask());
            await releaseDecoder.Task.ConfigureAwait(false);
            releases.Enqueue("decoder completed");
        });
        var input = new ThumbnailOwnershipTestResource(() =>
        {
            releases.Enqueue("input");
            return ValueTask.CompletedTask;
        });
        loader = new ThumbnailLoader<int>(dispatcher, 64, 1, decoderOwner: decoder, inputOwner: input);
        loader.BeginSession((_, _, token) =>
        {
            using var registration =
                token.Register(() => cancellationReentry.TrySetResult(loader.DisposeAsync().AsTask()));
            workerEntered.TrySetResult();
            // The decoder deliberately finishes its own input access after cancellation has been requested.
            if (!releaseWorker.Wait(WaitLimit, CancellationToken.None))
                throw new TimeoutException("The test decoder was not released.");
            releases.Enqueue("worker completed");
            return null;
        }, TestContext.Current.CancellationToken);
        loader.Request(Item());
        try
        {
            await workerEntered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            var disposal = loader.DisposeAsync().AsTask();
            Assert.Same(disposal,
                await cancellationReentry.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
            Assert.Same(disposal, loader.DisposeAsync().AsTask());
            Assert.False(disposal.IsCompleted);
            Assert.Equal(0, decoder.Calls);
            Assert.Equal(0, input.Calls);

            releaseWorker.Set();
            Assert.Same(disposal,
                await decoderReentry.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
            Assert.False(disposal.IsCompleted);
            Assert.Equal(1, decoder.Calls);
            Assert.Equal(0, input.Calls);
            Assert.Equal(["worker completed", "decoder started"], releases.ToArray());

            releaseDecoder.TrySetResult();
            await disposal.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            loader.Dispose();
            Assert.Same(disposal, loader.DisposeAsync().AsTask());
            Assert.Equal(1, decoder.Calls);
            Assert.Equal(1, input.Calls);
            Assert.Equal(["worker completed", "decoder started", "decoder completed", "input"], releases.ToArray());
        }
        finally
        {
            releaseWorker.Set();
            releaseDecoder.TrySetResult();
            await loader.DisposeAsync().AsTask().WaitAsync(WaitLimit, CancellationToken.None);
        }
    }

    /// <summary>Session clearing drains workers without transferring the loader's decoder or source ownership.</summary>
    [Fact]
    public async Task ClearingAndReplacingSessionsRetainsOwnersUntilFinalDisposal()
    {
        using var dispatcher = new DispatcherQueue();
        var decoder = new ThumbnailOwnershipTestResource();
        var input = new ThumbnailOwnershipTestResource();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, decoderOwner: decoder, inputOwner: input);
        for (var session = 0; session < 2; session++)
        {
            loader.BeginSession((_, _, _) => null, TestContext.Current.CancellationToken);
            loader.Request(Item());
            await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
            await loader.ClearSessionAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            Assert.Equal(0, decoder.Calls);
            Assert.Equal(0, input.Calls);
        }

        await loader.DisposeAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(1, input.Calls);
        Assert.Throws<ObjectDisposedException>(() =>
            loader.BeginSession((_, _, _) => null, TestContext.Current.CancellationToken));
    }

    /// <summary>Both owner callbacks can observe asynchronous retirement, while synchronous reentry fails without deadlocking.</summary>
    [Fact]
    public async Task OwnerCallbacksRejectSynchronousDisposalAndObserveSameAsyncTask()
    {
        using var dispatcher = new DispatcherQueue();
        ThumbnailLoader<int>? loader = null;
        Task? decoderRetirement = null;
        Task? inputRetirement = null;
        Exception? decoderSynchronousError = null;
        Exception? inputSynchronousError = null;
        var decoder = new ThumbnailOwnershipTestResource(() =>
        {
            decoderRetirement = loader!.DisposeAsync().AsTask();
            decoderSynchronousError = Record.Exception(() => loader.Dispose());
            return ValueTask.CompletedTask;
        });
        var input = new ThumbnailOwnershipTestResource(() =>
        {
            inputRetirement = loader!.DisposeAsync().AsTask();
            inputSynchronousError = Record.Exception(() => loader.Dispose());
            return ValueTask.CompletedTask;
        });
        loader = new ThumbnailLoader<int>(dispatcher, 64, 1, decoderOwner: decoder, inputOwner: input);

        // A bounded caller task lets a broken synchronous reentry guard fail the test instead of blocking its thread.
        var invocation = Task.Run(() => loader.DisposeAsync().AsTask(), CancellationToken.None);
        await invocation.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        var retirement = loader.DisposeAsync().AsTask();
        Assert.Same(retirement, decoderRetirement);
        Assert.Same(retirement, inputRetirement);
        Assert.IsType<InvalidOperationException>(decoderSynchronousError);
        Assert.IsType<InvalidOperationException>(inputSynchronousError);
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(1, input.Calls);
        loader.Dispose();
    }

    /// <summary>Every constructor validation runs before ownership transfer, including rejecting aliased owners.</summary>
    /// <param name="invalidArgument">The constructor argument whose rejection is exercised.</param>
    [Theory]
    [InlineData("dispatcher")]
    [InlineData("extent")]
    [InlineData("scale")]
    [InlineData("entries")]
    [InlineData("bytes")]
    [InlineData("aliased owners")]
    public async Task InvalidConstructionLeavesOwnersWithCaller(string invalidArgument)
    {
        using var dispatcher = new DispatcherQueue();
        var decoder = new ThumbnailOwnershipTestResource();
        var input = new ThumbnailOwnershipTestResource();
        Assert.ThrowsAny<ArgumentException>(() => new ThumbnailLoader<int>(
            invalidArgument == "dispatcher" ? null! : dispatcher,
            invalidArgument == "extent" ? 0 : 64,
            invalidArgument == "scale" ? double.NaN : 1,
            invalidArgument == "entries" ? 0 : 10,
            invalidArgument == "bytes" ? 0 : 1024,
            decoder,
            invalidArgument == "aliased owners" ? decoder : input));
        Assert.Equal(0, decoder.Calls);
        Assert.Equal(0, input.Calls);

        await decoder.DisposeAsync();
        await input.DisposeAsync();
        Assert.Equal(1, decoder.Calls);
        Assert.Equal(1, input.Calls);
    }

    /// <summary>A failed worker drain cannot release its decoder or source, and repeated disposal retains the failure.</summary>
    /// <remarks>Decoder self-disposal is intentionally unsupported and exercises the actual worker's failure boundary.</remarks>
    [Fact]
    public async Task FailedWorkerDrainRetainsBothOwnersAndDoesNotRetry()
    {
        using var dispatcher = new DispatcherQueue();
        var decoder = new ThumbnailOwnershipTestResource();
        var input = new ThumbnailOwnershipTestResource();
        var failedDrain = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, decoderOwner: decoder, inputOwner: input);
        loader.BeginSession((_, _, _) =>
        {
            failedDrain.TrySetResult(loader.ClearSessionAsync().AsTask());
            return null;
        }, TestContext.Current.CancellationToken);
        loader.Request(Item());

        var drain = await failedDrain.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            drain.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
        var disposal = loader.DisposeAsync().AsTask();
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            disposal.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
        Assert.Same(loader, failure.Data["Slfx77.Multitool.Thumbnail.RetirementOwner"]);
        Assert.Same(disposal, loader.DisposeAsync().AsTask());
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => loader.DisposeAsync().AsTask()));
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => loader.Dispose()));
        Assert.Equal(0, decoder.Calls);
        Assert.Equal(0, input.Calls);
    }

    /// <summary>Failed decoder release keeps input owned; retries remain observable and never release dependent input early.</summary>
    [Fact]
    public async Task FailedDecoderRetirementRetainsInputAndOriginalFailure()
    {
        using var dispatcher = new DispatcherQueue();
        var expected = new InvalidOperationException("Decoder retirement failed.");
        var decoder = new ThumbnailOwnershipTestResource(() => ValueTask.FromException(expected));
        var input = new ThumbnailOwnershipTestResource();
        var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, decoderOwner: decoder, inputOwner: input);

        var disposal = loader.DisposeAsync().AsTask();
        Assert.Same(expected,
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                disposal.WaitAsync(WaitLimit, TestContext.Current.CancellationToken)));
        Assert.Same(loader, expected.Data["Slfx77.Multitool.Thumbnail.RetirementOwner"]);
        var retry = loader.DisposeAsync().AsTask();
        Assert.NotSame(disposal, retry);
        Assert.Same(expected,
            await Assert.ThrowsAsync<InvalidOperationException>(() => retry));
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => loader.Dispose()));
        Assert.Equal(3, decoder.Calls);
        Assert.Equal(0, input.Calls);
    }

    /// <summary>A recovered release resumes in dependency order without replaying already successful cleanup.</summary>
    /// <param name="failDecoder">Whether the first failure occurs at the decoder or the final input lease.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OwnerReleaseCanRetryWithoutReopeningAdmission(bool failDecoder)
    {
        using var dispatcher = new DispatcherQueue();
        var releases = new List<string>();
        var failed = false;
        var retryEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRetry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ThumbnailLoader<int>? loader = null;
        Task? reentry = null;

        // Fail the selected dependency once, then hold its retry so overlapping calls can be observed.
        async ValueTask ReleaseAsync(string name, bool fail)
        {
            releases.Add(name);
            if (!fail) return;
            if (!failed)
            {
                failed = true;
                throw new IOException("Transient release failure.");
            }

            reentry = RequestDisposal(loader!);
            retryEntered.TrySetResult();
            await releaseRetry.Task.ConfigureAwait(false);
        }

        var decoder = new ThumbnailOwnershipTestResource(() => ReleaseAsync("decoder", failDecoder));
        var input = new ThumbnailOwnershipTestResource(() => ReleaseAsync("input", !failDecoder));
        loader = new ThumbnailLoader<int>(dispatcher, 64, 1, decoderOwner: decoder, inputOwner: input);
        loader.BeginSession((_, _, _) => null, TestContext.Current.CancellationToken);
        var original = RequestDisposal(loader);
        await Assert.ThrowsAsync<IOException>(() => original.WaitAsync(WaitLimit, TestContext.Current.CancellationToken));
        Assert.Equal(failDecoder ? ["decoder"] : ["decoder", "input"], releases);
        Assert.Throws<ObjectDisposedException>(() => loader.BeginSession((_, _, _) => null, CancellationToken.None));

        var retry = RequestDisposal(loader);
        try
        {
            await retryEntered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            Assert.NotSame(original, retry);
            Assert.Same(retry, reentry);
            Assert.Same(retry, RequestDisposal(loader));
            Assert.False(retry.IsCompleted);
        }
        finally
        {
            releaseRetry.TrySetResult();
            await retry.WaitAsync(WaitLimit, CancellationToken.None);
        }

        Assert.Same(retry, RequestDisposal(loader));
        Assert.Equal(failDecoder ? ["decoder", "decoder", "input"] : ["decoder", "input", "input"], releases);
        Assert.Equal(failDecoder ? 2 : 1, decoder.Calls);
        Assert.Equal(failDecoder ? 1 : 2, input.Calls);
    }

    /// <summary>Consumes one newly returned value task while preserving the underlying attempt identity for assertions.</summary>
    /// <param name="loader">The owner being asked to start, join or retry retirement.</param>
    /// <returns>The shared task for this particular retirement attempt.</returns>
    private static Task RequestDisposal(ThumbnailLoader<int> loader) => loader.DisposeAsync().AsTask();

    /// <summary>Creates one realized request without adding an unrelated image decoder to the lifecycle tests.</summary>
    /// <returns>A tile whose negative result still traverses the production worker and dispatcher.</returns>
    private static ThumbnailCacheTestItem Item()
    {
        return new ThumbnailCacheTestItem { Reference = 1, DisplayName = "input", IsRealized = true };
    }
}
