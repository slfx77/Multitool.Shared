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
///     Pins artwork retention in memory: a successful thumbnail stays in its source's session cache within the
///     loader's entry and byte limits, so a recycled tile shows its picture again without a decode and without disk.
///     The producer runs again only for a reference the limits evicted or could never hold, and after the source is
///     replaced or cleared.
/// </summary>
/// <remarks>
///     The producer below behaves as every application producer does: open storage per request, read, otherwise
///     decode and store, and draw when storage returns null or refuses. Each of its thumbnails is 8 x 8, 256 bytes.
/// </remarks>
public sealed class ThumbnailSourcePixelRetentionTests
{
    /// <summary>The cache's part count, stated independently of the production constant.</summary>
    private const int DiskCacheShards = 16;

    /// <summary>The estimated charge of one 8 x 8 thumbnail from the producer below.</summary>
    private const long ThumbnailBytes = 8 * 8 * 4;

    /// <summary>
    ///     With the disk cache Off, a tile scrolled away and back shows its picture from memory: the repeated reference
    ///     is a cache hit, never a second decode, and nothing is written to disk.
    /// </summary>
    /// <remarks>Near miss: a cache of results without artwork decodes reference 1 three times here.</remarks>
    [Fact]
    public async Task RecycledTileReusesCachedArtworkWithoutDecoding()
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

