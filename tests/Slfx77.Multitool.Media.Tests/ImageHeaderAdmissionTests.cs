// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Pins independent metadata facts and the deliberately retained identifier compatibility boundary.</summary>
public sealed class ImageHeaderAdmissionTests
{
    /// <summary>Gets the active xUnit test's cancellation token for metadata admission and fixture I/O.</summary>
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>BigTIFF normalization detection is bounded, origin-relative and explicitly separate from frame admission.</summary>
    /// <param name="bigEndian">Whether the independently authored BigTIFF header uses most-significant-byte order.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BigTiffDetectionRequiresNormalizationOptIn(bool bigEndian)
    {
        byte[] signature = bigEndian
            ? [77, 77, 0, 43, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 16]
            : [73, 73, 43, 0, 8, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0];
        using var input = new SourceReadBoundedTestStream([9, 8, 7, .. signature, 0, 0, 0, 0], maximumRead: 3);
        input.Position = 3;

        Assert.Throws<UnknownImageFormatException>(() => ImageHeaderAdmission.DetectFrameFormat(input, Token));
        Assert.Equal(3, input.Position);
        Assert.Equal("TIFF", ImageHeaderAdmission.DetectFrameFormat(input, Token, allowBigTiff: true));
        Assert.Equal(3, input.Position);
        Assert.All(input.ReadRequests, requested => Assert.InRange(requested, 1, 18));
        Assert.Equal(12, input.ReadRequests.Count);
        Assert.False(input.IsDisposed);
    }

    /// <summary>QOI admission reads its literal header without requiring pixels or its end marker.</summary>
    /// <param name="channels">The authored channel-count declaration.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void QoiHeaderRequiresNoRasterAndRetainsLiteralDimensions(byte channels)
    {
        byte[] encoded = [113, 111, 105, 102, 0, 0, 0, 7, 0, 0, 0, 3, channels, 0];
        using var input = new MemoryStream(encoded, false);
        var facts = Assert.IsType<ImageHeaderFacts>(ImageHeaderAdmission.TryRead(input, Token));
        Assert.Equal(new ImageHeaderFacts(7, 3, "QOI", 0, true), facts);
        var original = Image.Identify(encoded);
        Assert.Equal(7, original.Width);
        Assert.Equal(3, original.Height);
        Assert.Empty(original.FrameMetadataCollection);
        input.Position = 0;
        Assert.True(ImageFrameDecoder.Fits(input, 21, 7, Token));
        Assert.Equal(0, input.Position);
    }

    /// <summary>The original unsigned-to-signed dimension quirk is left to compatibility admission.</summary>
    [Fact]
    public void QoiUnsignedOverflowRetainsCompatibilityAdmission()
    {
        byte[] encoded = [113, 111, 105, 102, 255, 255, 255, 255, 0, 0, 0, 1, 4, 0];
        using var input = new MemoryStream(encoded, false);
        Assert.Null(ImageHeaderAdmission.TryRead(input, Token));
        input.Position = 0;
        var facts = ImageHeaderAdmission.Read(input, null, Token);
        Assert.Equal(-1, facts.Width);
        Assert.Equal(1, facts.Height);
        input.Position = 0;
        Assert.False(ImageFrameDecoder.Fits(input, int.MaxValue, int.MaxValue, Token));
        Assert.Equal(0, input.Position);
    }

    /// <summary>Like the pinned identifier, header inspection does not require compressed pixels or IEND.</summary>
    /// <param name="finalChunk">Whether the literal header also contains IEND.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PngHeaderDoesNotRequireRasterOrFinalChunk(bool finalChunk)
    {
        var encoded = PngHeader();
        if (finalChunk) encoded = Append(encoded, "IEND", []);
        using var input = new MemoryStream(encoded, false);
        Assert.Equal(new ImageHeaderFacts(3, 2, "PNG", 0, true), ImageHeaderAdmission.TryRead(input, Token));
        var original = Image.Identify(encoded);
        Assert.Equal(3, original.Width);
        Assert.Equal(2, original.Height);
        Assert.Empty(original.FrameMetadataCollection);
        input.Position = 0;
        Assert.True(ImageFrameDecoder.Fits(input, 6, 3, Token));
        Assert.Equal(0, input.Position);
    }

