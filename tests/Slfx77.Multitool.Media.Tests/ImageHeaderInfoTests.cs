// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Pins source-header metadata separately from pixel decoding, animation census and material opacity.</summary>
public sealed class ImageHeaderInfoTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Existing ordinary encoders retain their identifier's dimensions and format-specific bpp conventions.</summary>
    /// <param name="format">The ordinary source format, independent of its filename.</param>
    [Theory]
    [InlineData("PNG")]
    [InlineData("BMP")]
    [InlineData("TGA")]
    [InlineData("QOI")]
    [InlineData("JPEG")]
    [InlineData("GIF")]
    [InlineData("TIFF")]
    [InlineData("WEBP")]
    [InlineData("PBM")]
    public void SourceBitDepthMatchesExistingIdentifier(string format)
    {
        using var image = new Image<Rgba32>(3, 2, new Rgba32(31, 47, 59, 127));
        using var encoded = new MemoryStream();
        image.Save(encoded, Encoder(format));
        var bytes = encoded.ToArray();
        var original = Image.Identify(new DecoderOptions { MaxFrames = 1 }, bytes);
        using var input = new SourceReadBoundedTestStream([9, 8, 7, .. bytes], maximumRead: 3);
        input.Position = 3;

        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);

        Assert.Equal((format, original.Width, original.Height, original.PixelType.BitsPerPixel),
            (actual.Format, actual.Width, actual.Height, actual.BitsPerPixel));
        Assert.Equal(3, input.Position);
        Assert.False(input.IsDisposed);
        Assert.Equal(bytes, input.ToArray()[3..]);
    }

    /// <summary>Short literal headers require neither a decoded raster nor an encoded tail copy.</summary>
    /// <param name="format">The independently authored header layout.</param>
    [Theory]
    [InlineData("PNG")]
    [InlineData("BMP")]
    [InlineData("TGA")]
    [InlineData("QOI")]
    public void LiteralHeaderOnlyInputsRetainSourceFacts(string format)
    {
        var bytes = Header(format);
        var original = Image.Identify(new DecoderOptions { MaxFrames = 1 }, bytes);
        using var input = new SourceReadBoundedTestStream(bytes, 1);
        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);
        Assert.Equal((original.Width, original.Height, original.PixelType.BitsPerPixel),
            (actual.Width, actual.Height, actual.BitsPerPixel));
        Assert.Equal(format, actual.Format);
        Assert.All(input.ReadRequests, request => Assert.InRange(request, 1, 138));
        Assert.Equal(0, input.Position);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Signature-only admission works when dimensions lie outside a materializer's prefix.</summary>
    /// <param name="hex">Only enough independently authored bytes to recognize the format.</param>
    /// <param name="format">The recognized format.</param>
    [Theory]
    [InlineData("89504E470D0A1A0A", "PNG")]
    [InlineData("424D", "BMP")]
    [InlineData("474946383961", "GIF")]
    [InlineData("FFD8FF", "JPEG")]
    [InlineData("49492A00", "TIFF")]
    [InlineData("4D4D002B", "TIFF")]
    [InlineData("524946460000000057454250", "WEBP")]
    [InlineData("716F6966", "QOI")]
    [InlineData("50360A", "PBM")]
    public void SignatureRecognitionNeedsNoDimensionMetadata(string hex, string format)
    {
        var bytes = Convert.FromHexString(hex);
        Assert.True(ImageFrameDecoder.TryDetectFormat(bytes, out var actual));
        Assert.Equal(format, actual);
        Assert.False(ImageFrameDecoder.TryDetectFormat("unknown"u8, out var unknown));
        Assert.Null(unknown);
    }

    /// <summary>PNG bit depth and transparency come from source declarations even when the key is unused.</summary>
    /// <param name="color">The original PNG color model.</param>
    /// <param name="depth">Bits per stored sample.</param>
    /// <param name="bits">The identifier's total source bpp.</param>
    [Theory]
    [InlineData(0, 8, 8)]
    [InlineData(0, 16, 16)]
    [InlineData(2, 8, 24)]
    [InlineData(2, 16, 48)]
    [InlineData(4, 8, 16)]
    [InlineData(4, 16, 32)]
    [InlineData(6, 8, 32)]
    [InlineData(6, 16, 64)]
    public void PngSourceDepthAndUnusedTransparencyAreRetained(int color, int depth, int bits)
    {
        var channels = color switch { 0 => 1, 2 => 3, 4 => 2, _ => 4 };
        var samples = Enumerable.Repeat((ushort)0, channels).ToArray();
        var key = color is 0 or 2 ? Enumerable.Repeat((ushort)47, channels).ToArray() : null;
        var bytes = PngTextureFixture.Create(1, 1, color, depth, samples, false,
            2, key, corruptPhysicalFrame: 1);
        using var input = new MemoryStream(bytes, false);
        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);
        var original = Image.Identify(new DecoderOptions { MaxFrames = 1 }, bytes);
        Assert.Equal(bits, original.PixelType.BitsPerPixel);
        Assert.Equal(bits, actual.BitsPerPixel);
        Assert.Equal(color is 0 or 2 ? ImageHeaderTransparency.ColorKey : ImageHeaderTransparency.AlphaChannel,
            actual.Transparency);
        Assert.Equal((1, 1, 0L), (actual.Width, actual.Height, input.Position));
    }

    /// <summary>Cancellation never publishes facts, restores a nonzero cursor and leaves borrowed data open.</summary>
    /// <param name="beforeRead">Whether cancellation occurs before rather than during the first physical read.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationRetainsTokenCursorAndOwnership(bool beforeRead)
    {
        using var cancellation = new CancellationTokenSource();
        using var input = new SourceReadBoundedTestStream([9, 8, 7, .. Header("PNG")], maximumRead: 2,
            cancelAfterFirstRead: cancellation);
        input.Position = 3;
        if (beforeRead)
        {
            cancellation.Cancel();
        }

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageFrameDecoder.IdentifyHeader(input, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(3, input.Position);
        Assert.False(input.IsDisposed);
        if (beforeRead)
        {
            Assert.Empty(input.ReadRequests);
        }
        else
        {
            Assert.Single(input.ReadRequests);
        }
    }

    /// <summary>Malformed declarations fail as data, without consuming or acquiring the source.</summary>
    /// <param name="format">The fixed header to truncate.</param>
    [Theory]
    [InlineData("PNG")]
    [InlineData("BMP")]
    [InlineData("TGA")]
    [InlineData("QOI")]
    public void TruncatedHeaderDoesNotPublishFacts(string format)
    {
        using var input = new MemoryStream(Header(format)[..10], false);
        var error = Record.Exception(() => ImageFrameDecoder.IdentifyHeader(input, Token));
        Assert.True(error is InvalidDataException or EndOfStreamException);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>The new public probe preserves original source and cursor-restoration failures.</summary>
    [Fact]
    public void OriginalReadAndRestorationFailuresRemainObservable()
    {
        var read = new IOException("header read sentinel");
        var restore = new IOException("header restore sentinel");
        using var input = new HeaderFailureStream(Header("PNG"), read, restore);
        var error = Assert.Throws<AggregateException>(() => ImageFrameDecoder.IdentifyHeader(input, Token));
        Assert.Same(read, error.InnerExceptions[0]);
        Assert.Same(restore, error.InnerExceptions[1]);
        Assert.True(input.CanRead);
    }

    /// <summary>PBM and RGB PPM retain their historical component-depth identifier rather than expanded pixel size.</summary>
    /// <param name="text">An independently authored portable bitmap header with no samples.</param>
    /// <param name="bits">The externally visible identification bit depth.</param>
    [Theory]
    [InlineData("P4\n3 2\n", 8)]
    [InlineData("P6\n# source comment\n3 2\n255\n", 8)]
    [InlineData("P6\n3 2\n65535\n", 16)]
    public void PortableIdentifierDepthIsNotExpandedRgb(string text, int bits)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(text);
        using var input = new MemoryStream(bytes, false);
        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);
        // The legacy P4 identifier needs complete packed rows; the source probe above stays header-only.
        byte[] oracleBytes = text.StartsWith("P4\n", StringComparison.Ordinal) ? [.. bytes, 0xa0, 0x40] : bytes;
        Assert.Equal(bits, Image.Identify(oracleBytes).PixelType.BitsPerPixel);
        Assert.Equal((3, 2, bits, ImageHeaderTransparency.Unspecified),
            (actual.Width, actual.Height, actual.BitsPerPixel, actual.Transparency));
    }

    /// <summary>GIF identification reports the logical screen's declared index depth without scanning a local palette.</summary>
    /// <param name="packed">A literal logical-screen packed byte with distinct resolution and index-depth bits.</param>
    /// <param name="bits">The independently expected low-three-bit convention.</param>
    [Theory]
    [InlineData(0x70, 1)]
    [InlineData(0x07, 8)]
    public void GifDepthComesFromLogicalScreen(byte packed, int bits)
    {
        byte[] bytes = [71, 73, 70, 56, 57, 97, 3, 0, 2, 0, packed, 0, 0];
        using var input = new MemoryStream(bytes, false);
        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);
        Assert.Equal(bits, Image.Identify(bytes).PixelType.BitsPerPixel);
        Assert.Equal(bits, actual.BitsPerPixel);
        Assert.Equal(ImageHeaderTransparency.Unspecified, actual.Transparency);
    }

    /// <summary>Lossless and animated WebP retain the existing identifier's bpp instead of inferred alpha storage.</summary>
    /// <param name="animated">Whether a later WebP frame is present.</param>
    /// <param name="alpha">The source pixel alpha, which does not determine the reported bpp.</param>
    [Theory]
    [InlineData(false, 255)]
    [InlineData(false, 127)]
    [InlineData(true, 255)]
    public void WebpHeaderDepthRetainsLosslessAndAnimationConventions(bool animated, byte alpha)
    {
        using var image = new Image<Rgba32>(3, 2, new Rgba32(31, 47, 59, alpha));
        if (animated)
        {
            image.Frames.AddFrame(image.Frames.RootFrame);
        }

        using var encoded = new MemoryStream();
        image.Save(encoded, new SixLabors.ImageSharp.Formats.Webp.WebpEncoder
        {
            FileFormat = SixLabors.ImageSharp.Formats.Webp.WebpFileFormatType.Lossless
        });
        var bytes = encoded.ToArray();
        var original = Image.Identify(new DecoderOptions { MaxFrames = 1 }, bytes);
        using var input = new MemoryStream(bytes, false);
        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);
        Assert.Equal(animated ? 0 : 32, original.PixelType.BitsPerPixel);
        Assert.Equal(original.PixelType.BitsPerPixel, actual.BitsPerPixel);
        Assert.Equal((3, 2), (actual.Width, actual.Height));
    }

    /// <summary>Invalid WebP fixed-header flags are refused before any raster validation is attempted.</summary>
    /// <param name="invalidField">The independently authored malformed flag or frame-tag field.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WebpInvalidSourceHeaderIsRefused(int invalidField)
    {
        byte[] bytes =
        [
            82, 73, 70, 70, 22, 0, 0, 0, 87, 69, 66, 80,
            86, 80, 56, 32, 10, 0, 0, 0, 16, 0, 0, 0x9d, 1, 0x2a, 1, 0, 1, 0
        ];
        if (invalidField == 0)
        {
            bytes[15] = (byte)'X';
            bytes.AsSpan(20).Clear();
            bytes[20] = 0xc0;
        }
        else
        {
            bytes[20] = invalidField switch { 1 => 17, 2 => 24, 4 => 48, _ => 0 };
        }

        using var input = new MemoryStream(bytes, false);
        Assert.Throws<InvalidDataException>(() => ImageFrameDecoder.IdentifyHeader(input, Token));
        Assert.Equal(0, input.Position);
        Assert.ThrowsAny<ImageFormatException>(() => Image.Identify(bytes));
    }

    /// <summary>TIFF identification preserves the existing bounded channel-width convention and first-directory byte order.</summary>
    /// <param name="bigEndian">The directory byte order.</param>
    /// <param name="channels">The literal BitsPerSample array.</param>
    /// <param name="bits">The existing identifier's resulting bpp.</param>
    [Theory]
    [InlineData(false, new ushort[] { 8 }, 8)]
    [InlineData(true, new ushort[] { 8, 8 }, 16)]
    [InlineData(false, new ushort[] { 8, 8, 8 }, 24)]
    [InlineData(true, new ushort[] { 16, 16, 16, 16 }, 64)]
    [InlineData(false, new ushort[] { 64 }, 32)]
    [InlineData(true, new ushort[] { 8, 8, 8, 8, 8 }, 8)]
    public void TiffDepthRetainsIdentifierSampleConvention(bool bigEndian, ushort[] channels, int bits)
    {
        var bytes = TiffHeader(bigEndian, channels);
        using var input = new MemoryStream(bytes, false);
        var actual = ImageFrameDecoder.IdentifyHeader(input, Token);
        Assert.Equal(bits, Image.Identify(bytes).PixelType.BitsPerPixel);
        Assert.Equal((3, 2, bits), (actual.Width, actual.Height, actual.BitsPerPixel));
        Assert.Equal(ImageHeaderTransparency.Unspecified, actual.Transparency);
    }

    /// <summary>Absent TIFF depth is not guessed, and unsupported PAM is not admitted as an ordinary source header.</summary>
    [Fact]
    public void UnavailableSourceMetadataIsNotInvented()
    {
        using var tiff = new MemoryStream(TiffHeader(false, null), false);
        Assert.Throws<InvalidDataException>(() => ImageFrameDecoder.IdentifyHeader(tiff, Token));
        Assert.False(ImageFrameDecoder.TryDetectFormat("P7\n"u8, out _));
        using var pam = new MemoryStream("P7\n"u8.ToArray(), false);
        Assert.Throws<NotSupportedException>(() => ImageFrameDecoder.IdentifyHeader(pam, Token));
    }

    private static byte[] TiffHeader(bool bigEndian, ushort[]? channels)
    {
        var count = channels is null ? 2 : 3;
        var end = 8 + 2 + count * 12 + 4;
        var bytes = new byte[end + (channels is { Length: > 2 } ? channels.Length * 2 : 0)];
        bytes[0] = bytes[1] = bigEndian ? (byte)'M' : (byte)'I';

        void U16(int at, ushort value)
        {
            if (bigEndian)
            {
                BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(at), value);
            }
            else
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), value);
            }
        }

        void U32(int at, uint value)
        {
            if (bigEndian)
            {
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(at), value);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), value);
            }
        }

        U16(2, 42);
        U32(4, 8);
        U16(8, (ushort)count);
        U16(10, 256);
        U16(12, 4);
        U32(14, 1);
        U32(18, 3);
        U16(22, 257);
        U16(24, 4);
        U32(26, 1);
        U32(30, 2);
        if (channels is not null)
        {
            U16(34, 258);
            U16(36, 3);
            U32(38, (uint)channels.Length);
            var values = channels.Length <= 2 ? 42 : end;
            if (values == end)
            {
                U32(42, (uint)end);
            }

            for (var index = 0; index < channels.Length; index++)
            {
                U16(values + index * 2, channels[index]);
            }
        }

        return bytes;
    }

    private static byte[] Header(string format)
    {
        if (format == "PNG")
        {
            return Convert.FromHexString("89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE");
        }

        if (format == "QOI")
        {
            return [113, 111, 105, 102, 0, 0, 0, 1, 0, 0, 0, 1, 4, 0];
        }

        if (format == "TGA")
        {
            return [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 40];
        }

        var bytes = new byte[54];
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), 1);
        bytes[26] = 1;
        bytes[28] = 24;
        return bytes;
    }

    private static IImageEncoder Encoder(string format)
    {
        return format switch
        {
            "PNG" => new SixLabors.ImageSharp.Formats.Png.PngEncoder(),
            "BMP" => new SixLabors.ImageSharp.Formats.Bmp.BmpEncoder(),
            "TGA" => new SixLabors.ImageSharp.Formats.Tga.TgaEncoder(),
            "QOI" => new SixLabors.ImageSharp.Formats.Qoi.QoiEncoder(),
            "JPEG" => new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder(),
            "GIF" => new SixLabors.ImageSharp.Formats.Gif.GifEncoder(),
            "TIFF" => new SixLabors.ImageSharp.Formats.Tiff.TiffEncoder(),
            "WEBP" => new SixLabors.ImageSharp.Formats.Webp.WebpEncoder(),
            "PBM" => new SixLabors.ImageSharp.Formats.Pbm.PbmEncoder(),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }

    private sealed class HeaderFailureStream(byte[] bytes, IOException read, IOException restore)
        : MemoryStream(bytes, false)
    {
        private bool _failed;

        public override long Position
        {
            get => base.Position;
            set
            {
                if (_failed)
                {
                    throw restore;
                }

                base.Position = value;
            }
        }

        public override int Read(Span<byte> buffer)
        {
            _failed = true;
            throw read;
        }
    }
}
