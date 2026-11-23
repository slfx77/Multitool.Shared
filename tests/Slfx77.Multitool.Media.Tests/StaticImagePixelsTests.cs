// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using ImageMagick;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;
using ExifProfile = SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifProfile;
using ExifTag = SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifTag;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the admitted static Q16 boundary with literal samples and independent container framing.</summary>
public sealed class StaticImagePixelsTests
{
    private const long Allowance = 4 * 1024 * 1024;

    /// <summary>PNG sample bytes, including RGB under zero alpha, are not transformed by gamma/sRGB metadata.</summary>
    /// <param name="gamma">Whether the literal PNG carries authored color-transfer declarations.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PngBytesRetainHiddenColorAndStraightAlpha(bool gamma)
    {
        byte[] expected = [17, 33, 65, 0, 200, 100, 50, 128, 2, 4, 8, 255, 255, 127, 1, 254];
        var encoded = Png(2, 2, 8, 6, expected, gamma);
        var original = encoded.ToArray();
        using var input = new MemoryStream(encoded, false);
        var token = TestContext.Current.CancellationToken;
        Assert.True(StaticImagePixels.Supports(input, "PNG", token));
        Assert.Equal(0, input.Position);
        var decoded = StaticImagePixels.Decode(input, "PNG", 2, 2, Allowance, token);
        Assert.True(input.CanRead);
        Assert.Equal(original, encoded);
        input.Dispose();
        Array.Clear(encoded);
        Assert.Equal(expected, decoded.Pixels.ToArray());
    }

    /// <summary>Q16 output keeps low bits, alpha words and hidden RGB rather than round-tripping through RGBA8.</summary>
    [Fact]
    public void PngWordsRemainExactLittleEndianRgba16()
    {
        ushort[] words =
        [
            0x1234, 0x5678, 0x9abc, 0, 0x8000, 0x8001, 0xffff, 0x8001,
            0x00ff, 0x0100, 0x0101, 0xffff, 0xfeff, 0xff00, 0xff01, 0xffff,
            0x0080, 0x0081, 0x017f, 0xffff, 0x0181, 0x0182, 0xff7f, 0xffff
        ];
        var network = new byte[words.Length * 2];
        for (var index = 0; index < words.Length; index++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(network.AsSpan(index * 2, 2), words[index]);
        }

        var encoded = Png(6, 1, 16, 6, network, false);
        using var input = new MemoryStream(encoded, false);
        var decoded = StaticImagePixels.DecodeRgba16(input, 6, 1, Allowance, TestContext.Current.CancellationToken);
        input.Position = 0;
        var narrowed = StaticImagePixels.Decode(input, "PNG", 6, 1, Allowance, TestContext.Current.CancellationToken);
        byte[] expectedBytes =
        [
            18, 86, 154, 0, 128, 128, 255, 128,
            1, 1, 1, 255, 254, 254, 254, 255, 0, 1, 1, 255, 1, 2, 255, 255
        ];
        Assert.Equal(expectedBytes, narrowed.Pixels.ToArray());
        using (var legacy = Image.Load<Rgba32>(encoded))
        {
            var legacyBytes = new byte[expectedBytes.Length];
            legacy.CopyPixelDataTo(legacyBytes);
            Assert.Equal(expectedBytes, legacyBytes);
        }

        input.Position = 0;
        var routed = ImageFrameDecoder.Decode(input, 6, 6, TestContext.Current.CancellationToken);
        Assert.Equal(expectedBytes, routed.Pixels.ToArray());
        Assert.Equal(0, input.Position);
        input.Dispose();
        for (var index = 0; index < words.Length; index++)
        {
            Assert.Equal(words[index],
                BinaryPrimitives.ReadUInt16LittleEndian(decoded.Pixels.Span.Slice(index * 2, 2)));
        }
    }

