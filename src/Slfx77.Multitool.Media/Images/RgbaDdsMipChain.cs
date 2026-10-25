using System.Buffers.Binary;
using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Preserves authored straight RGBA8 or RGBA16 mip pixels in tightly packed two-dimensional DDS images.</summary>
/// <remarks>
///     No filtering, color conversion, compression, array interpretation or game-specific normal reconstruction occurs.
///     DX10 UNORM and SRGB retain identical encoded bytes; glTF material roles determine color or data interpretation.
/// </remarks>
internal static class RgbaDdsMipChain
{
    private const uint Magic = 0x20534444;
    private const uint Dx10 = 0x30315844;
    private const int HeaderBytes = 128;

    /// <summary>Encodes every authored PNG level, selecting RGBA16 DX10 storage when any level has sixteen-bit samples.</summary>
    /// <param name="source">Owned PNG level zero and optional floor-halved lower levels.</param>
    /// <param name="reserveBytes">Aggregate admission callback called before encoded copies, decoding and output allocation.</param>
    /// <param name="cancellationToken">Cancellation during PNG decoding and bounded row copying.</param>
    /// <returns>New tight DDS storage, retaining partial chains and expanding eight-bit channels by exactly 257 when promoted.</returns>
    /// <exception cref="InvalidDataException">PNG dimensions or the authored chain are inconsistent.</exception>
    /// <exception cref="NotSupportedException">A PNG is animated.</exception>
    internal static byte[] Encode(SceneImage source, Action<long> reserveBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(reserveBytes);
        cancellationToken.ThrowIfCancellationRequested();
        long encodedBytes = source.ByteLength;
        foreach (var mip in source.MipLevels) encodedBytes = checked(encodedBytes + mip.ByteLength);
        reserveBytes(encodedBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var count = checked(source.MipLevels.Count + 1);
        var encodedLevels = new byte[count][];
        encodedLevels[0] = source.CopyContent();
        var (width, height, depth) = PngDimensions(encodedLevels[0]);
        var wide = depth == 16;
        var levelWidth = width;
        var levelHeight = height;
        for (var level = 1; level < count; level++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (levelWidth == 1 && levelHeight == 1)
                throw new InvalidDataException("Authored PNG mip levels continue past the one-pixel tail.");
            levelWidth = Math.Max(1, levelWidth / 2);
            levelHeight = Math.Max(1, levelHeight / 2);
            var mip = source.MipLevels[level - 1];
            var encoded = encodedLevels[level] = mip.CopyContent();
            var dimensions = PngDimensions(encoded);
            if (dimensions.Width != levelWidth || dimensions.Height != levelHeight ||
                mip.Width != levelWidth || mip.Height != levelHeight)
                throw new InvalidDataException("Authored PNG mip dimensions do not match the DDS chain.");
            wide |= dimensions.Depth == 16;
        }

        var pixelBytes = wide ? 8 : 4;
        var headerBytes = wide ? 148 : HeaderBytes;
        var payload = PayloadBytes(width, height, count, pixelBytes);
        if (payload > Array.MaxLength - headerBytes)
            throw new InvalidDataException("Authored DDS pixels exceed the managed output array limit.");
        // Includes output, up to two decoded frames, decoder scratch, and PNG metadata working storage.
        reserveBytes(checked(payload * 8 + encodedBytes * 2 + count * 65536L + headerBytes));
        cancellationToken.ThrowIfCancellationRequested();
        var output = new byte[checked((int)payload + headerBytes)];
        WriteHeader(output, width, height, count, wide);
        var offset = headerBytes;
        for (var level = 0; level < count; level++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (wide) CopyPngPixels16(encodedLevels[level], output, offset, width, height, cancellationToken);
            else CopyPngPixels(encodedLevels[level], output, offset, width, height, cancellationToken);
            offset = checked(offset + width * height * pixelBytes);
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return output;
    }

    /// <summary>Decodes canonical legacy RGBA8 or DX10 RGBA8/RGBA16 DDS into independently owned PNG levels.</summary>
    /// <param name="source">Borrowed DDS bytes retained unchanged until this call returns.</param>
    /// <param name="name">Source image label, independent of identity.</param>
    /// <param name="extrasJson">Optional source metadata retained on the resulting image.</param>
    /// <param name="maximumPixels">Maximum level-zero pixel count admitted before encoding.</param>
    /// <param name="reserveBytes">Aggregate import budget accounting for encoder intermediates and owned PNG copies.</param>
    /// <param name="cancellationToken">Cancellation between and during PNG encodes.</param>
    /// <returns>One owned image with authored lower levels; absent lower levels are not generated.</returns>
    /// <exception cref="InvalidDataException">Framing, dimensions, pitch, mip count or exact payload length are invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     Compression, pixel masks, arrays, cubes, volumes or alpha interpretation are
    ///     unsupported.
    /// </exception>
    internal static SceneImage Decode(ReadOnlyMemory<byte> source, string name, string? extrasJson,
        long maximumPixels, Action<long> reserveBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reserveBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        cancellationToken.ThrowIfCancellationRequested();
        var (width, height, count, offset, pixelBytes) = ReadHeader(source.Span);
        if ((long)width * height > maximumPixels)
            throw new InvalidDataException("The DDS level-zero image exceeds the decoded pixel limit.");
        var payload = PayloadBytes(width, height, count, pixelBytes);
        if (payload != source.Length - offset)
            throw new InvalidDataException("DDS mip payload is truncated or contains unexpected trailing bytes.");
        // PNG encoder staging, compressed streams, returned arrays and immutable image ownership copies.
        reserveBytes(checked(payload * 8 + count * 65536L));
        var levels = new List<SceneImageMipLevel>(count - 1);
        byte[]? top = null;
        for (var level = 0; level < count; level++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = checked(width * height * pixelBytes);
            var png = pixelBytes == 8
                ? PngExporter.Encode(new Rgba16Image(width, height, source.Slice(offset, length)), cancellationToken)
                : PngExporter.Encode(new DecodedImage(width, height, source.Slice(offset, length)), cancellationToken);
            if (level == 0) top = png;
            else levels.Add(new SceneImageMipLevel(width, height, png));
            offset += length;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneImage(name, top!, extrasJson, levels);
    }

    /// <summary>Checks the complete fixed header and returns a supported tight two-dimensional pixel layout.</summary>
    /// <param name="source">The unchanged complete DDS input.</param>
    /// <returns>Positive dimensions, authored count, payload offset and bytes per pixel.</returns>
    /// <exception cref="InvalidDataException">Required header fields are absent or inconsistent.</exception>
    /// <exception cref="NotSupportedException">The format, alpha interpretation or surface organization is unsupported.</exception>
    private static (int Width, int Height, int Count, int Offset, int PixelBytes) ReadHeader(ReadOnlySpan<byte> source)
    {
        if (source.Length < HeaderBytes || Read(source, 0) != Magic || Read(source, 4) != 124 || Read(source, 76) != 32)
            throw new InvalidDataException("Expected a complete DDS header and pixel-format descriptor.");
        var flags = Read(source, 8);
        if ((flags & 0x1007) != 0x1007 || (Read(source, 108) & 0x1000) == 0)
            throw new InvalidDataException("DDS required texture dimensions and format flags are missing.");
        var width = checked((int)Read(source, 16));
        var height = checked((int)Read(source, 12));
        if (width <= 0 || height <= 0) throw new InvalidDataException("DDS dimensions must be positive.");
        if ((flags & 0x800000) != 0 || Read(source, 24) > 1 || Read(source, 112) != 0)
            throw new NotSupportedException("DDS cubes, volumes and non-two-dimensional surfaces are not supported.");
        if ((flags & 0x80000) != 0)
            throw new NotSupportedException(
                "DDS linear-size compression flags cannot describe canonical tight RGBA rows.");
        var countField = Read(source, 28);
        var count = countField == 0 ? 1 : checked((int)countField);
        if (count > 1 && (flags & 0x20000) == 0)
            throw new InvalidDataException("DDS multiple mip levels require a declared mip count.");
        var pixelFlags = Read(source, 80);
        var offset = HeaderBytes;
        var pixelBytes = 4;
        if ((pixelFlags & 4) != 0)
        {
            if (pixelFlags != 4)
                throw new NotSupportedException(
                    "DDS DX10 pixel flags cannot combine FourCC with a legacy pixel layout.");
            if (Read(source, 84) != Dx10)
                throw new NotSupportedException("Compressed and non-RGBA DDS formats require a separate decoder.");
            if (source.Length < 148) throw new InvalidDataException("DDS DX10 header is truncated.");
            var format = Read(source, 128);
            if (format is not (11 or 28 or 29))
                throw new NotSupportedException(
                    "Only DX10 R16G16B16A16 UNORM or R8G8B8A8 UNORM/SRGB pixels are supported.");
            pixelBytes = format == 11 ? 8 : 4;
            if (Read(source, 132) != 3 || Read(source, 136) != 0 || Read(source, 140) != 1)
                throw new NotSupportedException(
                    "DDS DX10 arrays, cubes and non-two-dimensional resources are not supported.");
            if (Read(source, 144) > 1)
                throw new NotSupportedException(
                    "DDS premultiplied, opaque or custom alpha modes require explicit conversion.");
            offset = 148;
        }
        else if (pixelFlags != 0x41 || Read(source, 88) != 32 || Read(source, 92) != 0xff ||
                 Read(source, 96) != 0xff00 || Read(source, 100) != 0xff0000 || Read(source, 104) != 0xff000000)
            throw new NotSupportedException("Only straight RGBA8 DDS pixel masks are supported.");

        if ((flags & 8) != 0 && Read(source, 20) != checked((long)width * pixelBytes))
            throw new NotSupportedException("DDS RGBA rows must be tightly packed without padding.");
        return (width, height, count, offset, pixelBytes);
    }

    /// <summary>Checks mip-count progression before any loop whose length depends on source metadata.</summary>
    /// <param name="width">The positive base width.</param>
    /// <param name="height">The positive base height.</param>
    /// <param name="count">The authored level count, including the base.</param>
    /// <param name="pixelBytes">Four for RGBA8 or eight for RGBA16.</param>
    /// <returns>The exact tight payload summed over the authored chain.</returns>
    /// <exception cref="InvalidDataException">The chain has an invalid count or continues beyond one pixel.</exception>
    /// <exception cref="OverflowException">Byte accounting exceeds signed 64-bit storage.</exception>
    private static long PayloadBytes(int width, int height, int count, int pixelBytes)
    {
        if (count is < 1 or > 31)
            throw new InvalidDataException("DDS mip count exceeds a two-dimensional integer-sized chain.");
        long bytes = 0;
        for (var level = 0; level < count; level++)
        {
            bytes = checked(bytes + (long)width * height * pixelBytes);
            if (level + 1 < count && width == 1 && height == 1)
                throw new InvalidDataException("DDS mip levels continue beyond the one-pixel tail.");
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }

        return bytes;
    }

    /// <summary>Checks PNG dimensions and precision without allocating decoder storage.</summary>
    /// <param name="source">The complete encoded PNG bytes borrowed for header inspection.</param>
    /// <returns>Positive dimensions and the exact source channel or palette-index depth.</returns>
    /// <exception cref="InvalidDataException">The header, dimensions or color/depth combination is invalid.</exception>
    private static (int Width, int Height, int Depth) PngDimensions(ReadOnlySpan<byte> source)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (source.Length < 33 || !source.StartsWith(signature) ||
            BinaryPrimitives.ReadUInt32BigEndian(source[8..]) != 13 || !source.Slice(12, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Expected a PNG image header for an authored DDS level.");
        var width = BinaryPrimitives.ReadInt32BigEndian(source[16..]);
        var height = BinaryPrimitives.ReadInt32BigEndian(source[20..]);
        if (width <= 0 || height <= 0) throw new InvalidDataException("PNG dimensions must be positive.");
        var depth = source[24];
        var legal = source[25] switch
        {
            0 => depth is 1 or 2 or 4 or 8 or 16,
            2 or 4 or 6 => depth is 8 or 16,
            3 => depth is 1 or 2 or 4 or 8,
            _ => false
        };
        if (!legal || source[26] != 0 || source[27] != 0 || source[28] > 1)
            throw new InvalidDataException("The authored PNG has an invalid sample layout.");
        return (width, height, depth);
    }

    /// <summary>Decodes one admitted PNG and copies complete RGBA rows with bounded cancellation intervals.</summary>
    /// <param name="encoded">The complete admitted PNG.</param>
    /// <param name="destination">The owned DDS output.</param>
    /// <param name="offset">The current mip's destination byte offset.</param>
    /// <param name="width">The admitted mip width.</param>
    /// <param name="height">The admitted mip height.</param>
    /// <param name="cancellationToken">Cancellation during decoding and bounded row copying.</param>
    /// <exception cref="InvalidDataException">Decoded dimensions disagree with the admitted header.</exception>
    /// <exception cref="NotSupportedException">The source contains multiple animation frames.</exception>
    private static void CopyPngPixels(byte[] encoded, byte[] destination, int offset, int width, int height,
        CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(encoded, false);
        // Encode admitted eight pixel-sized work buffers plus encoded staging before allocating this output.
        var allowance = checked((long)width * height * 32 + encoded.LongLength * 2 + 65536);
        if (StaticImagePixels.Fits(width, height, 4, encoded.LongLength, allowance) &&
            StaticImagePixels.Supports(stream, "PNG", cancellationToken))
        {
            var decoded = StaticImagePixels.Decode(stream, "PNG", width, height, allowance, cancellationToken);
            CopyDecodedPixels(decoded.Pixels, destination, offset, cancellationToken);
            return;
        }

        using var image = Image.LoadAsync<Rgba32>(new DecoderOptions { SkipMetadata = true, MaxFrames = 2 },
            stream, cancellationToken).GetAwaiter().GetResult();
        if (image.Width != width || image.Height != height)
            throw new InvalidDataException("Decoded PNG dimensions differ from the admitted image header.");
        if (image.Frames.Count != 1)
            throw new NotSupportedException("Animated PNGs cannot represent one authored DDS mip level.");
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                var row = MemoryMarshal.AsBytes(accessor.GetRowSpan(y));
                for (var start = 0; start < row.Length; start += 65536)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var length = Math.Min(65536, row.Length - start);
                    row.Slice(start, length).CopyTo(destination.AsSpan(offset + y * width * 4 + start, length));
                }
            }
        });
    }

