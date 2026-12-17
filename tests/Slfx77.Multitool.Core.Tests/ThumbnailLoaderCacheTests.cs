using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises exact loader cache and worker ownership with only the native presentation boundary substituted.</summary>
public sealed class ThumbnailLoaderCacheTests
{
    /// <summary>Positive, negative and diagnostic entries report real charges, hits and least-recent evictions.</summary>
    [Fact]
    public async Task StatisticsAndTrimmingUseRealPositiveNegativeAndDiagnosticEntries()
    {
        using var dispatcher = new DispatcherQueue();
        var diagnostic = new ThumbnailContent(null, [DocumentText.Raw("Unavailable companion")]);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1,
            10, diagnostic.EstimatedCacheBytes + 9);
        var decoded = 0;
        loader.BeginContentSession((reference, _, _) =>
        {
            Interlocked.Increment(ref decoded);
            return reference switch { 1 => Image(2), 2 => null, _ => diagnostic };
        }, TestContext.Current.CancellationToken);

        var first = await RequestAsync(loader, dispatcher, 1);
        var image = first.Thumbnail;
        await RequestAsync(loader, dispatcher, 2);
        var third = await RequestAsync(loader, dispatcher, 3);
        Assert.Same(diagnostic.Diagnostics[0], Assert.Single(third.Diagnostics));
        await RequestAsync(loader, dispatcher, 1);
        await RequestAsync(loader, dispatcher, 2);
        await RequestAsync(loader, dispatcher, 3);
        Assert.Equal(new CacheStatistics(3, diagnostic.EstimatedCacheBytes + 9, 3, 3, 0), loader.CacheStatistics);
        Assert.Equal(3, decoded);

        var submitted = dispatcher.Enqueued;
        loader.Request(first);
        Assert.Equal(submitted, dispatcher.Enqueued);
        Assert.Equal(9,
            await Task.Run(() => loader.TrimCacheToBytes(diagnostic.EstimatedCacheBytes),
                TestContext.Current.CancellationToken));
        Assert.Equal(new CacheStatistics(1, diagnostic.EstimatedCacheBytes, 3, 3, 2), loader.CacheStatistics);
        Assert.Equal(submitted, dispatcher.Enqueued);
        Assert.Same(image, first.Thumbnail);
        Assert.Equal(3, decoded);
        Assert.Equal(0, loader.TrimCacheToBytes(long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => loader.TrimCacheToBytes(-1));
    }

    /// <summary>The original three-argument call retains 1,024 negative entries and evicts the oldest.</summary>
    [Fact]
    public async Task ExistingConstructorPreservesDefaultEntryBudget()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginSession((_, _, _) => null, TestContext.Current.CancellationToken);
        for (var reference = 0; reference <= 1024; reference++)
        {
            await RequestAsync(loader, dispatcher, reference);
        }