    /// <summary>Both BMP storage directions produce the same authored top-left pixel grid.</summary>
    /// <param name="topDown">Whether the signed DIB height declares top-first storage.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BitmapStorageDirectionIsNotAnExifOrientationPolicy(bool topDown)
    {
        var encoded = new byte[70];
        encoded[0] = (byte)'B';
        encoded[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(2, 4), encoded.Length);
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(10, 4), 54);
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(18, 4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(22, 4), topDown ? -2 : 2);
        BinaryPrimitives.WriteInt16LittleEndian(encoded.AsSpan(26, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(encoded.AsSpan(28, 2), 24);
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(34, 4), 16);
        byte[] top = [0, 0, 255, 0, 255, 0, 0, 0];
        byte[] bottom = [255, 0, 0, 255, 255, 255, 0, 0];
        (topDown ? top : bottom).CopyTo(encoded, 54);
        (topDown ? bottom : top).CopyTo(encoded, 62);
        using var input = new MemoryStream(encoded, false);
        var decoded = StaticImagePixels.Decode(input, "BMP", 2, 2, Allowance, TestContext.Current.CancellationToken);
        byte[] expected = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255];
        Assert.Equal(expected, decoded.Pixels.ToArray());
    }

    /// <summary>TGA's authored origin changes storage order but does not rotate the returned grid.</summary>
    /// <param name="topDown">Whether bit5 declares a top-left TGA origin.</param>
    /// <param name="prefixed">Whether the borrowed image begins after unrelated source bytes.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TgaOriginRetainsTheOriginalTopLeftGrid(bool topDown, bool prefixed)
    {
        var encoded = new byte[24];
        encoded[2] = 2;
        encoded[12] = 1;
        encoded[14] = 2;
        encoded[16] = 24;
        encoded[17] = topDown ? (byte)32 : (byte)0;
        byte[] top = [3, 2, 1];
        byte[] bottom = [6, 5, 4];
        (topDown ? top : bottom).CopyTo(encoded, 18);
        (topDown ? bottom : top).CopyTo(encoded, 21);
        var original = prefixed ? [91, 92, 93, 94, 95, 96, 97, .. encoded] : encoded;
        using var input = new MemoryStream(original, false);
        var origin = prefixed ? 7 : 0;
        input.Position = origin;
        var decoded = StaticImagePixels.Decode(input, "TGA", 1, 2, Allowance, TestContext.Current.CancellationToken);
        byte[] expected = [1, 2, 3, 255, 4, 5, 6, 255];
        Assert.Equal(expected, decoded.Pixels.ToArray());
        Assert.Equal(origin, input.Position);
        Assert.Equal(original, input.ToArray());
    }

    /// <summary>Literal QOI RGBA opcodes retain independently specified hidden and partial-alpha colors.</summary>
    [Fact]
    public void QoiOpcodesRetainAllFourChannels()
    {
        byte[] encoded =
        [
            113, 111, 105, 102, 0, 0, 0, 2, 0, 0, 0, 1, 4, 0,
            255, 1, 2, 3, 0, 255, 4, 5, 6, 128, 0, 0, 0, 0, 0, 0, 0, 1
        ];
        using var input = new MemoryStream(encoded, false);
        var decoded = StaticImagePixels.Decode(input, "QOI", 2, 1, Allowance, TestContext.Current.CancellationToken);
        byte[] expected = [1, 2, 3, 0, 4, 5, 6, 128];
        Assert.Equal(expected, decoded.Pixels.ToArray());
    }

    /// <summary>The existing PBM family also covers literal P6 RGB samples without a color transform.</summary>
    [Fact]
    public void PortablePixmapRetainsLiteralSamples()
    {
        byte[] encoded = [80, 54, 10, 50, 32, 49, 10, 50, 53, 53, 10, 17, 33, 65, 200, 100, 50];
        using var input = new MemoryStream(encoded, false);
        var decoded = StaticImagePixels.Decode(input, "PBM", 2, 1, Allowance, TestContext.Current.CancellationToken);
        byte[] expected = [17, 33, 65, 255, 200, 100, 50, 255];
        Assert.Equal(expected, decoded.Pixels.ToArray());
    }

    /// <summary>The source's EXIF orientation does not silently change Shared's existing unrotated dimension policy.</summary>
    [Fact]
    public void JpegExifDoesNotAutoOrientTheNeutralPixels()
    {
        using var fixture = new Image<Rgb24>(2, 3, new Rgb24(255, 0, 0));
        fixture.Metadata.ExifProfile = new ExifProfile();
        fixture.Metadata.ExifProfile.SetValue(ExifTag.Orientation, (ushort)6);
        using var encoded = new MemoryStream();
        fixture.Save(encoded, new JpegEncoder { Quality = 100 });
        encoded.Position = 0;
        var decoded = ImageFrameDecoder.Decode(encoded, 6, 3, TestContext.Current.CancellationToken);
        Assert.Equal((2, 3), (decoded.Width, decoded.Height));
        for (var offset = 0; offset < decoded.Pixels.Length; offset += 4)
        {
            Assert.InRange(decoded.Pixels.Span[offset], (byte)250, byte.MaxValue);
            Assert.InRange(decoded.Pixels.Span[offset + 1], (byte)0, (byte)5);
            Assert.InRange(decoded.Pixels.Span[offset + 2], (byte)0, (byte)5);
            Assert.Equal(255, decoded.Pixels.Span[offset + 3]);
        }

        Assert.Equal(0, encoded.Position);
    }

    /// <summary>
    ///     CMYK and YCCK use the native backend's unprofiled conversion, including its component rounding.
    ///     Authored patch ordering independently catches wrong colors or swapped channels.
    /// </summary>
    /// <param name="color">The independently encoded four-component JPEG organization.</param>
    [Theory]
    [InlineData(JpegEncodingColor.Cmyk)]
    [InlineData(JpegEncodingColor.Ycck)]
    public void FourComponentJpegUsesNativeUnprofiledColorConversion(JpegEncodingColor color)
    {
        using var fixture = new Image<Rgb24>(8, 8, new Rgb24(29, 101, 203));
        fixture[0, 0] = new Rgb24(200, 30, 70);
        fixture[7, 7] = new Rgb24(9, 223, 51);
        using var encoded = new MemoryStream();
        fixture.Save(encoded, new JpegEncoder { Quality = 100, ColorType = color });
        var bytes = encoded.ToArray();
        Assert.Equal(color, Image.Identify(bytes).Metadata.GetJpegMetadata().ColorType);
        // The November 11 runtime replacement deliberately uses native RGB conversion. ImageSharp
        // still authors this independent fixture, but its different JPEG rounding is not the output contract.
        using var reference = new MagickImage();
        reference.Read(bytes, new MagickReadSettings { Format = MagickFormat.Jpeg });
        Assert.Equal(ColorSpace.CMYK, reference.ColorSpace);
        reference.ColorSpace = ColorSpace.sRGB;
        using var referencePixels = reference.GetPixels();
        var expected = Assert.IsType<byte[]>(referencePixels.ToByteArray(0, 0, 8, 8, PixelMapping.RGBA));
        encoded.Position = 0;
        var actual = ImageFrameDecoder.Decode(encoded, 64, 8, TestContext.Current.CancellationToken);
        Assert.Equal((8, 8), (actual.Width, actual.Height));
        Assert.Equal(8 * 8 * 4, actual.Pixels.Length);
        Assert.Equal(expected, actual.Pixels.ToArray());
        // These deliberately separated channel ranks survive the fixture's lossy encoding and do
        // not depend on either decoder's exact rounding. They also distinguish all three RGB lanes.
        (int Pixel, int High, int Middle, int Low)[] patches = [(0, 0, 2, 1), (36, 2, 1, 0), (63, 1, 2, 0)];
        foreach (var patch in patches)
        {
            var pixel = actual.Pixels.Span.Slice(patch.Pixel * 4, 4);
            Assert.True(pixel[patch.High] > pixel[patch.Middle]);
            Assert.True(pixel[patch.Middle] > pixel[patch.Low]);
        }

        for (var offset = 3; offset < actual.Pixels.Length; offset += 4)
        {
            Assert.Equal((byte)255, actual.Pixels.Span[offset]);
        }

        Assert.Equal(0, encoded.Position);
        Assert.True(encoded.CanRead);
        Assert.Equal(bytes, encoded.ToArray());
    }

    /// <summary>Unqualified frame/delegate formats cannot enter native format discovery.</summary>
    /// <param name="format">An animation, multipage, external-delegate or unknown identifier.</param>
    [Theory]
    [InlineData("GIF")]
    [InlineData("WEBP")]
    [InlineData("TIFF")]
    [InlineData("PDF")]
    [InlineData(null)]
    public void OtherFormatsRetainTheirExistingDecoder(string? format)
    {
        using var input = new ObservedReadStream([], new IOException("No source read is allowed."));
        Assert.False(StaticImagePixels.Supports(input, format, TestContext.Current.CancellationToken));
        Assert.Equal(0, input.Reads);
    }

    /// <summary>An animation-control chunk prevents the static PNG route without decoding or discarding any frames.</summary>
    [Fact]
    public void PngAnimationControlRetainsTheFrameAwareCompatibilityPath()
    {
        using var encoded = new MemoryStream();
        encoded.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Chunk(encoded, "acTL"u8, new byte[] { 0, 0, 0, 2, 0, 0, 0, 0 });
        encoded.Position = 0;
        Assert.False(StaticImagePixels.Supports(encoded, "PNG", TestContext.Current.CancellationToken));
        Assert.Equal(0, encoded.Position);
    }

    /// <summary>Admission charges native caches, independent output, a row and encoded staging before source reads.</summary>
    [Fact]
    public void ByteAdmissionIsInclusiveAndPreservesLargeCompatibilityDimensions()
    {
        const long required = 2 * 3 * 20 + 2 * 3 * 4 + 2 * 4 + 100 * 2 + 65536;
        Assert.Equal(required, StaticImagePixels.RequiredBytes(2, 3, 4, 100));
        Assert.True(StaticImagePixels.Fits(2, 3, 4, 100, required));
        Assert.False(StaticImagePixels.Fits(2, 3, 4, 100, required - 1));
        Assert.False(StaticImagePixels.Fits(1, 1, 4, long.MaxValue, long.MaxValue));
        using var input = new ObservedReadStream(new byte[100], new IOException("A refused decode must not read."));
        Assert.Throws<NotSupportedException>(() => StaticImagePixels.Decode(input, "PNG", 2, 3, required - 1,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, input.Reads);
        Assert.True(ImageFrameDecoder.FitsDimensions(8192, 8192, 64 * 1024 * 1024, 8192));
        Assert.False(StaticImagePixels.Fits(8192, 8192, 4, 100,
            ImageFrameDecoder.AllocationLimitMegabytes(8192, 8192) * 1048576L));
    }

    /// <summary>Native error translation cannot replace the exact exception raised by a borrowed source.</summary>
    [Fact]
    public void SourceFailureRemainsTheOriginalObjectAndOwnerStaysOpen()
    {
        var failure = new IOException("Synthetic original source read failure.");
        using var input = new ObservedReadStream(new byte[100], failure);
        var actual = Assert.Throws<IOException>(() => StaticImagePixels.Decode(input, "BMP", 1, 1, Allowance,
            TestContext.Current.CancellationToken));
        Assert.Same(failure, actual);
        Assert.True(input.CanRead);
    }

    /// <summary>Pre-cancellation precedes all source reads and preserves the supplied token.</summary>
    [Fact]
    public void PreCancellationNeverEntersTheNativeDecoder()
    {
        using var input = new ObservedReadStream(new byte[100], new IOException("Must remain unread."));
        var token = new CancellationToken(true);
        var actual = Assert.Throws<OperationCanceledException>(() =>
            StaticImagePixels.Decode(input, "PNG", 1, 1, Allowance, token));
        Assert.Equal(token, actual.CancellationToken);
        Assert.Equal(0, input.Reads);
    }

    /// <summary>Creates filter-zero PNG framing independently of either production decoder/encoder.</summary>
    private static byte[] Png(int width, int height, byte depth, byte color, byte[] samples, bool gamma)
    {
        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = depth;
        header[9] = color;
        Chunk(output, "IHDR"u8, header);
        if (gamma)
        {
            Chunk(output, "gAMA"u8, new byte[] { 0, 0, 177, 143 });
            Chunk(output, "sRGB"u8, new byte[] { 0 });
        }

        using var compressed = new MemoryStream();
        using (var deflate = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            var row = samples.Length / height;
            for (var y = 0; y < height; y++)
            {
                deflate.WriteByte(0);
                deflate.Write(samples.AsSpan(y * row, row));
            }
        }

        Chunk(output, "IDAT"u8, compressed.ToArray());
        Chunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Writes the literal chunk and its independent bitwise CRC.</summary>
    private static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, payload.Length);
        output.Write(word);
        output.Write(type);
        output.Write(payload);
        var crc = uint.MaxValue;
        for (var section = 0; section < 2; section++)
        {
            foreach (var value in section == 0 ? type : payload)
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320;
                }
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
        output.Write(word);
    }

    /// <summary>A borrowed source with a deterministic original exception and observable physical reads.</summary>
    private sealed class ObservedReadStream(byte[] bytes, Exception failure) : MemoryStream(bytes, false)
    {
        internal int Reads { get; private set; }

        /// <summary>Counts an array-read attempt and throws the original source failure before copying or consuming bytes.</summary>
        /// <param name="buffer">The untouched caller-owned destination.</param>
        /// <param name="offset">The unused destination offset.</param>
        /// <param name="count">The unused requested byte count.</param>
        /// <remarks>The configured exception is thrown unchanged, even for an otherwise invalid segment.</remarks>
        public override int Read(byte[] buffer, int offset, int count)
        {
            Reads++;
            throw failure;
        }

        /// <summary>Counts a span-read attempt and throws the original source failure without advancing the borrowed stream.</summary>
        /// <param name="buffer">The untouched caller-owned destination span.</param>
        /// <remarks>Does not delegate to MemoryStream, allowing admission tests to observe that no physical read was attempted.</remarks>
        public override int Read(Span<byte> buffer)
        {
            Reads++;
            throw failure;
        }
    }
}
