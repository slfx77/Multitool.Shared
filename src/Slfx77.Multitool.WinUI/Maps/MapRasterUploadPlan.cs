// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>How one raster's pixels reach a premultiplied GPU bitmap, decided from plain values.</summary>
/// <remarks>
///     Direct2D admits no straight alpha for 8-bit RGBA bitmaps. A <see cref="MapRasterAlpha.Straight" /> raster is
///     therefore premultiplied and swizzled to B8G8R8A8 into one image-sized temporary, the conversion the native image
///     controls share, exactly as before rasters declared their alpha. A <see cref="MapRasterAlpha.Premultiplied" /> or
///     <see cref="MapRasterAlpha.Opaque" /> raster already holds the bytes the GPU needs, so they upload as premultiplied
///     R8G8B8A8: straight from the producer's array when the pixel memory is that whole array, after one copy otherwise,
///     and never through a per-pixel conversion. This file names no Win2D or XAML type and no map type but
///     <see cref="MapRasterAlpha" />, so the portable WinUI tests link it with that one Core file.
/// </remarks>
internal sealed class MapRasterUploadPlan
{
    /// <summary>Stores a selected upload route and its existing byte-array reference without copying pixels.</summary>
    /// <param name="route">The route already classified by the planner.</param>
    /// <param name="bytes">The producer's whole array or the planner's copy, or null when conversion remains to be done.</param>
    /// <remarks>This plan neither disposes nor modifies the supplied array.</remarks>
    private MapRasterUploadPlan(UploadRoute route, byte[]? bytes)
    {
        Route = route;
        Bytes = bytes;
    }

    /// <summary>Gets how the pixels reach the GPU.</summary>
    internal UploadRoute Route { get; }

    /// <summary>
    ///     Gets the bytes to upload: the producer's own array (<see cref="UploadRoute.Direct" />), its one copy
    ///     (<see cref="UploadRoute.Copy" />), or null when the uploader must premultiply and swizzle the pixels first.
    /// </summary>
    internal byte[]? Bytes { get; }

    /// <summary>Gets whether the upload format is R8G8B8A8; otherwise it is B8G8R8A8. Both are premultiplied.</summary>
    internal bool RedFirst => Route != UploadRoute.PremultiplyAndSwizzle;

    /// <summary>Plans one raster's upload.</summary>
    /// <param name="width">The positive image width in pixels.</param>
    /// <param name="height">The positive image height in pixels.</param>
    /// <param name="alpha">What the pixel bytes mean for alpha.</param>
    /// <param name="pixels">Exactly width times height four-byte RGBA pixels, borrowed and never written.</param>
    /// <returns>The plan; only <see cref="UploadRoute.Copy" /> allocates, one buffer the size of the pixels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive or the alpha mode is undefined.</exception>
    /// <exception cref="ArgumentException">The pixel memory does not hold exactly width times height pixels.</exception>
    internal static MapRasterUploadPlan Create(int width, int height, MapRasterAlpha alpha,
        ReadOnlyMemory<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!Enum.IsDefined(alpha))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha));
        }

        if (checked((long)width * height * 4) != pixels.Length)
        {
            throw new ArgumentException("The pixel memory does not hold width by height RGBA pixels.", nameof(pixels));
        }

        if (alpha == MapRasterAlpha.Straight)
        {
            return new MapRasterUploadPlan(UploadRoute.PremultiplyAndSwizzle, null);
        }

        return MemoryMarshal.TryGetArray(pixels, out var segment) && segment.Array is { } array &&
               segment.Offset == 0 && segment.Count == array.Length
            ? new MapRasterUploadPlan(UploadRoute.Direct, array)
            : new MapRasterUploadPlan(UploadRoute.Copy, pixels.ToArray());
    }

    /// <summary>The ways pixels reach the GPU.</summary>
    internal enum UploadRoute
    {
        /// <summary>The producer's own whole array, uploaded unchanged as premultiplied R8G8B8A8.</summary>
        Direct,

        /// <summary>One copy of pixel memory that is not a whole array, uploaded unchanged as premultiplied R8G8B8A8.</summary>
        Copy,

        /// <summary>Straight pixels premultiplied and swizzled into a new B8G8R8A8 buffer before the upload.</summary>
        PremultiplyAndSwizzle
    }
}
