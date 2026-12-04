using System.Globalization;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Persists bounded typed entries using one shared quota, lease and recovery implementation.</summary>
/// <remarks>
///     Sixteen digest shards each receive an equal byte and entry quota. A shard's OS file lease and
///     durable mutation token coordinate multiple instances and recover interrupted writes. Ordinary
///     local operations reuse its bounded catalog; only first use or a foreign/interrupted mutation
///     rescans that shard. Unused capacity in another shard is deliberately not borrowed.
///     Every read and store re-reads the 28-byte root record before it touches a shard and again under the shard's
///     lease. A record changed by another instance or process therefore takes effect on that instance's next request:
///     a lowered quota is adopted and an over-quota shard is trimmed before it is read, and a recorded Off returns a
///     miss (or <see cref="DiskCacheStoreResult.Off" />) without opening, touching or serving any entry, even when an
///     interrupted removal left entry files behind.
/// </remarks>
internal sealed class BoundedDiskCache<T> where T : class
{
    private const int ShardCount = DiskCacheQuota.ShardCount;
    private const int MetadataReserve = DiskCacheQuota.MetadataReserve;
    private readonly IDiskCacheCodec<T> _codec;
    private readonly DiskCacheQuota _defaultQuota;
    private readonly DiskCachePolicy _policy;
    private readonly DiskCacheShard[] _shards;
    private string? _lastError;
    private DiskCacheQuota _quota;
    private long _recoveryScans;

