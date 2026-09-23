using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes one bounded S3TC image into independently owned straight-alpha RGBA8 pixels.</summary>
/// <remarks>Blocks are stored left to right, then top to bottom, including complete blocks at partial image edges.
/// RGB565 expansion and color or alpha interpolation use integer arithmetic without color-space conversion or premultiplication.
/// The compressed source is borrowed only until the call returns; the resulting image retains its newly allocated pixel array.</remarks>
public static class S3tcDecoder
{
    private const int ComponentCount = 4;

    /// <summary>Counts the exact encoded bytes for one image, including complete blocks at partial edges.</summary>
    /// <param name="width">The positive image width in pixels.</param>
    /// <param name="height">The positive image height in pixels.</param>
    /// <param name="format">The explicit supported block layout and color policy.</param>
    /// <returns>The checked signed 64-bit encoded extent, without allocating or reading pixels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive or the format is unknown.</exception>
    /// <exception cref="OverflowException">The encoded byte count cannot be represented as a signed 64-bit value.</exception>
    public static long GetEncodedLength(int width, int height, S3tcFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var blockBytes = GetBlockBytes(format);
        return checked(((long)width + 3) / 4 * (((long)height + 3) / 4) * blockBytes);
    }

    /// <summary>Admits the complete encoded extent and decoded pixel budget before allocating one RGBA8 image.</summary>
    /// <param name="pixels">Exactly one encoded image, borrowed and kept unchanged until decoding returns.</param>
    /// <param name="width">The positive decoded image width.</param>
    /// <param name="height">The positive decoded image height.</param>
    /// <param name="format">The explicit supported block layout and color policy.</param>
    /// <param name="maximumDecodedBytes">The positive inclusive byte budget for the newly allocated RGBA8 pixels.</param>
    /// <param name="cancellationToken">Cancellation checked before admission, on each block row, every 256 blocks and before returning.</param>
    /// <returns>A top-left-origin image backed by newly allocated pixels that do not retain the compressed source.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or budget is not positive, or the format is unknown.</exception>
    /// <exception cref="InvalidDataException">The encoded extent is not exact, or decoded pixels exceed the budget or managed array limit.</exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; no partial image is returned.</exception>
    public static DecodedImage Decode(ReadOnlySpan<byte> pixels, int width, int height, S3tcFormat format,
        long maximumDecodedBytes = 256L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var encodedLength = GetEncodedLength(width, height, format);
        var pixelCount = (long)width * height;
        if (pixelCount > Array.MaxLength / ComponentCount)
            throw new InvalidDataException("The decoded S3TC image exceeds managed array limits.");
        var decodedLength = checked((int)(pixelCount * ComponentCount));
        if (decodedLength > maximumDecodedBytes)
            throw new InvalidDataException("The decoded S3TC image exceeds the decoded-pixel budget.");
        if (pixels.Length != encodedLength)
            throw new InvalidDataException($"The S3TC image has {pixels.Length} encoded bytes, expected {encodedLength}.");

        cancellationToken.ThrowIfCancellationRequested();
        var rgba = new byte[decodedLength];
        var blockBytes = GetBlockBytes(format);
        var blocksWide = (int)(((long)width + 3) / 4);
        var blocksHigh = (int)(((long)height + 3) / 4);
        Span<uint> colors = stackalloc uint[4];
        Span<byte> alpha = stackalloc byte[16];
        var source = 0;
        for (var blockY = 0; blockY < blocksHigh; blockY++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var blockX = 0; blockX < blocksWide; blockX++, source += blockBytes)
            {
                if ((blockX & 255) == 0) cancellationToken.ThrowIfCancellationRequested();
                var block = pixels.Slice(source, blockBytes);
                var colorOffset = format is S3tcFormat.Bc2 or S3tcFormat.Bc3 ? 8 : 0;
                DecodeColors(block[colorOffset..], format != S3tcFormat.Bc1PunchThroughAlpha, colors);

                switch (format)
                {
                    case S3tcFormat.Bc2:
                        DecodeBc2Alpha(block, alpha);
                        break;
                    case S3tcFormat.Bc3:
                        DecodeBc3Alpha(block, alpha);
                        break;
                    default:
                        alpha.Fill(byte.MaxValue);
                        break;
                }

                var colorIndices = BinaryPrimitives.ReadUInt32LittleEndian(block[(colorOffset + 4)..]);
                for (var pixel = 0; pixel < 16; pixel++)
                {
                    var localX = pixel & 3;
                    var localY = pixel >> 2;
                    var x = blockX * 4 + localX;
                    var y = blockY * 4 + localY;
                    if (x >= width || y >= height) continue;

                    var color = colors[(int)((colorIndices >> (pixel * 2)) & 3)];
                    var target = (y * width + x) * ComponentCount;
                    rgba[target] = (byte)color;
                    rgba[target + 1] = (byte)(color >> 8);
                    rgba[target + 2] = (byte)(color >> 16);
                    rgba[target + 3] = format == S3tcFormat.Bc1PunchThroughAlpha && color >> 24 == 0
                        ? (byte)0
                        : alpha[pixel];
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, rgba);
    }

    /// <summary>Returns the block extent while rejecting unknown format values before any source access.</summary>
    /// <param name="format">The explicit block layout.</param>
    /// <returns>Eight bytes for BC1 or sixteen bytes for BC2 and BC3.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The format value is unknown.</exception>
    private static int GetBlockBytes(S3tcFormat format) => format switch
    {
        S3tcFormat.Bc1FourColor or S3tcFormat.Bc1PunchThroughAlpha => 8,
        S3tcFormat.Bc2 or S3tcFormat.Bc3 => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The S3TC format is unknown.")
    };

    /// <summary>Expands RGB565 endpoints and constructs the exact integer color palette for one block.</summary>
    /// <param name="block">The eight-byte color block, excluding any separate alpha data.</param>
    /// <param name="forceFourColors">Whether four opaque colors are required regardless of endpoint ordering.</param>
    /// <param name="colors">The four packed RGBA entries, with red in the least significant byte.</param>
    private static void DecodeColors(ReadOnlySpan<byte> block, bool forceFourColors, Span<uint> colors)
    {
        var color0 = BinaryPrimitives.ReadUInt16LittleEndian(block);
        var color1 = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
        colors[0] = ExpandRgb565(color0) | 0xff000000u;
        colors[1] = ExpandRgb565(color1) | 0xff000000u;

        if (forceFourColors || color0 > color1)
        {
            colors[2] = Interpolate(colors[0], colors[1], 2, 1, 3) | 0xff000000u;
            colors[3] = Interpolate(colors[0], colors[1], 1, 2, 3) | 0xff000000u;
        }
        else
        {
            colors[2] = Interpolate(colors[0], colors[1], 1, 1, 2) | 0xff000000u;
            colors[3] = 0;
        }
    }

    /// <summary>Expands each explicitly stored four-bit alpha sample to its exact eight-bit multiple of seventeen.</summary>
    /// <param name="block">The complete sixteen-byte BC2 block, beginning with its alpha nibbles.</param>
    /// <param name="alpha">Sixteen row-major alpha values.</param>
    private static void DecodeBc2Alpha(ReadOnlySpan<byte> block, Span<byte> alpha)
    {
        for (var pixel = 0; pixel < 16; pixel++)
        {
            var nibble = (block[pixel >> 1] >> ((pixel & 1) * 4)) & 0x0f;
            alpha[pixel] = (byte)(nibble * 17);
        }
    }

    /// <summary>Builds the endpoint-ordered BC3 alpha palette and unpacks its little-endian three-bit indices.</summary>
    /// <param name="block">The complete sixteen-byte BC3 block, beginning with alpha endpoints and indices.</param>
    /// <param name="alpha">Sixteen row-major alpha values.</param>
    private static void DecodeBc3Alpha(ReadOnlySpan<byte> block, Span<byte> alpha)
    {
        Span<byte> palette = stackalloc byte[8];
        palette[0] = block[0];
        palette[1] = block[1];
        if (palette[0] > palette[1])
        {
            for (var index = 1; index <= 6; index++)
                palette[index + 1] = (byte)(((7 - index) * palette[0] + index * palette[1]) / 7);
        }
        else
        {
            for (var index = 1; index <= 4; index++)
                palette[index + 1] = (byte)(((5 - index) * palette[0] + index * palette[1]) / 5);
            palette[6] = 0;
            palette[7] = byte.MaxValue;
        }

        ulong indices = 0;
        for (var index = 0; index < 6; index++)
            indices |= (ulong)block[index + 2] << (index * 8);
        for (var pixel = 0; pixel < 16; pixel++)
            alpha[pixel] = palette[(int)((indices >> (pixel * 3)) & 7)];
    }

    /// <summary>Expands RGB565 channels by bit replication while preserving red in the least significant output byte.</summary>
    /// <param name="packed">One stored sixteen-bit RGB endpoint.</param>
    /// <returns>Packed eight-bit RGB channels with the alpha byte clear.</returns>
    private static uint ExpandRgb565(ushort packed)
    {
        var red = (packed >> 11) & 0x1f;
        var green = (packed >> 5) & 0x3f;
        var blue = packed & 0x1f;
        return (uint)((red << 3) | (red >> 2) |
                      (((green << 2) | (green >> 4)) << 8) |
                      (((blue << 3) | (blue >> 2)) << 16));
    }

    /// <summary>Interpolates packed RGB channels independently using integer division without rounding.</summary>
    /// <param name="first">The first packed RGB endpoint.</param>
    /// <param name="second">The second packed RGB endpoint.</param>
    /// <param name="firstWeight">The first endpoint's positive integer weight.</param>
    /// <param name="secondWeight">The second endpoint's positive integer weight.</param>
    /// <param name="divisor">The positive sum of the interpolation weights.</param>
    /// <returns>The interpolated packed RGB channels with the alpha byte clear.</returns>
    private static uint Interpolate(uint first, uint second, int firstWeight, int secondWeight, int divisor)
    {
        uint result = 0;
        for (var shift = 0; shift < 24; shift += 8)
        {
            var value = (((first >> shift) & 0xff) * (uint)firstWeight +
                         ((second >> shift) & 0xff) * (uint)secondWeight) / (uint)divisor;
            result |= value << shift;
        }
        return result;
    }
}
