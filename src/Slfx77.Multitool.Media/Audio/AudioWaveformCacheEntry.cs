using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Binds one resolved waveform identity to optional bounded storage without retaining a media source.</summary>
public sealed class AudioWaveformCacheEntry
{
    private readonly AudioWaveformDiskCache _cache;
    private readonly AudioWaveformCacheKey _key;

    /// <summary>Retains the exact cache and identity resolved by a preparation request.</summary>
    internal AudioWaveformCacheEntry(AudioWaveformDiskCache cache, AudioWaveformCacheKey key)
    {
        _cache = cache;
        _key = key;
    }

    /// <summary>Reads a complete validated envelope, or returns null for unavailable or corrupt storage.</summary>
    /// <param name="cancellationToken">Cancels storage admission and bounded reads.</param>
    public AudioWaveformEnvelope? TryRead(CancellationToken cancellationToken = default)
    {
        return _cache.TryRead(_key, cancellationToken);
    }

    /// <summary>Stores a completed envelope only after the producer and its owned decoder retire successfully.</summary>
    /// <param name="envelope">A final snapshot; progressive or failed scans must not be persisted.</param>
    /// <param name="cancellationToken">Cancels publication without replacing a prior valid entry.</param>
    /// <returns>Whether persistence succeeded; playback and waveform display remain independent.</returns>
    public bool TryStore(AudioWaveformEnvelope envelope, CancellationToken cancellationToken = default)
    {
        return _cache.TryStore(_key, envelope, cancellationToken);
    }
}