        Assert.Equal(new CacheStatistics(1024, 1024, 0, 1025, 1), loader.CacheStatistics);
        await RequestAsync(loader, dispatcher, 1024);
        Assert.Equal(1, loader.CacheStatistics.Hits);
        await RequestAsync(loader, dispatcher, 0);
        Assert.Equal(new CacheStatistics(1024, 1024, 1, 1026, 2), loader.CacheStatistics);
    }

    /// <summary>Both configured bounds still limit retained negative entries.</summary>
    /// <param name="maximumEntries">The source cache's entry limit.</param>
    /// <param name="maximumBytes">The source cache's byte limit.</param>
    [Theory]
    [InlineData(1, 32)]
    [InlineData(10, 1)]
    public async Task ConfiguredEntryAndByteBudgetsAreEnforced(int maximumEntries, long maximumBytes)
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, maximumEntries, maximumBytes);
        loader.BeginContentSession((_, _, _) => null, TestContext.Current.CancellationToken);
        await RequestAsync(loader, dispatcher, 1);
        await RequestAsync(loader, dispatcher, 2);
        Assert.Equal(new CacheStatistics(1, 1, 0, 2, 1), loader.CacheStatistics);
    }

    /// <summary>Both configured bounds limit retained artwork as they limit negative entries.</summary>
    /// <param name="maximumEntries">The source cache's entry limit.</param>
    /// <param name="maximumBytes">The source cache's byte limit.</param>
    [Theory]
    [InlineData(1, 32)]
    [InlineData(10, 7)]
    public async Task ConfiguredEntryAndByteBudgetsLimitRetainedArtwork(int maximumEntries, long maximumBytes)
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, maximumEntries, maximumBytes);
        loader.BeginContentSession((_, _, _) => Image(1), TestContext.Current.CancellationToken);
        await RequestAsync(loader, dispatcher, 1);
        await RequestAsync(loader, dispatcher, 2);
        Assert.Equal(new CacheStatistics(1, 4, 0, 2, 1), loader.CacheStatistics);
    }

    /// <summary>Invalid limits fail at construction before any source worker starts.</summary>
    /// <param name="maximumEntries">The supplied entry limit, invalid in some cases.</param>
    /// <param name="maximumBytes">The supplied byte limit, invalid in the remaining cases.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void ConfiguredLimitsMustBePositive(int maximumEntries, long maximumBytes)
    {
        using var dispatcher = new DispatcherQueue();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ThumbnailLoader<int>(dispatcher, 64, 1, maximumEntries, maximumBytes));
    }

    /// <summary>Pressure returns actual removed bytes while concurrent production remains active and can refill afterward.</summary>
    [Fact]
    public async Task AnyThreadTrimDoesNotCancelDispatchOrClearRealizedArtwork()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var diagnostic = new ThumbnailContent(null, [DocumentText.Raw("Unavailable companion")]);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, token) =>
        {
            if (reference == 2)
            {
                entered.TrySetResult(token);
                if (!release.Wait(TimeSpan.FromSeconds(10), token))
                {
                    throw new TimeoutException("Test decoder was not released.");
                }
            }

            return reference == 1 ? Image(2) : diagnostic;
        }, TestContext.Current.CancellationToken);
        var first = await RequestAsync(loader, dispatcher, 1);
        var bitmap = first.Thumbnail;
        await RequestAsync(loader, dispatcher, 3);
        loader.Request(Item(2));
        try
        {
            var token = await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var submitted = dispatcher.Enqueued;
            Assert.Equal(diagnostic.EstimatedCacheBytes + 8,
                await Task.Run(() => loader.TrimCacheToBytes(0), TestContext.Current.CancellationToken));
            Assert.Equal(new CacheStatistics(0, 0, 0, 3, 2), loader.CacheStatistics);
            Assert.False(token.IsCancellationRequested);
            Assert.Equal(submitted, dispatcher.Enqueued);
            Assert.Same(bitmap, first.Thumbnail);
        }
        finally
        {
            release.Set();
        }

        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new CacheStatistics(1, diagnostic.EstimatedCacheBytes, 0, 3, 2), loader.CacheStatistics);
    }

    /// <summary>A detached but blocked worker keeps its real payload visible and trimmable until its drain succeeds.</summary>
    [Fact]
    public async Task DetachedDrainRemainsObservableAndSuccessfulDisposalRetainsCounters()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var diagnostic = new ThumbnailContent(null, [DocumentText.Raw("Unavailable companion")]);
        var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, _) =>
        {
            if (reference == 2)
            {
                entered.TrySetResult();
                // Source cancellation must leave this callback blocked until the test explicitly releases it.
                if (!release.Wait(TimeSpan.FromSeconds(10), CancellationToken.None))
                {
                    throw new TimeoutException("Test decoder was not released.");
                }
            }

            return diagnostic;
        }, TestContext.Current.CancellationToken);
        await RequestAsync(loader, dispatcher, 1);
        await RequestAsync(loader, dispatcher, 1);
        loader.Request(Item(2));
        Task? clear = null;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            clear = loader.ClearSessionAsync().AsTask();
            Assert.False(clear.IsCompleted);
            Assert.Equal(new CacheStatistics(1, diagnostic.EstimatedCacheBytes, 1, 2, 0),
                await Task.Run(() => loader.CacheStatistics, TestContext.Current.CancellationToken));
            Assert.Equal(diagnostic.EstimatedCacheBytes,
                await Task.Run(() => loader.TrimCacheToBytes(0), TestContext.Current.CancellationToken));
            Assert.False(clear.IsCompleted);
            Assert.Equal(new CacheStatistics(0, 0, 1, 2, 1), loader.CacheStatistics);
        }
        finally
        {
            release.Set();
            // Cleanup must finish even when the test's cancellation caused the assertion path to exit.
            if (clear is not null)
            {
                await clear.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
            }

            await loader.DisposeAsync();
        }

        Assert.Equal(new CacheStatistics(0, 0, 1, 2, 1), loader.CacheStatistics);
        Assert.Equal(0, await Task.Run(() => loader.TrimCacheToBytes(0), TestContext.Current.CancellationToken));
        await loader.DisposeAsync();
        Assert.Equal(new CacheStatistics(0, 0, 1, 2, 1), loader.CacheStatistics);
    }

    /// <summary>Replacing a source preserves lifetime counters and rejects queued artwork from the retired generation.</summary>
    [Fact]
    public async Task ReplacementDoesNotResetCountersOrPublishStaleArtwork()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, _) => Image(2), TestContext.Current.CancellationToken);
        var item = Item(1);
        loader.Request(item);
        await dispatcher.WaitForPendingAsync(TestContext.Current.CancellationToken);
        loader.BeginContentSession((_, _, _) => Image(1), TestContext.Current.CancellationToken);
        Assert.Equal(new CacheStatistics(0, 0, 0, 1, 1), loader.CacheStatistics);
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.Null(item.Thumbnail);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(item.Thumbnail);
        Assert.Equal(1d, item.ThumbnailWidth);
        Assert.Equal(new CacheStatistics(1, 4, 0, 2, 1), loader.CacheStatistics);
        await loader.DisposeAsync();
        Assert.Equal(new CacheStatistics(0, 0, 0, 2, 2), loader.CacheStatistics);
    }

    /// <summary>The self-disposal guard leaves failed retirement observable and does not silently retry it.</summary>
    /// <remarks>
    ///     Calling lifecycle methods inside a decoder is deliberately unsupported; this fault exercises the retained
    ///     failure boundary.
    /// </remarks>
    [Fact]
    public async Task FailedDrainRemainsObservableAndDoesNotBecomeSuccessfulOnRetry()
    {
        using var dispatcher = new DispatcherQueue();
        var failure = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var diagnostic = new ThumbnailContent(null, [DocumentText.Raw("Unavailable companion")]);
        var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, _) =>
        {
            if (reference == 2)
            {
                failure.TrySetResult(loader.ClearSessionAsync().AsTask());
            }

            return diagnostic;
        }, TestContext.Current.CancellationToken);
        await RequestAsync(loader, dispatcher, 1);
        loader.Request(Item(2));
        var retirement = await failure.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => retirement);
        Assert.Equal(new CacheStatistics(1, diagnostic.EstimatedCacheBytes, 0, 2, 0), loader.CacheStatistics);
        Assert.Equal(diagnostic.EstimatedCacheBytes,
            await Task.Run(() => loader.TrimCacheToBytes(0), TestContext.Current.CancellationToken));
        Assert.Equal(new CacheStatistics(0, 0, 0, 2, 1), loader.CacheStatistics);
        await Assert.ThrowsAsync<InvalidOperationException>(() => loader.DisposeAsync().AsTask());
        Assert.Equal(new CacheStatistics(0, 0, 0, 2, 1), loader.CacheStatistics);
    }

    /// <summary>Final scalar diagnostics do not retain a successfully retired decoder or its private source payload.</summary>
    [Fact]
    public async Task SuccessfulRetirementDoesNotKeepTheSourceAliveThroughStatistics()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var source = InstallCollectibleSource(loader);
        await RequestAsync(loader, dispatcher, 1);
        await loader.ClearSessionAsync();
        for (var attempt = 0; attempt < 3 && source.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.False(source.IsAlive);
        Assert.Equal(new CacheStatistics(0, 0, 0, 1, 1), loader.CacheStatistics);
        GC.KeepAlive(loader);
    }

    /// <summary>Installs a method-group decoder without extending its strong local lifetime into the collection assertion.</summary>
    /// <param name="loader">The production loader that temporarily owns the source decoder.</param>
    /// <returns>A weak observation of the application-owned decoder.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference InstallCollectibleSource(ThumbnailLoader<int> loader)
    {
        var source = new ThumbnailCacheTestDecoder();
        loader.BeginContentSession(source.Decode, TestContext.Current.CancellationToken);
        return new WeakReference(source);
    }

    /// <summary>Creates a tightly packed owned RGBA payload whose size is predictable for cache accounting.</summary>
    /// <param name="width">The number of pixels in the single-row image.</param>
    /// <returns>A thumbnail with exactly four bytes per pixel and no diagnostic surcharge.</returns>
    private static ThumbnailContent Image(int width)
    {
        return new ThumbnailContent(new DecodedImage(width, 1, new byte[width * 4]));
    }

    /// <summary>Creates a fresh realized tile for an exact source occurrence.</summary>
    /// <param name="reference">The test decoder's source identity.</param>
    /// <returns>A visible tile with no pending request or existing bitmap.</returns>
    private static ThumbnailCacheTestItem Item(int reference)
    {
        return new ThumbnailCacheTestItem
        {
            Reference = reference, DisplayName = reference.ToString(CultureInfo.InvariantCulture),
            IsRealized = true
        };
    }

    /// <summary>Requests one fresh tile and waits for the real worker to queue its presentation callback.</summary>
    /// <param name="loader">The production loader being exercised.</param>
    /// <param name="dispatcher">The explicitly drained test presentation queue.</param>
    /// <param name="reference">The exact source occurrence.</param>
    /// <returns>The tile after its decoded result or negative marker has been published.</returns>
    private static async Task<ThumbnailCacheTestItem> RequestAsync(ThumbnailLoader<int> loader,
        DispatcherQueue dispatcher, int reference)
    {
        var item = Item(reference);
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        return item;
    }
}
