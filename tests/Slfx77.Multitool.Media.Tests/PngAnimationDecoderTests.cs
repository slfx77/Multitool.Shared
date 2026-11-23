// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks APNG framing and composition using literal unfiltered samples and an independent fixture writer.</summary>
public sealed class PngAnimationDecoderTests
{
    private static readonly string[] RetainedMetadataTypes = ["tEXt", "vpAg", "vpBg"];
    private static readonly int[] AfterImageMetadataIndexes = [2];

    /// <summary>SOURCE, OVER, PREVIOUS and BACKGROUND produce independently owned complete canvases.</summary>
    [Fact]
    public void CompositionAndDisposalRetainEveryFrameAndExactDelays()
    {
        var encoded = Animation(2, 1, 8, true, 7,
            new Patch(2, 1, 0, 0, [255, 0, 0, 255, 0, 0, 255, 255], 1, 0),
            new Patch(1, 1, 0, 0, [0, 255, 0, 128], 7, 60, 2, 1),
            new Patch(1, 1, 1, 0, [255, 255, 0, 255], 13, 100, 1),
            new Patch(1, 1, 0, 0, [255, 255, 255, 255], 0, 65535),
            new Patch(1, 1, 1, 0, [19, 31, 47, 0], 9, 11));
        using var source = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.Read(source, false, TestContext.Current.CancellationToken);

        Assert.True(sequence.HasAnimation);
        Assert.True(sequence.AnimateRootFrame);
        Assert.Equal(7U, sequence.RepeatCount);
        Assert.Equal(5, sequence.Frames.Count);
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 }, sequence.Frames[0].Pixels);
        Assert.Equal(new byte[] { 127, 128, 0, 255, 0, 0, 255, 255 }, sequence.Frames[1].Pixels);
        Assert.Equal(new byte[] { 255, 0, 0, 255, 255, 255, 0, 255 }, sequence.Frames[2].Pixels);
        Assert.Equal(new byte[] { 255, 255, 255, 255, 0, 0, 0, 0 }, sequence.Frames[3].Pixels);
        Assert.Equal(new byte[] { 255, 255, 255, 255, 19, 31, 47, 0 }, sequence.Frames[4].Pixels);
        Assert.Equal((ushort)0, sequence.Frames[0].DelayDenominator);
        Assert.Equal(((ushort)7, (ushort)60, (byte)2, (byte)1),
            (sequence.Frames[1].DelayNumerator, sequence.Frames[1].DelayDenominator,
                sequence.Frames[1].DisposalMethod, sequence.Frames[1].BlendMethod));
        Assert.Equal(((ushort)0, ushort.MaxValue),
            (sequence.Frames[3].DelayNumerator, sequence.Frames[3].DelayDenominator));
        sequence.Frames[0].Pixels[0] = 1;
        Assert.Equal((byte)127, sequence.Frames[1].Pixels[0]);
        Assert.Equal(encoded.Length, source.Position);
    }

    /// <summary>An excluded default image never initializes the animation, and first-frame PREVIOUS clears its region.</summary>
    [Fact]
    public void ExcludedDefaultAndFirstPreviousBeginOnTransparentCanvas()
    {
        var encoded = Animation(2, 1, 8, false, 0,
            new Patch(2, 1, 0, 0, [255, 0, 0, 255, 255, 0, 0, 255]),
            new Patch(1, 1, 0, 0, [0, 255, 0, 128], 1, 5, 2, 1),
            new Patch(1, 1, 1, 0, [0, 0, 255, 255], 2, 5));
        using var source = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.Read(source, false, TestContext.Current.CancellationToken);

        Assert.True(sequence.HasAnimation);
        Assert.False(sequence.AnimateRootFrame);
        Assert.Equal(0U, sequence.RepeatCount);
        Assert.Equal(3, sequence.Frames.Count);
        Assert.Equal(new byte[] { 255, 0, 0, 255, 255, 0, 0, 255 }, sequence.Frames[0].Pixels);
        Assert.Equal(new byte[] { 0, 255, 0, 128, 0, 0, 0, 0 }, sequence.Frames[1].Pixels);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 0, 255, 255 }, sequence.Frames[2].Pixels);
        Assert.Equal((byte)2, sequence.Frames[1].DisposalMethod);
    }

    /// <summary>The default image keeps hidden RGB even when its first-frame control specifies OVER.</summary>
    [Fact]
    public void FirstOverFramePreservesHiddenColorForAlphaOnlyEdits()
    {
        var encoded = Animation(1, 1, 8, true, 1,
            new Patch(1, 1, 0, 0, [17, 33, 65, 0], Blend: 1));
        using var source = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 17, 33, 65, 0 }, sequence.Frames[0].Pixels);
        Assert.Equal((byte)1, sequence.Frames[0].BlendMethod);
    }

    /// <summary>RGBA16 words stay exact, while the RGBA8 path quantizes both patches before blending.</summary>
    [Fact]
    public void SixteenBitSamplesAndEightBitCompositionUseDistinctQuantizationBoundaries()
    {
        var encoded = Animation(1, 1, 16, true, 1,
            new Patch(1, 1, 0, 0, NetworkWords(0x1234, 0x5678, 0x9abc, 0x8000)),
            new Patch(1, 1, 0, 0, NetworkWords(0xff00, 0x0100, 0x8001, 0x8000), Blend: 1));
        using var source = new MemoryStream(encoded, false);
        var wide = PngAnimationDecoder.Read(source, false, TestContext.Current.CancellationToken);
        source.Position = 0;
        var narrow = PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken);

        Assert.Equal(16, wide.BitsPerSample);
        Assert.Equal(new ushort[] { 0x1234, 0x5678, 0x9abc, 0x8000 }, LittleWords(wide.Frames[0].Pixels));
        Assert.Equal(new ushort[] { 45074, 7549, 35050, 49152 }, LittleWords(wide.Frames[1].Pixels));
        Assert.Equal(8, narrow.BitsPerSample);
        Assert.Equal(new byte[] { 18, 86, 154, 128 }, narrow.Frames[0].Pixels);
        Assert.Equal(new byte[] { 176, 29, 137, 192 }, narrow.Frames[1].Pixels);
    }

    /// <summary>Metadata retains exact bytes and IDAT-side ordering; a borrowed prefixed source is consumed only through IEND.</summary>
    [Fact]
    public void StaticMetadataAndSourceRangeArePreservedWithoutTailReads()
    {
        var chunks = new List<(string Type, byte[] Data)>
        {
            ("IHDR", Header(1, 1, 8)),
            ("tEXt", "Comment\0authored text"u8.ToArray()),
            ("vpAg", new byte[] { 3, 5, 7 }),
            ("IDAT", CompressRows(new Patch(1, 1, 0, 0, [13, 29, 61, 0]), 8)),
            ("vpBg", new byte[] { 11, 17, 23 }),
            ("IEND", [])
        };
        var encoded = Pack(chunks);
        var combined = new byte[7 + encoded.Length + 19];
        encoded.CopyTo(combined, 7);
        using var source = new GuardedStream(combined, 7 + encoded.Length) { Position = 7 };
        var sequence = PngAnimationDecoder.Read(source, false, TestContext.Current.CancellationToken);

        Assert.False(sequence.HasAnimation);
        Assert.Single(sequence.Frames);
        Assert.Equal(new byte[] { 13, 29, 61, 0 }, sequence.Frames[0].Pixels);
        Assert.Equal(7 + encoded.Length, source.Position);
        Assert.True(source.CanRead);
        Assert.Equal(RetainedMetadataTypes, sequence.Metadata.Select(chunk => chunk.Type));
        Assert.Equal(chunks[1].Data, sequence.Metadata[0].Data);
        Assert.Equal(chunks[2].Data, sequence.Metadata[1].Data);
        Assert.Equal(chunks[4].Data, sequence.Metadata[2].Data);
        Assert.Equal(AfterImageMetadataIndexes, sequence.MetadataAfterImageData.Order());
        Array.Clear(combined);
        Assert.Equal("Comment\0authored text"u8.ToArray(), sequence.Metadata[0].Data);
    }

    /// <summary>The existing static decoder still expands palette transparency and preserves color under zero alpha.</summary>
    [Fact]
    public void PaletteFramesRetainTransparentColorsAndOriginalMetadata()
    {
        var header = Header(2, 1, 1);
        header[9] = 3;
        byte[] palette = [17, 33, 65, 101, 151, 201];
        byte[] transparency = [0, 127];
        var encoded = Pack([
            ("IHDR", header), ("PLTE", palette), ("tRNS", transparency),
            ("IDAT", CompressBytes([0, 0x40])), ("IEND", [])
        ]);
        using var source = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 17, 33, 65, 0, 101, 151, 201, 127 }, sequence.Frames[0].Pixels);
        Assert.Equal((byte)3, sequence.SourceColorType);
        Assert.Equal((byte)1, sequence.SourceBitDepth);
        Assert.Equal(palette, sequence.Metadata[0].Data);
        Assert.Equal(transparency, sequence.Metadata[1].Data);
    }

    /// <summary>Compressed text is validated using streaming decompression while its exact encoded metadata remains owned.</summary>
    [Fact]
    public void CompressedTextRetainsItsOriginalPayload()
    {
        var compressed = CompressBytes("original text"u8.ToArray());
        var text = new byte[] { (byte)'K', 0, 0 }.Concat(compressed).ToArray();
        var international = new byte[] { (byte)'I', 0, 1, 0, 0, 0 }.Concat(compressed).ToArray();
        var encoded = Pack([
            ("IHDR", Header(1, 1, 8)), ("zTXt", text), ("iTXt", international),
            ("IDAT", CompressRows(new Patch(1, 1, 0, 0, [1, 2, 3, 4]), 8)), ("IEND", [])
        ]);
        using var source = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken);
        Assert.Equal(text, sequence.Metadata[0].Data);
        Assert.Equal(international, sequence.Metadata[1].Data);
    }

    /// <summary>Chunk integrity, sequencing, geometry and declared counts fail before any frame is exposed.</summary>
    /// <param name="fault">The independent container defect to introduce.</param>
    [Theory]
    [InlineData("crc")]
    [InlineData("sequence")]
    [InlineData("bounds")]
    [InlineData("count")]
    [InlineData("truncated")]
    [InlineData("critical")]
    [InlineData("interrupted-idat")]
    [InlineData("compressed-metadata")]
    [InlineData("metadata-checksum")]
    public void InvalidContainersRetainImageFormatFailures(string fault)
    {
        var chunks = AnimationChunks(1, 1, 8, true, 1,
            [new Patch(1, 1, 0, 0, [1, 2, 3, 255]), new Patch(1, 1, 0, 0, [4, 5, 6, 255])]);
        switch (fault)
        {
            case "sequence":
                BinaryPrimitives.WriteUInt32BigEndian(chunks.Single(chunk => chunk.Type == "fdAT").Data, 99);
                break;
            case "bounds":
                BinaryPrimitives.WriteUInt32BigEndian(chunks.Last(chunk => chunk.Type == "fcTL").Data.AsSpan(12), 1);
                break;
            case "count":
                BinaryPrimitives.WriteUInt32BigEndian(chunks.Single(chunk => chunk.Type == "acTL").Data, 3);
                break;
            case "critical":
                chunks.Insert(1, ("ABCD", []));
                break;
            case "interrupted-idat":
                var index = chunks.FindIndex(chunk => chunk.Type == "IDAT");
                chunks.Insert(index + 1, ("tEXt", "Key\0value"u8.ToArray()));
                chunks.Insert(index + 2, ("IDAT", []));
                break;
            case "compressed-metadata":
                chunks.Insert(1, ("zTXt", new byte[] { (byte)'K', 0, 0, 1, 2, 3, 4 }));
                break;
            case "metadata-checksum":
                var text = new byte[] { (byte)'K', 0, 0 }.Concat(CompressBytes("text"u8.ToArray())).ToArray();
                text[^1] ^= 1;
                chunks.Insert(1, ("zTXt", text));
                break;
        }

        var encoded = Pack(chunks);
        if (fault == "crc")
        {
            encoded[^1] ^= 1;
        }

        if (fault == "truncated")
        {
            encoded = encoded[..^1];
        }

        using var source = new MemoryStream(encoded, false);
        Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.Read(source, false, TestContext.Current.CancellationToken));
        Assert.True(source.CanRead);
    }

    /// <summary>Cancellation before or during container reads preserves the borrowed source and its original exception.</summary>
    [Fact]
    public void CancellationAndCallerFailuresAreNotReclassifiedAsCorruptPixels()
    {
        var encoded = Animation(1, 1, 8, true, 1, new Patch(1, 1, 0, 0, [1, 2, 3, 4]));
        using var source = new GuardedStream(encoded, encoded.Length);
        Assert.ThrowsAny<OperationCanceledException>(() =>
            PngAnimationDecoder.Read(source, true, new CancellationToken(true)));
        Assert.Equal(0, source.Position);
        Assert.Equal(0, source.ReadCalls);

        using var cancellation = new CancellationTokenSource();
        source.AfterRead = () => cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => PngAnimationDecoder.Read(source, true, cancellation.Token));
        Assert.True(source.CanRead);
        source.Position = 0;
        source.AfterRead = null;
        var failure = new InvalidDataException("Original borrowed source failure.");
        source.Failure = failure;
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken)));
    }

    /// <summary>Opaque RGB source patches can create transparent animation canvases after background disposal.</summary>
    /// <returns>Completion after independent readback verifies alpha introduced only by animation composition.</returns>
    [Fact]
    public async Task RgbBackgroundDisposalRetainsTransparentCanvasInNormalizedOutput()
    {
        var chunks = AnimationChunks(2, 1, 8, true, 1,
        [
            new Patch(2, 1, 0, 0, [255, 0, 0, 255, 0, 0, 255, 255], Disposal: 1),
            new Patch(1, 1, 0, 0, [0, 255, 0, 255])
        ]);
        chunks[0].Data[9] = 2;
        var firstData = chunks.FindIndex(chunk => chunk.Type == "IDAT");
        chunks[firstData] = ("IDAT", CompressBytes([0, 255, 0, 0, 0, 0, 255]));
        var laterData = chunks.FindIndex(chunk => chunk.Type == "fdAT");
        chunks[laterData] = ("fdAT", [.. chunks[laterData].Data.AsSpan(0, 4), .. CompressBytes([0, 0, 255, 0])]);
        using var source = new MemoryStream(Pack(chunks), false);
        using var output = new MemoryStream();

        await PngExporter.NormalizeAsync(source, output, TestContext.Current.CancellationToken);

        var png = output.ToArray();
        Assert.Equal((byte)6, png[25]);
        using var decoded = Image.Load<Rgba32>(png);
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(new Rgba32(255, 0, 0, 255), decoded.Frames[0][0, 0]);
        Assert.Equal(new Rgba32(0, 255, 0, 255), decoded.Frames[1][0, 0]);
        Assert.Equal(new Rgba32(0, 0, 0, 0), decoded.Frames[1][1, 0]);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>A valid container whose complete canvases exceed the aggregate allowance fails before any raster decode.</summary>
    [Fact]
    public void AggregateCanvasLimitRejectsCompleteImageBeforeRasterAllocation()
    {
        var chunks = AnimationChunks(1, 1, 8, true, 1,
            [new Patch(1, 1, 0, 0, [1, 2, 3, 4]), new Patch(1, 1, 0, 0, [5, 6, 7, 8])]);
        BinaryPrimitives.WriteInt32BigEndian(chunks[0].Data, 16000);
        BinaryPrimitives.WriteInt32BigEndian(chunks[0].Data.AsSpan(4), 16000);
        var firstControl = chunks.First(chunk => chunk.Type == "fcTL").Data;
        BinaryPrimitives.WriteInt32BigEndian(firstControl.AsSpan(4), 16000);
        BinaryPrimitives.WriteInt32BigEndian(firstControl.AsSpan(8), 16000);
        using var source = new MemoryStream(Pack(chunks), false);

        var error = Assert.Throws<NotSupportedException>(() =>
            PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken));

        Assert.Contains("aggregate decoded-pixel", error.Message, StringComparison.Ordinal);
        Assert.True(source.CanRead);
    }

    /// <summary>An oversized retained chunk is refused from its header without reading or allocating the claimed payload.</summary>
    [Fact]
    public void MetadataBudgetRejectsOversizedChunkBeforePayloadRead()
    {
        using var prefix = new MemoryStream();
        prefix.Write(Pack([("IHDR", Header(1, 1, 8))]));
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, PngColorProfile.MaximumProfileBytes + 1);
        prefix.Write(length);
        prefix.Write("tEXt"u8);
        var bytes = prefix.ToArray();
        using var source = new ImageFrameReadCountStream(bytes, PngColorProfile.MaximumProfileBytes + 16);

        Assert.Throws<NotSupportedException>(() =>
            PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken));

        Assert.Equal(bytes.Length, source.BytesRead);
        Assert.True(source.CanRead);
    }

    /// <summary>Small compressed metadata cannot bypass the aggregate expanded-content allowance.</summary>
    [Fact]
    public void ExpandedMetadataBudgetRejectsCompressedOversize()
    {
        using var compressed = new MemoryStream();
        using (var compressor = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            var block = new byte[65536];
            for (var index = 0; index <= PngColorProfile.MaximumProfileBytes / block.Length; index++)
            {
                compressor.Write(block);
            }
        }

        byte[] metadata = [.. "Bounded text\0\0"u8, .. compressed.ToArray()];
        using var source = new MemoryStream(Pack([("IHDR", Header(1, 1, 8)), ("zTXt", metadata)]), false);

        var error = Assert.Throws<NotSupportedException>(() =>
            PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken));

        Assert.Contains("Expanded PNG metadata", error.Message, StringComparison.Ordinal);
        Assert.True(source.CanRead);
    }

    [Fact]
    public void SamplesOnlyRetainsCompleteIccWithUnfinishedCompression()
    {
        var encoded = IccPng(UnfinishedIccCompression(CompatibilityIccProfile()), out var metadata);
        var original = (byte[])encoded.Clone();
        using var source = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.ReadFrames(source, null, false, TestContext.Current.CancellationToken);
        Assert.Equal(metadata, Assert.Single(sequence.Metadata, item => item.Type == "iCCP").Data);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, Assert.Single(sequence.Frames).Pixels);
        using var legacy = Image.Load<Rgba32>(encoded);
        Assert.Equal(new Rgba32(1, 2, 3, 4), legacy[0, 0]);
        Assert.Equal(original, encoded);
        Assert.True(source.CanRead);
        using var strict = new MemoryStream(encoded, false);
        Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.Read(strict, true, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("incomplete-profile")]
    [InlineData("bad-signature")]
    [InlineData("bad-declared-length")]
    [InlineData("bad-zlib-header")]
    [InlineData("bad-checksum")]
    [InlineData("bad-deflate")]
    public void SamplesOnlyIccCompatibilityStillRejectsDamage(string fault)
    {
        var profile = CompatibilityIccProfile();
        if (fault == "incomplete-profile")
        {
            profile = profile[..^1];
        }

        if (fault == "bad-signature")
        {
            profile[36] ^= 1;
        }

        if (fault == "bad-declared-length")
        {
            BinaryPrimitives.WriteUInt32BigEndian(profile, 128);
        }

        var compressed = UnfinishedIccCompression(profile);
        if (fault == "bad-zlib-header")
        {
            compressed[0] = 0;
        }

        if (fault == "bad-checksum")
        {
            compressed = CompressBytes(profile);
            compressed[^1] ^= 1;
        }

        if (fault == "bad-deflate")
        {
            compressed = [0x78, 0x01, 0x07, 0, 0, 0, 0];
        }

        var encoded = IccPng(compressed, out _);
        using var source = new MemoryStream(encoded, false);
        Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.ReadFrames(source, null, false, TestContext.Current.CancellationToken));
        Assert.True(source.CanRead);
    }

    [Fact]
    public void SamplesOnlyIccCompatibilityRetainsTheExpandedMetadataLimit()
    {
        using var compressed = new MemoryStream();
        using (var compressor = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            var block = new byte[65536];
            BinaryPrimitives.WriteUInt32BigEndian(block, PngColorProfile.MaximumProfileBytes + 65536u);
            "acsp"u8.CopyTo(block.AsSpan(36));
            for (var index = 0; index <= PngColorProfile.MaximumProfileBytes / block.Length; index++)
            {
                compressor.Write(block);
            }
        }

        // Missing trailer must not turn oversized complete-looking profile bytes into an admitted profile.
        var encoded = IccPng(compressed.ToArray()[..^4], out _);
        using var source = new MemoryStream(encoded, false);
        var error = Assert.Throws<NotSupportedException>(() =>
            PngAnimationDecoder.ReadFrames(source, null, false, TestContext.Current.CancellationToken));
        Assert.Contains("Expanded PNG metadata", error.Message, StringComparison.Ordinal);
        Assert.True(source.CanRead);
    }

    [Fact]
    public void RootPixelEditKeepsStrictIccMetadataAdmission()
    {
        var encoded = IccPng(UnfinishedIccCompression(CompatibilityIccProfile()), out _);
        var original = (byte[])encoded.Clone();
        var called = false;
        Assert.Throws<InvalidDataException>(() =>
            PngExporter.TransformRootRgba8(encoded, (_, _, _) => called = true));
        Assert.False(called);
        Assert.Throws<InvalidDataException>(() =>
            PngExporter.TransformRootRgba8(encoded, (_, _, pixels) => pixels.Span[0] = 19));
        Assert.Equal(original, encoded);
    }

    [Fact]
    [Trait("Category", "Original")]
    public void OriginalThps3PngRetainsLegacyPixelsAndBorrowedBytes()
    {
        const string relative =
            "NeversoftMultitool/Sample/Builds/Tony Hawk's Pro Skater 3 (2001-10-25, PS2 - Final)/SKATE3/Intermediate/Textures/A-23.png";
        string? path = null;
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (!File.Exists(candidate))
            {
                continue;
            }

            path = candidate;
            break;
        }

        Assert.SkipWhen(path is null, "Original THPS3 A-23.png is not available.");
        var encoded = File.ReadAllBytes(path!);
        Assert.Equal("0b4e0b6fdce331824d78dabacb3893d51aab3858d109689c99545d1440cbe011",
            Convert.ToHexStringLower(SHA256.HashData(encoded)));
        var original = (byte[])encoded.Clone();
        using var legacy = Image.Load<Rgba32>(encoded);
        var expected = new byte[legacy.Width * legacy.Height * 4];
        legacy.CopyPixelDataTo(expected);
        using var source = new MemoryStream([0xCC, .. encoded], false);
        source.Position = 1;
        var image = ImageFrameDecoder.DecodeFirstFrame(source, "PNG", true, false,
            TestContext.Current.CancellationToken);
        Assert.Equal((legacy.Width, legacy.Height), (image.Width, image.Height));
        Assert.Equal(expected, image.Pixels.ToArray());
        Assert.Equal(1, source.Position);
        Assert.True(source.CanRead);
        Assert.Equal(original, source.ToArray().AsSpan(1).ToArray());
        Assert.Equal(original, File.ReadAllBytes(path!));
    }

    // A non-final stored DEFLATE block contains all profile bytes, but deliberately lacks the next
    // block and Adler trailer. This pins the observed historical EOF compatibility independently.
    private static byte[] UnfinishedIccCompression(byte[] profile)
    {
        var result = new byte[7 + profile.Length];
        result[0] = 0x78;
        result[1] = 0x01;
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(3), checked((ushort)profile.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(5), unchecked((ushort)~profile.Length));
        profile.CopyTo(result, 7);
        return result;
    }

    private static byte[] IccPng(byte[] compressed, out byte[] metadata)
    {
        metadata = [.. "Authored ICC\0\0"u8, .. compressed];
        return Pack([
            ("IHDR", Header(1, 1, 8)), ("iCCP", metadata),
            ("IDAT", CompressRows(new Patch(1, 1, 0, 0, [1, 2, 3, 4]), 8)), ("IEND", [])
        ]);
    }

    private static byte[] CompatibilityIccProfile()
    {
        var white = new byte[20];
        "XYZ "u8.CopyTo(white);
        BinaryPrimitives.WriteUInt32BigEndian(white.AsSpan(8), 0x0000F6D6);
        BinaryPrimitives.WriteUInt32BigEndian(white.AsSpan(12), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(white.AsSpan(16), 0x0000D32D);
        var curve = new byte[16];
        "curv"u8.CopyTo(curve);
        BinaryPrimitives.WriteUInt32BigEndian(curve.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16BigEndian(curve.AsSpan(12), 256);
        var text = "Authored linear gray\0"u8.ToArray();
        var description = new byte[12 + text.Length + 78];
        "desc"u8.CopyTo(description);
        BinaryPrimitives.WriteUInt32BigEndian(description.AsSpan(8), (uint)text.Length);
        text.CopyTo(description, 12);
        (string Name, byte[] Data)[] tags =
        [
            ("desc", description),
            ("cprt", [.. "text\0\0\0\0Authored test data\0"u8]), ("wtpt", white), ("kTRC", curve)
        ];
        var profile = new byte[132 + tags.Length * 12 + tags.Sum(tag => (tag.Data.Length + 3) & ~3)];
        BinaryPrimitives.WriteUInt32BigEndian(profile, (uint)profile.Length);
        BinaryPrimitives.WriteUInt32BigEndian(profile.AsSpan(8), 0x02100000);
        "mntrGRAYXYZ "u8.CopyTo(profile.AsSpan(12));
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(24), 2026);
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(28), 1);
        "acsp"u8.CopyTo(profile.AsSpan(36));
        white.AsSpan(8, 12).CopyTo(profile.AsSpan(68));
        BinaryPrimitives.WriteUInt32BigEndian(profile.AsSpan(128), (uint)tags.Length);
        var offset = 132 + tags.Length * 12;
        for (var index = 0; index < tags.Length; index++)
        {
            var entry = profile.AsSpan(132 + index * 12, 12);
            Encoding.ASCII.GetBytes(tags[index].Name).CopyTo(entry);
            BinaryPrimitives.WriteUInt32BigEndian(entry[4..], (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(entry[8..], (uint)tags[index].Data.Length);
            tags[index].Data.CopyTo(profile, offset);
            offset += (tags[index].Data.Length + 3) & ~3;
        }

        return profile;
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(6, false)]
    [InlineData(6, true)]
    public void InlineAlphaIgnoresRedundantTrnsOnlyForRawSamples(int colorType, bool skipMetadata)
    {
        var encoded = InlineAlphaPng(colorType);
        var original = (byte[])encoded.Clone();
        using var legacy = Image.Load<Rgba32>(encoded);
        var expected = new byte[legacy.Width * legacy.Height * 4];
        legacy.CopyPixelDataTo(expected);
        byte[] literal = colorType == 4
            ? [17, 17, 17, 0, 39, 39, 39, 127, 63, 63, 63, 255]
            : [17, 33, 65, 0, 101, 151, 201, 127, 7, 9, 11, 255];
        Assert.Equal(literal, expected);
        using var source = new MemoryStream([0xCC, .. encoded], false);
        source.Position = 1;
        var header = ImageFrameDecoder.IdentifyHeader(source, TestContext.Current.CancellationToken);
        Assert.Equal(("PNG", 3, 1, colorType == 4 ? 16 : 32, ImageHeaderTransparency.AlphaChannel),
            (header.Format, header.Width, header.Height, header.BitsPerPixel, header.Transparency));
        Assert.Equal(1, source.Position);
        var image = ImageFrameDecoder.DecodeFirstFrame(source, "PNG", true, skipMetadata,
            TestContext.Current.CancellationToken);
        Assert.Equal(literal, image.Pixels.ToArray());
        Assert.Equal(1, source.Position);
        Assert.True(source.CanRead);
        Assert.Equal(original, source.ToArray().AsSpan(1).ToArray());
        using var raw = new MemoryStream(encoded, false);
        var sequence = PngAnimationDecoder.ReadFrames(raw, null, skipMetadata, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(sequence.Metadata, item => item.Type == "tRNS");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void InlineAlphaTrnsStillRejectsNormalizationAndRootRepublishing(int colorType)
    {
        var encoded = InlineAlphaPng(colorType);
        using var source = new MemoryStream(encoded, false);
        Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.Read(source, true, TestContext.Current.CancellationToken));
        var called = false;
        Assert.Throws<InvalidDataException>(() =>
            PngExporter.TransformRootRgba8(encoded, (_, _, _) => called = true));
        Assert.False(called);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("after-data")]
    [InlineData("crc")]
    [InlineData("oversized")]
    public void InlineAlphaTrnsCompatibilityKeepsFramingAndOrderChecks(string fault)
    {
        using var source = new MemoryStream(InlineAlphaPng(6, fault), false);
        Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.ReadFrames(source, null, false, TestContext.Current.CancellationToken));
        Assert.True(source.CanRead);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("crc")]
    [InlineData("oversized")]
    [InlineData("truncated")]
    public void InlineAlphaHeaderCompatibilityKeepsFramingChecks(string fault)
    {
        var encoded = InlineAlphaPng(6, fault);
        if (fault == "truncated")
        {
            encoded = encoded[..42]; // tRNS data without its CRC.
        }

        using var source = new MemoryStream([0xCC, .. encoded], false);
        source.Position = 1;
        Assert.Throws<InvalidDataException>(() =>
            ImageFrameDecoder.IdentifyHeader(source, TestContext.Current.CancellationToken));
        Assert.Equal(1, source.Position);
        Assert.True(source.CanRead);
        Assert.Equal(encoded, source.ToArray().AsSpan(1).ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void NonInlineAlphaTypesStillRejectMalformedTrns(int colorType)
    {
        using var source = new MemoryStream(InlineAlphaPng(colorType), false);
        Assert.Throws<InvalidDataException>(() =>
            PngAnimationDecoder.ReadFrames(source, null, false, TestContext.Current.CancellationToken));
        source.Position = 0;
        Assert.Throws<InvalidDataException>(() =>
            ImageFrameDecoder.IdentifyHeader(source, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void IgnoredInlineAlphaTrnsStillConsumesTheAggregateMetadataAllowance()
    {
        using var source = new MemoryStream(Pack([
            ("IHDR", Header(1, 1, 8)),
            ("vpAg", new byte[PngColorProfile.MaximumProfileBytes - 25]),
            ("tRNS", [0]), ("vpBg", [1])
        ]), false);
        Assert.Throws<NotSupportedException>(() =>
            PngAnimationDecoder.ReadFrames(source, null, false, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Original")]
    public void OriginalThps3InlineAlphaTrnsRetainsPixelsAndBorrowedBytes()
    {
        const string relative =
            "NeversoftMultitool/Sample/Builds/Tony Hawk's Pro Skater 3 (2001-10-25, PS2 - Final)/SKATE3/Textures/skater_m/CS_NN_Scar_arm03.png";
        string? path = null;
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (!File.Exists(candidate))
            {
                continue;
            }

            path = candidate;
            break;
        }

        Assert.SkipWhen(path is null, "Original THPS3 inline-alpha PNG is not available.");
        var encoded = File.ReadAllBytes(path!);
        Assert.Equal("0a445e760dbba42967c9796986f1323f684c06dc51ffee0603bc670addc1e482",
            Convert.ToHexStringLower(SHA256.HashData(encoded)));
        using var legacy = Image.Load<Rgba32>(encoded);
        var expected = new byte[legacy.Width * legacy.Height * 4];
        legacy.CopyPixelDataTo(expected);
        using var source = new MemoryStream([0xCC, .. encoded], false);
        source.Position = 1;
        var header = ImageFrameDecoder.IdentifyHeader(source, TestContext.Current.CancellationToken);
        Assert.Equal(("PNG", 32, 32, 32, ImageHeaderTransparency.AlphaChannel),
            (header.Format, header.Width, header.Height, header.BitsPerPixel, header.Transparency));
        Assert.Equal(1, source.Position);
        var image = ImageFrameDecoder.DecodeFirstFrame(source, "PNG", true, false,
            TestContext.Current.CancellationToken);
        Assert.Equal((32, 32), (image.Width, image.Height));
        Assert.Equal(expected, image.Pixels.ToArray());
        Assert.Equal(1, source.Position);
        Assert.True(source.CanRead);
        Assert.Equal(encoded, source.ToArray().AsSpan(1).ToArray());
        Assert.Equal(encoded, File.ReadAllBytes(path!));
    }

    private static byte[] InlineAlphaPng(int colorType, string? fault = null)
    {
        var header = Header(3, 1, 8);
        header[9] = checked((byte)colorType);
        byte[] pixels = colorType switch
        {
            0 => [17, 39, 63], 2 => [17, 33, 65, 101, 151, 201, 7, 9, 11], 3 => [0, 0, 0],
            4 => [17, 0, 39, 127, 63, 255], _ => [17, 33, 65, 0, 101, 151, 201, 127, 7, 9, 11, 255]
        };
        byte[] transparency = fault == "oversized" ? new byte[257] : colorType == 3 ? [0, 127] : [0];
        List<(string Type, byte[] Data)> chunks = [("IHDR", header)];
        if (colorType == 3)
        {
            chunks.Add(("PLTE", [17, 33, 65]));
        }

        if (fault != "after-data")
        {
            chunks.Add(("tRNS", transparency));
        }

        if (fault == "duplicate")
        {
            chunks.Add(("tRNS", transparency));
        }

        chunks.Add(("IDAT", CompressBytes([0, .. pixels])));
        if (fault == "after-data")
        {
            chunks.Add(("tRNS", transparency));
        }

        chunks.Add(("IEND", []));
        var encoded = Pack(chunks);
        if (fault == "crc")
        {
            encoded[42] ^= 1; // First tRNS CRC after signature and IHDR.
        }

        return encoded;
    }

    /// <summary>Serializes a literal APNG fixture without using production PNG framing or an image encoder.</summary>
    private static byte[] Animation(int width, int height, byte depth, bool animateRoot, uint repeat,
        params Patch[] patches)
    {
        return Pack(AnimationChunks(width, height, depth, animateRoot, repeat, patches));
    }

    /// <summary>Builds separately mutable fixture chunks for malformed-container cases.</summary>
    private static List<(string Type, byte[] Data)> AnimationChunks(int width, int height, byte depth,
        bool animateRoot, uint repeat, Patch[] patches)
    {
        var animation = new byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(animation, checked((uint)(patches.Length - (animateRoot ? 0 : 1))));
        BinaryPrimitives.WriteUInt32BigEndian(animation.AsSpan(4), repeat);
        var chunks = new List<(string Type, byte[] Data)>
            { ("IHDR", Header(width, height, depth)), ("acTL", animation) };
        uint sequence = 0;
        for (var index = 0; index < patches.Length; index++)
        {
            var patch = patches[index];
            if (index > 0 || animateRoot)
            {
                var control = new byte[26];
                BinaryPrimitives.WriteUInt32BigEndian(control, sequence++);
                BinaryPrimitives.WriteInt32BigEndian(control.AsSpan(4), patch.Width);
                BinaryPrimitives.WriteInt32BigEndian(control.AsSpan(8), patch.Height);
                BinaryPrimitives.WriteInt32BigEndian(control.AsSpan(12), patch.X);
                BinaryPrimitives.WriteInt32BigEndian(control.AsSpan(16), patch.Y);
                BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(20), patch.Numerator);
                BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(22), patch.Denominator);
                control[24] = patch.Disposal;
                control[25] = patch.Blend;
                chunks.Add(("fcTL", control));
            }

            var compressed = CompressRows(patch, depth);
            if (index == 0)
            {
                chunks.Add(("IDAT", compressed));
            }
            else
            {
                var data = new byte[compressed.Length + 4];
                BinaryPrimitives.WriteUInt32BigEndian(data, sequence++);
                compressed.CopyTo(data, 4);
                chunks.Add(("fdAT", data));
            }
        }

        chunks.Add(("IEND", []));
        return chunks;
    }

    /// <summary>Creates a literal RGBA PNG header with no dependency on the production encoder.</summary>
    private static byte[] Header(int width, int height, byte depth)
    {
        var data = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(data, width);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4), height);
        data[8] = depth;
        data[9] = 6;
        return data;
    }

    /// <summary>Compresses filter-zero literal rows; no shared PNG filter implementation is involved.</summary>
    private static byte[] CompressRows(Patch patch, byte depth)
    {
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.NoCompression, true))
        {
            var rowBytes = patch.Width * (depth == 16 ? 8 : 4);
            for (var row = 0; row < patch.Height; row++)
            {
                compressor.WriteByte(0);
                compressor.Write(patch.Pixels.AsSpan(row * rowBytes, rowBytes));
            }
        }

        return output.ToArray();
    }

    /// <summary>Compresses literal metadata or packed palette rows without invoking an image codec.</summary>
    private static byte[] CompressBytes(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.NoCompression, true))
        {
            compressor.Write(bytes);
        }

        return output.ToArray();
    }

    /// <summary>Writes fixture CRCs by the bit recurrence instead of the production lookup table.</summary>
    private static byte[] Pack(List<(string Type, byte[] Data)> chunks)
    {
        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Span<byte> number = stackalloc byte[4];
        foreach (var (type, data) in chunks)
        {
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            output.Write(number);
            var name = Encoding.ASCII.GetBytes(type);
            output.Write(name);
            output.Write(data);
            var crc = uint.MaxValue;
            foreach (var value in name.Concat(data))
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320U);
                }
            }

            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
            output.Write(number);
        }

        return output.ToArray();
    }

    /// <summary>Converts authored ushort samples to the network-order fixture bytes.</summary>
    private static byte[] NetworkWords(params ushort[] words)
    {
        var bytes = new byte[words.Length * 2];
        for (var index = 0; index < words.Length; index++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(index * 2), words[index]);
        }

        return bytes;
    }

    /// <summary>Reads returned little-endian samples independently of production compositing.</summary>
    private static ushort[] LittleWords(byte[] bytes)
    {
        var words = new ushort[bytes.Length / 2];
        for (var index = 0; index < words.Length; index++)
        {
            words[index] = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(index * 2));
        }

        return words;
    }

    /// <summary>Describes literal frame samples and authored APNG controls.</summary>
    private sealed record Patch(
        int Width,
        int Height,
        int X,
        int Y,
        byte[] Pixels,
        ushort Numerator = 1,
        ushort Denominator = 100,
        byte Disposal = 0,
        byte Blend = 0);

    /// <summary>Rejects original-stream tail reads and exposes controlled cancellation or caller I/O failures.</summary>
    // Both references borrow the same array; direct reads keep this fault-injection seam independent of base virtual dispatch.
