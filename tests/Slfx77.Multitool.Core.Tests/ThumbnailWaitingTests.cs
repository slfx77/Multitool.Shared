using System.Globalization;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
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

    /// <summary>A window's application catalog keeps its own captions and resolves shared waiting help in place.</summary>
    /// <param name="pseudo">Whether to exercise expanded display strings.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WaitingTileUsesFoundationTextWithAnApplicationCatalog(bool pseudo)
    {
        var culture = CultureInfo.GetCultureInfo("fr-CA");
        var resources = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string> { ["Asset.Caption"] = "Asset" },
            ["fr"] = new Dictionary<string, string> { ["Asset.Caption"] = "Objet" }
        };
        var application = new StringCatalog(resources, culture, pseudo);
        var shared = SharedStrings.Create(culture, pseudo);
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        loader.BeginContentSession((_, _, token) => BlockUntilCanceled(started, token),
            TestContext.Current.CancellationToken);
        var tile = Item(1);
        tile.RefreshMetadata(application);
        loader.Request(tile);
        await started.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.True(tile.IsWaiting);
        var expected = shared.GetString("Thumbnail.Waiting");
        Assert.Contains(WaitingLine, expected, StringComparison.Ordinal);
        Assert.EndsWith(expected, tile.PresentationMetadata, StringComparison.Ordinal);
        Assert.Contains("Objet", application.GetString("Asset.Caption"), StringComparison.Ordinal);
        Assert.Equal(shared.Format("Models.Thumbnail.IdleUnavailable", "Idle01"),
            application.Format("Models.Thumbnail.IdleUnavailable", "Idle01"));

        var overrides = new Dictionary<string, IReadOnlyDictionary<string, string>>(resources)
        {
            ["fr"] = new Dictionary<string, string> { ["Thumbnail.Waiting"] = "En attente" }
        };
        var localized = new StringCatalog(overrides, culture, pseudo);
        tile.RefreshMetadata(localized);
        Assert.Contains("En attente", tile.PresentationMetadata, StringComparison.Ordinal);
        Assert.Equal(shared.GetString("Unknown.Asset.Key"), localized.GetString("Unknown.Asset.Key"));
    }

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

    /// <summary>Replacement can serve the current tile while it drains an old producer that is still reading.</summary>
    [Fact]
    public async Task AwaitedOldProductionCannotPublishToAReusedTile()
    {
        using var dispatcher = new DispatcherQueue();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var testToken = TestContext.Current.CancellationToken;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        var opening = loader.BeginContentSessionAsync(async (_, _, token) =>
        {
            using var cancellation = token.Register(() => canceled.TrySetResult());
            entered.SetResult();
            await release.Task.WaitAsync(testToken);
            return Image();
        }, testToken);
        Assert.True(opening.IsCompletedSuccessfully);
        await opening;

        var item = Item(1);
        Task replacement;
        try
        {
            loader.Request(item);
            await entered.Task.WaitAsync(WaitLimit, testToken);
            replacement = loader.BeginContentSessionAsync((_, _, _) => ValueTask.FromResult<ThumbnailContent?>(Image()),
                testToken).AsTask();
            await canceled.Task.WaitAsync(WaitLimit, testToken);
            Assert.False(replacement.IsCompleted);
            Assert.False(item.IsWaiting);
            loader.Request(item);
            await dispatcher.DispatchNextAsync(testToken).WaitAsync(WaitLimit, testToken);
            Assert.NotNull(item.Thumbnail);
            Assert.False(item.IsWaiting);
        }
        finally
        {
            release.TrySetResult();
        }

        await replacement.WaitAsync(WaitLimit, testToken);
        Assert.Equal(1, dispatcher.Enqueued);
    }

    /// <summary>Picture work finishes while scene and media each hold their worker, and clearing drains both.</summary>
    [Fact]
    public async Task IndependentWorkersKeepPicturesResponsiveAndDrainTheSameSource()
    {
        using var dispatcher = new DispatcherQueue();
        var testToken = TestContext.Current.CancellationToken;
        var sceneEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediaEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sceneRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediaRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sceneReturned = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scene = Item(1);
        var media = Item(2);
        var picture = Item(3);
        var sourceToken = CancellationToken.None;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        await loader.BeginContentSessionAsync(async (reference, _, token) =>
        {
            if (reference == 1)
            {
                sourceToken = token;
                sceneEntered.SetResult();
                await sceneRelease.Task.WaitAsync(testToken);
                sceneReturned.SetResult();
            }
            else if (reference == 2)
            {
                mediaEntered.SetResult();
                await mediaRelease.Task.WaitAsync(testToken);
            }

            return Image();
        }, static reference => reference switch
        {
            1 => ThumbnailWorkClass.Scene,
            2 => ThumbnailWorkClass.Media,
            _ => ThumbnailWorkClass.Picture
        }, testToken);

        Task drained;
        try
        {
            loader.Request(scene);
            loader.Request(media);
            await Task.WhenAll(sceneEntered.Task, mediaEntered.Task).WaitAsync(WaitLimit, testToken);
            Assert.Equal(2, loader.WaitingCount);
            loader.Request(picture);
            await dispatcher.DispatchNextAsync(testToken).WaitAsync(WaitLimit, testToken);
            Assert.NotNull(picture.Thumbnail);
            Assert.Null(scene.Thumbnail);
            Assert.Null(media.Thumbnail);

            drained = loader.ClearSessionAsync().AsTask();
            Assert.True(sourceToken.IsCancellationRequested);
            Assert.False(drained.IsCompleted);
            sceneRelease.SetResult();
            await sceneReturned.Task.WaitAsync(WaitLimit, testToken);
            Assert.False(drained.IsCompleted);
        }
        finally
        {
            sceneRelease.TrySetResult();
            mediaRelease.TrySetResult();
        }

        await drained.WaitAsync(WaitLimit, testToken);
        Assert.Equal(1, dispatcher.Enqueued);
        Assert.Equal(0, loader.WaitingCount);
    }

    /// <summary>A picture miss waits on Media while another picture publishes, or is dropped when the source retires.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PictureMissContinuesOnMediaWithoutBlockingPictures(bool retireSource)
    {
        using var dispatcher = new DispatcherQueue();
        var testToken = TestContext.Current.CancellationToken;
        var mediaEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseMedia = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pictureEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var media = Item(1);
        var pictureMiss = Item(2);
        var picture = Item(3);
        var fallbackCalls = 0;
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1);
        await loader.BeginContentSessionAsync(async (reference, _, _) =>
        {
            if (reference == media.Reference)
            {
                mediaEntered.SetResult();
                await releaseMedia.Task.WaitAsync(testToken);
            }

            if (reference == pictureMiss.Reference)
            {
                pictureEntered.SetResult();
                return null;
            }

            return Image();
        }, static reference => reference == 1 ? ThumbnailWorkClass.Media : ThumbnailWorkClass.Picture,
        (reference, _, _) =>
        {
            Assert.Equal(pictureMiss.Reference, reference);
            Interlocked.Increment(ref fallbackCalls);
            return ValueTask.FromResult<ThumbnailContent?>(Image());
        }, testToken);

        try
        {
            loader.Request(media);
            await mediaEntered.Task.WaitAsync(WaitLimit, testToken);
            loader.Request(pictureMiss);
            await pictureEntered.Task.WaitAsync(WaitLimit, testToken);
            loader.Request(picture);
            await dispatcher.DispatchNextAsync(testToken).WaitAsync(WaitLimit, testToken);
            Assert.NotNull(picture.Thumbnail);
            Assert.Null(pictureMiss.Thumbnail);
            Assert.Equal(0, Volatile.Read(ref fallbackCalls));

            if (retireSource)
            {
                var clear = loader.ClearSessionAsync().AsTask();
                Assert.False(clear.IsCompleted);
                releaseMedia.SetResult();
                await clear.WaitAsync(WaitLimit, testToken);
                Assert.Equal(0, fallbackCalls);
                Assert.Null(pictureMiss.Thumbnail);
                return;
            }

            releaseMedia.SetResult();
            await dispatcher.DispatchNextAsync(testToken).WaitAsync(WaitLimit, testToken);
            await dispatcher.DispatchNextAsync(testToken).WaitAsync(WaitLimit, testToken);
            Assert.NotNull(media.Thumbnail);
            Assert.NotNull(pictureMiss.Thumbnail);
            Assert.Equal(1, fallbackCalls);
        }
        finally
        {
            releaseMedia.TrySetResult();
        }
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
