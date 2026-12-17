using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Builds bounded poster identities from complete source occurrences and effective pixel inputs.</summary>
public static class VideoPosterCacheIdentity
{
    /// <summary>Hashes separately framed identity fields without retaining unbounded source names.</summary>
    /// <param name="reference">Stable source, relative path and optional exact occurrence.</param>
    /// <param name="originalFileName">Original basename used by the format adapter.</param>
    /// <param name="contentHash">SHA-256 of the exact bytes used for decoding.</param>
    /// <param name="width">Requested positive poster width bound.</param>
    /// <param name="height">Requested positive poster height bound.</param>
    /// <param name="policy">The exact immutable versioned pixel settings passed to decoding.</param>
    /// <param name="cancellationToken">Cancels bounded text hashing before the key is returned.</param>
    /// <returns>A canonical key independent of localization, logging and source generations.</returns>
    /// <exception cref="ArgumentException">An identity field or digest length is invalid.</exception>
    /// <remarks>
    ///     Legacy references retain their exact serialized identity. Explicit occurrences append a separately
    ///     framed version tag and fixed-size digest; opaque tokens are neither normalized nor treated as paths.
    /// </remarks>
    public static ThumbnailCacheKey Create(AssetReference reference, string originalFileName,
        ReadOnlySpan<byte> contentHash, int width, int height, VideoPosterCachePolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, VideoPoster.MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, VideoPoster.MaximumDimension);
        if (contentHash.Length != 32)
        {
            throw new ArgumentException("A poster content hash must contain 32 bytes.", nameof(contentHash));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var identity = new MemoryStream(512);
        using (var writer = new BinaryWriter(identity, Encoding.UTF8, true))
        {
            writer.Write(policy.KeySchema);
            writer.Write(HashText(reference.SourceId, cancellationToken));
            writer.Write(HashText(reference.Path, cancellationToken));
            writer.Write(HashText(originalFileName, cancellationToken));
            writer.Write(contentHash);
            writer.Write(policy.DecoderRecipe);
            writer.Write(policy.PosterRecipe);
            writer.Write(policy.PixelOptions);
            writer.Write(width);
            writer.Write(height);
            if (reference.OccurrenceId is { } occurrence)
            {
                writer.Write("asset-occurrence-v1");
                writer.Write(HashText(occurrence, cancellationToken));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ThumbnailCacheKey(identity.GetBuffer().AsSpan(0, checked((int)identity.Length)));
    }

    /// <summary>Hashes exact UTF-16 code units in bounded little-endian blocks, including unmatched surrogates.</summary>
    /// <param name="value">An existing identity string; no normalized or localized replacement is used.</param>
    /// <param name="cancellationToken">Cancels between blocks.</param>
    /// <returns>A fixed 32-byte digest without allocating a complete encoded string.</returns>
    private static byte[] HashText(string value, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> buffer = stackalloc byte[2048];
        for (var offset = 0; offset < value.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(buffer.Length / 2, value.Length - offset);
            for (var index = 0; index < count; index++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(index * 2, 2), value[offset + index]);
            }

            hash.AppendData(buffer[..(count * 2)]);
            offset += count;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return hash.GetHashAndReset();
    }
}
