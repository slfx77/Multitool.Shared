using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ThumbnailCacheLimitFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Pins offscreen disposal: successful source pixels never enter the session cache, recycled unsaved thumbnails
///     regenerate, and saved thumbnails can still be read from disk without decoding again.
/// </summary>
/// <remarks>
///     The producer below behaves as every application producer does: open storage per request, read, otherwise
///     decode and store, and draw when storage returns null or refuses.
/// </remarks>
public sealed class ThumbnailSourcePixelRetentionTests
{
    /// <summary>The cache's part count, stated independently of the production constant.</summary>
    private const int DiskCacheShards = 16;

    /// <summary>
    ///     With the cache Off, a realized tile reuses its bitmap but every recycled thumbnail decodes again, even when
    ///     the same reference would fit in the source cache.
    /// </summary>
    /// <remarks>Near miss: even a one-entry positive cache would serve the repeated reference without decoding.</remarks>
    [Fact]
    public async Task OffRegeneratesRecycledTilesWithoutRetainingSourcePixels()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        Assert.True(owner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token).Succeeded);
        var producer = new StoringProducer(owner);
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, 2, 1024);
        loader.BeginContentSession(producer.Decode, Token);

        foreach (var reference in new[] { 1, 1, 2, 1 })
        {
            var item = await RequestAsync(loader, dispatcher, reference);
            var bitmap = item.Thumbnail;
            var submitted = dispatcher.Enqueued;
            loader.Request(item);
            Assert.Equal(submitted, dispatcher.Enqueued);
            Assert.Same(bitmap, item.Thumbnail);
            Recycle(item);
        }

        Assert.Equal(4, producer.Decodes);
        Assert.Equal(0, producer.Stored);
        Assert.Equal(4, producer.StoreOutcomes.Count(outcome => outcome == ThumbnailStoreOutcome.Off));
        Assert.Equal(new CacheStatistics(0, 0, 0, 4, 0), loader.CacheStatistics);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
    }

    /// <summary>A full cache retains its saved entries; recycled unsaved tiles regenerate while saved tiles reuse disk.</summary>
    /// <remarks>
    ///     The quota (1,024 + 16 x 400 bytes, 16 entries) holds one 8 x 8 entry per shard, so references 1 to 16 take
    ///     one key in each shard (0 to 15) and fill every part; references 17 to 56 then all meet a full part.
    ///     Near miss: the former eviction would replace the first saved set while references 17 to 56 are drawn.
    /// </remarks>
    [Fact]
    public async Task FullCacheKeepsSavedEntriesAndRegeneratesUnsavedTiles()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        ThumbnailDiskCache.ApplyLimit(folder.Root, 1024 + 16 * 400, 16, null, Token);
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var producer = new StoringProducer(owner, keyOf: reference => reference <= DiskCacheShards
            ? KeysInShard(reference - 1, 1, "retention-full")[0]
            : ThumbnailCacheTestDirectory.Key("retention-late-" + reference.ToString(CultureInfo.InvariantCulture)));
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, 2, 1024);
        loader.BeginContentSession(producer.Decode, Token);

        for (var reference = 1; reference <= DiskCacheShards; reference++)
        {
            Recycle(await RequestAsync(loader, dispatcher, reference));
        }

        var saved = Directory.GetFiles(folder.Root, "*.thumb", SearchOption.AllDirectories).Order().ToArray();
        Assert.Equal(DiskCacheShards, saved.Length);
        Assert.Equal(DiskCacheShards, producer.Stored);
        for (var reference = DiskCacheShards + 1; reference <= DiskCacheShards + 40; reference++)
        {
            Recycle(await RequestAsync(loader, dispatcher, reference));
        }

        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(1, producer.DiskHits);
        Assert.Equal(DiskCacheShards + 40, producer.Decodes);
        Recycle(await RequestAsync(loader, dispatcher, DiskCacheShards + 40));

        Assert.Equal(saved, Directory.GetFiles(folder.Root, "*.thumb", SearchOption.AllDirectories).Order().ToArray());
        Assert.Equal(DiskCacheShards, producer.Stored);
        Assert.Equal(41, producer.StoreOutcomes.Count(outcome => outcome == ThumbnailStoreOutcome.Full));
        Assert.Equal(DiskCacheShards + 41, producer.Decodes);
        Assert.Equal(DiskCacheShards + 41, producer.StoreOutcomes.Count);
        Assert.Equal(new CacheStatistics(0, 0, 0, DiskCacheShards + 42, 0), loader.CacheStatistics);
    }

    /// <summary>
    ///     Offscreen pixels are collectible with the source still open, and source retirement releases its remaining
    ///     cache.
    /// </summary>
    /// <remarks>Near miss: a positive source cache would keep these buffers alive until source retirement or eviction.</remarks>
    [Fact]
    public async Task OffscreenReleasesSourcePixelsBeforeSourceRetirement()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        Assert.True(owner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token).Succeeded);
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, 8, 1024);
        var pixels = InstallObservedSource(loader, owner);
        for (var reference = 1; reference <= 3; reference++)
        {
            Recycle(await RequestAsync(loader, dispatcher, reference));
        }

        Assert.Equal(3, pixels.Count);
        Assert.Equal(0, loader.CacheStatistics.Count);
        Assert.Equal(0, loader.CacheStatistics.Bytes);
        // A no-image request runs after the last image worker has returned, without retiring the source.
        await RequestAsync(loader, dispatcher, 0, false);
        for (var attempt = 0; attempt < 3 && pixels.Any(buffer => buffer.IsAlive); attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.All(pixels, buffer => Assert.False(buffer.IsAlive));
        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(4, pixels.Count);
        Assert.Equal(1, loader.CacheStatistics.Count);
        await loader.ClearSessionAsync();
        Assert.Equal(0, loader.CacheStatistics.Count);
        Assert.Equal(0, loader.CacheStatistics.Bytes);
        GC.KeepAlive(loader);
    }

    /// <summary>
    ///     Clear and Off from another owner preserve a realized bitmap but cannot leave pixels to serve after recycling.
    ///     Turning storage back on permits a new save and a later disk hit in the same source session.
    /// </summary>
    [Fact]
    public async Task DiskActionsAffectRecycledTilesWithoutClearingRealizedArtwork()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        var producer = new StoringProducer(owner);
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, 8, 1024);
        loader.BeginContentSession(producer.Decode, Token);
        var item = await RequestAsync(loader, dispatcher, 1);
        var bitmap = item.Thumbnail;
        Assert.Equal(1, producer.Stored);

        var otherOwner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        Assert.True(otherOwner.Clear(null, Token).Succeeded);
        Assert.True(otherOwner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token).Succeeded);
        var submitted = dispatcher.Enqueued;
        loader.Request(item);
        Assert.Equal(submitted, dispatcher.Enqueued);
        Assert.Same(bitmap, item.Thumbnail);
        Recycle(item);
        item.IsRealized = true;
        loader.Request(item);
        await dispatcher.DispatchNextAsync(Token);

        Assert.NotNull(item.Thumbnail);
        Assert.Equal(2, producer.Decodes);
        Assert.Equal(0, producer.DiskHits);
        Assert.Equal(new[] { ThumbnailStoreOutcome.Stored, ThumbnailStoreOutcome.Off }, producer.StoreOutcomes);
        Assert.Equal(0, loader.CacheStatistics.Count);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));

        Assert.True(otherOwner.ApplyLimit(ThumbnailCacheLimit.Default, null, Token).Succeeded);
        Recycle(item);
        Recycle(await RequestAsync(loader, dispatcher, 1));
        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(3, producer.Decodes);
        Assert.Equal(2, producer.Stored);
        Assert.Equal(1, producer.DiskHits);
        Assert.Equal(new CacheStatistics(0, 0, 0, 4, 0), loader.CacheStatistics);
    }

    /// <summary>Installs a producer whose pixel buffers are observed weakly, outside the test's strong locals.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> InstallObservedSource(ThumbnailLoader<int> loader,
        ApplicationThumbnailCache owner)
    {
        var observed = new List<WeakReference>();
        var producer = new StoringProducer(owner, pixels =>
        {
            lock (observed)
            {
                observed.Add(new WeakReference(pixels));
            }
        });
        // Reference zero supplies a no-image worker fence without closing the session or allocating another image.
        loader.BeginContentSession((reference, cellPixels, token) =>
            reference == 0 ? null : producer.Decode(reference, cellPixels, token), Token);
        return observed;
    }

    /// <summary>Requests one fresh realized tile and dispatches its publication.</summary>
    private static async Task<ThumbnailCacheTestItem> RequestAsync(ThumbnailLoader<int> loader,
        DispatcherQueue dispatcher, int reference, bool expectArtwork = true)
    {
        var item = new ThumbnailCacheTestItem
        {
            Reference = reference, DisplayName = reference.ToString(CultureInfo.InvariantCulture), IsRealized = true
        };
        loader.Request(item);
        await dispatcher.DispatchNextAsync(Token);
        if (expectArtwork)
        {
            Assert.NotNull(item.Thumbnail);
        }
        else
        {
            Assert.Null(item.Thumbnail);
        }

        return item;
    }

    /// <summary>Exercises the same realization transition that the gallery uses when a tile scrolls offscreen.</summary>
    private static void Recycle(ThumbnailCacheTestItem item)
    {
        item.IsRealized = false;
        Assert.Null(item.Thumbnail);
        Assert.Empty(item.Diagnostics);
    }

    /// <summary>A producer shaped like the applications': open per request, read, else decode and store.</summary>
    /// <param name="owner">The application cache owner.</param>
    /// <param name="decoded">Observes each freshly decoded pixel buffer; may be null.</param>
    /// <param name="keyOf">Maps a reference to its key; null keys reference N as "retention-N".</param>
    private sealed class StoringProducer(
        ApplicationThumbnailCache owner,
        Action<byte[]>? decoded = null,
        Func<int, ThumbnailCacheKey>? keyOf = null)
    {
        private readonly List<ThumbnailStoreOutcome> _outcomes = [];
        private int _decodes;
        private int _diskHits;
        private int _stored;

        /// <summary>Source decodes performed.</summary>
        public int Decodes => Volatile.Read(ref _decodes);

        /// <summary>Saved thumbnails read without decoding their source again.</summary>
        public int DiskHits => Volatile.Read(ref _diskHits);

        /// <summary>Thumbnails saved.</summary>
        public int Stored => Volatile.Read(ref _stored);

        /// <summary>Every store outcome; Off when storage returned null.</summary>
        public IReadOnlyList<ThumbnailStoreOutcome> StoreOutcomes
        {
            get
            {
                lock (_outcomes)
                {
                    return _outcomes.ToArray();
                }
            }
        }

        /// <summary>Reads, else decodes one 8 x 8 thumbnail and tries to save it.</summary>
        public ThumbnailContent Decode(int reference, int cellPixels, CancellationToken cancellationToken)
        {
            var key = keyOf?.Invoke(reference)
                      ?? ThumbnailCacheTestDirectory.Key(
                          "retention-" + reference.ToString(CultureInfo.InvariantCulture));
            var cache = owner.TryOpen(cancellationToken);
            if (cache?.TryRead(key, cancellationToken) is { } hit)
            {
                Interlocked.Increment(ref _diskHits);
                return new ThumbnailContent(hit);
            }

            Interlocked.Increment(ref _decodes);
            var pixels = new byte[8 * 8 * 4];
            pixels.AsSpan().Fill(unchecked((byte)reference));
            decoded?.Invoke(pixels);
            var image = new DecodedImage(8, 8, pixels);
            var outcome = cache?.Store(key, image, cancellationToken) ?? ThumbnailStoreOutcome.Off;
            if (outcome == ThumbnailStoreOutcome.Stored)
            {
                Interlocked.Increment(ref _stored);
            }

            lock (_outcomes)
            {
                _outcomes.Add(outcome);
            }

            return new ThumbnailContent(image);
        }
    }
}
