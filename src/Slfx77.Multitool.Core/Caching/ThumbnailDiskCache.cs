using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Persists bounded thumbnail pixels independently of browser generations and native controls.</summary>
/// <remarks>
///     Sixteen digest shards receive equal byte and entry quotas. Their shared storage engine
///     coordinates processes and recovers interrupted mutations without borrowing unused capacity from other shards.
///     At its limit the cache stops saving: a store into a full shard returns <see cref="ThumbnailStoreOutcome.Full" />
///     and nothing is evicted, so new thumbnails are drawn when shown. A hit records its use at most once a day.
///     The limit is the folder's 28-byte record:
///     <see cref="ApplyLimit(string, ThumbnailCacheLimit, IProgress{ThumbnailCacheProgress}, CancellationToken)" />
///     changes it for every instance and process, and every read and store re-reads it. Existing thumbnail files and
///     the record layout remain compatible; a folder at the default limit still opens in earlier builds.
/// </remarks>
public sealed class ThumbnailDiskCache
{
    /// <summary>The initial per-application limit, including internal metadata and temporary entries.</summary>
    public const long DefaultMaximumBytes = 512L * 1024 * 1024;

    /// <summary>The initial metadata and entry-count bound across all shards.</summary>
    public const int DefaultMaximumEntries = 16384;

    private static readonly ThumbnailDiskCacheCodec Codec = new();
    private readonly BoundedDiskCache<DecodedImage> _storage;

    /// <summary>Opens a dedicated cache directory with recorded, process-consistent quota settings.</summary>
    /// <param name="directory">An owned cache directory separate from sources and user exports.</param>
    /// <param name="maximumBytes">Logical file-byte budget, including 1 KiB reserved for metadata.</param>
    /// <param name="maximumEntries">Total entry bound, divided evenly across sixteen shards.</param>
    /// <param name="cancellationToken">Cancels lease admission and initialization between filesystem calls.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quotas cannot accommodate sixteen one-pixel entries.</exception>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">Recorded configuration is corrupt or uses different quotas.</exception>
    /// <exception cref="OperationCanceledException">Initialization was canceled.</exception>
    /// <remarks>
    ///     This strict form refuses a folder that records a different limit, Off included, exactly as earlier builds
    ///     do. Applications open their folder with <see cref="Open" /> instead.
    /// </remarks>
    public ThumbnailDiskCache(string directory, long maximumBytes = DefaultMaximumBytes,
        int maximumEntries = DefaultMaximumEntries, CancellationToken cancellationToken = default)
    {
        _storage = new BoundedDiskCache<DecodedImage>(directory, Codec, maximumBytes, maximumEntries,
            cancellationToken, DiskCachePolicy.Refusing);
    }

    /// <summary>Wraps an instance opened at the folder's recorded limit.</summary>
    /// <param name="storage">The opened engine.</param>
    private ThumbnailDiskCache(BoundedDiskCache<DecodedImage> storage)
    {
        _storage = storage;
    }

    /// <summary>The absolute directory owned by this cache.</summary>
    public string StoragePath => _storage.StoragePath;

    /// <summary>The total logical file-byte ceiling last read from the record; zero while it says Off.</summary>
    public long MaximumBytes => _storage.MaximumBytes;

    /// <summary>The total entry-count ceiling last read from the record; zero while it says Off.</summary>
    public int MaximumEntries => _storage.MaximumEntries;

    /// <summary>Whether the record said Off when this instance last read it; every request reads it again.</summary>
    public bool IsOff => _storage.IsOff;

    /// <summary>The recovery scans performed by this instance.</summary>
    public long RecoveryScans => _storage.RecoveryScans;

    /// <summary>The latest optional storage failure without an exception or source reference.</summary>
    public string? LastError => _storage.LastError;

    /// <summary>Opens a folder at the limit it records, recording the default limit for a new folder.</summary>
    /// <param name="directory">An owned cache directory separate from sources and user exports.</param>
    /// <param name="cancellationToken">Cancels lease admission and initialization between filesystem calls.</param>
    /// <returns>The cache, or null when the folder records Off.</returns>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">The record is corrupt, belongs to another layout or records an unusable limit.</exception>
    /// <exception cref="OperationCanceledException">Opening was canceled.</exception>
    public static ThumbnailDiskCache? Open(string directory, CancellationToken cancellationToken = default)
    {
        var storage = BoundedDiskCache<DecodedImage>.Open(directory, Codec, DefaultMaximumBytes,
            DefaultMaximumEntries, DiskCachePolicy.Refusing, cancellationToken);
        return storage is null ? null : new ThumbnailDiskCache(storage);
    }

