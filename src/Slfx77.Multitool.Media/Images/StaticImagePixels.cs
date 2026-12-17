// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using ImageMagick;
using ImageMagick.Formats;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Copies admitted static-image pixels from a private Q16 decoder into the existing neutral image types.</summary>
/// <remarks>
///     This boundary never auto-orients, resizes, applies an ICC profile, premultiplies alpha or changes PNG gamma.
///     CMYK/YCCK JPEG retains the existing decoder's conversion policy. A forced, previously identified
///     raster codec prevents delegate-based format discovery. Animation and multipage formats remain on their
///     existing bounded decoder. Each call owns its native image, observes borrowed source failures and returns
///     only copied managed pixels. No process-global Magick settings or resource limits are changed.
///     Cancellation is checked during borrowed reads, native progress notifications and bounded pixel exports;
///     synchronous codec work between those callbacks is not guaranteed to be interruptible.
/// </remarks>
internal static class StaticImagePixels
{
    // Two five-channel Q16 caches cover the pixel cache and a color-conversion copy. This is conservative buffer
    // accounting, not a process-total/native allocator cap; codec workspace and unrelated allocations remain external.
    private const int NativePixelBytes = 20;
    private const int PngMetadataBytes = 65536;

    /// <summary>Accounts for two Q16 caches, owned output, an export row, encoded staging and bounded PNG metadata.</summary>
    /// <param name="width">The admitted positive width.</param>
    /// <param name="height">The admitted positive height.</param>
    /// <param name="outputPixelBytes">Two for Gray16, four for RGBA8 or eight for RGBA16.</param>
    /// <param name="encodedBytes">The complete remaining encoded extent, including any unused tail.</param>
    /// <returns>The checked conservative buffer allowance, excluding unrelated/process-wide allocations.</returns>
    internal static long RequiredBytes(int width, int height, int outputPixelBytes, long encodedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegative(encodedBytes);
        if (outputPixelBytes is not (2 or 4 or 8))
        {
            throw new ArgumentOutOfRangeException(nameof(outputPixelBytes));
        }

        var output = checked((long)width * height * outputPixelBytes);
        if (output > Array.MaxLength)
        {
            throw new NotSupportedException("Decoded image pixels exceed the managed array limit.");
        }

        return checked((long)width * height * NativePixelBytes + output + (long)width * outputPixelBytes +
                       encodedBytes * 2 + PngMetadataBytes);
    }

    /// <summary>Whether the native buffers fit the call's existing admitted allowance without reducing supported dimensions.</summary>
    /// <param name="width">The positive admitted width.</param>
    /// <param name="height">The positive admitted height.</param>
    /// <param name="outputPixelBytes">The exact returned bytes per pixel.</param>
    /// <param name="encodedBytes">The complete borrowed encoded extent.</param>
    /// <param name="maximumWorkingBytes">The call's existing inclusive buffer allowance.</param>
    /// <returns>Whether the conservative buffer requirement fits; no allocation or native work occurs.</returns>
    internal static bool Fits(int width, int height, int outputPixelBytes, long encodedBytes, long maximumWorkingBytes)
    {
        try
        {
            return RequiredBytes(width, height, outputPixelBytes, encodedBytes) <= maximumWorkingBytes;
        }
        catch (OverflowException)
        {
            // An unrepresentable native staging allowance retains the existing prefix-reading decoder.
            return false;
        }
    }

    /// <summary>Recognizes only static raster codecs and leaves the borrowed cursor at its incoming position on success.</summary>
    /// <param name="source">The already identified, readable and seekable source.</param>
    /// <param name="formatName">The existing identifier's format name; filenames are never used.</param>
    /// <param name="cancellationToken">Cancels each metadata step.</param>
    /// <returns>False for animations, multipage/unknown codecs, or a PNG whose static framing is not established.</returns>
    /// <remarks>When probing fails, the enclosing existing source-position boundary still restores the original cursor.</remarks>
    internal static bool Supports(Stream source, string? formatName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Format(formatName) is null)
        {
            return false;
        }

        if (formatName != "PNG")
        {
            return true;
        }

