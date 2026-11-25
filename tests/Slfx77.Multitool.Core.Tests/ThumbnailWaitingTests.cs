using System.Globalization;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises a tile's waiting mark and the loader's waiting count through the actual worker and tile.</summary>
public sealed class ThumbnailWaitingTests
{
    private const string FailureMarker = "";
    private const string WaitingLine = "Thumbnail waiting to be drawn.";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>A requested tile shows the waiting marker and help text until its artwork is published.</summary>
    [Fact]
    public async Task RequestedTileWaitsUntilItsArtworkIsPublished()
    {
        using var dispatcher = new DispatcherQueue();
        using var release = new ManualResetEventSlim();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) =>
        {
            started.TrySetResult();
            if (!release.Wait(WaitLimit, token))
            {
                throw new TimeoutException("The test never released the decode.");
            }

            return Image();
        }, TestContext.Current.CancellationToken);
        var item = Item(1);
        var changed = new List<string?>();
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        loader.Request(item);

        Assert.True(item.IsWaiting);
        Assert.Equal(item.WaitingGlyph, item.PlaceholderGlyph);
        Assert.NotEqual(item.NoArtworkGlyph, item.PlaceholderGlyph);
        Assert.Equal(string.Join(Environment.NewLine, "1", "thumbnail", WaitingLine), item.PresentationMetadata);
        Assert.Contains(nameof(ThumbnailTile.IsWaiting), changed);
        Assert.Contains(nameof(ThumbnailTile.PlaceholderGlyph), changed);
        Assert.Contains(nameof(ThumbnailTile.PresentationMetadata), changed);
        await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.Equal(1, loader.WaitingCount);

        changed.Clear();
        release.Set();
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(item.Thumbnail);
        Assert.False(item.IsWaiting);
        Assert.Equal(string.Join(Environment.NewLine, "1", "thumbnail"), item.PresentationMetadata);
        Assert.Contains(nameof(ThumbnailTile.IsWaiting), changed);
        Assert.True(SpinWait.SpinUntil(() => loader.WaitingCount == 0, WaitLimit));
    }

    /// <summary>A failure and a decline each end the wait and show their own markers, never the waiting marker.</summary>
    [Fact]
    public async Task FailureAndDeclineEndTheWaitWithTheirOwnMarkers()
    {
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((reference, _, _) => reference == 1
            ? null
            : ThumbnailContent.Declined(DocumentText.Raw("Declined.")), TestContext.Current.CancellationToken);
        var failed = Item(1);
        var declined = Item(2);

        loader.Request(failed);
        loader.Request(declined);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);

        Assert.False(failed.IsWaiting);
        Assert.Equal(FailureMarker, failed.PlaceholderGlyph);
        Assert.DoesNotContain(WaitingLine, failed.PresentationMetadata, StringComparison.Ordinal);
        Assert.False(declined.IsWaiting);
        Assert.True(declined.IsDeclined);
        Assert.Equal(declined.DeclinedGlyph, declined.PlaceholderGlyph);
        Assert.DoesNotContain(WaitingLine, declined.PresentationMetadata, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Recycling and a reset end their tiles' waits at once, and clearing the source ends the wait of a tile whose
    ///     decode it canceled, without queuing a publication.
    /// </summary>
    [Fact]
    public async Task RecyclingResetAndSourceRetirementEndTheWait()
    {
        using var dispatcher = new DispatcherQueue();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) => BlockUntilCanceled(started, token),
            TestContext.Current.CancellationToken);
        var running = Item(1);
        var recycled = Item(2);
        var reset = Item(3);
        loader.Request(running);
        await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        loader.Request(recycled);
        loader.Request(reset);
        Assert.True(recycled.IsWaiting);
        Assert.True(reset.IsWaiting);
        Assert.Equal(3, loader.WaitingCount);

        recycled.IsRealized = false;
        reset.Reset();

        Assert.False(recycled.IsWaiting);
        Assert.False(reset.IsWaiting);
        Assert.Equal(reset.NoArtworkGlyph, reset.PlaceholderGlyph);
        Assert.True(running.IsWaiting);

        await loader.ClearSessionAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.True(running.IsRealized);
        Assert.False(running.IsWaiting);
        Assert.Equal(running.NoArtworkGlyph, running.PlaceholderGlyph);
        Assert.Equal(string.Join(Environment.NewLine, "1", "thumbnail"), running.PresentationMetadata);
        Assert.Equal(0, loader.WaitingCount);
        Assert.Equal(0, dispatcher.Enqueued);
    }

    /// <summary>A new source ends the old source's wait; requesting the tile again waits for the new source's answer.</summary>
    [Fact]
    public async Task NewSourceEndsTheOldWaitAndTheNextRequestWaitsForItsOwnAnswer()
    {
        using var dispatcher = new DispatcherQueue();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) => BlockUntilCanceled(started, token),
            TestContext.Current.CancellationToken);
        var item = Item(1);
        loader.Request(item);
        await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        loader.BeginContentSession((_, _, _) => Image(), TestContext.Current.CancellationToken);

        Assert.False(item.IsWaiting);
        loader.Request(item);
        Assert.True(item.IsWaiting);
        await dispatcher.DispatchNextAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(item.Thumbnail);
        Assert.False(item.IsWaiting);
        Assert.Equal(1, dispatcher.Enqueued);
    }

    /// <summary>A request a full queue evicts ends its tile's wait at the next request; the count excludes it.</summary>
    [Fact]
    public async Task EvictedRequestEndsItsTilesWait()
    {
        using var dispatcher = new DispatcherQueue();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        loader.BeginContentSession((_, _, token) => BlockUntilCanceled(started, token),
            TestContext.Current.CancellationToken);
        var running = Item(0);
        loader.Request(running);
        await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        // The session's queue holds 512 waiting requests; the 513th queued here evicts one of them.
        var queued = Enumerable.Range(1, 513).Select(Item).ToArray();

        foreach (var item in queued)
        {
            loader.Request(item);
        }

        Assert.True(running.IsWaiting);
        Assert.Equal(512, queued.Count(item => item.IsWaiting));
        Assert.Equal(513, loader.WaitingCount);
        var evicted = Assert.Single(queued, item => !item.IsWaiting);
        Assert.Equal(evicted.NoArtworkGlyph, evicted.PlaceholderGlyph);

        await loader.ClearSessionAsync().AsTask().WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(queued, item => item.IsWaiting);
        Assert.Equal(0, dispatcher.Enqueued);
    }

    /// <summary>Holds the worker inside one decode until its source retires.</summary>
    /// <param name="started">Completed when the decode begins.</param>
    /// <param name="token">The decode's own token, linked to its source's retirement.</param>
    /// <returns>Never; the decode ends by cancellation.</returns>
    private static ThumbnailContent BlockUntilCanceled(TaskCompletionSource started, CancellationToken token)
    {
        started.TrySetResult();
        token.WaitHandle.WaitOne(WaitLimit);
        token.ThrowIfCancellationRequested();
        throw new TimeoutException("The blocked decode was not canceled.");
    }

    /// <summary>Creates a one-pixel owned RGBA thumbnail.</summary>
    /// <returns>A thumbnail with artwork.</returns>
    private static ThumbnailContent Image()
    {
        return new ThumbnailContent(new DecodedImage(1, 1, new byte[4]));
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
