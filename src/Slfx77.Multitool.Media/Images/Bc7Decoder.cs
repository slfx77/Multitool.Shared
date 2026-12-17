// SPDX-License-Identifier: 0BSD

using BCnEncoder.Decoder;
using BCnEncoder.Shared;
using CommunityToolkit.HighPerformance;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes bounded BC7 blocks through the pinned portable codec without copying the encoded image.</summary>
/// <remarks>
///     Source blocks are row-major, including complete blocks at partial edges. Stored RGBA8 values
///     are preserved without gamma conversion, alpha rewriting or game interpretation. The codec owns bounded
///     per-block scratch; this adapter reuses one output block and does not retain the borrowed input.
/// </remarks>
public static class Bc7Decoder
{
    /// <summary>Admits exact block storage and an output budget before decoding one BC7 image.</summary>
    /// <param name="pixels">Exactly one borrowed encoded level, unchanged until decoding returns.</param>
    /// <param name="width">Positive visible width in texels.</param>
    /// <param name="height">Positive visible height in texels.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive RGBA8 allocation limit, defaulting to 256 MiB.</param>
    /// <param name="cancellationToken">Cancels before admission, allocation, every block and publication.</param>
    /// <returns>Owned top-left-origin RGBA8 pixels with padded block edges removed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or budget is not positive.</exception>
    /// <exception cref="InvalidDataException">
    ///     Encoded storage is inexact or the output exceeds its budget or managed array
    ///     limits.
    /// </exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; no partial image is returned.</exception>
    public static DecodedImage Decode(ReadOnlySpan<byte> pixels, int width, int height,
        long maximumDecodedBytes = 256L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var pixelCount = (long)width * height;
        if (pixelCount > Array.MaxLength / 4 || pixelCount > maximumDecodedBytes / 4)
        {
            throw new InvalidDataException("The decoded BC7 image exceeds its pixel budget or managed array limits.");
        }

        var blocksWide = (width + 3L) / 4;
        var blocksHigh = (height + 3L) / 4;
        if (pixels.Length != blocksWide * blocksHigh * 16)
        {
            throw new InvalidDataException("BC7 bytes must exactly match the image's complete blocks.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var rgba = new byte[(int)(pixelCount * 4)];
        var decoder = new BcDecoder();
        Span<ColorRgba32> block = stackalloc ColorRgba32[16];
        var blockView = block.AsSpan2D(4, 4);
        var source = 0;
        for (var blockY = 0; blockY < blocksHigh; blockY++)
        {
            for (var blockX = 0; blockX < blocksWide; blockX++, source += 16)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Direct3D defines the reserved no-mode block as zero; the codec substitutes diagnostic magenta.
                if (pixels[source] == 0)
                {
                    block.Clear();
                }
                else
                {
                    decoder.DecodeBlock(pixels.Slice(source, 16), CompressionFormat.Bc7, blockView);
                }

                for (var pixel = 0; pixel < 16; pixel++)
                {
                    var x = blockX * 4 + (pixel & 3);
                    var y = blockY * 4 + (pixel >> 2);
                    if (x >= width || y >= height)
                    {
                        continue;
                    }

                    var target = (y * width + x) * 4;
                    var color = block[pixel];
                    rgba[target] = color.r;
                    rgba[target + 1] = color.g;
                    rgba[target + 2] = color.b;
                    rgba[target + 3] = color.a;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, rgba);
    }
}