        Assert.Equal(2, producer.Decodes);
        Assert.Equal(0, producer.Stored);
        Assert.Equal(0, producer.DiskHits);
        Assert.Equal(2, producer.StoreOutcomes.Count(outcome => outcome == ThumbnailStoreOutcome.Off));
        Assert.Equal(new CacheStatistics(2, 2 * ThumbnailBytes, 2, 2, 0), loader.CacheStatistics);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
    }

    /// <summary>A reference the byte limit evicted is decoded again; a reference still held is served from memory.</summary>
    /// <remarks>
    ///     The 512-byte limit holds two thumbnails. References 1, 2 and 3 leave 2 and 3; reference 1 then decodes again
    ///     and displaces 2, the least recently used; reference 3 is still held.
    /// </remarks>
    [Fact]
    public async Task ArtworkBeyondByteBudgetIsDecodedAgain()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        Assert.True(owner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token).Succeeded);
        var producer = new StoringProducer(owner);
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, 8, 2 * ThumbnailBytes);
        loader.BeginContentSession(producer.Decode, Token);

        for (var reference = 1; reference <= 3; reference++)
        {
            Recycle(await RequestAsync(loader, dispatcher, reference));
        }

        Assert.Equal(3, producer.Decodes);
        Assert.Equal(new CacheStatistics(2, 2 * ThumbnailBytes, 0, 3, 1), loader.CacheStatistics);

        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(4, producer.Decodes);
        Recycle(await RequestAsync(loader, dispatcher, 3));
        Assert.Equal(4, producer.Decodes);
        Assert.Equal(new CacheStatistics(2, 2 * ThumbnailBytes, 1, 4, 2), loader.CacheStatistics);
    }

    /// <summary>
    ///     A thumbnail larger than the whole byte limit is shown but never kept, and it displaces nothing: its tile
    ///     decodes again each time it is realized.
    /// </summary>
    [Fact]
    public async Task ArtworkLargerThanTheWholeBudgetIsNeverRetained()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var owner = new ApplicationThumbnailCache("AweMultitool", folder.Root);
        Assert.True(owner.ApplyLimit(ThumbnailCacheLimit.Off, null, Token).Succeeded);
        var producer = new StoringProducer(owner);
        using var dispatcher = new DispatcherQueue();
        await using var loader = new ThumbnailLoader<int>(dispatcher, 64, 1, 8, ThumbnailBytes - 1);
        loader.BeginContentSession(producer.Decode, Token);

        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(new CacheStatistics(0, 0, 0, 1, 0), loader.CacheStatistics);
        Recycle(await RequestAsync(loader, dispatcher, 1));

        Assert.Equal(2, producer.Decodes);
        Assert.Equal(new CacheStatistics(0, 0, 0, 2, 0), loader.CacheStatistics);
    }

    /// <summary>
    ///     A full disk cache retains its saved entries. Memory serves the references it still holds; a reference it
    ///     evicted reads its saved entry when it has one and is drawn again when the full cache refused it.
    /// </summary>
    /// <remarks>
    ///     The quota (1,024 + 16 x 400 bytes, 16 entries) holds one 8 x 8 entry per shard, so references 1 to 16 take
    ///     one key in each shard (0 to 15) and fill every part; references 17 to 56 then all meet a full part. The
    ///     loader keeps two thumbnails in memory, so only the two most recent references are served without the producer.
    ///     Near miss: the former eviction would replace the first saved set while references 17 to 56 are drawn.
    /// </remarks>
    [Fact]
    public async Task FullDiskCacheKeepsSavedEntriesWhileMemoryServesWhatItHolds()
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

        // Reference 1 left memory long ago and is read from its saved entry.
        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(1, producer.DiskHits);
        Assert.Equal(DiskCacheShards + 40, producer.Decodes);
        // The last reference drawn is still in memory: no producer call at all.
        Recycle(await RequestAsync(loader, dispatcher, DiskCacheShards + 40));
        Assert.Equal(DiskCacheShards + 40, producer.Decodes);
        Assert.Equal(DiskCacheShards + 40, producer.StoreOutcomes.Count);
        // Reference 17 left memory and was never saved, so it is drawn again and refused again.
        Recycle(await RequestAsync(loader, dispatcher, DiskCacheShards + 1));

        Assert.Equal(saved, Directory.GetFiles(folder.Root, "*.thumb", SearchOption.AllDirectories).Order().ToArray());
        Assert.Equal(DiskCacheShards, producer.Stored);
        Assert.Equal(1, producer.DiskHits);
        Assert.Equal(41, producer.StoreOutcomes.Count(outcome => outcome == ThumbnailStoreOutcome.Full));
        Assert.Equal(DiskCacheShards + 41, producer.Decodes);
        Assert.Equal(DiskCacheShards + 41, producer.StoreOutcomes.Count);
        Assert.Equal(new CacheStatistics(2, 2 * ThumbnailBytes, 1, DiskCacheShards + 42, DiskCacheShards + 40),
            loader.CacheStatistics);
    }

    /// <summary>
    ///     Cached pixels stay alive offscreen while the cache holds them, become collectible once pressure trims them
    ///     with the source still open, and source retirement releases whatever the cache still holds.
    /// </summary>
    /// <remarks>Near miss: a cache that kept a second reference to trimmed buffers would hold them until retirement.</remarks>
    [Fact]
    public async Task CachedPixelsLiveUntilTrimmedOrTheSourceRetires()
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
        Assert.Equal(3, loader.CacheStatistics.Count);
        Assert.Equal(3 * ThumbnailBytes, loader.CacheStatistics.Bytes);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(pixels, buffer => Assert.True(buffer.IsAlive));

        Assert.Equal(3 * ThumbnailBytes, loader.TrimCacheToBytes(0));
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
        // The negative fence result and the thumbnail drawn again.
        Assert.Equal(2, loader.CacheStatistics.Count);
        Assert.Equal(ThumbnailBytes + 1, loader.CacheStatistics.Bytes);
        await loader.ClearSessionAsync();
        Assert.Equal(0, loader.CacheStatistics.Count);
        Assert.Equal(0, loader.CacheStatistics.Bytes);
        GC.KeepAlive(loader);
    }

    /// <summary>
    ///     Clear and Off from another owner remove what is on disk and nothing held in memory: a realized tile keeps its
    ///     bitmap and a recycled tile is still served without a decode, until the source is replaced. A new source then
    ///     draws again, and turning storage back on permits a new save and a later disk hit.
    /// </summary>
    [Fact]
    public async Task DiskActionsLeaveCachedArtworkServingUntilTheSourceIsReplaced()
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
        Assert.Equal(1, producer.Decodes);
        Assert.Equal(0, producer.DiskHits);
        Assert.Equal(new[] { ThumbnailStoreOutcome.Stored }, producer.StoreOutcomes);
        Assert.Equal(new CacheStatistics(1, ThumbnailBytes, 1, 1, 0), loader.CacheStatistics);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));

        // A replaced source starts with an empty memory cache; storage is still Off, so the tile is drawn again.
        Recycle(item);
        loader.BeginContentSession(producer.Decode, Token);
        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(2, producer.Decodes);
        Assert.Equal(new[] { ThumbnailStoreOutcome.Stored, ThumbnailStoreOutcome.Off }, producer.StoreOutcomes);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));

        Assert.True(otherOwner.ApplyLimit(ThumbnailCacheLimit.Default, null, Token).Succeeded);
        loader.BeginContentSession(producer.Decode, Token);
        Recycle(await RequestAsync(loader, dispatcher, 1));
        loader.BeginContentSession(producer.Decode, Token);
        Recycle(await RequestAsync(loader, dispatcher, 1));
        Assert.Equal(3, producer.Decodes);
        Assert.Equal(2, producer.Stored);
        Assert.Equal(1, producer.DiskHits);
        Assert.Equal(new CacheStatistics(1, ThumbnailBytes, 1, 4, 3), loader.CacheStatistics);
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
