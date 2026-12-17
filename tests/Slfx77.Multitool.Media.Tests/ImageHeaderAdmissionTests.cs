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

/// <summary>Pins independent metadata facts and embedded PNG/JPEG admission behavior.</summary>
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

        Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.DetectFrameFormat(input, Token));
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
        var facts = ImageHeaderAdmission.ReadFrame(input, null, Token);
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
        if (finalChunk)
        {
            encoded = Append(encoded, "IEND", []);
        }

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
            Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token));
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
        var routed = ImageHeaderAdmission.Read(input, Token);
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
        Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token));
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

    /// <summary>Single default-frame APNG remains byte-exact; multiple physical images have an intentional GLB refusal.</summary>
    /// <param name="animateRoot">Whether the default image is also the first animation frame.</param>
    /// <param name="animationFrames">The number of frames declared in the animation.</param>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void ApngPhysicalImagesHaveExplicitGlbAdmission(bool animateRoot, int animationFrames)
    {
        var png = AuthoredApng(animateRoot, animationFrames);
        var physicalImages = animationFrames + (animateRoot ? 0 : 1);
        using var decodedInput = new MemoryStream(png, false);
#pragma warning disable xUnit1051
        using var decoded = PngDecoder.Instance.Decode<Rgba32>(new DecoderOptions(), decodedInput);
#pragma warning restore xUnit1051
        Assert.Equal(physicalImages, decoded.Frames.Count);
        Assert.Equal(animateRoot, decoded.Metadata.GetPngMetadata().AnimateRootFrame);
        using var input = new MemoryStream(png, false);
        var facts = ImageHeaderAdmission.Read(input, Token);
        Assert.Equal(3, facts.Width);
        Assert.Equal(2, facts.Height);
        Assert.Equal(Math.Min(physicalImages, 2), facts.LegacyFrameMetadataCount);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
        if (physicalImages > 1)
        {
            // This is an adapter capability refusal, not the retired ImageSharp fdAT overskip diagnosis.
            var error = Assert.Throws<NotSupportedException>(() =>
                SceneGlbImporter.Read(Glb(png), "authored-apng", cancellationToken: Token));
            Assert.Contains("frame-aware", error.Message);
        }
        else
        {
            var scene = SceneGlbImporter.Read(Glb(png), "authored-apng", cancellationToken: Token);
            Assert.Equal(png, Assert.Single(scene.Images).CopyContent());
        }
    }

    /// <summary>Malformed controls are still image failures, even when a valid single-frame APNG would be retained.</summary>
    /// <param name="defect">The independently altered APNG declaration, sequence or rectangle.</param>
    [Theory]
    [InlineData("zero-frames")]
    [InlineData("sequence")]
    [InlineData("rectangle")]
    [InlineData("missing-control")]
    public void MalformedApngIsNotMistakenForStaticOrUnsupportedAnimation(string defect)
    {
        var png = AuthoredApng(true, 1);
        // Authored layout: IHDR ends at 33, acTL payload starts at 41, fcTL payload starts at 61.
        // Ancillary CRCs are intentionally ignored by the established identification policy.
        switch (defect)
        {
            case "zero-frames": png.AsSpan(41, 4).Clear(); break;
            case "sequence": BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(61), 4); break;
            case "rectangle": BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(65), 4); break;
            case "missing-control": BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(41), 2); break;
        }

        using var input = new MemoryStream(png, false);
        Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token));
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(Glb(png), "malformed-apng", cancellationToken: Token));
    }

    /// <summary>Optional text follows bounded metadata admission while the embedded static PNG bytes stay exact.</summary>
    [Fact]
    public void EmbeddedPngMetadataRetainsExactBytesAtPixelBudget()
    {
        var png = AuthoredPngWithText();
        var original = png.ToArray();
        using var input = new MemoryStream([9, 8, 7, .. png], false);
        input.Position = 3;
        var admissions = 0;
        var facts = ImageHeaderAdmission.Read(input, Token, admitted =>
        {
            Assert.Equal(new ImageHeaderFacts(3, 2, "PNG", 0, true), admitted);
            admissions++;
        });
        Assert.Equal(new ImageHeaderFacts(3, 2, "PNG", 0, true), facts);
        Assert.Equal(1, admissions);
        Assert.Equal(3, input.Position);
        Assert.True(input.CanRead);
        var scene = SceneGlbImporter.Read(Glb(png), "png", limits: new SceneGlbImportLimits { MaximumImagePixels = 6 },
            cancellationToken: Token);
        Assert.Equal(png, Assert.Single(scene.Images).CopyContent());
        var refused = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(Glb(png), "too-many-pixels",
            limits: new SceneGlbImportLimits { MaximumImagePixels = 5 }, cancellationToken: Token));
        Assert.Contains("pixel limit", refused.Message);
        Assert.Equal(original, png);
    }

    /// <summary>PNG dimensions and ownership charge can refuse before native metadata reads or output publication.</summary>
    [Fact]
    public void EmbeddedPngAdmissionRefusalPrecedesNativeMetadata()
    {
        var png = Append(PngHeader(), "iCCP", [65, 0, 0, 1, 2, 3]);
        using var input = new MemoryStream([9, .. png], false);
        input.Position = 1;
        var expected = new InvalidDataException("authored admission refusal");
        var actual =
            Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token, _ => throw expected));
        Assert.Same(expected, actual);
        Assert.Equal(1, input.Position);
        Assert.True(input.CanRead);
        var refused = Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(Glb(png), "budget",
            limits: new SceneGlbImportLimits { MaximumDecodedBytes = 65536 }, cancellationToken: Token));
        Assert.Contains("decoded-payload limit", refused.Message);
    }

    /// <summary>Malformed compressed ancillary payloads retain the pinned identifier's acceptance or refusal.</summary>
    /// <param name="chunk">The compressed profile or text chunk whose zlib header is invalid.</param>
    [Theory]
    [InlineData("iCCP")]
    [InlineData("zTXt")]
    public void EmbeddedPngMalformedCompressedMetadataRetainsIdentifierDisposition(string chunk)
    {
        // A valid keyword and compression method precede an independently malformed zlib header.
        // Native codecs can report this as a warning, so compare the established admission boundary explicitly.
        var png = Append(PngHeader(), chunk, [65, 0, 0, 1, 2, 3]);
        png = Append(png, "IDAT", DeflatedPixels());
        png = Append(png, "IEND", []);
        var originalFailure = Record.Exception(() => Image.Identify(png));
        using var input = new MemoryStream([7, .. png], false);
        input.Position = 1;
        if (originalFailure is null)
        {
            Assert.Equal(new ImageHeaderFacts(3, 2, "PNG", 0, true), ImageHeaderAdmission.Read(input, Token));
            var scene = SceneGlbImporter.Read(Glb(png), "ancillary-metadata", cancellationToken: Token);
            Assert.Equal(png, Assert.Single(scene.Images).CopyContent());
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token));
            Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(Glb(png), "ancillary-metadata",
                cancellationToken: Token));
        }

        Assert.Equal(1, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Critical CRC errors cannot be hidden behind optional metadata that selects the native identification path.</summary>
    /// <param name="chunk">The corrupted critical chunk.</param>
    [Theory]
    [InlineData("IHDR")]
    [InlineData("IDAT")]
    [InlineData("PLTE")]
    public void EmbeddedPngMetadataDoesNotBypassCriticalCrc(string chunk)
    {
        var png = Append(PngHeader(chunk == "PLTE" ? (byte)3 : (byte)6), "tEXt", "note\0literal"u8.ToArray());
        if (chunk == "PLTE")
        {
            png = Append(png, "PLTE", [17, 33, 65]);
        }

        png = Append(png, "IDAT", DeflatedPixels());
        png = Append(png, "IEND", []);
        CorruptChunkCrc(png, chunk);
        using var input = new MemoryStream(png, false);
        Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token));
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(Glb(png), "crc", cancellationToken: Token));
    }

    /// <summary>Optional metadata cannot conceal a truncated chunk extent.</summary>
    [Fact]
    public void EmbeddedPngTruncatedMetadataRestoresBorrowedCursor()
    {
        var png = Append(PngHeader(), "tEXt", "note\0literal"u8.ToArray());
        using var input = new MemoryStream([7, .. png[..^2]], false);
        input.Position = 1;
        Assert.Throws<InvalidDataException>(() => ImageHeaderAdmission.Read(input, Token));
        Assert.Equal(1, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Read-triggered cancellation wins over format detection and restores the caller's source cursor.</summary>
    [Fact]
    public void EmbeddedImageReadCancellationRetainsTokenAndBorrowedCursor()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        using var input = new SourceReadBoundedTestStream([9, .. AuthoredPngWithText()], maximumRead: 3,
            cancelAfterFirstRead: cancellation);
        input.Position = 1;
        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageHeaderAdmission.Read(input, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(1, input.Position);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Ordinary JPEG dimensions are admitted without entropy decoding; GLB retains its existing PNG conversion.</summary>
    [Fact]
    public void EmbeddedJpegKeepsDimensionsAndConversion()
    {
        using var image = new Image<Rgb24>(7, 3, new Rgb24(17, 33, 65));
        using var output = new MemoryStream();
        image.SaveAsJpeg(output);
        var jpeg = output.ToArray();
        var original = jpeg.ToArray();
        using var input = new SourceReadBoundedTestStream([9, .. jpeg], maximumRead: 3);
        input.Position = 1;
        Assert.Equal(new ImageHeaderFacts(7, 3, "JPEG", 0, true), ImageHeaderAdmission.Read(input, Token));
        Assert.Equal(1, input.Position);
        Assert.False(input.IsDisposed);
        var scene = SceneGlbImporter.Read(Glb(jpeg, "image/jpeg"), "jpeg",
            limits: new SceneGlbImportLimits { MaximumImagePixels = 21 }, cancellationToken: Token);
        using var decoded = Image.Load<Rgba32>(Assert.Single(scene.Images).CopyContent());
        Assert.Equal(7, decoded.Width);
        Assert.Equal(3, decoded.Height);
        Assert.Equal(original, jpeg);
    }

    /// <summary>Uncertified palette placement retains the original full decoder's result or public format-failure category.</summary>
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
        if (originalFailure is null)
        {
            Assert.Null(actualFailure);
            Assert.Equal(expected, actual);
        }
        else
        {
            Assert.IsAssignableFrom<ImageFormatException>(originalFailure);
            Assert.IsType<InvalidDataException>(actualFailure);
        }

        Assert.True(input.CanRead);
    }

    /// <summary>Authors a static PNG with optional text outside the original independent-header subset.</summary>
    private static byte[] AuthoredPngWithText()
    {
        var png = Append(PngHeader(), "tEXt", "note\0literal"u8.ToArray());
        return Append(Append(png, "IDAT", DeflatedPixels()), "IEND", []);
    }

    /// <summary>Authors complete one/multiple-frame APNG layouts without an animation encoder.</summary>
    private static byte[] AuthoredApng(bool animateRoot, int frameCount)
    {
        byte[] declaration = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(declaration, frameCount);
        var png = Append(PngHeader(), "acTL", declaration);
        uint sequence = 0;
        if (animateRoot)
        {
            png = Append(png, "fcTL", Control(sequence++));
        }

        png = Append(png, "IDAT", DeflatedPixels());
        for (var frame = animateRoot ? 1 : 0; frame < frameCount; frame++)
        {
            png = Append(png, "fcTL", Control(sequence++));
            var compressed = DeflatedPixels();
            var data = new byte[compressed.Length + 4];
            BinaryPrimitives.WriteUInt32BigEndian(data, sequence++);
            compressed.CopyTo(data, 4);
            png = Append(png, "fdAT", data);
        }

        return Append(png, "IEND", []);

        static byte[] Control(uint sequenceNumber)
        {
            var control = new byte[26];
            BinaryPrimitives.WriteUInt32BigEndian(control, sequenceNumber);
            BinaryPrimitives.WriteUInt32BigEndian(control.AsSpan(4), 3);
            BinaryPrimitives.WriteUInt32BigEndian(control.AsSpan(8), 2);
            BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(20), 1);
            BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(22), 10);
            return control;
        }
    }

    /// <summary>Compresses literal 3x2 RGBA rows with filter zero; source colors are independently specified.</summary>
    private static byte[] DeflatedPixels()
    {
        byte[] row = [0, 17, 33, 65, 255, 17, 33, 65, 255, 17, 33, 65, 255];
        using var output = new MemoryStream();
        using (var compressed = new ZLibStream(output, CompressionLevel.Fastest, true))
        {
            compressed.Write(row);
            compressed.Write(row);
        }

        return output.ToArray();
    }

    /// <summary>Changes only one critical checksum, leaving exact chunk framing and image declarations intact.</summary>
    private static void CorruptChunkCrc(byte[] png, string type)
    {
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            if (Encoding.ASCII.GetString(png, offset + 4, 4) == type)
            {
                png[offset + 8 + length] ^= 1;
                return;
            }

            offset += 12 + length;
        }

        throw new InvalidDataException("Missing authored chunk: " + type);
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
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320;
            }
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

        if (adobe >= 0 && !lateAdobe)
        {
            Adobe();
        }

        output.Write([255, 219, 0, 67, 0]);
        output.Write(Enumerable.Repeat((byte)1, 64).ToArray());
        output.Write([255, 192, 0, (byte)(8 + 3 * components), 8, 0, 3, 0, 7, (byte)components]);
        for (var component = 0; component < components; component++)
        {
            output.Write([(byte)(component + 1), 17, 0]);
        }

        if (adobe >= 0 && lateAdobe)
        {
            Adobe();
        }

        output.Write([255, 218, 0, 2]);
        return output.ToArray();
    }

    /// <summary>Embeds the original bytes directly in a minimal valid GLB without running an image exporter.</summary>
    private static byte[] Glb(byte[] png, string mimeType = "image/png")
    {
        var json = Encoding.UTF8.GetBytes("{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{}]," +
                                          "\"buffers\":[{\"byteLength\":" + png.Length +
                                          "}],\"bufferViews\":[{\"buffer\":0,\"byteLength\":" +
                                          png.Length +
                                          "}],\"images\":[{\"bufferView\":0,\"mimeType\":\"" + mimeType + "\"}]}");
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
