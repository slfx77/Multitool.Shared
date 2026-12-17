// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Processing.Images;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Inspects and decodes explicit signed BC5 DDS storage without unsigned remapping.</summary>
internal static class DdsBc5SnormDecoder
{
    /// <summary>Inspects only an explicitly signed BC5S or DXGI84 level-zero surface without decoding pixels.</summary>
    internal static DdsImageInfo InspectBc5Snorm(ReadOnlySpan<byte> content,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = DdsHeaderReader.ReadHeader(content, content.Length, true);
        RequireBc5Snorm(header);
        var level = header.Levels[0];
        cancellationToken.ThrowIfCancellationRequested();
        return new DdsImageInfo(header.Width, header.Height, header.DeclaredMipCount, header.HasMipCountFlag,
            (int)level.EncodedOffset, (int)level.EncodedLength, (int)level.RowPitch, header.Layout, "RG",
            header.AlphaMode);
    }

    /// <summary>Validates every authored signed-BC5 mip extent using the ordinary bounded DDS header parser.</summary>
    internal static DdsMipChainInfo InspectBc5SnormMipChain(Stream input,
        CancellationToken cancellationToken = default)
    {
        var chain = DdsImageInspection.InspectMipChainCore(input, true, cancellationToken);
        RequireBc5Snorm(chain);
        cancellationToken.ThrowIfCancellationRequested();
        return chain;
    }