    /// <summary>Default metadata CRC validation covers critical payloads but excludes ancillary chunks and IEND.</summary>
    /// <param name="chunk">The literal chunk whose CRC is corrupted.</param>
    /// <param name="rejects">Whether the original identifier must refuse it.</param>
    [Theory]
    [InlineData("IHDR", true)]
    [InlineData("IDAT", true)]
    [InlineData("PLTE", true)]
    [InlineData("IEND", false)]
    [InlineData("gAMA", false)]
    [InlineData("pHYs", false)]
    [InlineData("sRGB", false)]
    public void PngCriticalAndAncillaryCrcPoliciesMatchTheOriginalIdentifier(string chunk, bool rejects)
    {
        var encoded = PngHeader(chunk == "PLTE" ? (byte)3 : (byte)6);
        if (chunk != "IHDR")
        {
            byte[] payload = chunk switch
            {
                "IDAT" => [1, 2, 3],
                "PLTE" => [17, 33, 65],
                "gAMA" => [0, 0, 177, 143],
                "pHYs" => [0, 0, 14, 196, 0, 0, 14, 196, 1],
                "sRGB" => [0],
                _ => []
            };
            encoded = Append(encoded, chunk, payload);
        }

        encoded[^1] ^= 1;
        using var input = new MemoryStream(encoded, false);
        if (rejects)
        {
            Assert.Null(ImageHeaderAdmission.TryRead(input, Token));
            Assert.ThrowsAny<ImageFormatException>(() => Image.Identify(encoded));
            input.Position = 0;
            Assert.ThrowsAny<ImageFormatException>(() => ImageHeaderAdmission.Read(input, null, Token));
        }
        else
        {
            Assert.Equal(new ImageHeaderFacts(3, 2, "PNG", 0, true), ImageHeaderAdmission.TryRead(input, Token));
            var original = Image.Identify(encoded);
            Assert.Equal(3, original.Width);
            Assert.Equal(2, original.Height);
        }
    }

    /// <summary>JPEG admission stops before entropy and never routes four components through the static RGB decoder.</summary>
    /// <param name="components">The authored SOF component count.</param>
    /// <param name="adobe">The APP14 transform, or negative for an absent marker.</param>
    /// <param name="lateAdobe">Whether APP14 follows SOF instead of preceding it.</param>
    [Theory]
    [InlineData(1, -1, false)]
    [InlineData(3, -1, false)]
    [InlineData(3, 0, false)]
    [InlineData(4, 0, false)]
    [InlineData(4, 2, false)]
    [InlineData(4, 2, true)]
    public void JpegHeaderStopsAtSosAndKeepsFourComponentRouting(int components, int adobe, bool lateAdobe)
    {
        var encoded = Jpeg(components, adobe, lateAdobe);
        using var input = new MemoryStream(encoded, false);
        var facts = Assert.IsType<ImageHeaderFacts>(ImageHeaderAdmission.TryRead(input, Token));
        Assert.Equal(new ImageHeaderFacts(7, 3, "JPEG", 0, components != 4), facts);
        var original = Image.Identify(encoded);
        Assert.Equal(7, original.Width);
        Assert.Equal(3, original.Height);
        Assert.Empty(original.FrameMetadataCollection);
        input.Position = 0;
        var routed = ImageHeaderAdmission.Read(input, null, Token);
        Assert.Equal(facts, routed);
    }

    /// <summary>Malformed quantization tables retain the original identifier's refusal rather than bypassing validation.</summary>
    /// <param name="tableHeader">The invalid table index or precision.</param>
    [Theory]
    [InlineData(4)]
    [InlineData(32)]
    [InlineData(16)]
    public void MalformedJpegTablesRetainOriginalRefusal(byte tableHeader)
    {
        var encoded = Jpeg(3, -1, false);
        encoded[6] = tableHeader;
        using var input = new MemoryStream(encoded, false);
        Assert.Null(ImageHeaderAdmission.TryRead(input, Token));
        Assert.ThrowsAny<ImageFormatException>(() => Image.Identify(encoded));
        input.Position = 0;
        Assert.ThrowsAny<ImageFormatException>(() => ImageHeaderAdmission.Read(input, null, Token));
    }

    /// <summary>Real encoded JPEG tables use the independent path, while pixels remain outside metadata admission.</summary>
    [Fact]
    public void CommonEncodedJpegUsesIndependentHeaderAdmission()
    {
        using var image = new Image<Rgb24>(7, 3, new Rgb24(17, 33, 65));
        using var encoded = new MemoryStream();
        image.SaveAsJpeg(encoded);
        encoded.Position = 0;
        Assert.Equal(new ImageHeaderFacts(7, 3, "JPEG", 0, true), ImageHeaderAdmission.TryRead(encoded, Token));
    }

