namespace Slfx77.Multitool.Core.Caching;

/// <summary>Identifies waveform-producing content, decoder behavior and reduction options across sessions.</summary>
/// <remarks>
///     Canonical bytes must include retained source content, relevant companions or sound banks,
///     track and loop interpretation, decoder revision and waveform recipe/options. Temporary filenames,
///     browser generations and localized captions are not content identities.
/// </remarks>
public sealed class AudioWaveformCacheKey : IEquatable<AudioWaveformCacheKey>
{
    /// <summary>The largest accepted canonical identity representation.</summary>
    public const int MaximumIdentityBytes = 64 * 1024;

    /// <summary>Hashes a bounded identity without retaining caller-owned memory.</summary>
    /// <param name="identity">An unambiguous canonical identity containing one to 65,536 bytes.</param>
    /// <exception cref="ArgumentException">The identity is empty or exceeds the bound.</exception>
    public AudioWaveformCacheKey(ReadOnlySpan<byte> identity)
    {
        if (identity.IsEmpty || identity.Length > MaximumIdentityBytes)
        {
            throw new ArgumentException("Waveform identity must contain between 1 and 65536 bytes.", nameof(identity));
        }

        StorageKey = new DiskCacheKey(identity);
    }

    /// <summary>The invariant lowercase SHA-256 digest used for lookup.</summary>
    public string Digest => StorageKey.Digest;

    /// <summary>The validated identity supplied to the common storage engine.</summary>
    internal DiskCacheKey StorageKey { get; }

    /// <summary>Compares immutable content and recipe identity digests.</summary>
    public bool Equals(AudioWaveformCacheKey? other)
    {
        return other is not null && Digest == other.Digest;
    }

    /// <summary>Compares only another waveform cache identity.</summary>
    public override bool Equals(object? obj)
    {
        return obj is AudioWaveformCacheKey other && Equals(other);
    }

    /// <summary>Returns an ordinal digest hash for process-local dictionaries.</summary>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(Digest);
    }
}