    /// <summary>Records a new limit for a folder and removes thumbnails until it fits.</summary>
    /// <param name="directory">The cache directory; created when absent.</param>
    /// <param name="limit">The new limit; Off removes every saved thumbnail.</param>
    /// <param name="progress">Receives progress after each removed thumbnail; may be null.</param>
    /// <param name="cancellationToken">Observed between files; completed removals stay removed.</param>
    /// <remarks>
    ///     The record is written first, so every instance in every process adopts the new limit on its next read or
    ///     store; Off is never served after it is recorded, even while its removal is still running or was canceled.
    ///     Lowering removes the thumbnails used longest ago. Leaving Off starts empty. A part left over its quota by
    ///     cancellation is finished by the next request that reaches it.
    /// </remarks>
    /// <exception cref="IOException">Storage is unavailable, linked or a lease stays unavailable.</exception>
    /// <exception cref="OperationCanceledException">The change was canceled between filesystem operations.</exception>
    public static void ApplyLimit(string directory, ThumbnailCacheLimit limit,
        IProgress<ThumbnailCacheProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ApplyLimit(directory, limit.Bytes, limit.EntryBound, progress, cancellationToken);
    }

    /// <summary>Records explicit quotas for a folder, as the strict constructor accepts them, or Off as (0, 0).</summary>
    /// <param name="directory">The cache directory; created when absent.</param>
    /// <param name="maximumBytes">Logical file-byte budget including the 1 KiB metadata reserve, or 0 for Off.</param>
    /// <param name="maximumEntries">Total entry bound, or 0 for Off.</param>
    /// <param name="progress">Receives progress after each removed thumbnail; may be null.</param>
    /// <param name="cancellationToken">Observed between files; completed removals stay removed.</param>
    /// <exception cref="ArgumentOutOfRangeException">The quotas are neither Off nor usable.</exception>
    /// <exception cref="IOException">Storage is unavailable, linked or a lease stays unavailable.</exception>
    /// <exception cref="OperationCanceledException">The change was canceled between filesystem operations.</exception>
    public static void ApplyLimit(string directory, long maximumBytes, int maximumEntries,
        IProgress<ThumbnailCacheProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        BoundedDiskCache<DecodedImage>.ApplyQuota(directory, Codec, new DiskCacheQuota(maximumBytes, maximumEntries),
            Report(progress), cancellationToken);
    }

    /// <summary>Returns newly owned pixels or null for missing, corrupt, unavailable or turned-off storage.</summary>
    /// <param name="key">The complete immutable source, companion and recipe identity.</param>
    /// <param name="cancellationToken">Cancels admission or bounded reads.</param>
    /// <returns>Fresh pixels; callers must still verify their source and realization before publication.</returns>
    /// <exception cref="OperationCanceledException">Reading was canceled.</exception>
    public DecodedImage? TryRead(ThumbnailCacheKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _storage.TryRead(key.StorageKey, cancellationToken);
    }

    /// <summary>Atomically stores copied pixels; an existing valid full-key entry is retained.</summary>
    /// <param name="key">Identity covering every pixel-producing input.</param>
    /// <param name="image">Straight-alpha RGBA pixels copied before persistence.</param>
    /// <param name="cancellationToken">Cancels before publication while preserving a valid prior entry.</param>
    /// <returns>True when the thumbnail is saved (now or already); false otherwise. Preview success remains independent.</returns>
    /// <exception cref="OperationCanceledException">Writing was canceled.</exception>
    public bool TryStore(ThumbnailCacheKey key, DecodedImage image, CancellationToken cancellationToken = default)
    {
        return Store(key, image, cancellationToken) is ThumbnailStoreOutcome.Stored
            or ThumbnailStoreOutcome.AlreadyStored;
    }

    /// <summary>Atomically stores copied pixels and says why they were or were not saved.</summary>
    /// <param name="key">Identity covering every pixel-producing input.</param>
    /// <param name="image">Straight-alpha RGBA pixels copied before persistence.</param>
    /// <param name="cancellationToken">Cancels before publication while preserving a valid prior entry.</param>
    /// <returns>The outcome; a full cache returns <see cref="ThumbnailStoreOutcome.Full" /> and evicts nothing.</returns>
    /// <exception cref="OperationCanceledException">Writing was canceled.</exception>
    public ThumbnailStoreOutcome Store(ThumbnailCacheKey key, DecodedImage image,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(image);
        return _storage.Store(key.StorageKey, image, cancellationToken) switch
        {
            DiskCacheStoreResult.Stored => ThumbnailStoreOutcome.Stored,
            DiskCacheStoreResult.AlreadyStored => ThumbnailStoreOutcome.AlreadyStored,
            DiskCacheStoreResult.Full => ThumbnailStoreOutcome.Full,
            DiskCacheStoreResult.TooLarge => ThumbnailStoreOutcome.TooLarge,
            DiskCacheStoreResult.Off => ThumbnailStoreOutcome.Off,
            _ => ThumbnailStoreOutcome.Unavailable
        };
    }

    /// <summary>Clears committed and pending entries; concurrent later producers may repopulate storage.</summary>
    /// <param name="cancellationToken">Cancels between files; removed entries stay removed.</param>
    /// <exception cref="IOException">An entry cannot be removed or a lease remains unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease contains unexpected data.</exception>
    public void Clear(CancellationToken cancellationToken = default)
    {
        _storage.Clear(cancellationToken);
    }

