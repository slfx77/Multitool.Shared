using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Reads and writes a bounded, checksum-protected internal RGBA cache entry.</summary>
internal static class ThumbnailCacheFile
{
    /// <summary>The fixed magic, identity, dimensions and pixel checksum header length.</summary>
    public const int HeaderLength = 80;

    /// <summary>The maximum allocation accepted for an individual cached image.</summary>
    public const int MaximumPixelBytes = 16 * 1024 * 1024;

    private const int BlockBytes = 65536;

    /// <summary>Reads one complete entry, validating all allocation sizes before allocating its pixels.</summary>
    /// <param name="path">The entry filename supplied by the cache.</param>
    /// <param name="key">The expected full identity digest.</param>
    /// <param name="maximumLength">The shard's complete entry-size limit.</param>
    /// <param name="cancellationToken">Cancels between bounded reads.</param>
    /// <returns>A newly owned image; separate calls never share a mutable pixel buffer.</returns>
    /// <exception cref="InvalidDataException">The header, length, digest or checksum is invalid.</exception>
    public static DecodedImage Read(string path, DiskCacheKey key, long maximumLength,
        CancellationToken cancellationToken)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            BlockBytes, FileOptions.SequentialScan);
        if (stream.Length < HeaderLength || stream.Length > maximumLength ||
            stream.Length > HeaderLength + MaximumPixelBytes)
        {
            throw new InvalidDataException("Thumbnail entry length exceeds its bounds.");
        }

        Span<byte> header = stackalloc byte[HeaderLength];
        stream.ReadExactly(header);
        if (!header[..8].SequenceEqual("MTCACHE1"u8) || !header.Slice(8, 32).SequenceEqual(key.DigestBytes))
        {
            throw new InvalidDataException("Thumbnail entry identity or revision is invalid.");
        }

        var width = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(40, 4));
        var height = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(44, 4));
        var pixelCount = (long)width * height;
        if (width <= 0 || height <= 0 || pixelCount > MaximumPixelBytes / 4 ||
            pixelCount * 4 != stream.Length - HeaderLength)
        {
            throw new InvalidDataException("Thumbnail entry dimensions do not match its length.");
        }

        var pixels = new byte[(int)pixelCount * 4];
        for (var offset = 0; offset < pixels.Length; offset += BlockBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream.ReadExactly(pixels.AsSpan(offset, Math.Min(BlockBytes, pixels.Length - offset)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!Checksum(header[..48], pixels).AsSpan().SequenceEqual(header.Slice(48, 32)))
        {
            throw new InvalidDataException("Thumbnail pixels failed their checksum.");
        }

        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Writes an exclusively created temporary entry from a caller-independent pixel snapshot.</summary>
    /// <param name="path">A cache-owned temporary filename that does not already exist.</param>
    /// <param name="key">The content and recipe identity.</param>
    /// <param name="width">The validated positive width.</param>
    /// <param name="height">The validated positive height.</param>
    /// <param name="pixels">Owned straight-alpha RGBA pixels retained for this operation.</param>
    /// <param name="cancellationToken">Cancels between writes, before publication.</param>
    public static void Write(string path, DiskCacheKey key, int width, int height, ReadOnlySpan<byte> pixels,
        CancellationToken cancellationToken)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        "MTCACHE1"u8.CopyTo(header);
        key.DigestBytes.CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(40, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(44, 4), height);
        Checksum(header[..48], pixels).CopyTo(header[48..]);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            BlockBytes, FileOptions.SequentialScan);
        stream.Write(header);
        for (var offset = 0; offset < pixels.Length; offset += BlockBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream.Write(pixels.Slice(offset, Math.Min(BlockBytes, pixels.Length - offset)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        stream.Flush(true);
    }

    /// <summary>Binds image dimensions and identity to the pixels, detecting same-size header corruption.</summary>
    private static byte[] Checksum(ReadOnlySpan<byte> header, ReadOnlySpan<byte> pixels)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(header);
        hash.AppendData(pixels);
        return hash.GetHashAndReset();
    }
}