    /// <summary>Opens a dedicated cache directory with recorded, process-consistent quota settings.</summary>
    /// <param name="directory">The application's cache directory, separate from sources and user exports.</param>
    /// <param name="codec">The trusted entry codec and its fixed storage format.</param>
    /// <param name="maximumBytes">Logical file-byte budget, including 1 KiB reserved for internal metadata.</param>
    /// <param name="maximumEntries">Total entry bound; each shard receives the rounded-down one-sixteenth share.</param>
    /// <param name="cancellationToken">Cancels root lease admission and initialization between filesystem operations.</param>
    /// <param name="policy">The format's full-shard and recency rule; null keeps eviction and per-hit recency.</param>
    /// <exception cref="ArgumentOutOfRangeException">The quotas cannot accommodate sixteen minimum-size entries.</exception>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">Storage metadata is corrupt or records different quotas.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Initialization was canceled; complete prior configuration remains
    ///     reusable.
    /// </exception>
    /// <remarks>
    ///     This strict form refuses a folder whose record differs from the given quotas, as every earlier build does.
    ///     After it opens, it follows later record changes like any other instance.
    ///     Synchronous filesystem calls cannot be interrupted. For P path characters and C components, directory
    ///     traversal takes O(P*C) string work and O(P) auxiliary storage, plus external filesystem costs; configuration and
    ///     shard initialization have fixed bounds. Root lease contention retains its
    ///     two-second retry budget and observes cancellation between attempts.
    /// </remarks>
    public BoundedDiskCache(string directory, IDiskCacheCodec<T> codec, long maximumBytes,
        int maximumEntries, CancellationToken cancellationToken = default, DiskCachePolicy? policy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(codec);
        _codec = codec;
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes,
            MetadataReserve + ShardCount * (long)codec.MinimumLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumEntries, ShardCount);
        cancellationToken.ThrowIfCancellationRequested();
        _policy = policy ?? DiskCachePolicy.Evicting;
        StoragePath = Path.GetFullPath(directory);
        _defaultQuota = new DiskCacheQuota(maximumBytes, maximumEntries);
        _quota = _defaultQuota;
        EnsureDirectory(StoragePath, cancellationToken);
        using (DiskCacheFileLease.Acquire(Path.Combine(StoragePath, ".lease"), cancellationToken))
        {
            VerifyConfiguration(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _shards = CreateShards(StoragePath);
    }

    /// <summary>Creates an instance over a folder whose record was already read under the root lease.</summary>
    /// <param name="storagePath">The absolute, verified cache root.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="recorded">The usable recorded quota.</param>
    /// <param name="defaults">The quota written if the record later disappears.</param>
    /// <param name="policy">The format's full-shard and recency rule.</param>
    private BoundedDiskCache(string storagePath, IDiskCacheCodec<T> codec, DiskCacheQuota recorded,
        DiskCacheQuota defaults, DiskCachePolicy policy)
    {
        _codec = codec;
        _policy = policy;
        StoragePath = storagePath;
        _defaultQuota = defaults;
        _quota = recorded;
        _shards = CreateShards(StoragePath);
    }

    /// <summary>The absolute directory owned by this cache.</summary>
    public string StoragePath { get; }

    /// <summary>The total logical file-byte ceiling last observed in the record; zero while it records Off.</summary>
    public long MaximumBytes => Volatile.Read(ref _quota).Bytes;

    /// <summary>The total entry-count ceiling last observed in the record; zero while it records Off.</summary>
    public int MaximumEntries => Volatile.Read(ref _quota).Entries;

    /// <summary>Whether the record said Off when this instance last read it.</summary>
    public bool IsOff => Volatile.Read(ref _quota).IsOff;

    /// <summary>The number of shard recovery scans performed by this instance, for performance verification.</summary>
    public long RecoveryScans => Interlocked.Read(ref _recoveryScans);

    /// <summary>The latest recoverable storage failure; it never retains an exception or a source.</summary>
    public string? LastError => Volatile.Read(ref _lastError);

    /// <summary>Opens a folder at whatever limit it records, writing the defaults when it has no record yet.</summary>
    /// <param name="directory">The application's dedicated cache directory.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="defaultBytes">The byte budget recorded for a new folder.</param>
    /// <param name="defaultEntries">The entry bound recorded for a new folder.</param>
    /// <param name="policy">The format's full-shard and recency rule.</param>
    /// <param name="cancellationToken">Cancels root lease admission and initialization between filesystem operations.</param>
    /// <returns>The instance, or null when the record says Off (no instance is constructed for Off).</returns>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">The record is corrupt, belongs to another layout or records an unusable quota.</exception>
    /// <exception cref="OperationCanceledException">Opening was canceled.</exception>
    public static BoundedDiskCache<T>? Open(string directory, IDiskCacheCodec<T> codec, long defaultBytes,
        int defaultEntries, DiskCachePolicy policy, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(policy);
        var defaults = new DiskCacheQuota(defaultBytes, defaultEntries);
        defaults.Validate(codec.MinimumLength, false);
        cancellationToken.ThrowIfCancellationRequested();
        var root = Path.GetFullPath(directory);
        EnsureDirectory(root, cancellationToken);
        DiskCacheQuota recorded;
        using (DiskCacheFileLease.Acquire(Path.Combine(root, ".lease"), cancellationToken))
        {
            recorded = DiskCacheConfiguration.Read(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit)
                       ?? defaults;
            if (ReferenceEquals(recorded, defaults))
            {
                DiskCacheConfiguration.Write(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit, defaults,
                    cancellationToken);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (recorded.IsOff)
        {
            return null;
        }

        RequireUsable(recorded, codec);
        return new BoundedDiskCache<T>(root, codec, recorded, defaults, policy);
    }

    /// <summary>Reads a folder's record without a lease, an instance or creating anything.</summary>
    /// <param name="directory">The cache directory.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <returns>The recorded quota, Off, or null when the folder or its record does not exist.</returns>
    /// <exception cref="IOException">The record is linked or unreadable.</exception>
    /// <exception cref="InvalidDataException">The record is malformed.</exception>
    public static DiskCacheQuota? ReadRecorded(string directory, IDiskCacheCodec<T> codec)
    {
        var root = Path.GetFullPath(directory);
        return Directory.Exists(root)
            ? DiskCacheConfiguration.Read(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit)
            : null;
    }

    /// <summary>Records a new limit for a folder, then removes entries until every shard fits it.</summary>
    /// <param name="directory">The cache directory; created when absent.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="target">The new quota, or Off.</param>
    /// <param name="removed">Receives (removed, estimated total) after each removed entry; may be null.</param>
    /// <param name="cancellationToken">Observed between files; completed removals stay removed.</param>
    /// <remarks>
    ///     Raising or lowering writes the record first, so every instance adopts it on its next request; lowering then
    ///     removes the entries used longest ago, shard by shard. Off is also written first: no instance serves an entry
    ///     after that, and the removal that follows deletes every entry. Leaving Off removes any entries an interrupted
    ///     removal left behind while the record still says Off, then writes the new limit, so the cache starts empty.
    ///     A shard left over quota by cancellation is finished by the next request, store or scan that reaches it.
    ///     An unreadable record is replaced.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The target is neither Off nor a usable quota.</exception>
    /// <exception cref="IOException">Storage is unavailable, linked or a lease stays unavailable.</exception>
    /// <exception cref="OperationCanceledException">The change was canceled between filesystem operations.</exception>
    public static void ApplyQuota(string directory, IDiskCacheCodec<T> codec, DiskCacheQuota target,
        Action<long, long>? removed, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(target);
        target.Validate(codec.MinimumLength, true);
        cancellationToken.ThrowIfCancellationRequested();
        var root = Path.GetFullPath(directory);
        EnsureDirectory(root, cancellationToken);
        bool leavingOff;
        using (DiskCacheFileLease.Acquire(Path.Combine(root, ".lease"), cancellationToken))
        {
            DiskCacheQuota? current;
            try
            {
                current = DiskCacheConfiguration.Read(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit);
            }
            catch (InvalidDataException)
            {
                current = null;
            }

            leavingOff = current?.IsOff == true && !target.IsOff;
            if (!leavingOff)
            {
                DiskCacheConfiguration.Write(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit, target,
                    cancellationToken);
            }
        }

        RemoveToFit(CreateShards(root), codec, leavingOff ? DiskCacheQuota.Off : target, removed, cancellationToken);
        if (!leavingOff)
        {
            return;
        }

        using (DiskCacheFileLease.Acquire(Path.Combine(root, ".lease"), cancellationToken))
        {
            DiskCacheConfiguration.Write(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit, target,
                cancellationToken);
        }
    }

    /// <summary>Clears a folder's entries without an instance, for example while it records Off.</summary>
    /// <param name="directory">The cache directory; nothing is created when it is absent.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="removed">Receives (removed, estimated total) after each removed entry; may be null.</param>
    /// <param name="cancellationToken">Observed between files; completed removals stay removed.</param>
    /// <exception cref="IOException">An owned entry cannot be removed or a lease stays unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease file contains unexpected data.</exception>
    public static void ClearDirectory(string directory, IDiskCacheCodec<T> codec, Action<long, long>? removed,
        CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(directory);
        cancellationToken.ThrowIfCancellationRequested();
        if (!Directory.Exists(root))
        {
            return;
        }

        ClearShards(CreateShards(root), codec, removed, cancellationToken);
    }

    /// <summary>Writes the given quota as the folder's record, replacing an unreadable one.</summary>
    /// <param name="directory">The cache directory, which must exist.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="quota">The usable quota to record.</param>
    /// <param name="cancellationToken">Cancels lease admission.</param>
    /// <exception cref="IOException">The record cannot be written.</exception>
    public static void RepairConfiguration(string directory, IDiskCacheCodec<T> codec, DiskCacheQuota quota,
        CancellationToken cancellationToken)
    {
        quota.Validate(codec.MinimumLength, false);
        var root = Path.GetFullPath(directory);
        EnsureDirectory(root, cancellationToken);
        using var lease = DiskCacheFileLease.Acquire(Path.Combine(root, ".lease"), cancellationToken);
        DiskCacheConfiguration.Write(root, codec.ConfigurationMagic, codec.ConfigurationPayloadLimit, quota,
            cancellationToken);
    }

    /// <summary>Counts committed entry files without leases, catalogs or any change, for a folder that is Off.</summary>
    /// <param name="directory">The cache directory.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <returns>The entry file bytes and count found by one listing.</returns>
    public static (long Bytes, long Count) ListEntries(string directory, IDiskCacheCodec<T> codec)
    {
        var root = Path.GetFullPath(directory);
        long bytes = 0, count = 0;
        if (!Directory.Exists(root))
        {
            return (bytes, count);
        }

        foreach (var shard in CreateShards(root))
        {
            if (!Directory.Exists(shard.Directory))
            {
                continue;
            }

            foreach (var file in new DirectoryInfo(shard.Directory).EnumerateFiles())
            {
                if (!TryParseEntryName(file.Name, codec, out _))
                {
                    continue;
                }

                bytes += file.Length;
                count++;
            }
        }

        return (bytes, count);
    }

    /// <summary>Re-reads the record and adopts it, without touching any shard.</summary>
    /// <returns>The quota now in force, or Off.</returns>
    /// <exception cref="IOException">The record is linked or unreadable.</exception>
    /// <exception cref="InvalidDataException">The record is malformed or records an unusable quota.</exception>
    public DiskCacheQuota Refresh(CancellationToken cancellationToken = default)
    {
        return ObserveConfiguration(cancellationToken);
    }

    /// <summary>Returns independently owned values on a valid hit, or null for a missing, corrupt or unavailable entry.</summary>
    /// <param name="key">The complete immutable source, companion and recipe identity.</param>
    /// <param name="cancellationToken">Cancels lease waiting or bounded reads.</param>
    /// <returns>A caller-owned value. The caller must still check its current source and realization before publication.</returns>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <remarks>While the record says Off this returns null before it creates, opens or touches anything in a shard.</remarks>
    public T? TryRead(DiskCacheKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();
        var shard = GetShard(key);
        FileStream? lease = null;
        try
        {
            if (ObserveConfiguration(cancellationToken).IsOff)
            {
                return null;
            }

            EnsureDirectory(shard.Directory, cancellationToken);
            lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            // The second read is ordered after the lease: an Off published before this point is always seen.
            var quota = ObserveConfiguration(cancellationToken);
            if (quota.IsOff)
            {
                return null;
            }

            EnsureCatalog(shard, quota, cancellationToken);
            TrimOverQuota(shard, quota, cancellationToken);
            var value = ReadEntry(shard, key, quota, cancellationToken);
            if (value is null)
            {
                return null;
            }

            if (!NeedsTouch(shard, key.Value))
            {
                return value;
            }

            var epoch = BeginMutation(shard, cancellationToken);
            Touch(shard, key.Value);
            CommitMutation(shard, epoch, cancellationToken);
            return value;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            if (lease is not null)
            {
                shard.Epoch = Guid.Empty;
            }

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
    /// <returns>False when the value is not saved for any reason; preview success is independent.</returns>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public bool TryStore(DiskCacheKey key, T value, CancellationToken cancellationToken = default)
    {
        return Store(key, value, cancellationToken) is DiskCacheStoreResult.Stored
            or DiskCacheStoreResult.AlreadyStored;
    }

    /// <summary>Stores a positive result and says why it was or was not saved.</summary>
    /// <param name="key">The complete identity; producers must change it when any value-producing input changes.</param>
    /// <param name="value">The positive value; mutable input storage is copied before publication.</param>
    /// <param name="cancellationToken">Cancels before publication; a valid prior entry for this key is preserved.</param>
    /// <returns>The outcome; only <see cref="DiskCacheStoreResult.Unavailable" /> sets <see cref="LastError" />.</returns>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <remarks>
    ///     A refusing format returns <see cref="DiskCacheStoreResult.Full" /> for a shard at its byte or entry bound and
    ///     deletes nothing; an evicting format removes its least recently used entries to make room, as before.
    /// </remarks>
    public DiskCacheStoreResult Store(DiskCacheKey key, T value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();
        var length = _codec.GetLength(value);
        if (length < _codec.MinimumLength || length > _codec.MaximumLength)
        {
            return DiskCacheStoreResult.TooLarge;
        }

        var shard = GetShard(key);
        string? pending = null;
        FileStream? lease = null;
        try
        {
            var observed = ObserveConfiguration(cancellationToken);
            if (observed.IsOff)
            {
                return DiskCacheStoreResult.Off;
            }

            if (length > observed.ShardBytes)
            {
                return DiskCacheStoreResult.TooLarge;
            }

            EnsureDirectory(shard.Directory, cancellationToken);
            lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            var quota = ObserveConfiguration(cancellationToken);
            if (quota.IsOff)
            {
                return DiskCacheStoreResult.Off;
            }

            if (length > quota.ShardBytes)
            {
                return DiskCacheStoreResult.TooLarge;
            }

            EnsureCatalog(shard, quota, cancellationToken);
            TrimOverQuota(shard, quota, cancellationToken);
            if (ReadEntry(shard, key, quota, cancellationToken) is not null)
            {
                return DiskCacheStoreResult.AlreadyStored;
            }

            if (_policy.RefuseWhenFull &&
                (shard.Bytes + length > quota.ShardBytes || shard.Count >= quota.ShardEntries))
            {
                return DiskCacheStoreResult.Full;
            }

            var snapshot = _codec.Snapshot(value);
            cancellationToken.ThrowIfCancellationRequested();
            var epoch = BeginMutation(shard, cancellationToken);
            if (!_policy.RefuseWhenFull)
            {
                Trim(shard, _codec, quota.ShardBytes - length, quota.ShardEntries - 1, null, cancellationToken);
            }

            pending = Path.Combine(shard.Directory, ".pending-" + Guid.NewGuid().ToString("N") + ".tmp");
            _codec.Write(pending, key, snapshot, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var final = EntryPath(shard, key.Value);
            File.Move(pending, final);
            pending = null;
            shard.Set(key.Value, new DiskCacheEntry(length, File.GetLastWriteTimeUtc(final).Ticks));
            Touch(shard, key.Value);
            // The entry has been published. Finish the clean marker even if the caller cancels now.
            CommitMutation(shard, epoch, CancellationToken.None);
            return DiskCacheStoreResult.Stored;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            if (lease is not null)
            {
                shard.Epoch = Guid.Empty;
            }

            Volatile.Write(ref _lastError, error.Message);
            return DiskCacheStoreResult.Unavailable;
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
    /// <param name="cancellationToken">Cancels between files; already removed entries stay removed.</param>
    /// <param name="removed">Receives (removed, estimated total) after each removed entry; may be null.</param>
    /// <remarks>
    ///     Concurrent later requests may repopulate a cleared shard. This operation does not retire browser sources.
    ///     A canceled clear leaves its current shard marked dirty, so every instance rescans that shard before it serves
    ///     from it again; shards it never reached keep their entries and catalogs.
    /// </remarks>
    /// <exception cref="IOException">An owned cache entry cannot be removed or a lease remains unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease file contains unexpected data.</exception>
    public void Clear(CancellationToken cancellationToken = default, Action<long, long>? removed = null)
    {
        ClearShards(_shards, _codec, removed, cancellationToken);
    }

    /// <summary>Measures committed entries in every shard under its lease, adopting the current record first.</summary>
    /// <param name="cancellationToken">Cancels between shards and during a recovery scan.</param>
    /// <returns>The measurement; an Off record returns a listing of whatever entry files remain.</returns>
    /// <exception cref="IOException">Storage is unavailable or a lease stays unavailable.</exception>
    /// <exception cref="InvalidDataException">The record or a lease is malformed.</exception>
    public DiskCacheUsage Measure(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        long bytes = 0, count = 0;
        var full = 0;
        var quota = ObserveConfiguration(cancellationToken);
        foreach (var shard in _shards)
        {
            if (quota.IsOff)
            {
                break;
            }

            cancellationToken.ThrowIfCancellationRequested();
            EnsureDirectory(shard.Directory, cancellationToken);
            using var lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            quota = ObserveConfiguration(cancellationToken);
            if (quota.IsOff)
            {
                break;
            }

            try
            {
                EnsureCatalog(shard, quota, cancellationToken);
                TrimOverQuota(shard, quota, cancellationToken);
            }
            catch
            {
                shard.Epoch = Guid.Empty;
                throw;
            }

            bytes += shard.Bytes;
            count += shard.Count;
            if (IsFull(shard, quota))
            {
                full++;
            }
        }

        if (!quota.IsOff)
        {
            return new DiskCacheUsage(quota, bytes, count, full);
        }

        var listed = ListEntries(StoragePath, _codec);
        return new DiskCacheUsage(DiskCacheQuota.Off, listed.Bytes, listed.Count, 0);
    }

    /// <summary>Whether a shard cannot take another entry the size of its largest, or is at its entry bound.</summary>
    /// <param name="shard">A current catalog.</param>
    /// <param name="quota">The quota in force.</param>
    /// <returns>The display estimate used for Full and Nearly full.</returns>
    private static bool IsFull(DiskCacheShard shard, DiskCacheQuota quota)
    {
        if (shard.Count >= quota.ShardEntries)
        {
            return true;
        }

        return shard.Count > 0 && quota.ShardBytes - shard.Bytes < shard.LargestEntry();
    }

    /// <summary>Selects a fixed quota shard from the digest, without trusting input paths.</summary>
    private DiskCacheShard GetShard(DiskCacheKey key)
    {
        return _shards[key.DigestBytes[0] & (ShardCount - 1)];
    }

    /// <summary>Builds the sixteen shard catalogs beneath a root.</summary>
    /// <param name="root">The absolute cache root.</param>
    /// <returns>Empty catalogs that rescan on first use.</returns>
    private static DiskCacheShard[] CreateShards(string root)
    {
        return Enumerable.Range(0, ShardCount)
            .Select(index => new DiskCacheShard(Path.Combine(root, index.ToString("x2",
                CultureInfo.InvariantCulture)))).ToArray();
    }

    /// <summary>The committed entry path for a digest.</summary>
    private string EntryPath(DiskCacheShard shard, DiskCacheDigest digest)
    {
        return EntryPath(shard, digest, _codec);
    }

    /// <summary>The committed entry path for a digest under a format's extension.</summary>
    private static string EntryPath(DiskCacheShard shard, DiskCacheDigest digest, IDiskCacheCodec<T> codec)
    {
        return Path.Combine(shard.Directory, digest.ToHex() + codec.Extension);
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
            {
                throw new IOException("Disk cache directories cannot be filesystem links.");
            }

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
        Span<byte> expected = stackalloc byte[DiskCacheConfiguration.Length];
        DiskCacheConfiguration.Encode(_codec.ConfigurationMagic, _codec.ConfigurationPayloadLimit, _defaultQuota,
            expected);
        var path = DiskCacheConfiguration.PathFor(StoragePath);
        if (File.Exists(path))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("Disk cache configuration cannot be a filesystem link.");
            }

            using var existing = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            cancellationToken.ThrowIfCancellationRequested();
            Span<byte> actual = stackalloc byte[DiskCacheConfiguration.Length];
            if (existing.Length != actual.Length)
            {
                throw new InvalidDataException("Disk cache configuration is invalid.");
            }

            existing.ReadExactly(actual);
            if (!actual.SequenceEqual(expected))
            {
                throw new InvalidDataException("Disk cache configuration does not match its recorded quotas.");
            }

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

    /// <summary>Reads the record and adopts it; a record removed by hand is restored at this instance's defaults.</summary>
    /// <param name="cancellationToken">Cancels root lease admission when the record must be restored.</param>
    /// <returns>The quota in force, or Off.</returns>
    /// <exception cref="IOException">The record is linked or unreadable.</exception>
    /// <exception cref="InvalidDataException">The record is malformed or records an unusable quota.</exception>
    private DiskCacheQuota ObserveConfiguration(CancellationToken cancellationToken)
    {
        var recorded = DiskCacheConfiguration.Read(StoragePath, _codec.ConfigurationMagic,
            _codec.ConfigurationPayloadLimit);
        if (recorded is null)
        {
            EnsureDirectory(StoragePath, cancellationToken);
            using var lease = DiskCacheFileLease.Acquire(Path.Combine(StoragePath, ".lease"), cancellationToken);
            recorded = DiskCacheConfiguration.Read(StoragePath, _codec.ConfigurationMagic,
                _codec.ConfigurationPayloadLimit);
            if (recorded is null)
            {
                DiskCacheConfiguration.Write(StoragePath, _codec.ConfigurationMagic, _codec.ConfigurationPayloadLimit,
                    _defaultQuota, cancellationToken);
                recorded = _defaultQuota;
            }
        }

        if (!recorded.IsOff)
        {
            RequireUsable(recorded, _codec);
        }

        var previous = Volatile.Read(ref _quota);
        if (previous != recorded)
        {
            Volatile.Write(ref _quota, recorded);
        }

        return recorded;
    }

    /// <summary>Rejects a recorded quota that a strict constructor would refuse to create.</summary>
    /// <exception cref="InvalidDataException">The recorded quota cannot hold sixteen minimum entries.</exception>
    private static void RequireUsable(DiskCacheQuota quota, IDiskCacheCodec<T> codec)
    {
        if (quota.Bytes < MetadataReserve + ShardCount * (long)codec.MinimumLength || quota.Entries < ShardCount)
        {
            throw new InvalidDataException("Disk cache configuration records an unusable quota.");
        }
    }

    /// <summary>Reuses clean metadata or recovers one bounded shard after an unobserved mutation.</summary>
    private void EnsureCatalog(DiskCacheShard shard, DiskCacheQuota quota, CancellationToken cancellationToken)
    {
        var (epoch, dirty) = ReadState(shard);
        if (!dirty && epoch != Guid.Empty && shard.Epoch == epoch)
        {
            return;
        }

        var next = BeginMutation(shard, cancellationToken);
        Interlocked.Increment(ref _recoveryScans);
        ScanShard(shard, _codec, quota, null, cancellationToken);
        CommitMutation(shard, next, cancellationToken);
    }

    /// <summary>Rebuilds one shard catalog from a single listing and enforces the quota.</summary>
    /// <param name="shard">The leased shard; its catalog is replaced.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="quota">The quota in force; Off removes every entry.</param>
    /// <param name="removed">Called once per removed entry; may be null.</param>
    /// <param name="cancellationToken">Observed between files.</param>
    /// <remarks>
    ///     Sizes, attributes and times come from the directory listing itself, with no per-file metadata call. The
    ///     catalog is trimmed whenever it reaches twice its bound, so a scan of an over-quota folder holds at most twice
    ///     the shard's metadata.
    /// </remarks>
    private static void ScanShard(DiskCacheShard shard, IDiskCacheCodec<T> codec, DiskCacheQuota quota,
        Action? removed, CancellationToken cancellationToken)
    {
        shard.Reset();
        var entryLimit = 2L * Math.Max(quota.ShardEntries, 32);
        var byteLimit = 2 * quota.ShardBytes + codec.MaximumLength;
        foreach (var file in new DirectoryInfo(shard.Directory).EnumerateFiles())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = file.Name;
            if (IsPendingName(name))
            {
                file.Delete();
                continue;
            }

            if (!TryParseEntryName(name, codec, out var digest))
            {
                continue;
            }

            // Under Off every entry is removed by the ordered trim below, so a cancellation lands between files in use order.
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length < codec.MinimumLength ||
                (!quota.IsOff && file.Length > quota.ShardBytes) || file.Length > codec.MaximumLength)
            {
                file.Delete();
                removed?.Invoke();
                continue;
            }

            shard.Set(digest, new DiskCacheEntry(file.Length, file.LastWriteTimeUtc.Ticks));
            if (shard.Count >= entryLimit || shard.Bytes >= byteLimit)
            {
                Trim(shard, codec, quota.ShardBytes, quota.ShardEntries, removed, cancellationToken);
            }
        }

        Trim(shard, codec, quota.ShardBytes, quota.ShardEntries, removed, cancellationToken);
    }

    /// <summary>Trims a current catalog that a lowered record left over its quota.</summary>
    private void TrimOverQuota(DiskCacheShard shard, DiskCacheQuota quota, CancellationToken cancellationToken)
    {
        if (shard.Bytes <= quota.ShardBytes && shard.Count <= quota.ShardEntries)
        {
            return;
        }

        var epoch = BeginMutation(shard, cancellationToken);
        Trim(shard, _codec, quota.ShardBytes, quota.ShardEntries, null, cancellationToken);
        CommitMutation(shard, epoch, cancellationToken);
    }

    /// <summary>Visits every shard, removing the entries used longest ago until each fits the quota.</summary>
    /// <param name="shards">Catalogs for the folder's shards.</param>
    /// <param name="codec">The trusted entry codec.</param>
    /// <param name="quota">The target quota; Off removes every entry.</param>
    /// <param name="removed">Receives (removed, estimated total); may be null.</param>
    /// <param name="cancellationToken">Observed between files.</param>
    /// <remarks>
    ///     Only shards whose unleased listing needs a removal are visited, so raising a limit changes no shard and makes
    ///     no instance rescan. A store that was already admitted under the old quota can still leave a shard over the new
    ///     one; the next request there trims it (every request adopts the record first).
    /// </remarks>
    private static void RemoveToFit(DiskCacheShard[] shards, IDiskCacheCodec<T> codec, DiskCacheQuota quota,
        Action<long, long>? removed, CancellationToken cancellationToken)
    {
        var planned = EstimateRemovals(shards, codec, quota, cancellationToken);
        var total = planned.Sum();
        long done = 0;
        Action? count = removed is null
            ? null
            : () =>
            {
                done++;
                removed(done, Math.Max(total, done));
            };
        for (var index = 0; index < shards.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var shard = shards[index];
            if (planned[index] == 0 || !Directory.Exists(shard.Directory))
            {
                continue;
            }

            EnsureDirectory(shard.Directory, cancellationToken);
            using var lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            var epoch = BeginMutation(shard, cancellationToken);
            ScanShard(shard, codec, quota, count, cancellationToken);
            CommitMutation(shard, epoch, cancellationToken);
        }
    }

    /// <summary>Estimates how many entries a quota change removes, from one unleased listing per shard.</summary>
    /// <returns>Per-shard estimates; their sum is the progress total. Concurrent writers can change the actual count.</returns>
    private static long[] EstimateRemovals(DiskCacheShard[] shards, IDiskCacheCodec<T> codec, DiskCacheQuota quota,
        CancellationToken cancellationToken)
    {
        var planned = new long[shards.Length];
        for (var index = 0; index < shards.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var shard = shards[index];
            if (!Directory.Exists(shard.Directory))
            {
                continue;
            }

            EnsureDirectory(shard.Directory, cancellationToken);
            var entries = new List<(long Length, long LastUse, DiskCacheDigest Digest)>();
            foreach (var file in new DirectoryInfo(shard.Directory).EnumerateFiles())
            {
                if (TryParseEntryName(file.Name, codec, out var digest))
                {
                    entries.Add((file.Length, file.LastWriteTimeUtc.Ticks, digest));
                }
            }

            entries.Sort(static (x, y) =>
            {
                var time = x.LastUse.CompareTo(y.LastUse);
                return time == 0 ? x.Digest.CompareTo(y.Digest) : time;
            });
            var bytes = entries.Sum(static entry => entry.Length);
            var remaining = entries.Count;
            foreach (var entry in entries)
            {
                if (bytes <= quota.ShardBytes && remaining <= quota.ShardEntries)
                {
                    break;
                }

                bytes -= entry.Length;
                remaining--;
                planned[index]++;
            }
        }

        return planned;
    }

    /// <summary>Removes entry and pending files shard by shard under each lease.</summary>
    private static void ClearShards(DiskCacheShard[] shards, IDiskCacheCodec<T> codec, Action<long, long>? removed,
        CancellationToken cancellationToken)
    {
        long total = 0;
        if (removed is not null)
        {
            foreach (var shard in shards)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Directory.Exists(shard.Directory))
                {
                    continue;
                }

                EnsureDirectory(shard.Directory, cancellationToken);
                total += new DirectoryInfo(shard.Directory).EnumerateFiles()
                    .Count(file => TryParseEntryName(file.Name, codec, out _));
            }
        }

        long done = 0;
        foreach (var shard in shards)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(shard.Directory))
            {
                continue;
            }

            EnsureDirectory(shard.Directory, cancellationToken);
            using var lease = DiskCacheFileLease.Acquire(Path.Combine(shard.Directory, ".lease"), cancellationToken);
            var epoch = BeginMutation(shard, cancellationToken);
            foreach (var path in Directory.EnumerateFiles(shard.Directory))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(path);
                if (IsPendingName(name))
                {
                    File.Delete(path);
                    continue;
                }

                if (!TryParseEntryName(name, codec, out _))
                {
                    continue;
                }

                File.Delete(path);
                done++;
                removed?.Invoke(done, Math.Max(total, done));
            }

            shard.Reset();
            CommitMutation(shard, epoch, cancellationToken);
        }
    }

    /// <summary>Reads one indexed entry and removes corrupt cache data without treating it as a source failure.</summary>
    private T? ReadEntry(DiskCacheShard shard, DiskCacheKey key, DiskCacheQuota quota,
        CancellationToken cancellationToken)
    {
        if (!shard.Entries.ContainsKey(key.Value))
        {
            return null;
        }

        var path = EntryPath(shard, key.Value);
        try
        {
            return _codec.Read(path, key, quota.ShardBytes, cancellationToken);
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException or FileNotFoundException)
        {
            var epoch = BeginMutation(shard, cancellationToken);
            File.Delete(path);
            shard.Remove(key.Value);
            CommitMutation(shard, epoch, cancellationToken);
            return null;
        }
    }

    /// <summary>Evicts least-recent entries until the given space and metadata limits are available.</summary>
    /// <param name="shard">The leased catalog.</param>
    /// <param name="codec">The trusted entry codec, for the entry filenames.</param>
    /// <param name="bytes">The largest committed byte total allowed afterward.</param>
    /// <param name="entries">The largest entry count allowed afterward.</param>
    /// <param name="removed">Called once per removed entry; may be null.</param>
    /// <param name="cancellationToken">Observed between files.</param>
    private static void Trim(DiskCacheShard shard, IDiskCacheCodec<T> codec, long bytes, int entries, Action? removed,
        CancellationToken cancellationToken)
    {
        if (shard.Bytes <= bytes && shard.Count <= entries)
        {
            return;
        }

        var ordered = shard.OrderedByUse();
        var index = 0;
        while (shard.Bytes > bytes || shard.Count > entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index >= ordered.Length)
            {
                throw new InvalidDataException("Disk cache accounting is inconsistent.");
            }

            var oldest = ordered[index++].Key;
            File.Delete(EntryPath(shard, oldest, codec));
            shard.Remove(oldest);
            removed?.Invoke();
        }
    }

