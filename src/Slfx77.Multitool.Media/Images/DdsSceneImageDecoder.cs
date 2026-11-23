// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Normalizes admitted DDS mip pixels for scene rendering through the shared block decoders.</summary>
/// <remarks>
///     Compressed BC1–BC5 UNORM and typed BC7 use bounded tile decoding. Canonical RGBA8 and RGBA16
///     use their exact-layout paths. Material roles determine glTF color/data interpretation; stored samples
///     are not linearized, premultiplied, normal-reconstructed or filtered. Partial authored chains stay partial.
/// </remarks>
internal static class DdsSceneImageDecoder
{
    /// <summary>Decodes every declared level into independent PNG storage without copying the borrowed DDS payload.</summary>
    /// <param name="source">Complete embedded DDS bytes, unchanged until this operation returns.</param>
    /// <param name="name">The source label, independent of image identity.</param>
    /// <param name="extrasJson">Source metadata retained on the resulting image.</param>
    /// <param name="maximumPixels">Positive inclusive level-zero pixel limit.</param>
    /// <param name="reserveBytes">Aggregate allocation admission invoked before pixel decoding and PNG construction.</param>
    /// <param name="cancellationToken">Cancels inspection, bounded decoding, encoding and publication.</param>
    /// <returns>Owned base and lower PNG levels in authored order, retaining decoded samples at their admitted precision.</returns>
    /// <exception cref="ArgumentNullException">The allocation admission callback is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pixel limit is not positive.</exception>
    /// <exception cref="InvalidDataException">Headers, dimensions, exact chain extent or allocation limits are invalid.</exception>
    /// <exception cref="NotSupportedException">The DDS layout or source alpha meaning needs an explicit scene adapter.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled without returning a partial image.</exception>
    internal static SceneImage Decode(ReadOnlyMemory<byte> source, string name, string? extrasJson,
        long maximumPixels, Action<long> reserveBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reserveBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        cancellationToken.ThrowIfCancellationRequested();
        using var input = new BorrowedMemoryReadStream(source);
        var chain = DdsImageDecoder.InspectMipChain(input, cancellationToken);
        if (chain.Compression == "none")
        {
            return RgbaDdsMipChain.Decode(source, name, extrasJson, maximumPixels, reserveBytes, cancellationToken);
        }

        if (chain.AlphaMode is not (SceneAlphaMeaning.Unknown or SceneAlphaMeaning.Straight))
        {
            throw new NotSupportedException(
                "DDS scene images require unknown or straight source alpha; other meanings need explicit lowering.");
        }

        if ((long)chain.Width * chain.Height > maximumPixels)
        {
            throw new InvalidDataException("The DDS level-zero image exceeds the decoded pixel limit.");
        }

        var tail = chain.Levels[^1];
        if (tail.EncodedOffset + tail.EncodedLength != source.Length)
        {
            throw new InvalidDataException("DDS mip payload contains unexpected trailing bytes.");
        }

        long decodedBytes = 0;
        foreach (var level in chain.Levels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pixels = (long)level.Width * level.Height;
            if (pixels > Array.MaxLength / 4)
            {
                throw new InvalidDataException("An authored DDS mip exceeds managed decoded-image limits.");
            }

            decodedBytes = checked(decodedBytes + pixels * 4);
        }

        // Retained PNGs, encoder buffers, immutable copies, decoded images and one bounded DDS tile pair.
        reserveBytes(checked(decodedBytes * 8 + chain.Levels.Count * 65536L + 80 * 1024));
        cancellationToken.ThrowIfCancellationRequested();
        var levels = new List<SceneImageMipLevel>(chain.Levels.Count - 1);
        byte[]? top = null;
        foreach (var level in chain.Levels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var decoded = DdsImageDecoder.DecodeLevel(input, level.Level,
                checked((long)level.Width * level.Height * 4), cancellationToken);
            var png = PngExporter.Encode(decoded, cancellationToken);
            if (level.Level == 0)
            {
                top = png;
            }
            else
            {
                levels.Add(new SceneImageMipLevel(level.Width, level.Height, png));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneImage(name, top!, extrasJson, levels);
    }
}
