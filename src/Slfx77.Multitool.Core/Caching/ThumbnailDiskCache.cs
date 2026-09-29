using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Persists bounded thumbnail pixels independently of browser generations and native controls.</summary>
/// <remarks>
///     Sixteen digest shards receive equal byte and entry quotas. Their shared storage engine
///     coordinates processes, recovers interrupted mutations and evicts least-recent entries without
///     borrowing unused capacity from other shards. Existing thumbnail files remain compatible.
/// </remarks>
public sealed class ThumbnailDiskCache
{
    /// <summary>The initial per-application limit, including internal metadata and temporary entries.</summary>
    public const long DefaultMaximumBytes = 512L * 1024 * 1024;

    /// <summary>The initial metadata and entry-count bound across all shards.</summary>
    public const int DefaultMaximumEntries = 16384;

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
    public ThumbnailDiskCache(string directory, long maximumBytes = DefaultMaximumBytes,
        int maximumEntries = DefaultMaximumEntries, CancellationToken cancellationToken = default)
    {
        _storage = new BoundedDiskCache<DecodedImage>(directory, new ThumbnailDiskCacheCodec(),
            maximumBytes, maximumEntries, cancellationToken);
    }

    /// <summary>The absolute directory owned by this cache.</summary>
    public string StoragePath => _storage.StoragePath;

    /// <summary>The total logical file-byte ceiling.</summary>
    public long MaximumBytes => _storage.MaximumBytes;

    /// <summary>The total entry-count ceiling.</summary>
    public int MaximumEntries => _storage.MaximumEntries;

    /// <summary>The recovery scans performed by this instance.</summary>
    public long RecoveryScans => _storage.RecoveryScans;

    /// <summary>The latest optional storage failure without an exception or source reference.</summary>
    public string? LastError => _storage.LastError;

    /// <summary>Returns newly owned pixels or null for missing, corrupt or unavailable storage.</summary>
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
    /// <returns>False for oversize data or unavailable storage; preview success remains independent.</returns>
    /// <exception cref="OperationCanceledException">Writing was canceled.</exception>
    public bool TryStore(ThumbnailCacheKey key, DecodedImage image, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(image);
        return _storage.TryStore(key.StorageKey, image, cancellationToken);
    }

    /// <summary>Clears committed and pending entries; concurrent later producers may repopulate storage.</summary>
    /// <param name="cancellationToken">Cancels between shard operations; cleared shards remain cleared.</param>
    /// <exception cref="IOException">An entry cannot be removed or a lease remains unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease contains unexpected data.</exception>
    public void Clear(CancellationToken cancellationToken = default)
    {
        _storage.Clear(cancellationToken);
    }
}
