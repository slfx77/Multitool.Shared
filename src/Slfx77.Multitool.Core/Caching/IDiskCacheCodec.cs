namespace Slfx77.Multitool.Core.Caching;

/// <summary>Separates bounded entry serialization from shared storage ownership and eviction.</summary>
/// <typeparam name="T">The independently owned value returned on a valid hit.</typeparam>
internal interface IDiskCacheCodec<T> where T : class
{
    /// <summary>The fixed filename suffix, including its leading period.</summary>
    string Extension { get; }

    /// <summary>The eight-byte root configuration identity for this entry format.</summary>
    ReadOnlySpan<byte> ConfigurationMagic { get; }

    /// <summary>The recorded payload allocation limit, preserving existing format configuration.</summary>
    int ConfigurationPayloadLimit { get; }

    /// <summary>The smallest complete serialized entry, including its header.</summary>
    int MinimumLength { get; }

    /// <summary>The largest complete serialized entry, including its header.</summary>
    int MaximumLength { get; }

    /// <summary>Returns the exact serialized length, or zero when this value must not be persisted.</summary>
    long GetLength(T value);

    /// <summary>Copies mutable storage, or retains an immutable value, before any write is published.</summary>
    T Snapshot(T value);

    /// <summary>Validates identity, lengths, metadata and integrity before returning an owned value.</summary>
    /// <exception cref="InvalidDataException">Entry data is malformed or does not match the requested identity.</exception>
    T Read(string path, DiskCacheKey key, long maximumLength, CancellationToken cancellationToken);

    /// <summary>Writes and flushes a newly created temporary entry from the codec-owned snapshot.</summary>
    void Write(string path, DiskCacheKey key, T snapshot, CancellationToken cancellationToken);
}