    /// <summary>Whether a hit must rewrite its persisted use time under this format's recency resolution.</summary>
    private bool NeedsTouch(DiskCacheShard shard, DiskCacheDigest digest)
    {
        if (_policy.RecencyResolution <= TimeSpan.Zero)
        {
            return true;
        }

        return DateTime.UtcNow.Ticks - shard.Entries[digest].LastUse >= _policy.RecencyResolution.Ticks;
    }

    /// <summary>Persists recency independently of the entry's content and checksum.</summary>
    private void Touch(DiskCacheShard shard, DiskCacheDigest digest)
    {
        var previous = shard.Entries[digest];
        var ticks = Math.Min(DateTime.MaxValue.Ticks, Math.Max(DateTime.UtcNow.Ticks, shard.LastUse + 1));
        var path = EntryPath(shard, digest);
        File.SetLastWriteTimeUtc(path, new DateTime(ticks, DateTimeKind.Utc));
        shard.Set(digest, previous with { LastUse = File.GetLastWriteTimeUtc(path).Ticks });
    }

    /// <summary>Marks a shard dirty before any destructive or publishing operation can occur.</summary>
    private static Guid BeginMutation(DiskCacheShard shard, CancellationToken cancellationToken)
    {
        shard.Epoch = Guid.Empty;
        var epoch = Guid.NewGuid();
        WriteState(shard, epoch, true, cancellationToken);
        return epoch;
    }