        return PngLength(source, cancellationToken) is not null;
    }

    /// <summary>Finds a static PNG's exact container extent by seeking chunk payloads, never reading an unused tail.</summary>
    /// <param name="source">The unchanged PNG at its first byte.</param>
    /// <param name="cancellationToken">Cancellation at each bounded header step.</param>
    /// <returns>The PNG extent through IEND, or null when animation/static framing is not established.</returns>
    private static long? PngLength(Stream source, CancellationToken cancellationToken)
    {
        var origin = source.Position;
        Span<byte> header = stackalloc byte[8];
        long? extent = null;
        var data = false;
        if (source.ReadAtLeast(header, header.Length, false) == header.Length &&
            header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            while (source.Length - source.Position >= 12)
            {
                cancellationToken.ThrowIfCancellationRequested();
                source.ReadExactly(header);
                var length = BinaryPrimitives.ReadUInt32BigEndian(header);
                if (length > source.Length - source.Position - 4)
                {
                    break;
                }

                if (header[4..].SequenceEqual("acTL"u8))
                {
                    break;
                }

                if (header[4..].SequenceEqual("IDAT"u8))
                {
                    data = true;
                }

                if (header[4..].SequenceEqual("IEND"u8))
                {
                    if (data && length == 0)
                    {
                        extent = checked(source.Position + 4 - origin);
                    }

                    break;
                }

                source.Seek((long)length + 4, SeekOrigin.Current);
            }
        }

        source.Position = origin;
        cancellationToken.ThrowIfCancellationRequested();
        return extent;
    }

    /// <summary>Decodes one admitted static frame into independent, straight-alpha top-left RGBA8 storage.</summary>
    /// <param name="source">The unchanged identified static image, borrowed at its first byte.</param>
    /// <param name="formatName">An already admitted ordinary static codec.</param>
    /// <param name="width">The positive width already read from the original header.</param>
    /// <param name="height">The positive height already read from the original header.</param>
    /// <param name="maximumWorkingBytes">The existing inclusive buffer allowance.</param>
    /// <param name="cancellationToken">Cancels reads, native progress and pixel export/publication.</param>
    /// <returns>An immutable description backed by an independently owned managed byte array.</returns>
    internal static DecodedImage Decode(Stream source, string formatName, int width, int height,
        long maximumWorkingBytes, CancellationToken cancellationToken)
    {
        Admit(source, width, height, 4, maximumWorkingBytes, cancellationToken);
        using var observed = new SourceReadObservationStream(source, true);
        using var image = Read(observed, formatName, width, height, cancellationToken);
        if (image.ColorSpace == ColorSpace.CMYK)
        {
            throw new NotSupportedException("CMYK image conversion retains the existing decoder's color policy.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var output = new byte[checked(width * height * 4)];
        using var pixels = image.GetPixels();
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x += 16384)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(16384, width - x);
                var row = pixels.ToByteArray(x, y, (uint)count, 1, PixelMapping.RGBA)
                          ?? throw new InvalidDataException("The static image decoder returned no RGBA pixels.");
                if (row.Length != count * 4)
                {
                    throw new InvalidDataException("The static image decoder changed the RGBA layout.");
                }

                row.CopyTo(output.AsSpan(checked((y * width + x) * 4)));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, output);
    }

    /// <summary>Decodes a caller-validated static PNG without quantizing any sixteen-bit RGBA channel.</summary>
    /// <param name="source">The unchanged static PNG at its first byte.</param>
    /// <param name="width">The admitted positive width.</param>
    /// <param name="height">The admitted positive height.</param>
    /// <param name="maximumWorkingBytes">The existing inclusive buffer allowance.</param>
    /// <param name="cancellationToken">Cancels reads, native progress and groups of at most 128 pixels.</param>
    /// <returns>Independent little-endian RGBA16 storage.</returns>
    internal static Rgba16Image DecodeRgba16(Stream source, int width, int height, long maximumWorkingBytes,
        CancellationToken cancellationToken)
    {
        return new Rgba16Image(width, height,
            DecodeWords(source, width, height, 8, maximumWorkingBytes, cancellationToken));
    }

    /// <summary>Decodes caller-validated Gray16 PNG words without luminance conversion or transparent-color removal.</summary>
    /// <param name="source">The unchanged grayscale16 PNG at its first byte.</param>
    /// <param name="width">The admitted positive width.</param>
    /// <param name="height">The admitted positive height.</param>
    /// <param name="maximumWorkingBytes">The existing inclusive buffer allowance.</param>
    /// <param name="cancellationToken">Cancels reads, native progress and groups of at most 128 samples.</param>
    /// <returns>Independent little-endian original grayscale words.</returns>
    internal static byte[] DecodeGray16(Stream source, int width, int height, long maximumWorkingBytes,
        CancellationToken cancellationToken)
    {
        return DecodeWords(source, width, height, 2, maximumWorkingBytes, cancellationToken);
    }

    /// <summary>Copies Q16 channels in bounded groups to exact little-endian words before disposing native storage.</summary>
    private static byte[] DecodeWords(Stream source, int width, int height, int pixelBytes, long maximumWorkingBytes,
        CancellationToken cancellationToken)
    {
        Admit(source, width, height, pixelBytes, maximumWorkingBytes, cancellationToken);
        using var observed = new SourceReadObservationStream(source, true);
        using var image = Read(observed, "PNG", width, height, cancellationToken);
        var output = new byte[checked(width * height * pixelBytes)];
        using var pixels = image.GetPixels();
        var channels = pixelBytes / 2;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x += 128)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(128, width - x);
                // R selects the original grayscale channel; I/intensity would perform a luminance conversion.
                var row = pixels.ToShortArray(x, y, (uint)count, 1, channels == 1 ? "R" : "RGBA")
                          ?? throw new InvalidDataException("The static PNG decoder returned no sample words.");
                if (row.Length != count * channels)
                {
                    throw new InvalidDataException("The static PNG decoder changed its sample layout.");
                }

                var target = output.AsSpan(checked((y * width + x) * pixelBytes));
                for (var channel = 0; channel < row.Length; channel++)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(channel * 2, 2), row[channel]);
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return output;
    }

    /// <summary>Rejects an insufficient pixel allowance before opening a native decoder.</summary>
    private static void Admit(Stream source, int width, int height, int pixelBytes, long maximumWorkingBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Fits(width, height, pixelBytes, source.Length - source.Position, maximumWorkingBytes))
        {
            throw new NotSupportedException("The static Q16 image workspace exceeds the admitted byte allowance.");
        }
    }

    /// <summary>Reads one forced raster frame and preserves original source/cancellation failures over native wrappers.</summary>
    private static MagickImage Read(SourceReadObservationStream source, string formatName, int width, int height,
        CancellationToken cancellationToken)
    {
        var format = Format(formatName) ??
                     throw new NotSupportedException("The image format has no admitted static pixel decoder.");
        var image = new MagickImage();
        try
        {
            image.Progress += (_, progress) => progress.Cancel = cancellationToken.IsCancellationRequested;
            var settings = new MagickReadSettings { Format = format, FrameIndex = 0, FrameCount = 1 };
            if (format == MagickFormat.Png)
            {
                settings.Defines = new PngReadDefines
                {
                    IgnoreCrc = false,
                    SkipProfiles = PngProfileTypes.App | PngProfileTypes.EightBim | PngProfileTypes.Exif |
                                   PngProfileTypes.Icc | PngProfileTypes.Iptc | PngProfileTypes.Xmp,
                    ChunkCacheMax = 1, ChunkMallocMax = 65536
                };
            }

            var origin = source.Position;
            var length = format == MagickFormat.Png
                ? PngLength(source, cancellationToken)
                  ?? throw new InvalidDataException("Static PNG framing changed before pixel decoding.")
                : source.Length - origin;
            // Native codecs may probe an absent footer before the image's start (short TGA is one example).
            // Reject that cursor request locally; only actual borrowed-source failures belong to the observer.
            // The independent cursor also keeps all native seeks relative to this image's original offset.
            using var range = new BorrowedReadOnlyRangeStream(source, origin, length, cancellationToken);
            image.Read(range, settings);
            source.ThrowIfSourceFailed();
            cancellationToken.ThrowIfCancellationRequested();
            if (image.Width != width || image.Height != height)
            {
                throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
            }

            return image;
        }
        catch (MagickException error)
        {
            image.Dispose();
            source.ThrowIfSourceFailed();
            cancellationToken.ThrowIfCancellationRequested();
            // Malformed native image data uses the same dependency-neutral category as managed framing.
            throw new InvalidDataException("The admitted static image cannot be decoded: " + error.Message,
                error);
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    /// <summary>Maps only existing ordinary static codecs; unknown/delegate formats are never auto-detected natively.</summary>
    private static MagickFormat? Format(string? name)
    {
        return name switch
        {
            "PNG" => MagickFormat.Png,
            "JPEG" => MagickFormat.Jpeg,
            "BMP" => MagickFormat.Bmp,
            "PBM" => MagickFormat.Pnm,
            "QOI" => MagickFormat.Qoi,
            "TGA" => MagickFormat.Tga,
            _ => null
        };
    }
}
