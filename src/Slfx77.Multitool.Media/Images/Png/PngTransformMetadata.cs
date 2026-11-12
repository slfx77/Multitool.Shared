// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Preserves PNG ancillary data while adapting only metadata whose sample layout changes during encoding.</summary>
/// <remarks>
///     Profiles, density, gamma, text and animation-independent color declarations remain byte-exact.
///     Palette transparency is already represented by decoded alpha; palette histograms no longer describe
///     direct-color samples. Unknown chunks follow PNG's safe-to-copy bit and retain their side of IDAT.
///     No ICC transform, gamma correction, profile replacement or orientation is performed here.
/// </remarks>
internal static class PngTransformMetadata
{
    /// <summary>Writes the original before/after-image metadata partition with valid direct-color sample declarations.</summary>
    /// <param name="image">The owned sequence and original PNG metadata, in original order.</param>
    /// <param name="colorType">The selected direct-color output layout.</param>
    /// <param name="bitDepth">Eight or sixteen output bits per channel.</param>
    /// <param name="destination">Borrowed output; partial writes are not rolled back.</param>
    /// <param name="afterImageData">Whether to write the original post-IDAT partition.</param>
    /// <param name="cancellationToken">Cancellation while adapting and writing metadata.</param>
    /// <returns>Completion after the selected metadata has been written.</returns>
    internal static async Task WriteAsync(PngImageSequence image, int colorType, int bitDepth,
        Stream destination, bool afterImageData, CancellationToken cancellationToken)
    {
        if (!afterImageData && image.ConvertedBackground is { } background)
        {
            var data = new byte[6];
            for (var channel = 0; channel < 3; channel++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(channel * 2),
                    Scale(background[channel], 8, bitDepth));
            }

            await RawPngEncoder.WriteChunkAsync(destination, "bKGD"u8.ToArray(), data, cancellationToken)
                .ConfigureAwait(false);
        }

        for (var index = 0; index < image.Metadata.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (image.MetadataAfterImageData.Contains(index) != afterImageData)
            {
                continue;
            }

            var (type, data) = image.Metadata[index];
            if (type is "PLTE" or "tRNS" or "hIST")
            {
                continue;
            }

            var payload = type switch
            {
                "bKGD" => Background(image, data, colorType, bitDepth),
                "sBIT" => SignificantBits(image, data, colorType, bitDepth),
                _ => Copyable(type) ? data : null
            };
            if (payload is not null)
            {
                await RawPngEncoder.WriteChunkAsync(destination, Encoding.ASCII.GetBytes(type), payload,
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Recognizes understood ancillary chunks and PNG-defined safe-to-copy unknown ancillary chunks.</summary>
    private static bool Copyable(string type)
    {
        return type is "cHRM" or "gAMA" or "iCCP" or "sRGB" or "cICP" or "mDCV" or "cLLI" or
                   "pHYs" or "eXIf" or "tIME" or "tEXt" or "zTXt" or "iTXt" or "sPLT" ||
               (type.Length == 4 && char.IsAsciiLetterLower(type[0]) && char.IsAsciiLetterLower(type[3]));
    }

    /// <summary>Translates a background suggestion from gray/palette/direct samples without changing its color.</summary>
    private static byte[] Background(PngImageSequence image, byte[] data, int colorType, int bitDepth)
    {
        ushort red;
        ushort green;
        ushort blue;
        var sourceDepth = image.SourceBitDepth;
        if (image.SourceColorType == 3)
        {
            var palette = image.Metadata.Find(chunk => chunk.Type == "PLTE").Data;
            if (data.Length != 1 || palette is null || data[0] * 3 + 2 >= palette.Length)
            {
                throw new InvalidDataException("The PNG background palette index is invalid.");
            }

            red = palette[data[0] * 3];
            green = palette[data[0] * 3 + 1];
            blue = palette[data[0] * 3 + 2];
            sourceDepth = 8;
        }
        else if (image.SourceColorType is 0 or 4)
        {
            if (data.Length != 2)
            {
                throw new InvalidDataException("The grayscale PNG background has an invalid extent.");
            }

            red = green = blue = BinaryPrimitives.ReadUInt16BigEndian(data);
        }
        else
        {
            if (data.Length != 6)
            {
                throw new InvalidDataException("The RGB PNG background has an invalid extent.");
            }

            red = BinaryPrimitives.ReadUInt16BigEndian(data);
            green = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(2));
            blue = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        }

        var result = new byte[colorType is 0 or 4 ? 2 : 6];
        BinaryPrimitives.WriteUInt16BigEndian(result, Scale(red, sourceDepth, bitDepth));
        if (result.Length == 6)
        {
            BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(2), Scale(green, sourceDepth, bitDepth));
            BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(4), Scale(blue, sourceDepth, bitDepth));
        }

        return result;
    }

    /// <summary>Adapts authored significant-bit counts to expanded channels and any deliberate sample quantization.</summary>
    private static byte[] SignificantBits(PngImageSequence image, byte[] data, int colorType, int bitDepth)
    {
        var expected = image.SourceColorType switch { 0 => 1, 2 or 3 => 3, 4 => 2, _ => 4 };
        if (data.Length != expected ||
            data.Any(bits => bits == 0 || bits > (image.SourceColorType == 3 ? 8 : image.SourceBitDepth)))
        {
            throw new InvalidDataException("The PNG significant-bit declaration is invalid.");
        }

        var workingDepth = Math.Min(bitDepth, image.BitsPerSample);
        var red = Math.Min(data[0], workingDepth);
        var green = image.SourceColorType is 0 or 4 ? red : Math.Min(data[1], workingDepth);
        var blue = image.SourceColorType is 0 or 4 ? red : Math.Min(data[2], workingDepth);
        var alpha = !image.AlphaWasReplaced && image.SourceColorType is 4 or 6
            ? Math.Min(data[^1], workingDepth)
            : workingDepth;
        return colorType switch
        {
            0 => [checked((byte)red)],
            2 => [checked((byte)red), checked((byte)green), checked((byte)blue)],
            4 => [checked((byte)red), checked((byte)alpha)],
            _ => [checked((byte)red), checked((byte)green), checked((byte)blue), checked((byte)alpha)]
        };
    }

    /// <summary>Rescales a legal unsigned PNG sample with nearest rounding and no color-space conversion.</summary>
    private static ushort Scale(ushort value, int sourceDepth, int destinationDepth)
    {
        var sourceMaximum = (1u << sourceDepth) - 1;
        if (value > sourceMaximum)
        {
            throw new InvalidDataException("A PNG metadata sample exceeds its declared bit depth.");
        }

        var destinationMaximum = (1u << destinationDepth) - 1;
        return checked((ushort)(((ulong)value * destinationMaximum + sourceMaximum / 2) / sourceMaximum));
    }
}
