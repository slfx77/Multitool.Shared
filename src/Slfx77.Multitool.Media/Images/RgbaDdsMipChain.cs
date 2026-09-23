using System.Buffers.Binary;
using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Preserves authored straight RGBA8 mip pixels in tightly packed two-dimensional DDS images.</summary>
/// <remarks>No filtering, color conversion, compression, array interpretation or game-specific normal reconstruction occurs.
/// DX10 UNORM and SRGB retain identical encoded bytes; glTF material roles determine color or data interpretation.</remarks>
internal static class RgbaDdsMipChain
{
    private const uint Magic = 0x20534444;
    private const uint Dx10 = 0x30315844;
    private const int HeaderBytes = 128;

    /// <summary>Encodes every authored PNG level into one legacy RGBA8 DDS, retaining partial chains.</summary>
    /// <param name="source">Owned PNG level zero and optional floor-halved lower levels.</param>
    /// <param name="reserveBytes">Aggregate admission callback called before encoded copies, decoding and output allocation.</param>
    /// <param name="cancellationToken">Cancellation during PNG decoding and bounded row copying.</param>
    /// <returns>New tight RGBA8 DDS storage, including its header.</returns>
    /// <exception cref="InvalidDataException">PNG dimensions or the authored chain are inconsistent.</exception>
    /// <exception cref="NotSupportedException">A PNG is animated or contains greater-than-eight-bit samples.</exception>
    internal static byte[] Encode(SceneImage source, Action<long> reserveBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(reserveBytes);
        cancellationToken.ThrowIfCancellationRequested();
        long encodedBytes = source.ByteLength;
        foreach (var mip in source.MipLevels) encodedBytes = checked(encodedBytes + mip.ByteLength);
        reserveBytes(encodedBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var top = source.CopyContent();
        var (width, height) = PngDimensions(top);
        var count = checked(source.MipLevels.Count + 1);
        var payload = PayloadBytes(width, height, count);
        // Includes output, up to two decoded frames, decoder scratch, and PNG metadata working storage.
        reserveBytes(checked(payload * 8 + encodedBytes * 2 + count * 65536L + HeaderBytes));
        cancellationToken.ThrowIfCancellationRequested();
        var output = new byte[checked((int)payload + HeaderBytes)];
        WriteHeader(output, width, height, count);
        var offset = HeaderBytes;
        for (var level = 0; level < count; level++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var encoded = level == 0 ? top : source.MipLevels[level - 1].CopyContent();
            if (PngDimensions(encoded) != (width, height) || level > 0 &&
                (source.MipLevels[level - 1].Width != width || source.MipLevels[level - 1].Height != height))
                throw new InvalidDataException("Authored PNG mip dimensions do not match the DDS chain.");
            CopyPngPixels(encoded, output, offset, width, height, cancellationToken);
            offset = checked(offset + width * height * 4);
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return output;
    }

    /// <summary>Decodes canonical legacy or DX10 RGBA8 DDS into independently owned PNG levels.</summary>
    /// <param name="source">Borrowed DDS bytes retained unchanged until this call returns.</param>
    /// <param name="name">Source image label, independent of identity.</param>
    /// <param name="extrasJson">Optional source metadata retained on the resulting image.</param>
    /// <param name="maximumPixels">Maximum level-zero pixel count admitted before encoding.</param>
    /// <param name="reserveBytes">Aggregate import budget accounting for encoder intermediates and owned PNG copies.</param>
    /// <param name="cancellationToken">Cancellation between and during PNG encodes.</param>
    /// <returns>One owned image with authored lower levels; absent lower levels are not generated.</returns>
    /// <exception cref="InvalidDataException">Framing, dimensions, pitch, mip count or exact payload length are invalid.</exception>
    /// <exception cref="NotSupportedException">Compression, pixel masks, arrays, cubes, volumes or alpha interpretation are unsupported.</exception>
    internal static SceneImage Decode(ReadOnlyMemory<byte> source, string name, string? extrasJson,
        long maximumPixels, Action<long> reserveBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reserveBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        cancellationToken.ThrowIfCancellationRequested();
        var (width, height, count, offset) = ReadHeader(source.Span);
        if ((long)width * height > maximumPixels)
            throw new InvalidDataException("The DDS level-zero image exceeds the decoded pixel limit.");
        var payload = PayloadBytes(width, height, count);
        if (payload != source.Length - offset)
            throw new InvalidDataException("DDS mip payload is truncated or contains unexpected trailing bytes.");
        // PNG encoder staging, compressed streams, returned arrays and immutable image ownership copies.
        reserveBytes(checked(payload * 8 + count * 65536L));
        var levels = new List<SceneImageMipLevel>(count - 1);
        byte[]? top = null;
        for (var level = 0; level < count; level++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = checked(width * height * 4);
            var png = PngExporter.Encode(new DecodedImage(width, height, source.Slice(offset, length)), cancellationToken);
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
    private static (int Width, int Height, int Count, int Offset) ReadHeader(ReadOnlySpan<byte> source)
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
            throw new NotSupportedException("DDS linear-size compression flags cannot describe canonical tight RGBA8 rows.");
        if ((flags & 8) != 0 && Read(source, 20) != checked((long)width * 4))
            throw new NotSupportedException("DDS RGBA8 rows must be tightly packed without padding.");
        var countField = Read(source, 28);
        var count = countField == 0 ? 1 : checked((int)countField);
        if (count > 1 && (flags & 0x20000) == 0)
            throw new InvalidDataException("DDS multiple mip levels require a declared mip count.");
        var pixelFlags = Read(source, 80);
        var offset = HeaderBytes;
        if ((pixelFlags & 4) != 0)
        {
            if (pixelFlags != 4)
                throw new NotSupportedException("DDS DX10 pixel flags cannot combine FourCC with a legacy pixel layout.");
            if (Read(source, 84) != Dx10)
                throw new NotSupportedException("Compressed and non-RGBA8 DDS formats require a separate decoder.");
            if (source.Length < 148) throw new InvalidDataException("DDS DX10 header is truncated.");
            if (Read(source, 128) is not (28 or 29))
                throw new NotSupportedException("Only DX10 R8G8B8A8 UNORM or SRGB pixels are supported.");
            if (Read(source, 132) != 3 || Read(source, 136) != 0 || Read(source, 140) != 1)
                throw new NotSupportedException("DDS DX10 arrays, cubes and non-two-dimensional resources are not supported.");
            if (Read(source, 144) > 1)
                throw new NotSupportedException("DDS premultiplied, opaque or custom alpha modes require explicit conversion.");
            offset = 148;
        }
        else if (pixelFlags != 0x41 || Read(source, 88) != 32 || Read(source, 92) != 0xff ||
            Read(source, 96) != 0xff00 || Read(source, 100) != 0xff0000 || Read(source, 104) != 0xff000000)
            throw new NotSupportedException("Only straight RGBA8 DDS pixel masks are supported.");
        return (width, height, count, offset);
    }

    /// <summary>Checks mip-count progression before any loop whose length depends on source metadata.</summary>
    private static long PayloadBytes(int width, int height, int count)
    {
        if (count is < 1 or > 31) throw new InvalidDataException("DDS mip count exceeds a two-dimensional integer-sized chain.");
        long bytes = 0;
        for (var level = 0; level < count; level++)
        {
            bytes = checked(bytes + (long)width * height * 4);
            if (level + 1 < count && width == 1 && height == 1)
                throw new InvalidDataException("DDS mip levels continue beyond the one-pixel tail.");
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        return bytes;
    }

    /// <summary>Checks PNG dimensions and precision without allocating decoder storage.</summary>
    private static (int Width, int Height) PngDimensions(ReadOnlySpan<byte> source)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (source.Length < 33 || !source.StartsWith(signature) ||
            BinaryPrimitives.ReadUInt32BigEndian(source[8..]) != 13 || !source.Slice(12, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Expected a PNG image header for an authored DDS level.");
        var width = BinaryPrimitives.ReadInt32BigEndian(source[16..]);
        var height = BinaryPrimitives.ReadInt32BigEndian(source[20..]);
        if (width <= 0 || height <= 0) throw new InvalidDataException("PNG dimensions must be positive.");
        if (source[24] > 8) throw new NotSupportedException("Authored DDS export supports PNG samples of at most eight bits.");
        return (width, height);
    }

    /// <summary>Decodes one admitted PNG and copies complete RGBA rows with bounded cancellation intervals.</summary>
    private static void CopyPngPixels(byte[] encoded, byte[] destination, int offset, int width, int height,
        CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(encoded, writable: false);
        using var image = Image.LoadAsync<Rgba32>(new DecoderOptions { SkipMetadata = true, MaxFrames = 2 },
            stream, cancellationToken).GetAwaiter().GetResult();
        if (image.Width != width || image.Height != height)
            throw new InvalidDataException("Decoded PNG dimensions differ from the admitted image header.");
        if (image.Frames.Count != 1) throw new NotSupportedException("Animated PNGs cannot represent one authored DDS mip level.");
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

    /// <summary>Writes standard legacy RGBA8 masks and exact tight pitch, with an optional authored mip count.</summary>
    private static void WriteHeader(Span<byte> output, int width, int height, int count)
    {
        Write(output, 0, Magic); Write(output, 4, 124);
        Write(output, 8, count > 1 ? 0x2100fu : 0x100fu);
        Write(output, 12, (uint)height); Write(output, 16, (uint)width); Write(output, 20, checked((uint)width * 4));
        Write(output, 28, (uint)count); Write(output, 76, 32); Write(output, 80, 0x41); Write(output, 88, 32);
        Write(output, 92, 0xff); Write(output, 96, 0xff00); Write(output, 100, 0xff0000); Write(output, 104, 0xff000000);
        Write(output, 108, count > 1 ? 0x401008u : 0x1000u);
    }

    /// <summary>Reads one fixed little-endian DDS header field after framing admission.</summary>
    private static uint Read(ReadOnlySpan<byte> source, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(source[offset..]);

    /// <summary>Writes one fixed little-endian DDS header field into newly owned storage.</summary>
    private static void Write(Span<byte> destination, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(destination[offset..], value);
}
