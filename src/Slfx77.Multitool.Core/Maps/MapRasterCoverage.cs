// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Owns immutable two-bit source-alpha coverage for a top-left-origin raster image.</summary>
/// <remarks>
///     Coverage has no map placement, source identity or rendering owner. Adapters can share one instance
///     across repeated placements of the same art while retaining their own source and occurrence identities.
/// </remarks>
public sealed class MapRasterCoverage
{
    private readonly byte[] _pixels;

    /// <summary>Takes ownership of a complete admitted packed mask after all source processing succeeds.</summary>
    /// <param name="width">The positive source image width.</param>
    /// <param name="height">The positive source image height.</param>
    /// <param name="pixels">The owned row-major mask, with four pixels per byte and unused trailing bits zero.</param>
    private MapRasterCoverage(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    /// <summary>The original positive width in source pixels.</summary>
    public int Width { get; }

    /// <summary>The original positive height in source pixels.</summary>
    public int Height { get; }

    /// <summary>The exact owned mask length: the source pixel count divided by four, rounded upward.</summary>
    public long StorageBytes => _pixels.LongLength;

    /// <summary>Packs exact alpha classes without copying or retaining source color pixels.</summary>
    /// <param name="image">The borrowed tightly packed straight-alpha RGBA8 image; keep its pixels stable during this call.</param>
    /// <param name="maximumBytes">The inclusive positive byte budget for the packed coverage mask.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked before allocation, at most every 4096 pixels and before
    ///     publication.
    /// </param>
    /// <returns>An independently owned immutable mask; later source pixel changes do not affect it.</returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is nonpositive or the image's mask exceeds it.</exception>
    /// <exception cref="OverflowException">The dimensions or required mask length cannot be represented.</exception>
    /// <exception cref="OperationCanceledException">Packing was canceled before publication.</exception>
    /// <remarks>
    ///     Budget admission precedes allocation and access to the borrowed pixel span. Work is linear in the
    ///     source pixel count and auxiliary storage is exactly its two-bit mask, apart from fixed object overhead.
    /// </remarks>
    public static MapRasterCoverage Create(DecodedImage image, long maximumBytes = 16 * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var pixelCount = checked((long)image.Width * image.Height);
        var storageBytes = checked((pixelCount + 3) / 4);
        if (storageBytes > maximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(image), "The raster coverage exceeds its storage budget.");
        }

        var packed = new byte[checked((int)storageBytes)];
        var rgba = image.Pixels.Span;
        for (var index = 0; index < pixelCount; index++)
        {
            if ((index & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var alpha = rgba[checked(index * 4 + 3)];
            var coverage = alpha switch
            {
                0 => RasterPixelCoverage.Transparent,
                255 => RasterPixelCoverage.Opaque,
                _ => RasterPixelCoverage.Translucent
            };
            packed[index >> 2] |= (byte)((int)coverage << ((index & 3) * 2));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new MapRasterCoverage(image.Width, image.Height, packed);
    }

    /// <summary>Returns the exact alpha class at one original source-pixel coordinate in constant time.</summary>
    /// <param name="x">The column from zero through width minus one.</param>
    /// <param name="y">The row from zero through height minus one.</param>
    /// <returns>The retained transparent, translucent or opaque classification.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either coordinate is outside the source image.</exception>
    public RasterPixelCoverage GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width)
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        if ((uint)y >= (uint)Height)
        {
            throw new ArgumentOutOfRangeException(nameof(y));
        }

        var index = checked(y * Width + x);
        return (RasterPixelCoverage)((_pixels[index >> 2] >> ((index & 3) * 2)) & 3);
    }
}
