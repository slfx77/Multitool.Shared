using System.Buffers.Binary;
using System.Globalization;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Independent fixture helpers for limit tests: shard-addressed keys, record bytes and synchronous progress.</summary>
internal static class ThumbnailCacheLimitFixtures
{
    /// <summary>The shared test cancellation token.</summary>
    public static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    /// <summary>Finds distinct keys whose digest selects one shard, as the cache documents (first digest byte, low four bits).</summary>
    /// <param name="shard">The shard, 0 to 15.</param>
    /// <param name="count">How many keys.</param>
    /// <param name="prefix">A prefix keeping keys from different tests apart.</param>
    /// <returns>The keys.</returns>
    public static ThumbnailCacheKey[] KeysInShard(int shard, int count, string prefix)
    {
        var keys = new List<ThumbnailCacheKey>();
        for (var index = 0; keys.Count < count; index++)
        {
            var key = ThumbnailCacheTestDirectory.Key(prefix + "-" + index.ToString(CultureInfo.InvariantCulture));
            if ((Convert.ToByte(key.Digest[..2], 16) & 15) == shard)
            {
                keys.Add(key);
            }
        }

        return keys.ToArray();
    }

    /// <summary>The entry files in one shard directory, by an independent listing.</summary>
    /// <param name="root">The cache root.</param>
    /// <param name="shard">The shard.</param>
    /// <returns>The entry file names.</returns>
    public static string[] EntryFiles(string root, int shard)
    {
        var directory = Path.Combine(root, shard.ToString("x2", CultureInfo.InvariantCulture));
        return Directory.Exists(directory) ? Directory.GetFiles(directory, "*.thumb") : [];
    }

    /// <summary>Encodes a record independently of the production encoder: magic, i64 bytes, i32 entries, shards, payload.</summary>
    /// <param name="bytes">The recorded bytes.</param>
    /// <param name="entries">The recorded entries.</param>
    /// <param name="shards">The recorded shard count.</param>
    /// <returns>The 28 record bytes.</returns>
    public static byte[] Record(long bytes, int entries, int shards = 16)
    {
        var record = new byte[28];
        "MTCFG001"u8.CopyTo(record);
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(8), bytes);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(16), entries);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(20), shards);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(24), 16 * 1024 * 1024);
        return record;
    }

    /// <summary>Reads the record bytes.</summary>
    /// <param name="root">The cache root.</param>
    /// <returns>The bytes of <c>.configuration</c>.</returns>
    public static byte[] ReadRecord(string root)
    {
        return File.ReadAllBytes(Path.Combine(root, ".configuration"));
    }
}
