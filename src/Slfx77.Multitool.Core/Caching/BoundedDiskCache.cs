using System.Buffers.Binary;
using System.Globalization;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Persists bounded typed entries using one shared quota, lease and recovery implementation.</summary>
/// <remarks>
///     Sixteen digest shards each receive an equal byte and entry quota. A shard's OS file lease and
///     durable mutation token coordinate multiple instances and recover interrupted writes. Ordinary
///     local operations reuse its bounded LRU catalog; only first use or a foreign/interrupted mutation
///     rescans that shard. Unused capacity in another shard is deliberately not borrowed.
/// </remarks>
internal sealed class BoundedDiskCache<T> where T : class
{
    private const int ShardCount = 16;
    private const int MetadataReserve = 1024;
    private readonly IDiskCacheCodec<T> _codec;
    private readonly long _shardBytes;
    private readonly int _shardEntries;
    private readonly DiskCacheShard[] _shards;
    private string? _lastError;
    private long _recoveryScans;

    /// <summary>Opens a dedicated cache directory with recorded, process-consistent quota settings.</summary>
    /// <param name="codec">The trusted entry codec and its fixed storage format.</param>
    /// <param name="directory">The application's cache directory, separate from sources and user exports.</param>
    /// <param name="maximumBytes">Logical file-byte budget, including 1 KiB reserved for internal metadata.</param>
    /// <param name="maximumEntries">Total entry bound; each shard receives the rounded-down one-sixteenth share.</param>
    /// <param name="cancellationToken">Cancels root lease admission and initialization between filesystem operations.</param>
    /// <exception cref="ArgumentOutOfRangeException">The quotas cannot accommodate sixteen minimum-size entries.</exception>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">Storage metadata is corrupt or records different quotas.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Initialization was canceled; complete prior configuration remains
    ///     reusable.
    /// </exception>
    /// <remarks>
    ///     Synchronous filesystem calls cannot be interrupted. For P path characters and C components, directory
    ///     traversal takes O(P*C) string work and O(P) auxiliary storage, plus external filesystem costs; configuration and
    ///     shard initialization have fixed bounds. Root lease contention retains its
    ///     two-second retry budget and observes cancellation between attempts.
    /// </remarks>
    public BoundedDiskCache(string directory, IDiskCacheCodec<T> codec, long maximumBytes,
        int maximumEntries, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(codec);
        _codec = codec;
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes,
            MetadataReserve + ShardCount * (long)codec.MinimumLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumEntries, ShardCount);
        cancellationToken.ThrowIfCancellationRequested();
        StoragePath = Path.GetFullPath(directory);
        MaximumBytes = maximumBytes;
        MaximumEntries = maximumEntries;
        _shardBytes = (maximumBytes - MetadataReserve) / ShardCount;
        _shardEntries = maximumEntries / ShardCount;
        EnsureDirectory(StoragePath, cancellationToken);
        using (DiskCacheFileLease.Acquire(Path.Combine(StoragePath, ".lease"), cancellationToken))
            VerifyConfiguration(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        _shards = Enumerable.Range(0, ShardCount)
            .Select(index => new DiskCacheShard(Path.Combine(StoragePath, index.ToString("x2",
                CultureInfo.InvariantCulture)))).ToArray();
    }

    /// <summary>The absolute directory owned by this cache.</summary>
    public string StoragePath { get; }

    /// <summary>The configured total logical file-byte ceiling.</summary>
    public long MaximumBytes { get; }

    /// <summary>The configured total entry-count ceiling.</summary>
    public int MaximumEntries { get; }

    /// <summary>The number of shard recovery scans performed by this instance, for performance verification.</summary>
    public long RecoveryScans => Interlocked.Read(ref _recoveryScans);

    /// <summary>The latest recoverable storage failure; it never retains an exception or a source.</summary>
    public string? LastError => Volatile.Read(ref _lastError);

