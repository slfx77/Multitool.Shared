using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Persists complete bounded audio envelopes using the same storage engine as thumbnails.</summary>
/// <remarks>
///     Storage is optional and belongs on background workers. Sixteen equal quotas bound files
///     and metadata; capacity is not borrowed across shards. This separate budget does not consume or
///     expand the application's thumbnail allowance. Playback and source ownership remain external.
/// </remarks>
public sealed class AudioWaveformDiskCache
{
    /// <summary>The default logical waveform-byte allowance, including internal metadata and pending writes.</summary>
    public const long DefaultMaximumBytes = 64L * 1024 * 1024;

    /// <summary>The default total entry limit across sixteen shards.</summary>
    public const int DefaultMaximumEntries = 4096;

    private readonly BoundedDiskCache<AudioWaveformEnvelope> _storage;

    /// <summary>Opens dedicated waveform storage and verifies its persisted quotas and format.</summary>
    /// <param name="directory">A cache-owned directory distinct from thumbnail, source and export directories.</param>
    /// <param name="maximumBytes">Total logical file-byte limit, including 1 KiB of internal metadata.</param>
    /// <param name="maximumEntries">Total entry-count limit, divided equally across sixteen shards.</param>
    /// <param name="cancellationToken">Cancels admission and initialization between filesystem operations.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quotas cannot hold sixteen minimum entries.</exception>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">Recorded configuration is corrupt or incompatible.</exception>
    /// <exception cref="OperationCanceledException">Initialization was canceled.</exception>
    public AudioWaveformDiskCache(string directory, long maximumBytes = DefaultMaximumBytes,
        int maximumEntries = DefaultMaximumEntries, CancellationToken cancellationToken = default)
    {
        _storage = new BoundedDiskCache<AudioWaveformEnvelope>(directory, new AudioWaveformDiskCacheCodec(),
            maximumBytes, maximumEntries, cancellationToken);
    }

    /// <summary>The absolute directory owned by this waveform cache.</summary>
    public string StoragePath => _storage.StoragePath;

    /// <summary>The total logical file-byte ceiling.</summary>
    public long MaximumBytes => _storage.MaximumBytes;

    /// <summary>The total entry-count ceiling.</summary>
    public int MaximumEntries => _storage.MaximumEntries;

    /// <summary>The number of shard recovery scans performed by this instance.</summary>
    public long RecoveryScans => _storage.RecoveryScans;

    /// <summary>The latest optional storage failure without retaining an exception or source.</summary>
    public string? LastError => _storage.LastError;

    /// <summary>Reads an immutable complete envelope, or returns null for absent, corrupt or unavailable storage.</summary>
    /// <param name="key">The complete source, decoder and reduction identity.</param>
    /// <param name="cancellationToken">Cancels lease admission or bounded reads.</param>
    /// <returns>An independently owned envelope; publication still requires the caller's source-generation check.</returns>
    /// <exception cref="OperationCanceledException">Reading was canceled.</exception>
    public AudioWaveformEnvelope? TryRead(AudioWaveformCacheKey key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _storage.TryRead(key.StorageKey, cancellationToken);
    }

    /// <summary>Atomically stores a successful final envelope while retaining an existing valid full-key result.</summary>
    /// <param name="key">Identity covering actual retained bytes and all waveform-producing interpretation.</param>
    /// <param name="envelope">The immutable result of successful end-of-stream processing.</param>
    /// <param name="cancellationToken">Cancels before publication, preserving a prior valid entry.</param>
    /// <returns>False for progressive snapshots, oversized envelopes or unavailable storage.</returns>
    /// <exception cref="OperationCanceledException">Writing was canceled.</exception>
    public bool TryStore(AudioWaveformCacheKey key, AudioWaveformEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(envelope);
        return _storage.TryStore(key.StorageKey, envelope, cancellationToken);
    }

    /// <summary>Clears committed and pending waveform entries without affecting active playback or sources.</summary>
    /// <param name="cancellationToken">Cancels between shard operations; completed removals remain effective.</param>
    /// <exception cref="IOException">An entry cannot be removed or a lease remains unavailable.</exception>
    /// <exception cref="InvalidDataException">An owned lease contains unexpected data.</exception>
    public void Clear(CancellationToken cancellationToken = default)
    {
        _storage.Clear(cancellationToken);
    }
}