    /// <summary>Clears committed and pending entries with progress; the limit is kept.</summary>
    /// <param name="progress">Receives progress after each removed thumbnail; may be null.</param>
    /// <param name="cancellationToken">
    ///     Cancels between files; removed entries stay removed, and a part cleared in
    ///     part is rescanned by every instance before it serves again.
    /// </param>
    /// <exception cref="IOException">An entry cannot be removed or a lease remains unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease contains unexpected data.</exception>
    public void Clear(IProgress<ThumbnailCacheProgress>? progress, CancellationToken cancellationToken = default)
    {
        _storage.Clear(cancellationToken, Report(progress));
    }

    /// <summary>Measures the saved thumbnails under each part's lease, adopting the current record first.</summary>
    /// <param name="cancellationToken">Cancels between parts.</param>
    /// <returns>The usage; storage failures are reported as Unavailable rather than thrown.</returns>
    /// <exception cref="OperationCanceledException">Measuring was canceled.</exception>
    public ThumbnailCacheUsage MeasureUsage(CancellationToken cancellationToken = default)
    {
        try
        {
            return ToUsage(StoragePath, _storage.Measure(cancellationToken), null);
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            (long Bytes, long Count) listed;
            try
            {
                listed = BoundedDiskCache<DecodedImage>.ListEntries(StoragePath, Codec);
            }
            catch (Exception failure) when (IsStorageFailure(failure))
            {
                listed = (0, 0);
            }

            return new ThumbnailCacheUsage(StoragePath, MaximumBytes, MaximumEntries, listed.Bytes, listed.Count, 0,
                ThumbnailCacheState.Unavailable, error.Message);
        }
    }

    /// <summary>Reads a folder's recorded limit without a lease or creating anything.</summary>
    /// <param name="directory">The cache directory.</param>
    /// <returns>The recorded (bytes, entries), (0, 0) for Off, or null when the folder or record does not exist.</returns>
    /// <exception cref="IOException">The record is linked or unreadable.</exception>
    /// <exception cref="InvalidDataException">The record is malformed.</exception>
    internal static (long Bytes, int Entries)? ReadRecordedLimit(string directory)
    {
        var recorded = BoundedDiskCache<DecodedImage>.ReadRecorded(directory, Codec);
        return recorded is null ? null : (recorded.Bytes, recorded.Entries);
    }

    /// <summary>Re-reads this instance's record and adopts it.</summary>
    /// <returns>Whether the record says Off.</returns>
    /// <exception cref="IOException">The record is linked or unreadable.</exception>
    /// <exception cref="InvalidDataException">The record is malformed.</exception>
    internal bool RefreshIsOff(CancellationToken cancellationToken)
    {
        return _storage.Refresh(cancellationToken).IsOff;
    }

    /// <summary>Clears a folder without an instance, for a folder that is Off or whose record is unreadable.</summary>
    internal static void ClearDirectory(string directory, IProgress<ThumbnailCacheProgress>? progress,
        CancellationToken cancellationToken)
    {
        BoundedDiskCache<DecodedImage>.ClearDirectory(directory, Codec, Report(progress), cancellationToken);
    }

    /// <summary>Replaces an unreadable record with the default limit.</summary>
    internal static void RepairConfiguration(string directory, CancellationToken cancellationToken)
    {
        BoundedDiskCache<DecodedImage>.RepairConfiguration(directory, Codec,
            new DiskCacheQuota(DefaultMaximumBytes, DefaultMaximumEntries), cancellationToken);
    }

    /// <summary>Lists remaining entry files without changing anything.</summary>
    internal static (long Bytes, long Count) ListEntries(string directory)
    {
        return BoundedDiskCache<DecodedImage>.ListEntries(directory, Codec);
    }

    /// <summary>Maps an engine measurement to the public usage.</summary>
    internal static ThumbnailCacheUsage ToUsage(string? path, DiskCacheUsage usage, string? error)
    {
        var state = usage switch
        {
            { Quota.IsOff: true } => ThumbnailCacheState.Off,
            { FullShards: >= DiskCacheQuota.ShardCount } => ThumbnailCacheState.Full,
            { FullShards: > 0 } => ThumbnailCacheState.NearlyFull,
            _ => ThumbnailCacheState.Ready
        };
        return new ThumbnailCacheUsage(path, usage.Quota.Bytes, usage.Quota.Entries, usage.Bytes, usage.Count,
            usage.FullShards, state, error);
    }

    /// <summary>Distinguishes recoverable storage failures from cancellation and programming errors.</summary>
    private static bool IsStorageFailure(Exception error)
    {
        return error is IOException or UnauthorizedAccessException or InvalidDataException;
    }

    /// <summary>Adapts a public progress sink to the engine's callback; reports run synchronously on the worker.</summary>
    private static Action<long, long>? Report(IProgress<ThumbnailCacheProgress>? progress)
    {
        if (progress is null)
        {
            return null;
        }

        return (removed, total) => progress.Report(new ThumbnailCacheProgress(removed, total));
    }
}