    /// <summary>Publishes a clean token only after disk contents and local accounting agree.</summary>
    private static void CommitMutation(DiskCacheShard shard, Guid epoch, CancellationToken cancellationToken)
    {
        WriteState(shard, epoch, false, cancellationToken);
        shard.Epoch = epoch;
    }

    /// <summary>Reads a bounded mutation marker; absent or interrupted markers require recovery.</summary>
    private static (Guid Epoch, bool Dirty) ReadState(DiskCacheShard shard)
    {
        var path = Path.Combine(shard.Directory, ".state");
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            return (Guid.Empty, true);
        }

        using var stream = File.OpenRead(path);
        Span<byte> bytes = stackalloc byte[25];
        if (stream.Length != bytes.Length)
        {
            return (Guid.Empty, true);
        }

        stream.ReadExactly(bytes);
        return bytes[..8].SequenceEqual("MTSTATE1"u8) && bytes[24] <= 1
            ? (new Guid(bytes.Slice(8, 16)), bytes[24] != 0)
            : (Guid.Empty, true);
    }

    /// <summary>Flushes a fixed-size marker under the shard lease; incomplete writes are detected on recovery.</summary>
    private static void WriteState(DiskCacheShard shard, Guid epoch, bool dirty, CancellationToken cancellationToken)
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

        DiskCacheFileLease.ReplaceMetadata(pending, path, cancellationToken);
    }

    /// <summary>Recognizes only this format's fixed lowercase digest filenames and parses their digest.</summary>
    private static bool TryParseEntryName(string name, IDiskCacheCodec<T> codec, out DiskCacheDigest digest)
    {
        digest = default;
        return name.Length == 64 + codec.Extension.Length &&
               name.EndsWith(codec.Extension, StringComparison.Ordinal) &&
               DiskCacheDigest.TryParse(name.AsSpan(0, 64), out digest);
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
