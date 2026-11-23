using System.Buffers.Binary;
using System.Diagnostics;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Reads and replaces the 28-byte root configuration record that every instance and process obeys.</summary>
/// <remarks>
///     Layout (unchanged since the first release): an eight-byte format magic, then little-endian i64 total bytes, i32
///     total entries, i32 shard count and i32 payload limit. A limit change only changes the two quota values, so a
///     folder left at the default still opens in builds that compare the record strictly. Writers hold the root lease and
///     publish by atomic rename; readers take no lease and see either the old or the new record, never half of one.
/// </remarks>
internal static class DiskCacheConfiguration
{
    /// <summary>The fixed record length.</summary>
    public const int Length = 28;

    /// <summary>The record path beneath a cache root.</summary>
    /// <param name="root">The absolute cache root.</param>
    /// <returns>The <c>.configuration</c> path.</returns>
    public static string PathFor(string root)
    {
        return Path.Combine(root, ".configuration");
    }

    /// <summary>Reads the recorded quota without a lease.</summary>
    /// <param name="root">The absolute cache root.</param>
    /// <param name="magic">The format's expected eight-byte magic.</param>
    /// <param name="payloadLimit">The format's expected payload limit.</param>
    /// <returns>The recorded quota, <see cref="DiskCacheQuota.Off" />, or null when no record exists.</returns>
    /// <exception cref="IOException">The record is a filesystem link or cannot be read.</exception>
    /// <exception cref="InvalidDataException">The record is malformed or belongs to another format or layout.</exception>
    public static DiskCacheQuota? Read(string root, ReadOnlySpan<byte> magic, int payloadLimit)
    {
        var path = PathFor(root);
        Span<byte> actual = stackalloc byte[Length];
        for (var attempt = 0;; attempt++)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("Disk cache configuration cannot be a filesystem link.");
                }

                // Delete sharing lets a writer replace the record while this short read is open.
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                if (stream.Length != Length)
                {
                    throw new InvalidDataException("Disk cache configuration is invalid.");
                }

                stream.ReadExactly(actual);
                break;
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (IOException) when (attempt < 2)
            {
                Thread.Sleep(5);
            }
        }

        if (!actual[..8].SequenceEqual(magic))
        {
            throw new InvalidDataException("Disk cache configuration is invalid.");
        }

        if (BinaryPrimitives.ReadInt32LittleEndian(actual.Slice(20, 4)) != DiskCacheQuota.ShardCount ||
            BinaryPrimitives.ReadInt32LittleEndian(actual.Slice(24, 4)) != payloadLimit)
        {
            throw new InvalidDataException("Disk cache configuration does not match its recorded quotas.");
        }

        var bytes = BinaryPrimitives.ReadInt64LittleEndian(actual.Slice(8, 8));
        var entries = BinaryPrimitives.ReadInt32LittleEndian(actual.Slice(16, 4));
        if (bytes == 0 && entries == 0)
        {
            return DiskCacheQuota.Off;
        }

        if (bytes <= 0 || entries <= 0)
        {
            throw new InvalidDataException("Disk cache configuration is invalid.");
        }

        return new DiskCacheQuota(bytes, entries);
    }

    /// <summary>Encodes one record.</summary>
    /// <param name="magic">The format's eight-byte magic.</param>
    /// <param name="payloadLimit">The format's payload limit.</param>
    /// <param name="quota">The quota to record, or Off.</param>
    /// <param name="record">Exactly 28 bytes receiving the record.</param>
    public static void Encode(ReadOnlySpan<byte> magic, int payloadLimit, DiskCacheQuota quota, Span<byte> record)
    {
        magic.CopyTo(record);
        BinaryPrimitives.WriteInt64LittleEndian(record.Slice(8, 8), quota.Bytes);
        BinaryPrimitives.WriteInt32LittleEndian(record.Slice(16, 4), quota.Entries);
        BinaryPrimitives.WriteInt32LittleEndian(record.Slice(20, 4), DiskCacheQuota.ShardCount);
        BinaryPrimitives.WriteInt32LittleEndian(record.Slice(24, 4), payloadLimit);
    }

    /// <summary>Replaces the record atomically; the caller holds the root lease.</summary>
    /// <param name="root">The absolute cache root, which exists.</param>
    /// <param name="magic">The format's eight-byte magic.</param>
    /// <param name="payloadLimit">The format's payload limit.</param>
    /// <param name="quota">The quota to record, or Off.</param>
    /// <param name="cancellationToken">Observed before publication; a canceled write leaves the old record.</param>
    /// <exception cref="IOException">The record cannot be replaced within two seconds.</exception>
    /// <exception cref="OperationCanceledException">The write was canceled before publication.</exception>
    public static void Write(string root, ReadOnlySpan<byte> magic, int payloadLimit, DiskCacheQuota quota,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Span<byte> record = stackalloc byte[Length];
        Encode(magic, payloadLimit, quota, record);
        var path = PathFor(root);
        var pending = path + ".new";
        // Unlinking a stale temp never writes through its possible file link. CreateNew rejects races.
        File.Delete(pending);
        using (var created = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            created.Write(record);
            created.Flush(true);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                File.Move(pending, path, true);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
                                          Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(2))
            {
                // A reader may hold the record for a few microseconds without delete sharing on some file systems.
                if (cancellationToken.WaitHandle.WaitOne(10))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
    }
}
