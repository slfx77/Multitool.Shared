using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies persistent pixel ownership, identity invalidation, corruption and bounded shared storage.</summary>
public sealed class ThumbnailDiskCacheTests
{
    /// <summary>A fresh instance reconstructs exact dimensions and pixels without a decoder or session.</summary>
    [Fact]
    public void ReopenedCacheReturnsExactOwnedPixels()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("source-v1/occurrence-002/recipe-v1/96");
        var image = ThumbnailCacheTestDirectory.Image(67, 3, 2);
        Assert.True(new ThumbnailDiskCache(folder.Root).TryStore(key, image, TestContext.Current.CancellationToken));
        var reopened = new ThumbnailDiskCache(folder.Root);
        var hit = Assert.IsType<DecodedImage>(reopened.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Equal(3, hit.Width);
        Assert.Equal(2, hit.Height);
        Assert.Equal(image.Pixels.ToArray(), hit.Pixels.ToArray());
        Assert.True(MemoryMarshal.TryGetArray(hit.Pixels, out var storage));
        storage.Array![storage.Offset] ^= 255;
        Assert.Equal(image.Pixels.ToArray(),
            reopened.TryRead(key, TestContext.Current.CancellationToken)!.Pixels.ToArray());
    }

    /// <summary>Changing each pixel-producing input yields a miss while captions and session identity remain external.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void FullInputIdentityPreventsStaleHits(int changedInput)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var fields = new[]
            { "source-content", "occurrence-offset", "companion-content", "recipe-v1", "96x96", "appearance-pose" };
        var original = CompleteKey(fields);
        var cache = new ThumbnailDiskCache(folder.Root);
        Assert.True(cache.TryStore(original, ThumbnailCacheTestDirectory.Image(11),
            TestContext.Current.CancellationToken));
        fields[changedInput] += "-changed";
        Assert.Null(cache.TryRead(CompleteKey(fields), TestContext.Current.CancellationToken));
        Assert.NotNull(cache.TryRead(original, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed lengths, dimension overflow and modified pixels are misses and can be regenerated.</summary>
    [Theory]
    [InlineData("truncated")]
    [InlineData("trailing")]
    [InlineData("dimensions")]
    [InlineData("same-product-dimensions")]
    [InlineData("checksum")]
    [InlineData("identity")]
    public void CorruptEntryIsRemovedAndRegenerated(string damage)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("corruption");
        var cache = new ThumbnailDiskCache(folder.Root);
        var image = ThumbnailCacheTestDirectory.Image(42, 3, 2);
        Assert.True(cache.TryStore(key, image, TestContext.Current.CancellationToken));
        var path = folder.Entry(key);
        var bytes = File.ReadAllBytes(path);
        switch (damage)
        {
            case "truncated": bytes = bytes[..20]; break;
            case "trailing": bytes = [.. bytes, 7]; break;
            case "dimensions":
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40, 4), int.MaxValue);
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(44, 4), int.MaxValue);
                break;
            case "same-product-dimensions":
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40, 4), 2);
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(44, 4), 3);
                break;
            case "checksum": bytes[^1] ^= 255; break;
            case "identity": bytes[8] ^= 255; break;
        }

        File.WriteAllBytes(path, bytes);
        Assert.Null(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(path));
        Assert.True(cache.TryStore(key, image, TestContext.Current.CancellationToken));
        Assert.Equal(image.Pixels.ToArray(),
            cache.TryRead(key, TestContext.Current.CancellationToken)!.Pixels.ToArray());
    }

    /// <summary>Shard recovery removes an interrupted temporary write while retaining committed images.</summary>
    [Fact]
    public void InterruptedMutationRecoversCommittedEntry()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("survivor");
        Assert.True(new ThumbnailDiskCache(folder.Root).TryStore(key, ThumbnailCacheTestDirectory.Image(12),
            TestContext.Current.CancellationToken));
        var shard = Path.GetDirectoryName(folder.Entry(key))!;
        var marker = File.ReadAllBytes(Path.Combine(shard, ".state"));
        marker[24] = 1;
        File.WriteAllBytes(Path.Combine(shard, ".state"), marker);
        var partial = Path.Combine(shard, ".pending-" + Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllBytes(partial, "incomplete pixels"u8.ToArray());
        var reopened = new ThumbnailDiskCache(folder.Root);
        Assert.NotNull(reopened.TryRead(key, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(partial));
        Assert.Equal(1, reopened.RecoveryScans);
        Assert.Equal(0, File.ReadAllBytes(Path.Combine(shard, ".state"))[24]);
    }

    /// <summary>A full shard refuses the next store and keeps every saved entry; nothing is evicted to make room.</summary>
    /// <remarks>Near miss: the former least-recently-used eviction would have deleted keys[1] here.</remarks>
    [Fact]
    public void FullByteQuotaRefusesWithoutEvicting()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        const long budget = 1024 + 16 * 180;
        var cache = new ThumbnailDiskCache(folder.Root, budget);
        var keys = ThumbnailCacheTestDirectory.SameShardKeys(3);
        Assert.Equal(ThumbnailStoreOutcome.Stored,
            cache.Store(keys[0], ThumbnailCacheTestDirectory.Image(1), TestContext.Current.CancellationToken));
        Assert.Equal(ThumbnailStoreOutcome.Stored,
            cache.Store(keys[1], ThumbnailCacheTestDirectory.Image(2), TestContext.Current.CancellationToken));
        Assert.NotNull(cache.TryRead(keys[0], TestContext.Current.CancellationToken));
        Assert.Equal(ThumbnailStoreOutcome.Full,
            cache.Store(keys[2], ThumbnailCacheTestDirectory.Image(3), TestContext.Current.CancellationToken));
        Assert.False(
            cache.TryStore(keys[2], ThumbnailCacheTestDirectory.Image(3), TestContext.Current.CancellationToken));
        Assert.Null(cache.LastError);
        var reopened = new ThumbnailDiskCache(folder.Root, budget);
        Assert.NotNull(reopened.TryRead(keys[0], TestContext.Current.CancellationToken));
        Assert.NotNull(reopened.TryRead(keys[1], TestContext.Current.CancellationToken));
        Assert.Null(reopened.TryRead(keys[2], TestContext.Current.CancellationToken));
        Assert.Equal(2, Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories).Count());
        Assert.InRange(folder.TotalBytes(), 1, budget);
    }

    /// <summary>Tiny images cannot grow metadata beyond the recorded entry-count quota; the first entry is kept.</summary>
    [Fact]
    public void EntryQuotaRefusesWhenByteSpaceRemains()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root, maximumEntries: 16);
        var keys = ThumbnailCacheTestDirectory.SameShardKeys(2);
        Assert.Equal(ThumbnailStoreOutcome.Stored,
            cache.Store(keys[0], ThumbnailCacheTestDirectory.Image(1), TestContext.Current.CancellationToken));
        Assert.Equal(ThumbnailStoreOutcome.Full,
            cache.Store(keys[1], ThumbnailCacheTestDirectory.Image(2), TestContext.Current.CancellationToken));
        Assert.NotNull(cache.TryRead(keys[0], TestContext.Current.CancellationToken));
        Assert.Null(cache.TryRead(keys[1], TestContext.Current.CancellationToken));
        Assert.Single(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
    }

    /// <summary>Local hits and writes reuse metadata; another instance's mutation invalidates only its shard.</summary>
    [Fact]
    public void OrdinaryOperationsDoNotRepeatedlyScanDirectories()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var keys = ThumbnailCacheTestDirectory.SameShardKeys(3);
        var cache = new ThumbnailDiskCache(folder.Root);
        Assert.True(
            cache.TryStore(keys[0], ThumbnailCacheTestDirectory.Image(1), TestContext.Current.CancellationToken));
        Assert.Equal(1, cache.RecoveryScans);
        for (var index = 0; index < 5; index++)
        {
            Assert.NotNull(cache.TryRead(keys[0], TestContext.Current.CancellationToken));
        }

        Assert.True(
            cache.TryStore(keys[1], ThumbnailCacheTestDirectory.Image(2), TestContext.Current.CancellationToken));
        Assert.Equal(1, cache.RecoveryScans);
        Assert.True(new ThumbnailDiskCache(folder.Root).TryStore(keys[2], ThumbnailCacheTestDirectory.Image(3),
            TestContext.Current.CancellationToken));
        Assert.NotNull(cache.TryRead(keys[2], TestContext.Current.CancellationToken));
        Assert.Equal(2, cache.RecoveryScans);
    }

    /// <summary>Two independent catalogs serialize atomic writes; exactly the shard's capacity is stored, the rest refused.</summary>
    /// <remarks>Near miss: a store that trusted its own stale catalog would let the two instances exceed three entries.</remarks>
    [Fact]
    public async Task ConcurrentInstancesDoNotPublishPartialEntriesOrExceedQuota()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        const long budget = 1024 + 16 * 260;
        var first = new ThumbnailDiskCache(folder.Root, budget);
        var second = new ThumbnailDiskCache(folder.Root, budget);
        var keys = ThumbnailCacheTestDirectory.SameShardKeys(30);
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 2).Select(writer => Task.Run(() =>
        {
            var cache = writer == 0 ? first : second;
            var results = new List<ThumbnailStoreOutcome>();
            for (var index = writer; index < keys.Length; index += 2)
            {
                results.Add(cache.Store(keys[index], ThumbnailCacheTestDirectory.Image((byte)index),
                    TestContext.Current.CancellationToken));
            }

            return results;
        }, TestContext.Current.CancellationToken)));
        var all = outcomes.SelectMany(result => result).ToArray();
        Assert.Equal(3, all.Count(outcome => outcome == ThumbnailStoreOutcome.Stored));
        Assert.Equal(27, all.Count(outcome => outcome == ThumbnailStoreOutcome.Full));
        foreach (var key in keys)
        {
            var hit = first.TryRead(key, TestContext.Current.CancellationToken);
            if (hit is not null)
            {
                Assert.All(hit.Pixels.ToArray(), pixel => Assert.Equal((byte)Array.IndexOf(keys, key), pixel));
            }
        }

        Assert.Equal(3, Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories).Count());
        Assert.InRange(folder.TotalBytes(), 1, budget);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Canceling lease admission leaves a successful existing entry byte-for-byte intact.</summary>
    [Fact]
    public void CancellationWhileWaitingPreservesPriorEntry()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("cancel-existing");
        var cache = new ThumbnailDiskCache(folder.Root);
        Assert.True(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(31), TestContext.Current.CancellationToken));
        var path = folder.Entry(key);
        var original = File.ReadAllBytes(path);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using (var held = new FileStream(Path.Combine(Path.GetDirectoryName(path)!, ".lease"),
                   FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));
            Assert.ThrowsAny<OperationCanceledException>(() =>
                cache.TryStore(key, ThumbnailCacheTestDirectory.Image(99), cancellation.Token));
        }

        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal((byte)31, cache.TryRead(key, TestContext.Current.CancellationToken)!.Pixels.Span[0]);
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>A full key is immutable pixel identity; repeating it cannot replace a valid earlier result.</summary>
    [Fact]
    public void SameKeyStoreIsIdempotentAndDoesNotRetainInputMemory()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("stable-pixels");
        var image = ThumbnailCacheTestDirectory.Image(9);
        var cache = new ThumbnailDiskCache(folder.Root);
        Assert.True(cache.TryStore(key, image, TestContext.Current.CancellationToken));
        Assert.True(MemoryMarshal.TryGetArray(image.Pixels, out var callerStorage));
        callerStorage.Array![callerStorage.Offset] = 77;
        Assert.True(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(88), TestContext.Current.CancellationToken));
        Assert.All(cache.TryRead(key, TestContext.Current.CancellationToken)!.Pixels.ToArray(),
            value => Assert.Equal((byte)9, value));
    }

    /// <summary>Racing producers publish one complete full-key result without replacing the first successful writer.</summary>
    [Fact]
    public async Task ConcurrentSameKeyStoresPreserveOneCompleteResult()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("same-key-writers");
        var first = new ThumbnailDiskCache(folder.Root);
        var second = new ThumbnailDiskCache(folder.Root);
        await Task.WhenAll(
            Task.Run(
                () => Assert.True(first.TryStore(key, ThumbnailCacheTestDirectory.Image(17, 96, 96),
                    TestContext.Current.CancellationToken)), TestContext.Current.CancellationToken),
            Task.Run(
                () => Assert.True(second.TryStore(key, ThumbnailCacheTestDirectory.Image(93, 96, 96),
                    TestContext.Current.CancellationToken)), TestContext.Current.CancellationToken));
        var hit = new ThumbnailDiskCache(folder.Root).TryRead(key, TestContext.Current.CancellationToken)!;
        var value = hit.Pixels.Span[0];
        Assert.True(value is 17 or 93);
        Assert.All(hit.Pixels.ToArray(), pixel => Assert.Equal(value, pixel));
        Assert.Single(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Oversized entries are declined before allocation or eviction, and instances must agree on quotas.</summary>
    [Fact]
    public void OversizedEntryAndConflictingConfigurationAreRejected()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        const long budget = 1024 + 16 * 100;
        var cache = new ThumbnailDiskCache(folder.Root, budget);
        var key = ThumbnailCacheTestDirectory.Key("too-large");
        Assert.False(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(1, 3, 2),
            TestContext.Current.CancellationToken));
        Assert.Equal(ThumbnailStoreOutcome.TooLarge, cache.Store(key, ThumbnailCacheTestDirectory.Image(1, 3, 2),
            TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFiles(folder.Root, "*.thumb", SearchOption.AllDirectories));
        Assert.Throws<InvalidDataException>(() => new ThumbnailDiskCache(folder.Root, budget + 1));
    }

    /// <summary>Clearing removes only owned entry names and leaves sources or unrelated files untouched.</summary>
    [Fact]
    public void ClearDoesNotDeleteUnrecognizedFilesOrRetireCallerData()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var key = ThumbnailCacheTestDirectory.Key("clear");
        var cache = new ThumbnailDiskCache(folder.Root);
        Assert.True(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(18), TestContext.Current.CancellationToken));
        var retained = cache.TryRead(key, TestContext.Current.CancellationToken)!;
        var unrelated = Path.Combine(Path.GetDirectoryName(folder.Entry(key))!, "unrelated.txt");
        File.WriteAllText(unrelated, "retained");
        cache.Clear(TestContext.Current.CancellationToken);
        Assert.Null(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Equal("retained", File.ReadAllText(unrelated));
        Assert.Equal((byte)18, retained.Pixels.Span[0]);
    }

    /// <summary>Encodes explicit field lengths so differently partitioned adapter inputs cannot collide.</summary>
    private static ThumbnailCacheKey CompleteKey(IEnumerable<string> fields)
    {
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, Encoding.UTF8, true))
        {
            foreach (var field in fields)
            {
                var encoded = Encoding.UTF8.GetBytes(field);
                writer.Write(encoded.Length);
                writer.Write(encoded);
            }
        }

        return new ThumbnailCacheKey(bytes.ToArray());
    }
}