    /// <summary>
    ///     Copies exact sixteen-bit channels, expanding lower-precision samples without intermediate RGB or alpha
    ///     conversion.
    /// </summary>
    /// <param name="encoded">The admitted PNG whose stored samples determine all output channels.</param>
    /// <param name="destination">The preallocated DDS output.</param>
    /// <param name="offset">The admitted level offset.</param>
    /// <param name="width">The admitted level width.</param>
    /// <param name="height">The admitted level height.</param>
    /// <param name="cancellationToken">Cancellation during borrowed encoded reads and each group of 128 output pixels.</param>
    /// <exception cref="InvalidDataException">Decoded dimensions differ from the admitted source.</exception>
    /// <exception cref="NotSupportedException">The PNG contains multiple animation frames.</exception>
    private static void CopyPngPixels16(byte[] encoded, byte[] destination, int offset, int width, int height,
        CancellationToken cancellationToken)
    {
        var transparent = ReadTransparency16(encoded, cancellationToken);
        using var stream = new MemoryStream(encoded, false);
        var allowance = checked((long)width * height * 64 + encoded.LongLength * 2 + 65536);
        if (StaticImagePixels.Fits(width, height, 8, encoded.LongLength, allowance) &&
            StaticImagePixels.Supports(stream, "PNG", cancellationToken))
        {
            var decoded = StaticImagePixels.DecodeRgba16(stream, width, height, allowance, cancellationToken);
            CopyDecodedPixels(decoded.Pixels, destination, offset, cancellationToken);
            if (transparent is { } marker)
            {
                for (var pixel = 0; pixel < checked(width * height); pixel++)
                {
                    if ((pixel & 127) == 0) cancellationToken.ThrowIfCancellationRequested();
                    var target = destination.AsSpan(checked(offset + pixel * 8), 8);
                    var matches = BinaryPrimitives.ReadUInt16LittleEndian(target) == marker.Red &&
                                  BinaryPrimitives.ReadUInt16LittleEndian(target[2..]) == marker.Green &&
                                  BinaryPrimitives.ReadUInt16LittleEndian(target[4..]) == marker.Blue;
                    BinaryPrimitives.WriteUInt16LittleEndian(target[6..], matches ? (ushort)0 : ushort.MaxValue);
                }
            }
            return;
        }

        var configuration = Configuration.Default.Clone();
        configuration.MaxDegreeOfParallelism = 1;
        configuration.MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            AllocationLimitMegabytes = Math.Max(4, (int)(((long)width * height * 8 + 1048575) / 1048576)),
            MaximumPoolSizeMegabytes = 0
        });
        using var borrowed = new ImageFramePrefixStream(stream, 0, null, cancellationToken);
        using var image = Image.Load<Rgba64>(new DecoderOptions
            { Configuration = configuration, SkipMetadata = true, MaxFrames = 2 }, borrowed);
        if (image.Width != width || image.Height != height)
            throw new InvalidDataException("Decoded PNG dimensions differ from the admitted image header.");
        if (image.Frames.Count != 1)
            throw new NotSupportedException("Animated PNGs cannot represent one authored DDS mip level.");
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = accessor.GetRowSpan(y);
                var target = destination.AsSpan(offset + y * width * 8, width * 8);
                for (var x = 0; x < row.Length; x++)
                {
                    if ((x & 127) == 0) cancellationToken.ThrowIfCancellationRequested();
                    var pixel = row[x];
                    BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(x * 8, 2), pixel.R);
                    BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(x * 8 + 2, 2), pixel.G);
                    BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(x * 8 + 4, 2), pixel.B);
                    var alpha = transparent is { } marker
                        ? pixel.R == marker.Red && pixel.G == marker.Green && pixel.B == marker.Blue
                            ? (ushort)0
                            : ushort.MaxValue
                        : pixel.A;
                    BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(x * 8 + 6, 2), alpha);
                }
            }
        });
    }

    /// <summary>Copies independently decoded words or bytes without changing the authored output layout.</summary>
    /// <param name="pixels">The decoder-owned managed pixels retained through this call.</param>
    /// <param name="destination">The already admitted DDS output.</param>
    /// <param name="offset">The authored mip's first output byte.</param>
    /// <param name="cancellationToken">Cancellation checked at most every 64 KiB and before return.</param>
    private static void CopyDecodedPixels(ReadOnlyMemory<byte> pixels, byte[] destination, int offset,
        CancellationToken cancellationToken)
    {
        for (var start = 0; start < pixels.Length; start += 65536)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(65536, pixels.Length - start);
            pixels.Span.Slice(start, count).CopyTo(destination.AsSpan(checked(offset + start), count));
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    ///     Reads original sixteen-bit grayscale or RGB transparency markers without relying on decoder marker
    ///     interpretation.
    /// </summary>
    /// <param name="source">The bounded PNG whose header and sample layout were already inspected.</param>
    /// <param name="cancellationToken">Cancellation checked before each source-bounded chunk step.</param>
    /// <returns>The exact big-endian marker expanded to RGB, or null when no applicable tRNS chunk is present.</returns>
    /// <exception cref="InvalidDataException">Chunk bounds, marker size or duplicate transparency contradict the PNG layout.</exception>
    /// <exception cref="OperationCanceledException">The scan was canceled.</exception>
    /// <remarks>
    ///     The PNG decoder still owns pixel reconstruction and CRC validation. This scan only recovers
    ///     the original marker; replacing alpha never changes hidden RGB values or applies a color transfer function.
    /// </remarks>
    private static (ushort Red, ushort Green, ushort Blue)? ReadTransparency16(ReadOnlySpan<byte> source,
        CancellationToken cancellationToken)
    {
        if (source[24] != 16 || source[25] is not (0 or 2)) return null;
        (ushort Red, ushort Green, ushort Blue)? transparent = null;
        var offset = 33;
        while (offset < source.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (source.Length - offset < 12)
                throw new InvalidDataException("The authored PNG has a truncated chunk before image data.");
            var length = BinaryPrimitives.ReadUInt32BigEndian(source[offset..]);
            var end = checked(offset + length + 12);
            if (end > source.Length)
                throw new InvalidDataException("The authored PNG chunk exceeds its encoded extent.");
            var type = source.Slice(offset + 4, 4);
            if (type.SequenceEqual("IDAT"u8)) return transparent;
            if (type.SequenceEqual("tRNS"u8))
            {
                var gray = source[25] == 0;
                if (length != (gray ? 2u : 6u) || transparent.HasValue)
                    throw new InvalidDataException("The authored PNG has an invalid sixteen-bit transparency marker.");
                var red = BinaryPrimitives.ReadUInt16BigEndian(source.Slice(offset + 8, 2));
                var green = gray ? red : BinaryPrimitives.ReadUInt16BigEndian(source.Slice(offset + 10, 2));
                var blue = gray ? red : BinaryPrimitives.ReadUInt16BigEndian(source.Slice(offset + 12, 2));
                transparent = (red, green, blue);
            }

            if (type.SequenceEqual("IEND"u8)) break;
            offset = checked((int)end);
        }

        throw new InvalidDataException("The authored PNG has no image-data chunk.");
    }

    /// <summary>Writes legacy RGBA8 masks or a straight-alpha DX10 RGBA16 profile with exact pitch and authored count.</summary>
    /// <param name="output">The newly zero-filled DDS storage.</param>
    /// <param name="width">The base width.</param>
    /// <param name="height">The base height.</param>
    /// <param name="count">The authored mip count.</param>
    /// <param name="wide">Whether channels require sixteen-bit DX10 storage.</param>
    private static void WriteHeader(Span<byte> output, int width, int height, int count, bool wide)
    {
        if (wide)
        {
            DdsHeaderWriter.WriteDx10(output, width, height, checked((uint)width * 8u), (uint)count, 11);
        }
        else
        {
            DdsHeaderWriter.WriteLegacy(output, width, height, checked((uint)width * 4u), (uint)count,
                new DdsPixelLayout(DdsImageFormatIds.RgbMasks, 32, "RGBA", "none", 0,
                    0xff, 0xff00, 0xff0000, 0xff000000));
        }
    }

    /// <summary>Reads one fixed little-endian DDS header field after framing admission.</summary>
    /// <param name="source">The validated source header.</param>
    /// <param name="offset">The field byte offset.</param>
    /// <returns>The unsigned little-endian field.</returns>
    private static uint Read(ReadOnlySpan<byte> source, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(source[offset..]);
    }


}
