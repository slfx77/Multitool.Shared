using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Retains the existing thumbnail byte format while using the common disk-cache engine.</summary>
internal sealed class ThumbnailDiskCacheCodec : IDiskCacheCodec<DecodedImage>
{
    /// <summary>The unchanged committed thumbnail suffix.</summary>
    public string Extension => ".thumb";

    /// <summary>The unchanged root configuration marker.</summary>
    public ReadOnlySpan<byte> ConfigurationMagic => "MTCFG001"u8;

    /// <summary>The unchanged recorded pixel allocation ceiling.</summary>
    public int ConfigurationPayloadLimit => ThumbnailCacheFile.MaximumPixelBytes;

    /// <summary>The existing header and one RGBA pixel.</summary>
    public int MinimumLength => ThumbnailCacheFile.HeaderLength + 4;

    /// <summary>The existing header and maximum pixel allocation.</summary>
    public int MaximumLength => ThumbnailCacheFile.HeaderLength + ThumbnailCacheFile.MaximumPixelBytes;

    /// <summary>Computes the fixed header plus all caller-provided RGBA pixels.</summary>
    public long GetLength(DecodedImage value)
    {
        return ThumbnailCacheFile.HeaderLength + (long)value.Pixels.Length;
    }

    /// <summary>Copies pixels so storage never retains or writes through the caller's image memory.</summary>
    public DecodedImage Snapshot(DecodedImage value)
    {
        return new DecodedImage(value.Width, value.Height, value.Pixels.ToArray());
    }

    /// <summary>Reads the unchanged image format with bounded pixel allocation and integrity checks.</summary>
    public DecodedImage Read(string path, DiskCacheKey key, long maximumLength, CancellationToken cancellationToken)
    {
        return ThumbnailCacheFile.Read(path, key, maximumLength, cancellationToken);
    }

    /// <summary>Writes the unchanged image header, checksum and RGBA bytes from an owned snapshot.</summary>
    public void Write(string path, DiskCacheKey key, DecodedImage snapshot, CancellationToken cancellationToken)
    {
        ThumbnailCacheFile.Write(path, key, snapshot.Width, snapshot.Height, snapshot.Pixels.Span, cancellationToken);
    }
}
