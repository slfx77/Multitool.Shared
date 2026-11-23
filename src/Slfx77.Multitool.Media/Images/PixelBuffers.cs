namespace Slfx77.Multitool.Media.Images;

/// <summary>Converts decoded pixels to normalized RGBA or the premultiplied BGRA used by WinUI surfaces.</summary>
/// <remarks>Owned AWT/NMT adaptation under the repository's 0BSD license; source provenance is recorded in NOTICE.md.</remarks>
public static class PixelBuffers
{
    /// <summary>Expands borrowed byte indices through a straight RGBA palette into separate caller-owned storage.</summary>
    /// <param name="indices">One palette index per output pixel; source bytes remain unchanged.</param>
    /// <param name="paletteRgba">Complete four-byte straight RGBA entries, including RGB beneath zero alpha.</param>
    /// <param name="destinationRgba">Exactly four bytes per index; it must not overlap either input.</param>
    /// <param name="cancellationToken">Checked before index validation, every 1024 pixels in both passes, and before return.</param>
    /// <exception cref="ArgumentException">
    ///     The palette is incomplete, destination length differs, spans overlap, or an index
    ///     has no palette entry.
    /// </exception>
    /// <exception cref="OverflowException">Four bytes per input index cannot fit in one span.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; destination can be partially written.</exception>
    /// <remarks>
    ///     Shape and overlap checks precede cancellation. A cancellable first pass validates every index before any write,
    ///     so malformed input never changes the destination. Cancellation during expansion can leave partial output;
    ///     callers must publish only after successful return. Empty inputs are supported. Palette interpretation,
    ///     missing-entry fallback, row layout, alpha policy and image ownership remain adapter responsibilities.
    ///     Successful work takes O(indices.Length) time and O(1) auxiliary space without allocating an image or buffer.
    /// </remarks>
    public static void ExpandIndexedRgba(ReadOnlySpan<byte> indices, ReadOnlySpan<byte> paletteRgba,
        Span<byte> destinationRgba, CancellationToken cancellationToken = default)
    {
        if (paletteRgba.Length % 4 != 0)
        {
            throw new ArgumentException("The palette must contain complete RGBA entries.", nameof(paletteRgba));
        }

        if (destinationRgba.Length != checked(indices.Length * 4))
        {
            throw new ArgumentException("Destination length must be four bytes per index.", nameof(destinationRgba));
        }

        if (indices.Overlaps(destinationRgba) || paletteRgba.Overlaps(destinationRgba))
        {
            throw new ArgumentException("Destination must not overlap indices or palette.", nameof(destinationRgba));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var paletteEntries = paletteRgba.Length / 4;
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            if ((pixel & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (indices[pixel] >= paletteEntries)
            {
                throw new ArgumentException("An index has no matching palette entry.", nameof(indices));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            if ((pixel & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            paletteRgba.Slice(indices[pixel] * 4, 4).CopyTo(destinationRgba.Slice(pixel * 4, 4));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Converts complete straight-alpha RGBA pixels without allowing hidden RGB to leak through alpha.</summary>
    /// <param name="rgba">Complete four-byte pixels in red, green, blue, alpha order.</param>
    /// <returns>A new equally sized premultiplied BGRA buffer.</returns>
    /// <exception cref="ArgumentException">The input ends with an incomplete pixel.</exception>
    public static byte[] PremultiplyRgba(ReadOnlySpan<byte> rgba)
    {
        return PremultiplyRgba(rgba, CancellationToken.None);
    }

    /// <summary>Converts straight-alpha RGBA to a separate premultiplied BGRA buffer with bounded cancellation intervals.</summary>
    /// <param name="rgba">Complete four-byte source pixels, retained unchanged.</param>
    /// <param name="cancellationToken">Checked before allocation, every 1024 pixels, and before returning the completed image.</param>
    /// <returns>One equally sized converted buffer; partial pixels are never published.</returns>
    /// <exception cref="ArgumentException">The input ends with an incomplete pixel.</exception>
    /// <exception cref="OperationCanceledException">Conversion is canceled before completion.</exception>
    public static byte[] PremultiplyRgba(ReadOnlySpan<byte> rgba, CancellationToken cancellationToken)
    {
        if (rgba.Length % 4 != 0)
        {
            throw new ArgumentException("RGBA data must contain complete pixels.", nameof(rgba));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var bgra = new byte[rgba.Length];
        PremultiplyRgba(rgba, bgra, cancellationToken);
        return bgra;
    }

    /// <summary>Fully writes separate reusable storage as premultiplied BGRA without changing source pixels.</summary>
    /// <param name="rgba">Complete four-byte straight-alpha RGBA pixels, borrowed without modification.</param>
    /// <param name="bgra">Exactly equally sized, nonoverlapping destination storage; every byte is overwritten.</param>
    /// <param name="cancellationToken">Checked before writes, every 1024 pixels, and before successful return.</param>
    /// <exception cref="ArgumentException">Pixels are incomplete, destination length differs, or spans overlap.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled; destination may then be partially written.</exception>
    /// <remarks>Validate all span arguments before cancellation or writes. The caller must not publish a partial destination.</remarks>
    public static void PremultiplyRgba(ReadOnlySpan<byte> rgba, Span<byte> bgra, CancellationToken cancellationToken)
    {
        if (rgba.Length % 4 != 0)
        {
            throw new ArgumentException("RGBA data must contain complete pixels.", nameof(rgba));
        }

        if (bgra.Length != rgba.Length)
        {
            throw new ArgumentException("Destination length must match the RGBA input.", nameof(bgra));
        }

        if (rgba.Overlaps(bgra))
        {
            throw new ArgumentException("Source and destination must not overlap.", nameof(bgra));
        }

        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < rgba.Length; index += 4)
        {
            if ((index & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var alpha = rgba[index + 3];
            if (alpha == 0)
            {
                bgra.Slice(index, 4).Clear();
                continue;
            }

            if (alpha == byte.MaxValue)
            {
                bgra[index] = rgba[index + 2];
                bgra[index + 1] = rgba[index + 1];
                bgra[index + 2] = rgba[index];
                bgra[index + 3] = alpha;
                continue;
            }

            bgra[index] = (byte)(rgba[index + 2] * alpha / 255);
            bgra[index + 1] = (byte)(rgba[index + 1] * alpha / 255);
            bgra[index + 2] = (byte)(rgba[index] * alpha / 255);
            bgra[index + 3] = alpha;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Converts complete opaque RGB pixels to premultiplied BGRA with full alpha.</summary>
    /// <param name="rgb">Complete three-byte pixels in red, green, blue order.</param>
    /// <returns>A new BGRA buffer containing one opaque pixel per source pixel.</returns>
    /// <exception cref="ArgumentException">The input ends with an incomplete pixel.</exception>
    /// <exception cref="OverflowException">The expanded pixel count cannot fit in a managed buffer.</exception>
    public static byte[] OpaqueRgb(ReadOnlySpan<byte> rgb)
    {
        return ConvertOpaqueRgb(rgb, true, CancellationToken.None);
    }

    /// <summary>Expands borrowed RGB24 pixels to a separate straight-alpha RGBA8 buffer with full alpha.</summary>
    /// <param name="rgb">Complete three-byte pixels in red, green, blue order, retained unchanged.</param>
    /// <param name="cancellationToken">
    ///     Checked before allocation, every 1024 pixels, and before returning the completed
    ///     buffer.
    /// </param>
    /// <returns>One new four-byte RGBA pixel per source pixel; empty input returns an empty buffer.</returns>
    /// <exception cref="ArgumentException">The input ends with an incomplete pixel, checked before cancellation.</exception>
    /// <exception cref="OverflowException">The expanded pixel count cannot fit in a managed buffer.</exception>
    /// <exception cref="OperationCanceledException">Conversion is canceled before completion.</exception>
    /// <remarks>Time and output storage are linear in the pixel count; auxiliary storage is constant.</remarks>
    public static byte[] OpaqueRgba(ReadOnlySpan<byte> rgb, CancellationToken cancellationToken)
    {
        return ConvertOpaqueRgb(rgb, false, cancellationToken);
    }

    /// <summary>Expands opaque RGB once, choosing only the red/blue destination order.</summary>
    /// <param name="rgb">Complete RGB pixels, borrowed without modification.</param>
    /// <param name="blueFirst">Whether the destination is BGRA rather than RGBA.</param>
    /// <param name="cancellationToken">Cancellation observed before allocation, periodically, and before return.</param>
    /// <returns>A newly owned four-byte-per-pixel buffer with opaque alpha.</returns>
    /// <exception cref="ArgumentException">The input contains an incomplete RGB pixel.</exception>
    /// <exception cref="OverflowException">The expanded pixels cannot fit in a managed buffer.</exception>
    /// <exception cref="OperationCanceledException">Conversion is canceled before completion.</exception>
    private static byte[] ConvertOpaqueRgb(ReadOnlySpan<byte> rgb, bool blueFirst, CancellationToken cancellationToken)
    {
        if (rgb.Length % 3 != 0)
        {
            throw new ArgumentException("RGB data must contain complete pixels.", nameof(rgb));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new byte[checked(rgb.Length / 3 * 4)];
        var firstChannel = blueFirst ? 2 : 0;
        var thirdChannel = 2 - firstChannel;
        for (var source = 0; source < rgb.Length; source += 3)
        {
            var target = source / 3 * 4;
            if ((target & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            pixels[target] = rgb[source + firstChannel];
            pixels[target + 1] = rgb[source + 1];
            pixels[target + 2] = rgb[source + thirdChannel];
            pixels[target + 3] = byte.MaxValue;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return pixels;
    }
}