    /// <summary>Valid APNG pixels and census do not bypass the original identifier's refusal at the GLB boundary.</summary>
    /// <param name="animateRoot">Whether the APNG default image is also its first animation frame.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApngIdentifierRefusalIsRetainedWhileDecodeAndCensusSeeBothFrames(bool animateRoot)
    {
        using var image = new Image<Rgba32>(2, 1, new Rgba32(255, 0, 0, 255));
        using var next = new Image<Rgba32>(2, 1, new Rgba32(0, 0, 255, 255));
        image.Frames.AddFrame(next.Frames.RootFrame);
        image.Metadata.GetPngMetadata().AnimateRootFrame = animateRoot;
        foreach (var sourceFrame in image.Frames)
        {
            sourceFrame.Metadata.GetPngMetadata().BlendMethod = PngBlendMethod.Source;
        }

        using var encoded = new MemoryStream();
        image.SaveAsPng(encoded);
        var png = encoded.ToArray();
        using var decodedInput = new MemoryStream(png, false);
        // The explicit decoder proves that this is a valid two-frame fixture, independently of Identify.
#pragma warning disable xUnit1051
        using var decoded = PngDecoder.Instance.Decode<Rgba32>(new DecoderOptions(), decodedInput);
#pragma warning restore xUnit1051
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(animateRoot, decoded.Metadata.GetPngMetadata().AnimateRootFrame);
        for (var x = 0; x < 2; x++)
        {
            Assert.Equal(new Rgba32(255, 0, 0, 255), decoded.Frames[0][x, 0]);
            Assert.Equal(new Rgba32(0, 0, 255, 255), decoded.Frames[1][x, 0]);
        }

        // ImageSharp 3.1.12 PngDecoderCore.Identify skips fdAT's sequence number and then its full
        // length again. The four-byte overskip corrupts the next chunk read; Decode subtracts four.
        var original = Assert.Throws<InvalidImageContentException>(() => Image.Identify(png));
        using var input = new MemoryStream(png, false);
        Assert.Null(ImageHeaderAdmission.TryRead(input, Token));
        input.Position = 0;
        var admitted = Assert.Throws<InvalidImageContentException>(() =>
            ImageHeaderAdmission.Read(input, null, Token));
        Assert.Equal(original.Message, admitted.Message);
        input.Position = 0;
        var frames = ImageFrameDecoder.InspectFrames(input, new ImageFramePolicy(2, 2, 4, 64), Token);
        Assert.Equal(2, frames.FrameCount);
        var imported = Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(Glb(png), "authored-apng", cancellationToken: Token));
        Assert.Equal(original.Message, Assert.IsType<InvalidImageContentException>(imported.InnerException).Message);
        Assert.Equal("Invalid GLB scene: " + original.Message, imported.Message);
    }

    /// <summary>Uncertified palette placement retains the original full decoder's result or exact failure.</summary>
    /// <param name="color">The original PNG color type.</param>
    /// <param name="metadata">Optional color metadata placed after PLTE.</param>
    /// <param name="latePalette">Whether indexed pixels precede their required palette.</param>
    [Theory]
    [InlineData(0, null, false)]
    [InlineData(4, null, false)]
    [InlineData(3, "gAMA", false)]
    [InlineData(3, "sRGB", false)]
    [InlineData(3, null, true)]
    public void StrictPngDeclinesNoncanonicalPaletteOrdering(byte color, string? metadata, bool latePalette)
    {
        var encoded = PngHeader(color);
        byte[] palette = [17, 33, 65];
        if (!latePalette)
        {
            encoded = Append(encoded, "PLTE", palette);
        }

        if (metadata is not null)
        {
            byte[] value = metadata == "gAMA" ? [0, 0, 177, 143] : [0];
            encoded = Append(encoded, metadata, value);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            // Two filter-zero rows: grayscale/index samples are zero; gray-alpha samples also have zero alpha.
            zlib.Write(new byte[2 * (1 + 3 * (color == 4 ? 2 : 1))]);
        }

        encoded = Append(encoded, "IDAT", compressed.ToArray());
        if (latePalette)
        {
            encoded = Append(encoded, "PLTE", palette);
        }

        encoded = Append(encoded, "IEND", []);

        using var input = new MemoryStream(encoded, false);
        Assert.Equal(new ImageHeaderFacts(3, 2, "PNG", 0, true), ImageHeaderAdmission.TryRead(input, Token));
        input.Position = 0;
        Assert.Null(ImageHeaderAdmission.TryRead(input, true, Token));

        ImageAlphaFacts expected = default;
        var originalFailure = Record.Exception(() =>
        {
            using var image = Image.Load<Rgba32>(encoded);
            var alpha = image[0, 0].A;
            expected = new ImageAlphaFacts(alpha < 255, alpha is > 0 and < 255);
        });
        ImageAlphaFacts actual = default;
        var actualFailure = Record.Exception(() => actual = ImageAlphaAnalyzer.AnalyzeEncoded(encoded, Token));
        Assert.Equal(originalFailure?.GetType(), actualFailure?.GetType());
        Assert.Equal(originalFailure?.Message, actualFailure?.Message);
        Assert.Equal(expected, actual);
        Assert.True(input.CanRead);
    }

    /// <summary>Writes only a literal 3x2 IHDR using the ordinary PNG sample layout.</summary>
    private static byte[] PngHeader(byte color = 6)
    {
        byte[] signature = [137, 80, 78, 71, 13, 10, 26, 10];
        byte[] header = [0, 0, 0, 3, 0, 0, 0, 2, 8, color, 0, 0, 0];
        return Append(signature, "IHDR", header);
    }

    /// <summary>Adds an independently checksummed literal PNG chunk.</summary>
    private static byte[] Append(byte[] prefix, string tag, byte[] payload)
    {
        using var output = new MemoryStream();
        output.Write(prefix);
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, payload.Length);
        output.Write(word);
        var type = Encoding.ASCII.GetBytes(tag);
        output.Write(type);
        output.Write(payload);
        var crc = uint.MaxValue;
        foreach (var value in type.Concat(payload))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++) crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320;
        }

        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
        output.Write(word);
        return output.ToArray();
    }

    /// <summary>Writes valid quantization/SOF metadata followed by a literal SOS with no entropy payload.</summary>
    private static byte[] Jpeg(int components, int adobe, bool lateAdobe)
    {
        using var output = new MemoryStream();
        output.Write([255, 216]);

        // <summary>Appends the literal Adobe APP14 marker with the captured transform byte at the chosen point in the JPEG fixture.</summary>
        // <remarks>Writes to the enclosing borrowed output without closing it; the caller decides whether the marker precedes or follows SOF.</remarks>
        void Adobe()
        {
            output.Write([255, 238, 0, 14, 65, 100, 111, 98, 101, 0, 100, 0, 0, 0, 0, (byte)adobe]);
        }

        if (adobe >= 0 && !lateAdobe) Adobe();
        output.Write([255, 219, 0, 67, 0]);
        output.Write(Enumerable.Repeat((byte)1, 64).ToArray());
        output.Write([255, 192, 0, (byte)(8 + 3 * components), 8, 0, 3, 0, 7, (byte)components]);
        for (var component = 0; component < components; component++)
            output.Write([(byte)(component + 1), 17, 0]);
        if (adobe >= 0 && lateAdobe) Adobe();
        output.Write([255, 218, 0, 2]);
        return output.ToArray();
    }

    /// <summary>Embeds the original bytes directly in a minimal valid GLB without running an image exporter.</summary>
    private static byte[] Glb(byte[] png)
    {
        var json = Encoding.UTF8.GetBytes("{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{}]," +
                                          "\"buffers\":[{\"byteLength\":" + png.Length +
                                          "}],\"bufferViews\":[{\"buffer\":0,\"byteLength\":" +
                                          png.Length +
                                          "}],\"images\":[{\"bufferView\":0,\"mimeType\":\"image/png\"}]}");
        var jsonLength = (json.Length + 3) & ~3;
        var binaryLength = (png.Length + 3) & ~3;
        var bytes = new byte[checked(28 + jsonLength + binaryLength)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x46546c67);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), jsonLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), 0x4e4f534a);
        bytes.AsSpan(20, jsonLength).Fill(32);
        json.CopyTo(bytes, 20);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20 + jsonLength), binaryLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24 + jsonLength), 0x004e4942);
        png.CopyTo(bytes, 28 + jsonLength);
        return bytes;
    }
}
