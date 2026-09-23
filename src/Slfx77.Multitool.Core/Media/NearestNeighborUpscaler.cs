namespace Slfx77.Multitool.Core.Media;

/// <summary>
///     Enlarges a tightly packed four-channel image by a whole factor, replicating every source pixel into a
///     scale-by-scale block. The row shape mirrors the image preview's CPU enlargement: one horizontally replicated
///     destination row is built per source row and then stamped scale minus one more times.
/// </summary>
public static class NearestNeighborUpscaler
{
    /// <summary>Bytes per pixel of the tightly packed four-channel input and output.</summary>
    public const int BytesPerPixel = 4;

    /// <summary>Computes the destination size of an enlargement in checked arithmetic.</summary>
    /// <param name="width">The positive source pixel width.</param>
    /// <param name="height">The positive source pixel height.</param>
    /// <param name="scale">The positive whole enlargement factor.</param>
    /// <returns>Width times height times four times scale squared.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or the scale is not positive.</exception>
    /// <exception cref="OverflowException">The scaled buffer would not fit a 64-bit byte count.</exception>
    public static long ScaledByteCount(int width, int height, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        return checked((long)width * height * BytesPerPixel * scale * scale);
    }

    /// <summary>
    ///     Replicates every source pixel into a scale-by-scale block of the destination, optionally exchanging the
    ///     first and third channels of each pixel. Scale one degenerates to a copy with the same optional exchange.
    /// </summary>
    /// <param name="rgba">Exactly width times height times four bytes of straight-alpha pixels, top-left origin.</param>
    /// <param name="width">The positive source pixel width.</param>
    /// <param name="height">The positive source pixel height.</param>
    /// <param name="scale">The positive whole enlargement factor.</param>
    /// <param name="destination">
    ///     Exactly <see cref="ScaledByteCount" /> bytes, written tightly packed with a row stride of scale times width
    ///     times four.
    /// </param>
    /// <param name="swapRedBlue">
    ///     True to exchange bytes zero and two of every pixel, turning RGBA into BGRA. Alpha is copied straight; no
    ///     channel is premultiplied.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or the scale is not positive.</exception>
    /// <exception cref="ArgumentException">A buffer length does not match the dimensions.</exception>
    /// <exception cref="OverflowException">The scaled buffer would not fit a 64-bit byte count.</exception>
    public static void Upscale(ReadOnlySpan<byte> rgba, int width, int height, int scale, Span<byte> destination, bool swapRedBlue)
    {
        var scaledLength = ScaledByteCount(width, height, scale);

        // The source length divides the checked scaled length, so it cannot overflow here.
        var sourceLength = (long)width * height * BytesPerPixel;
        if (rgba.Length != sourceLength)
        {
            throw new ArgumentException("The RGBA buffer does not match the image dimensions.", nameof(rgba));
        }

        if (destination.Length != scaledLength)
        {
            throw new ArgumentException("The destination does not match the scaled image size.", nameof(destination));
        }

        // Both buffers are spans, so every row and block offset below fits an int.
        var sourceRowBytes = width * BytesPerPixel;
        var targetRowBytes = sourceRowBytes * scale;
        var blockBytes = targetRowBytes * scale;
        for (var y = 0; y < height; y++)
        {
            var source = rgba.Slice(y * sourceRowBytes, sourceRowBytes);
            var block = destination.Slice(y * blockBytes, blockBytes);
            var row = block[..targetRowBytes];
            ReplicateRow(source, row, scale, swapRedBlue);
            for (var copy = 1; copy < scale; copy++)
            {
                row.CopyTo(block.Slice(copy * targetRowBytes, targetRowBytes));
            }
        }
    }

    /// <summary>Writes one source row into a destination row, repeating each pixel scale times horizontally.</summary>
    /// <param name="source">One tightly packed source row.</param>
    /// <param name="row">The destination row, scale times as long as the source row.</param>
    /// <param name="scale">The positive whole enlargement factor.</param>
    /// <param name="swapRedBlue">True to exchange bytes zero and two of every pixel.</param>
    private static void ReplicateRow(ReadOnlySpan<byte> source, Span<byte> row, int scale, bool swapRedBlue)
    {
        var target = 0;
        for (var offset = 0; offset < source.Length; offset += BytesPerPixel)
        {
            var first = source[offset];
            var second = source[offset + 1];
            var third = source[offset + 2];
            var alpha = source[offset + 3];
            if (swapRedBlue)
            {
                (first, third) = (third, first);
            }

            for (var copy = 0; copy < scale; copy++)
            {
                row[target] = first;
                row[target + 1] = second;
                row[target + 2] = third;
                row[target + 3] = alpha;
                target += BytesPerPixel;
            }
        }
    }
}
