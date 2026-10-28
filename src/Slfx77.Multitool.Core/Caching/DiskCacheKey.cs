using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Owns a content digest shared by typed cache facades and their entry codecs.</summary>
internal sealed class DiskCacheKey
{
    private readonly byte[] _digest;

    /// <summary>Hashes canonical identity bytes without retaining caller-owned memory.</summary>
    /// <param name="identity">A validated, nonempty and bounded format-specific identity.</param>
    internal DiskCacheKey(ReadOnlySpan<byte> identity)
    {
        _digest = SHA256.HashData(identity);
        Digest = Convert.ToHexStringLower(_digest);
        Value = DiskCacheDigest.FromBytes(_digest);
    }

    /// <summary>The fixed lowercase digest used as a safe filename.</summary>
    internal string Digest { get; }

    /// <summary>The privately owned digest used for shard selection and entry verification.</summary>
    internal ReadOnlySpan<byte> DigestBytes => _digest;

    /// <summary>The digest as the catalog's value key.</summary>
    internal DiskCacheDigest Value { get; }
}
