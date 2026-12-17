using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes bounded BC4/BC5 UNORM storage into raw red/green channels in independently owned RGBA8 pixels.</summary>
/// <remarks>
///     Blocks are stored left to right, then top to bottom, including complete blocks at partial image edges.
///     BC4 writes red with zero green and blue; BC5 writes red and green with zero blue. Both write opaque alpha.
///     Normal reconstruction, specular merging, color-space conversion, signed normalization and container/platform
///     interpretation are outside this decoder. The borrowed input must remain unchanged until decoding returns.
/// </remarks>
public static class Bc4Bc5Decoder
{
    private const int ComponentCount = 4;

    /// <summary>Counts the exact encoded extent of one level, including complete blocks at partial image edges.</summary>
    /// <param name="width">The positive image width in texels.</param>
    /// <param name="height">The positive image height in texels.</param>
    /// <param name="format">The explicit BC4 or BC5 unsigned normalized storage layout.</param>
    /// <returns>The checked signed 64-bit byte count, without allocating or inspecting source data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive or the format is unknown.</exception>
    /// <exception cref="OverflowException">The encoded extent exceeds signed 64-bit arithmetic.</exception>
    public static long GetEncodedLength(int width, int height, Bc4Bc5Format format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var blockBytes = GetBlockBytes(format);
        return checked(((long)width + 3) / 4 * (((long)height + 3) / 4) * blockBytes);
    }

    /// <summary>Admits the complete encoded extent and decoded byte budget before producing one raw-channel RGBA8 image.</summary>
    /// <param name="pixels">Exactly one encoded level in row-major block order, borrowed through this call.</param>
    /// <param name="width">The positive decoded width.</param>
    /// <param name="height">The positive decoded height.</param>
    /// <param name="format">The explicit unsigned BC4/BC5 layout; no signed format is implicitly admitted.</param>
    /// <param name="maximumDecodedBytes">The positive inclusive byte budget for the newly allocated RGBA8 pixels.</param>
    /// <param name="cancellationToken">
    ///     Cancels before admission/allocation, on each block row, every 256 blocks and before
    ///     return.
    /// </param>
    /// <returns>A top-left-origin straight-alpha RGBA8 image whose pixel buffer does not alias the input.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or budget is not positive, or the format is unknown.</exception>
    /// <exception cref="InvalidDataException">
    ///     The encoded extent is inexact, or decoded storage exceeds its budget or array
    ///     limit.
    /// </exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; no partially decoded image is returned.</exception>
    /// <remarks>
    ///     The output allocation is exactly four bytes per visible texel. Temporary storage consists only of
    ///     fixed-size channel blocks; encoded input is not copied and edge padding is never exposed as image pixels.
    /// </remarks>
    public static DecodedImage Decode(ReadOnlySpan<byte> pixels, int width, int height, Bc4Bc5Format format,
        long maximumDecodedBytes = 256L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var encodedLength = GetEncodedLength(width, height, format);
        var pixelCount = (long)width * height;
        if (pixelCount > Array.MaxLength / ComponentCount)
        {
            throw new InvalidDataException("The decoded BC4/BC5 image exceeds managed array limits.");
        }

        var decodedLength = checked((int)(pixelCount * ComponentCount));
        if (decodedLength > maximumDecodedBytes)
        {
            throw new InvalidDataException("The decoded BC4/BC5 image exceeds the decoded-pixel budget.");
        }

        if (pixels.Length != encodedLength)
        {
            throw new InvalidDataException(
                "BC4/BC5 encoded bytes must exactly match the declared image's complete blocks.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var rgba = new byte[decodedLength];
        var blockBytes = GetBlockBytes(format);
        var blocksWide = (int)(((long)width + 3) / 4);
        var blocksHigh = (int)(((long)height + 3) / 4);
        Span<byte> red = stackalloc byte[16];
        Span<byte> green = stackalloc byte[16];
        green.Clear();
        var source = 0;
        for (var blockY = 0; blockY < blocksHigh; blockY++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var blockX = 0; blockX < blocksWide; blockX++, source += blockBytes)
            {
                if ((blockX & 255) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var block = pixels.Slice(source, blockBytes);
                BcUnormChannelBlock.Decode(block, red);
                if (format == Bc4Bc5Format.Bc5Unorm)
                {
                    BcUnormChannelBlock.Decode(block[8..], green);
                }

                for (var pixel = 0; pixel < 16; pixel++)
                {
                    var x = blockX * 4 + (pixel & 3);
                    var y = blockY * 4 + (pixel >> 2);
                    if (x >= width || y >= height)
                    {
                        continue;
                    }

                    var target = (y * width + x) * ComponentCount;
                    rgba[target] = red[pixel];
                    rgba[target + 1] = green[pixel];
                    rgba[target + 2] = 0;
                    rgba[target + 3] = byte.MaxValue;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, rgba);
    }

    /// <summary>Returns the stored block stride and rejects every format outside the explicit UNORM pair.</summary>
    /// <param name="format">The declared storage format.</param>
    /// <returns>Eight bytes for BC4 UNORM or sixteen for BC5 UNORM.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The format is not an implemented UNORM layout.</exception>
    private static int GetBlockBytes(Bc4Bc5Format format)
    {
        return format switch
        {
            Bc4Bc5Format.Bc4Unorm => 8,
            Bc4Bc5Format.Bc5Unorm => 16,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The BC4/BC5 UNORM format is unknown.")
        };
    }
}
