// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes admitted DDS storage into bounded unsigned eight-bit color samples.</summary>
internal static class DdsRgba8Decoder
{
    /// <summary>Decodes one authored level with bounded encoded tiles and skips every unrelated mip payload.</summary>
    internal static DecodedImage DecodeLevel(Stream input, int level, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var chain = DdsImageInspection.InspectMipChain(input, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, chain.Levels.Count);
            return DecodeSelected(input, start, chain, chain.Levels[level], maximumDecodedBytes, cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Decodes level zero with bounded reads without requiring complete lower mip payloads.</summary>
    internal static DecodedImage Decode(Stream input, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var header = DdsHeaderReader.ReadStreamHeader(input, input.Length - start, cancellationToken);
            return DecodeSelected(input, start, header, header.Levels[0], maximumDecodedBytes, cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Decodes an already admitted extent using bounded tiles shared by top-only and selected-mip operations.</summary>
    /// <param name="input">Borrowed unchanged source, repositioned per tile; the caller restores its position.</param>
    /// <param name="start">Absolute position of the source's DDS magic.</param>
    /// <param name="chain">Admitted layout and source alpha interpretation.</param>
    /// <param name="selected">The single validated extent to decode.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive output allocation budget.</param>
    /// <param name="cancellationToken">Cancels allocation admission, reads, tile work and publication.</param>
    /// <returns>Owned RGBA8 pixels without borrowing source storage.</returns>
    private static DecodedImage DecodeSelected(Stream input, long start, DdsMipChainInfo chain,
        DdsMipLevelInfo selected, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        RequireRgba8(chain.Layout, chain.AlphaMode);
        var pixels = (long)selected.Width * selected.Height;
        if (pixels > Array.MaxLength / 4 || pixels > maximumDecodedBytes / 4)
        {
            throw new InvalidDataException(
                "The selected DDS level exceeds its decoded-pixel budget or managed array limit.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var rgba = new byte[(int)(pixels * 4)];
        var encoded = new byte[(int)Math.Min(selected.RowPitch, 16 * 1024)];
        var blockBytes = chain.Layout.BlockBytes;
        var rowStep = blockBytes == 0 ? 1 : 4;
        for (var y = 0; y < selected.Height; y += rowStep)
        {
            var tileHeight = Math.Min(rowStep, selected.Height - y);
            for (var x = 0; x < selected.Width;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var tileWidth = Math.Min(4096, selected.Width - x);
                var encodedLength = blockBytes == 0
                    ? tileWidth * (chain.BitsPerPixel / 8)
                    : (tileWidth + 3) / 4 * blockBytes;
                var columnOffset = blockBytes == 0 ? (long)x * (chain.BitsPerPixel / 8) : (long)(x / 4) * blockBytes;
                input.Position = start + selected.EncodedOffset + y / rowStep * selected.RowPitch + columnOffset;
                DdsStreamReader.ReadExactly(input, encoded.AsSpan(0, encodedLength), cancellationToken);
                var tile = DecodePixels(encoded.AsSpan(0, encodedLength), tileWidth, tileHeight,
                    encodedLength, chain.Layout, 64 * 1024, cancellationToken);
                for (var row = 0; row < tileHeight; row++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    tile.Pixels.Span.Slice(row * tileWidth * 4, tileWidth * 4)
                        .CopyTo(rgba.AsSpan(((y + row) * selected.Width + x) * 4));
                }

                x += tileWidth;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(selected.Width, selected.Height, rgba);
    }

    /// <summary>Rejects unsupported alpha meanings and component narrowing before a decoded image is allocated.</summary>
    /// <param name="layout">The header's validated storage descriptor.</param>
    /// <param name="alphaMode">The source alpha interpretation, independent of stored channel values.</param>
    private static void RequireRgba8(DdsPixelLayout layout, SceneAlphaMeaning alphaMode)
    {
        if (alphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
        {
            throw new NotSupportedException(
                "DDS premultiplied or custom alpha requires explicit interpretation before RGBA decoding.");
        }

        if (layout.BitsPerPixel > 32 || BitOperations.PopCount(layout.RedMask) > 8 ||
            BitOperations.PopCount(layout.GreenMask) > 8 ||
            BitOperations.PopCount(layout.BlueMask) > 8 || BitOperations.PopCount(layout.AlphaMask) > 8)
        {
            throw new NotSupportedException(
                "DDS components wider than eight bits require a higher-precision output contract.");
        }
    }

    /// <summary>Decodes only the admitted level zero into a new bounded RGBA8 buffer, leaving all source bytes unchanged.</summary>
    internal static DecodedImage Decode(ReadOnlySpan<byte> content, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var info = DdsImageInspection.Inspect(content, cancellationToken);
        RequireRgba8(info.Layout, info.AlphaMode);
        var pixels = content.Slice(info.EncodedOffset, info.EncodedLength);
        return DecodePixels(pixels, info.Width, info.Height, info.RowPitch, info.Layout, maximumDecodedBytes,
            cancellationToken);
    }

    /// <summary>Dispatches one complete admitted image or bounded tile to the existing sample decoder.</summary>
    /// <param name="pixels">Exactly the selected image or tile's encoded bytes.</param>
    /// <param name="width">Positive visible width.</param>
    /// <param name="height">Positive visible height.</param>
    /// <param name="rowPitch">Encoded packed row width; block decoders derive their complete block rows.</param>
    /// <param name="layout">Previously admitted source masks or compressed storage.</param>
    /// <param name="maximumDecodedBytes">Inclusive output allocation budget.</param>
    /// <param name="cancellationToken">Cancels decoder work without returning partial pixels.</param>
    /// <returns>Independently owned straight RGBA8 pixels.</returns>
    private static DecodedImage DecodePixels(ReadOnlySpan<byte> pixels, int width, int height, int rowPitch,
        DdsPixelLayout layout, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        return layout.Compression switch
        {
            "BC1" => S3tcDecoder.Decode(pixels, width, height, S3tcFormat.Bc1PunchThroughAlpha, maximumDecodedBytes,
                cancellationToken),
            "BC2" => S3tcDecoder.Decode(pixels, width, height, S3tcFormat.Bc2, maximumDecodedBytes, cancellationToken),
            "BC3" => S3tcDecoder.Decode(pixels, width, height, S3tcFormat.Bc3, maximumDecodedBytes, cancellationToken),
            "BC4" => Bc4Bc5Decoder.Decode(pixels, width, height, Bc4Bc5Format.Bc4Unorm, maximumDecodedBytes,
                cancellationToken),
            "BC5" => Bc4Bc5Decoder.Decode(pixels, width, height, Bc4Bc5Format.Bc5Unorm, maximumDecodedBytes,
                cancellationToken),
            "BC7" => Bc7Decoder.Decode(pixels, width, height, maximumDecodedBytes, cancellationToken),
            _ => DecodePacked(pixels, width, height, rowPitch, layout, maximumDecodedBytes, cancellationToken)
        };
    }

    /// <summary>Maps admitted masks to the existing packed decoder, duplicating luminance only in output channel routing.</summary>
    /// <param name="pixels">The exact encoded image or tile, including its row padding.</param>
    /// <param name="width">The positive visible width.</param>
    /// <param name="height">The positive visible height.</param>
    /// <param name="rowPitch">The encoded row extent.</param>
    /// <param name="layout">Validated contiguous masks with at most eight bits per component.</param>
    /// <param name="maximumDecodedBytes">The inclusive RGBA output limit.</param>
    /// <param name="cancellationToken">Cancels the existing row and pixel decoder.</param>
    /// <returns>Owned straight RGBA pixels with the established nearest-integer normalization.</returns>
    private static DecodedImage DecodePacked(ReadOnlySpan<byte> pixels, int width, int height, int rowPitch,
        DdsPixelLayout layout, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        Span<uint> masks =
        [
            layout.RedMask, layout.Luminance ? layout.RedMask : layout.GreenMask,
            layout.Luminance ? layout.RedMask : layout.BlueMask, layout.AlphaMask
        ];
        Span<int> shifts = stackalloc int[4];
        Span<int> bits = stackalloc int[4];
        for (var index = 0; index < masks.Length; index++)
        {
            shifts[index] = masks[index] == 0 ? 0 : BitOperations.TrailingZeroCount(masks[index]);
            bits[index] = BitOperations.PopCount(masks[index]);
        }

        return PackedPixelDecoder.Decode(pixels, width, height, rowPitch, layout.BitsPerPixel / 8,
            shifts, bits, maximumDecodedBytes, cancellationToken);
    }
}
