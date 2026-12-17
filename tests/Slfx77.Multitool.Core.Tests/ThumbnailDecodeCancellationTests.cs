using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises each decode's own cancellation through the actual worker, cache and tile lifecycle.</summary>
public sealed class ThumbnailDecodeCancellationTests
{
    private const string FailureMarker = "";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Recycling a tile cancels only its running decode: a queued tile recycled before its turn never decodes, a
    ///     queued sibling then decodes with a live token, and the canceled decode publishes no marker and caches nothing.
    /// </summary>
    [Fact]
    public async Task RecyclingCancelsOnlyItsOwnRunningDecode()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var tokens = new ConcurrentDictionary<int, CancellationToken>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, token) =>
        {
            tokens[reference] = token;
            if (reference != 1)
            {
                return Image(1);
            }

            entered.TrySetResult();
            // Observes only its own token; the fixture never releases this decode.
            if (!release.Wait(WaitLimit, token))
            {
                throw new TimeoutException("The recycled decode was not canceled.");
            }

            return Image(1);
        }, TestContext.Current.CancellationToken);
        var recycled = Item(1);
        var sibling = Item(2);
        var skipped = Item(3);
        loader.Request(recycled);
        await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        loader.Request(sibling);
        loader.Request(skipped);
        skipped.IsRealized = false;
        Assert.False(tokens[1].IsCancellationRequested);

        recycled.IsRealized = false;

        Assert.True(tokens[1].IsCancellationRequested);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(sibling.Thumbnail);
        Assert.False(tokens[2].IsCancellationRequested);
        Assert.False(tokens.ContainsKey(3));
        Assert.Null(recycled.Thumbnail);
        Assert.Equal(recycled.NoArtworkGlyph, recycled.PlaceholderGlyph);
        Assert.Equal(1, dispatcher.Enqueued);
        // Only the sibling's artwork is cached: the canceled decode left nothing behind.
        Assert.Equal(new CacheStatistics(1, 4, 0, 2, 0), loader.CacheStatistics);
    }

    /// <summary>Retiring the source still cancels a running decode whose tile stays realized, and nothing is cached.</summary>
    [Fact]
    public async Task SessionRetirementStillCancelsTheRunningDecode()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) =>
        {
            started.TrySetResult(token);
            if (!release.Wait(WaitLimit, token))
            {
                throw new TimeoutException("The retired decode was not canceled.");
            }

            return Image(1);
        }, TestContext.Current.CancellationToken);
        var item = Item(1);
        loader.Request(item);
        var token = await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        await loader.ClearSessionAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.True(token.IsCancellationRequested);
        Assert.True(item.IsRealized);
        Assert.Null(item.Thumbnail);
        Assert.NotEqual(FailureMarker, item.PlaceholderGlyph);
        Assert.Equal(0, dispatcher.Enqueued);
        Assert.Equal(new CacheStatistics(0, 0, 0, 1, 0), loader.CacheStatistics);
    }

    /// <summary>
    ///     A decoder that ignores its token keeps the worker until it returns, and its result is then discarded: nothing
    ///     is published or cached, so the tile decodes again when it is realized again. Only that second result is cached.
    /// </summary>
    [Fact]
    public async Task IgnoredTokenCostsTheWholeDecodeAndItsResult()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var decodes = 0;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, _) =>
        {
            if (Interlocked.Increment(ref decodes) > 1)
            {
                return Image(2);
            }

            entered.TrySetResult();
            // An uncooperative decoder: it never looks at its token.
            if (!release.Wait(WaitLimit, CancellationToken.None))
            {
                throw new TimeoutException("The fixture did not release the decode.");
            }

            return Image(2);
        }, TestContext.Current.CancellationToken);
        var item = Item(1);
        loader.Request(item);
        await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        item.IsRealized = false;
        release.Set();
        item.IsRealized = true;
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(item.Thumbnail);
        Assert.Equal(2, Volatile.Read(ref decodes));
        Assert.Equal(1, dispatcher.Enqueued);
        Assert.Equal(new CacheStatistics(1, 8, 0, 2, 0), loader.CacheStatistics);
    }

    /// <summary>
    ///     A tile realized again while its canceled decode is still winding down cannot claim itself, so the worker
    ///     queues it again and it still receives its artwork.
    /// </summary>
    [Fact]
    public async Task TileRealizedAgainDuringItsCanceledDecodeIsQueuedAgain()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var decodes = 0;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) =>
        {
            if (Interlocked.Increment(ref decodes) > 1)
            {
                return Image(1);
            }

            entered.TrySetResult();
            // Holds its claim after cancellation until the fixture releases it, then reports the cancellation.
            if (!release.Wait(WaitLimit, CancellationToken.None))
            {
                throw new TimeoutException("The fixture did not release the decode.");
            }

            token.ThrowIfCancellationRequested();
            return Image(1);
        }, TestContext.Current.CancellationToken);
        var item = Item(1);
        loader.Request(item);
        await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        item.IsRealized = false;
        item.IsRealized = true;
        loader.Request(item);
        Assert.Equal(1, Volatile.Read(ref decodes));
        release.Set();
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(item.Thumbnail);
        Assert.Equal(2, Volatile.Read(ref decodes));
        Assert.Equal(1, dispatcher.Enqueued);
        Assert.Equal(new CacheStatistics(1, 4, 0, 2, 0), loader.CacheStatistics);
    }

    /// <summary>Resetting a tile cancels its superseded running decode; that result is discarded and a fresh decode publishes.</summary>
    [Fact]
    public async Task ResetCancelsTheSupersededDecode()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var decodes = 0;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) =>
        {
            if (Interlocked.Increment(ref decodes) > 1)
            {
                return Image(1);
            }

            started.TrySetResult(token);
            if (!release.Wait(WaitLimit, CancellationToken.None))
            {
                throw new TimeoutException("The fixture did not release the decode.");
            }

            return Image(3);
        }, TestContext.Current.CancellationToken);
        var item = Item(1);
        loader.Request(item);
        var token = await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        item.Reset();

        Assert.True(token.IsCancellationRequested);
        release.Set();
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(item.Thumbnail);
        Assert.Equal(1d, item.ThumbnailWidth);
        Assert.Equal(2, Volatile.Read(ref decodes));
        // The superseded three-pixel result was discarded; the one-pixel result that was published is the one kept.
        Assert.Equal(new CacheStatistics(1, 4, 0, 2, 0), loader.CacheStatistics);
    }

    /// <summary>
    ///     A decoder's throwing cancellation callback never escapes recycling on the presentation thread; the worker
    ///     reports it as a decoder fault, nothing is published, and the tile is served when it is requested again.
    /// </summary>
    [Fact]
    public async Task ThrowingCancellationCallbackStaysOffThePresentationThread()
    {
        using var dispatcher = new DispatcherQueue();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var decodes = 0;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) =>
        {
            if (Interlocked.Increment(ref decodes) > 1)
            {
                return Image(1);
            }

            using var registration = token.Register(static () =>
                throw new InvalidOperationException("Synthetic faulty cancellation callback."));
            entered.TrySetResult();
            if (!token.WaitHandle.WaitOne(WaitLimit))
            {
                throw new TimeoutException("The decode was not canceled.");
            }

            token.ThrowIfCancellationRequested();
            return Image(1);
        }, TestContext.Current.CancellationToken);
        var item = Item(1);
        var later = Item(2);
        loader.Request(item);
        await entered.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Null(Record.Exception(() => { item.IsRealized = false; }));
        // The worker handles the faulted request before it reaches this later tile.
        loader.Request(later);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(later.Thumbnail);
        Assert.Null(item.Thumbnail);
        Assert.NotEqual(FailureMarker, item.PlaceholderGlyph);

        item.IsRealized = true;
        loader.Request(item);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(item.Thumbnail);
        Assert.Equal(3, Volatile.Read(ref decodes));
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
            Reference = reference, DisplayName = reference.ToString(CultureInfo.InvariantCulture), IsRealized = true
        };
    }
}