    /// <summary>Returns independently owned values on a valid hit, or null for a missing, corrupt or unavailable entry.</summary>
    /// <param name="key">The complete immutable source, companion and recipe identity.</param>
    /// <param name="cancellationToken">Cancels lease waiting or bounded reads.</param>
    /// <returns>A caller-owned value. The caller must still check its current source and realization before publication.</returns>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public T? TryRead(DiskCacheKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();
        var shard = GetShard(key);
        FileStream? lease = null;
        try
        {
            EnsureDirectory(shard.Directory, cancellationToken);
            lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            EnsureCatalog(shard, cancellationToken);
            var value = ReadEntry(shard, key, cancellationToken);
            if (value is null) return null;
            var epoch = BeginMutation(shard);
            Touch(shard, key.Digest + _codec.Extension);
            CommitMutation(shard, epoch);
            return value;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            if (lease is not null) shard.Epoch = Guid.Empty;
            Volatile.Write(ref _lastError, error.Message);
            return null;
        }
        finally
        {
            lease?.Dispose();
        }
    }

    /// <summary>Atomically stores a positive result; an existing valid full-key result is retained unchanged.</summary>
    /// <param name="key">The complete identity; producers must change it when any value-producing input changes.</param>
    /// <param name="value">The positive value; mutable input storage is copied before publication.</param>
    /// <param name="cancellationToken">Cancels before publication; a valid prior entry for this key is preserved.</param>
    /// <returns>False when the value exceeds one shard's bound or storage is unavailable; preview success is independent.</returns>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public bool TryStore(DiskCacheKey key, T value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();
        var length = _codec.GetLength(value);
        if (length < _codec.MinimumLength || length > _codec.MaximumLength || length > _shardBytes) return false;
        var shard = GetShard(key);
        string? pending = null;
        FileStream? lease = null;
        try
        {
            EnsureDirectory(shard.Directory, cancellationToken);
            lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            EnsureCatalog(shard, cancellationToken);
            if (ReadEntry(shard, key, cancellationToken) is not null) return true;
            var snapshot = _codec.Snapshot(value);
            cancellationToken.ThrowIfCancellationRequested();
            var epoch = BeginMutation(shard);
            Trim(shard, _shardBytes - length, _shardEntries - 1, cancellationToken);
            pending = Path.Combine(shard.Directory, ".pending-" + Guid.NewGuid().ToString("N") + ".tmp");
            _codec.Write(pending, key, snapshot, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var name = key.Digest + _codec.Extension;
            var final = Path.Combine(shard.Directory, name);
            File.Move(pending, final);
            pending = null;
            shard.Set(new DiskCacheEntry(name, length, File.GetLastWriteTimeUtc(final).Ticks));
            Touch(shard, name);
            CommitMutation(shard, epoch);
            return true;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            if (lease is not null) shard.Epoch = Guid.Empty;
            Volatile.Write(ref _lastError, error.Message);
            return false;
        }
        finally
        {
            if (pending is not null)
            {
                // A canceled or failed mutation remains marked dirty for the next lease holder.
                shard.Epoch = Guid.Empty;
                try
                {
                    File.Delete(pending);
                }
                catch (Exception error) when (IsStorageFailure(error))
                {
                    Volatile.Write(ref _lastError, error.Message);
                }
            }

            lease?.Dispose();
        }
    }

    /// <summary>Clears committed values and pending entries while serializing each shard against other processes.</summary>
    /// <param name="cancellationToken">Cancels between shard operations; already cleared shards remain cleared.</param>
    /// <remarks>Concurrent later requests may repopulate a cleared shard. This operation does not retire browser sources.</remarks>
    /// <exception cref="IOException">An owned cache entry cannot be removed or a lease remains unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease file contains unexpected data.</exception>
    public void Clear(CancellationToken cancellationToken = default)
    {
        foreach (var shard in _shards)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureDirectory(shard.Directory, cancellationToken);
            using var lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            var epoch = BeginMutation(shard);
            foreach (var path in Directory.EnumerateFiles(shard.Directory))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(path);
                if (IsEntryName(name) || IsPendingName(name)) File.Delete(path);
            }

            shard.Reset();
            CommitMutation(shard, epoch);
        }
    }

    /// <summary>Selects a fixed quota shard from the digest, without trusting input paths.</summary>
    private DiskCacheShard GetShard(DiskCacheKey key)
    {
        return _shards[key.DigestBytes[0] & (ShardCount - 1)];
    }

    /// <summary>Creates owned path components and refuses a reparse-point redirection.</summary>
    /// <param name="path">The full cache-owned directory path.</param>
    /// <param name="cancellationToken">Cancels before filesystem access to the next component.</param>
    /// <exception cref="OperationCanceledException">The caller canceled between directory operations.</exception>
    /// <exception cref="IOException">A component is linked or cannot be created.</exception>
    private static void EnsureDirectory(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var current = Path.GetPathRoot(path)!;
        foreach (var segment in path[current.Length..].Split(Path.DirectorySeparatorChar,
                     StringSplitOptions.RemoveEmptyEntries))
        {
            cancellationToken.ThrowIfCancellationRequested();
            current = Path.Combine(current, segment);
            if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Disk cache directories cannot be filesystem links.");
            Directory.CreateDirectory(current);
        }
    }

    /// <summary>Creates or verifies the fixed configuration under the root lease without publishing a partial file.</summary>
    /// <param name="cancellationToken">Cancels before reads or publication; a complete existing configuration is preserved.</param>
    /// <exception cref="OperationCanceledException">The caller canceled between filesystem operations.</exception>
    /// <exception cref="IOException">Configuration storage is linked or unavailable.</exception>
    /// <exception cref="InvalidDataException">Existing configuration does not match this cache's bounds.</exception>
    private void VerifyConfiguration(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Span<byte> expected = stackalloc byte[28];
        _codec.ConfigurationMagic.CopyTo(expected);
        BinaryPrimitives.WriteInt64LittleEndian(expected.Slice(8, 8), MaximumBytes);
        BinaryPrimitives.WriteInt32LittleEndian(expected.Slice(16, 4), MaximumEntries);
        BinaryPrimitives.WriteInt32LittleEndian(expected.Slice(20, 4), ShardCount);
        BinaryPrimitives.WriteInt32LittleEndian(expected.Slice(24, 4), _codec.ConfigurationPayloadLimit);
        var path = Path.Combine(StoragePath, ".configuration");
        if (File.Exists(path))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Disk cache configuration cannot be a filesystem link.");
            using var existing = File.OpenRead(path);
            cancellationToken.ThrowIfCancellationRequested();
            Span<byte> actual = stackalloc byte[28];
            if (existing.Length != actual.Length)
                throw new InvalidDataException("Disk cache configuration is invalid.");
            existing.ReadExactly(actual);
            if (!actual.SequenceEqual(expected))
                throw new InvalidDataException("Disk cache configuration does not match its recorded quotas.");
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var pending = path + ".new";
        File.Delete(pending);
        using (var created = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            created.Write(expected);
            created.Flush(true);
        }

        // Cancellation can leave this private pending file; the next holder removes it before creating configuration.
        cancellationToken.ThrowIfCancellationRequested();
        File.Move(pending, path);
    }

    /// <summary>Reuses clean metadata or recovers one bounded shard after an unobserved mutation.</summary>
    private void EnsureCatalog(DiskCacheShard shard, CancellationToken cancellationToken)
    {
        var (epoch, dirty) = ReadState(shard);
        if (!dirty && epoch != Guid.Empty && shard.Epoch == epoch) return;
        var next = BeginMutation(shard);
        shard.Reset();
        Interlocked.Increment(ref _recoveryScans);
        foreach (var path in Directory.EnumerateFiles(shard.Directory))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            if (IsPendingName(name))
            {
                File.Delete(path);
                continue;
            }

            if (!IsEntryName(name)) continue;
            var file = new FileInfo(path);
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length < _codec.MinimumLength ||
                file.Length > _shardBytes || file.Length > _codec.MaximumLength)
            {
                File.Delete(path);
                continue;
            }

            shard.Set(new DiskCacheEntry(name, file.Length, file.LastWriteTimeUtc.Ticks));
            // Enforce both limits during enumeration, rather than retaining unbounded metadata first.
            Trim(shard, _shardBytes, _shardEntries, cancellationToken);
        }

        CommitMutation(shard, next);
    }

    /// <summary>Reads one indexed entry and removes corrupt cache data without treating it as a source failure.</summary>
    private T? ReadEntry(DiskCacheShard shard, DiskCacheKey key, CancellationToken cancellationToken)
    {
        var name = key.Digest + _codec.Extension;
        if (!shard.Entries.ContainsKey(name)) return null;
        try
        {
            return _codec.Read(Path.Combine(shard.Directory, name), key, _shardBytes, cancellationToken);
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException or FileNotFoundException)
        {
            var epoch = BeginMutation(shard);
            File.Delete(Path.Combine(shard.Directory, name));
            shard.Remove(name);
            CommitMutation(shard, epoch);
            return null;
        }
    }

    /// <summary>Evicts least-recent entries until reserved write space and metadata limits are available.</summary>
    private static void Trim(DiskCacheShard shard, long bytes, int entries, CancellationToken cancellationToken)
    {
        while (shard.Bytes > bytes || shard.Entries.Count > entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var oldest = shard.Order.Min ?? throw new InvalidDataException("Disk cache accounting is inconsistent.");
            File.Delete(Path.Combine(shard.Directory, oldest.Name));
            shard.Remove(oldest.Name);
        }
    }

    /// <summary>Persists recency independently of the entry's content and checksum.</summary>
    private static void Touch(DiskCacheShard shard, string name)
    {
        var previous = shard.Entries[name];
        var ticks = Math.Min(DateTime.MaxValue.Ticks, Math.Max(DateTime.UtcNow.Ticks, shard.LastUse + 1));
        var path = Path.Combine(shard.Directory, name);
        File.SetLastWriteTimeUtc(path, new DateTime(ticks, DateTimeKind.Utc));
        shard.Set(previous with { LastUse = File.GetLastWriteTimeUtc(path).Ticks });
    }

    /// <summary>Marks a shard dirty before any destructive or publishing operation can occur.</summary>
    private static Guid BeginMutation(DiskCacheShard shard)
    {
        shard.Epoch = Guid.Empty;
        var epoch = Guid.NewGuid();
        WriteState(shard, epoch, true);
        return epoch;
    }

    /// <summary>Publishes a clean token only after disk contents and local accounting agree.</summary>
    private static void CommitMutation(DiskCacheShard shard, Guid epoch)
    {
        WriteState(shard, epoch, false);
        shard.Epoch = epoch;
    }

    /// <summary>Reads a bounded mutation marker; absent or interrupted markers require recovery.</summary>
    private static (Guid Epoch, bool Dirty) ReadState(DiskCacheShard shard)
    {
        var path = Path.Combine(shard.Directory, ".state");
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            return (Guid.Empty, true);
        using var stream = File.OpenRead(path);
        Span<byte> bytes = stackalloc byte[25];
        if (stream.Length != bytes.Length) return (Guid.Empty, true);
        stream.ReadExactly(bytes);
        return bytes[..8].SequenceEqual("MTSTATE1"u8) && bytes[24] <= 1
            ? (new Guid(bytes.Slice(8, 16)), bytes[24] != 0)
            : (Guid.Empty, true);
    }

    /// <summary>Flushes a fixed-size marker under the shard lease; incomplete writes are detected on recovery.</summary>
    private static void WriteState(DiskCacheShard shard, Guid epoch, bool dirty)
    {
        Span<byte> bytes = stackalloc byte[25];
        "MTSTATE1"u8.CopyTo(bytes);
        epoch.TryWriteBytes(bytes.Slice(8, 16));
        bytes[24] = dirty ? (byte)1 : (byte)0;
        var path = Path.Combine(shard.Directory, ".state");
        var pending = path + ".new";
        // Unlinking a stale temp never writes through its possible file link. CreateNew rejects races.
        File.Delete(pending);
        using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(true);
        }

        File.Move(pending, path, true);
    }

    /// <summary>Recognizes only this format's fixed lowercase digest filenames.</summary>
    private bool IsEntryName(string name)
    {
        return name.Length == 64 + _codec.Extension.Length &&
               name.EndsWith(_codec.Extension, StringComparison.Ordinal) &&
               name.AsSpan(0, 64).IndexOfAnyExcept("0123456789abcdef".AsSpan()) < 0;
    }

    /// <summary>Recognizes exclusively cache-owned temporary filenames without following directories.</summary>
    private static bool IsPendingName(string name)
    {
        return name.Length == 45 && name.StartsWith(".pending-", StringComparison.Ordinal) &&
               name.EndsWith(".tmp", StringComparison.Ordinal) && Guid.TryParseExact(name.AsSpan(9, 32), "N", out _);
    }

    /// <summary>Distinguishes recoverable cache-storage failures from cancellation and programming errors.</summary>
    private static bool IsStorageFailure(Exception error)
    {
        return error is IOException or UnauthorizedAccessException or InvalidDataException;
    }
}