    /// <summary>Decodes signed BC5 level zero to Float32 RG data without unsigned remapping or normal reconstruction.</summary>
    internal static LinearRgbaImage DecodeRgbaFloat(ReadOnlySpan<byte> content,
        long maximumDecodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var header = DdsHeaderReader.ReadHeader(content, content.Length, true);
        var selected = header.Levels[0];
        var rgba = AllocateBc5Snorm(header, selected, maximumDecodedBytes, cancellationToken);
        for (var y = 0; y < selected.Height; y += 4)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = content.Slice((int)(selected.EncodedOffset + y / 4 * selected.RowPitch),
                (int)selected.RowPitch);
            DecodeBc5SnormRow(row, 0, y, selected.Width, selected.Height, rgba, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new LinearRgbaImage(selected.Width, selected.Height, rgba);
    }

    /// <summary>Reads signed BC5 level zero as Float32 samples without reading or requiring lower mip payloads.</summary>
    internal static LinearRgbaImage DecodeRgbaFloat(Stream input,
        long maximumDecodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var header = DdsHeaderReader.ReadStreamHeader(input, input.Length - start, cancellationToken, true);
            return DecodeBc5SnormSelected(input, start, header, header.Levels[0], maximumDecodedBytes,
                cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Decodes one authored signed-BC5 mip to Float32 after validating the complete declared chain.</summary>
    internal static LinearRgbaImage DecodeRgbaFloatLevel(Stream input, int level,
        long maximumDecodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var chain = InspectBc5SnormMipChain(input, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, chain.Levels.Count);
            return DecodeBc5SnormSelected(input, start, chain, chain.Levels[level], maximumDecodedBytes,
                cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Checks exact signed identities and alpha interpretation without admitting other BC5 layouts.</summary>
    /// <param name="chain">Previously admitted DDS dimensions, layout and alpha metadata.</param>
    /// <exception cref="NotSupportedException">The identity or alpha interpretation is outside the signed-BC5 contract.</exception>
    private static void RequireBc5Snorm(DdsMipChainInfo chain)
    {
        if (chain.FormatId is not (DdsImageFormatIds.Bc5S or DdsImageFormatIds.Bc5Snorm) ||
            chain.AlphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
        {
            throw new NotSupportedException(
                "Float32 DDS decoding requires BC5S or DXGI BC5_SNORM with no premultiplied/custom alpha.");
        }
    }

    /// <summary>Admits signed metadata and the entire Float32 output before allocating any image-sized storage.</summary>
    /// <param name="chain">Previously admitted signed surface metadata.</param>
    /// <param name="selected">The authored level whose dimensions bound the output allocation.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive Float32 output byte budget.</param>
    /// <param name="cancellationToken">Checked immediately before allocation.</param>
    /// <returns>The single owned output array; samples have not yet been populated.</returns>
    /// <exception cref="InvalidDataException">The output would exceed its byte budget or managed-array extent.</exception>
    private static byte[] AllocateBc5Snorm(DdsMipChainInfo chain, DdsMipLevelInfo selected,
        long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        RequireBc5Snorm(chain);
        var pixels = (long)selected.Width * selected.Height;
        if (pixels > Array.MaxLength / 16 || pixels > maximumDecodedBytes / 16)
        {
            throw new InvalidDataException(
                "The selected DDS level exceeds its Float32 pixel budget or managed array limit.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new byte[(int)(pixels * 16)];
    }

    /// <summary>Reads bounded encoded row segments directly into the one retained Float32 output.</summary>
    /// <param name="input">Borrowed seekable source; its outer caller restores the position.</param>
    /// <param name="start">Absolute location of DDS magic.</param>
    /// <param name="chain">Admitted signed layout and surface metadata.</param>
    /// <param name="selected">One validated authored payload extent.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive decoded output byte budget.</param>
    /// <param name="cancellationToken">Cancels allocation, tile reads, block work and publication.</param>
    /// <returns>Fully populated owned Float32 samples, with no source buffers retained.</returns>
    private static LinearRgbaImage DecodeBc5SnormSelected(Stream input, long start, DdsMipChainInfo chain,
        DdsMipLevelInfo selected, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        var rgba = AllocateBc5Snorm(chain, selected, maximumDecodedBytes, cancellationToken);
        var encoded = new byte[(int)Math.Min(selected.RowPitch, 16 * 1024)];
        for (var y = 0; y < selected.Height; y += 4)
        {
            for (var x = 0; x < selected.Width; x += 4096)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var width = Math.Min(4096, selected.Width - x);
                var length = (width + 3) / 4 * 16;
                input.Position = start + selected.EncodedOffset + y / 4 * selected.RowPitch + (long)(x / 4) * 16;
                DdsStreamReader.ReadExactly(input, encoded.AsSpan(0, length), cancellationToken);
                DecodeBc5SnormRow(encoded.AsSpan(0, length), x, y, selected.Width, selected.Height,
                    rgba, cancellationToken);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new LinearRgbaImage(selected.Width, selected.Height, rgba);
    }

    /// <summary>Decodes complete blocks while clipped edge texels retain their original four-wide selector indices.</summary>
    /// <param name="encoded">One complete encoded block row or a bounded segment of it.</param>
    /// <param name="firstX">Pixel column corresponding to the first encoded block.</param>
    /// <param name="firstY">Pixel row corresponding to the encoded block row.</param>
    /// <param name="width">Full admitted output width.</param>
    /// <param name="height">Full admitted output height.</param>
    /// <param name="output">The single exact-size Float32 RGBA output array.</param>
    /// <param name="cancellationToken">Checked for each bounded block decode.</param>
    private static void DecodeBc5SnormRow(ReadOnlySpan<byte> encoded, int firstX, int firstY, int width, int height,
        Span<byte> output, CancellationToken cancellationToken)
    {
        Span<double> samples = stackalloc double[64];
        for (var block = 0; block < encoded.Length / 16; block++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bytes = encoded.Slice(block * 16, 16);
            Bc5SnormBlockDecoder.Decode(bytes, samples, cancellationToken);
            var x = firstX + block * 4;
            for (var row = 0; row < 4 && firstY + row < height; row++)
            {
                for (var column = 0; column < 4 && x + column < width; column++)
                {
                    var sample = (row * 4 + column) * 4;
                    var pixel = output.Slice(((firstY + row) * width + x + column) * 16, 16);
                    BinaryPrimitives.WriteSingleLittleEndian(pixel, (float)samples[sample]);
                    BinaryPrimitives.WriteSingleLittleEndian(pixel[4..], (float)samples[sample + 1]);
                    BinaryPrimitives.WriteSingleLittleEndian(pixel[8..], 0);
                    BinaryPrimitives.WriteSingleLittleEndian(pixel[12..], 1);
                }
            }
        }
    }
}
