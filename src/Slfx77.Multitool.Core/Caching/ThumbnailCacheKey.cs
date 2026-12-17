namespace Slfx77.Multitool.Core.Caching;

/// <summary>An immutable digest of an adapter's complete, versioned thumbnail identity.</summary>
/// <remarks>
///     Identity bytes must encode source and occurrence identity, actual primary and companion content,
///     the rendering recipe and pixel size, and any resolved appearance inputs without ambiguous joins.
///     Session generations and localized labels do not belong in this identity.
/// </remarks>
public sealed class ThumbnailCacheKey : IEquatable<ThumbnailCacheKey>
{
    /// <summary>The largest accepted identity representation, including all companion inputs.</summary>
    public const int MaximumIdentityBytes = 64 * 1024;

    /// <summary>Copies and hashes a nonempty complete identity, independent of subsequent caller mutations.</summary>
    /// <param name="identity">The adapter's canonical identity bytes, at most 64 KiB.</param>
    /// <exception cref="ArgumentException">The identity is empty or exceeds the bound.</exception>
    public ThumbnailCacheKey(ReadOnlySpan<byte> identity)
    {
        if (identity.IsEmpty || identity.Length > MaximumIdentityBytes)
        {
            throw new ArgumentException("Thumbnail identity must contain between 1 and 65536 bytes.", nameof(identity));
        }

        StorageKey = new DiskCacheKey(identity);
        Digest = StorageKey.Digest;
    }

    /// <summary>The invariant lowercase SHA-256 digest used as a safe cache filename.</summary>
    public string Digest { get; }

    /// <summary>The immutable digest bytes used to verify an entry header.</summary>
    internal ReadOnlySpan<byte> DigestBytes => StorageKey.DigestBytes;

    /// <summary>The validated common identity used by the shared storage engine.</summary>
    internal DiskCacheKey StorageKey { get; }

    /// <summary>Compares complete identity digests without culture-sensitive rules.</summary>
    public bool Equals(ThumbnailCacheKey? other)
    {
        return other is not null && Digest == other.Digest;
    }

    /// <summary>Compares another object only when it is a thumbnail identity.</summary>
    public override bool Equals(object? obj)
    {
        return obj is ThumbnailCacheKey other && Equals(other);
    }

    /// <summary>Returns the ordinal digest hash for process-local dictionaries.</summary>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(Digest);
    }
}
