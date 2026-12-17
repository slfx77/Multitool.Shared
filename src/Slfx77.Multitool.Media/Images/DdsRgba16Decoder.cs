// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Preserves authored RGBA16 UNORM samples while decoding bounded DDS extents.</summary>
internal static class DdsRgba16Decoder
{
    /// <summary>Copies level-zero DXGI R16G16B16A16_UNORM samples into owned tight RGBA16 storage.</summary>
    internal static Rgba16Image DecodeRgba16(ReadOnlySpan<byte> content, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var header = DdsHeaderReader.ReadHeader(content, content.Length);
        var selected = header.Levels[0];
        var rgba = AllocateRgba16(header, selected, maximumDecodedBytes, cancellationToken);
        var rowBytes = selected.Width * 8;
        for (var y = 0; y < selected.Height; y++)
        {
            var source = content.Slice((int)(selected.EncodedOffset + y * selected.RowPitch), rowBytes);
            var destination = rgba.AsSpan(y * rowBytes, rowBytes);
            while (!source.IsEmpty)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(source.Length, 16 * 1024);
                source[..count].CopyTo(destination);
                source = source[count..];
                destination = destination[count..];
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new Rgba16Image(selected.Width, selected.Height, rgba);
    }

    /// <summary>Reads level-zero DXGI R16G16B16A16_UNORM samples without requiring declared lower payloads.</summary>
    internal static Rgba16Image DecodeRgba16(Stream input, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var header = DdsHeaderReader.ReadStreamHeader(input, input.Length - start, cancellationToken);
            return DecodeRgba16Selected(input, start, header, header.Levels[0], maximumDecodedBytes, cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Reads one authored DXGI R16G16B16A16_UNORM level while skipping every unrelated payload.</summary>
    internal static Rgba16Image DecodeRgba16Level(Stream input, int level, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = DdsStreamReader.RequireStream(input, cancellationToken);
        try
        {
            var chain = DdsImageInspection.InspectMipChain(input, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, chain.Levels.Count);
            return DecodeRgba16Selected(input, start, chain, chain.Levels[level], maximumDecodedBytes,
                cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Reads only tight sample rows of one admitted wide level directly into independently owned storage.</summary>
    /// <param name="input">Borrowed unchanged source; the enclosing operation restores its position.</param>
    /// <param name="start">Absolute position of the DDS magic.</param>
    /// <param name="chain">Validated storage and alpha declarations.</param>
    /// <param name="selected">The admitted level whose samples are copied.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive output allocation budget.</param>
    /// <param name="cancellationToken">Cancels allocation, bounded reads and publication.</param>
    /// <returns>Owned RGBA16 little-endian pixels with row padding removed.</returns>
    private static Rgba16Image DecodeRgba16Selected(Stream input, long start, DdsMipChainInfo chain,
        DdsMipLevelInfo selected, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        var rgba = AllocateRgba16(chain, selected, maximumDecodedBytes, cancellationToken);
        var rowBytes = selected.Width * 8;
        for (var y = 0; y < selected.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            input.Position = start + selected.EncodedOffset + y * selected.RowPitch;
            DdsStreamReader.ReadExactly(input, rgba.AsSpan(y * rowBytes, rowBytes), cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new Rgba16Image(selected.Width, selected.Height, rgba);
    }

    /// <summary>Admits exact UNORM channel interpretation and the entire output size before allocating sample storage.</summary>
    /// <param name="chain">The validated storage and alpha descriptors.</param>
    /// <param name="selected">Positive admitted image dimensions.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive allocation budget.</param>
    /// <param name="cancellationToken">Cancels immediately before allocation.</param>
    /// <returns>New tight eight-byte-per-pixel storage without any source ownership.</returns>
    /// <exception cref="NotSupportedException">The format or alpha meaning cannot be represented by this raw UNORM path.</exception>
    /// <exception cref="InvalidDataException">The output exceeds its budget or managed array limit.</exception>
    private static byte[] AllocateRgba16(DdsMipChainInfo chain, DdsMipLevelInfo selected,
        long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        if (chain.FormatId != DdsImageFormatIds.Rgba16Unorm ||
            chain.AlphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
        {
            throw new NotSupportedException(
                "RGBA16 decoding requires DXGI R16G16B16A16_UNORM with unknown, straight or opaque alpha.");
        }

        var pixels = (long)selected.Width * selected.Height;
        if (pixels > Array.MaxLength / 8 || pixels > maximumDecodedBytes / 8)
        {
            throw new InvalidDataException(
                "The selected DDS level exceeds its decoded-pixel budget or managed array limit.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new byte[(int)(pixels * 8)];
    }
}