#pragma warning disable CS9107
    private sealed class GuardedStream(byte[] bytes, long end) : MemoryStream(bytes, false)
#pragma warning restore CS9107
    {
        internal int ReadCalls { get; private set; }
        internal Action? AfterRead { get; set; }
        internal Exception? Failure { get; set; }

        /// <summary>
        ///     Rejects an injected failure or a request crossing IEND before counting a read, then copies borrowed bytes and
        ///     advances the cursor.
        /// </summary>
        /// <param name="buffer">Caller-owned output whose full requested extent must fit the configured boundary.</param>
        /// <returns>The copied byte count; the post-read hook runs after consumption and may cancel or throw.</returns>
        /// <remarks>Configured failures propagate as the original exception, and hook failures do not roll the cursor back.</remarks>
        public override int Read(Span<byte> buffer)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            if (Position + buffer.Length > end)
            {
                throw new IOException("Read beyond the PNG IEND boundary.");
            }

            ReadCalls++;
            var read = Math.Min(buffer.Length, bytes.Length - checked((int)Position));
            bytes.AsSpan(checked((int)Position), read).CopyTo(buffer);
            Position += read;
            AfterRead?.Invoke();
            return read;
        }

        /// <summary>Routes the array segment through the same IEND boundary guard and post-read hook as span reads.</summary>
        /// <param name="buffer">The caller-owned destination array.</param>
        /// <param name="offset">The first destination byte to fill.</param>
        /// <param name="count">The requested extent, checked before any bytes are copied.</param>
        /// <returns>The copied byte count; invalid segments and guarded-read failures propagate.</returns>
        public override int Read(byte[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }
    }
}
