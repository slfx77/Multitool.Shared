// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks measured straight-alpha facts, root-frame semantics and cancellation without mutating borrowed pixels.</summary>
public sealed class ImageAlphaAnalyzerTests
{
    /// <summary>Opaque, cutout and fractional alpha produce distinct facts for both encoded and already decoded input.</summary>
    /// <param name="alpha">The authored alpha of the second pixel.</param>
    /// <param name="any">Whether the alpha represents nonopaque pixels.</param>
    /// <param name="soft">Whether the alpha requires fractional blending.</param>
    [Theory]
    [InlineData(255, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, true, true)]
    [InlineData(128, true, true)]
    [InlineData(254, true, true)]
    public void EncodedAndDecodedPixelsHaveTheSameMeasuredFacts(byte alpha, bool any, bool soft)
    {
        byte[] rgba = [10, 20, 30, 255, 200, 100, 50, alpha];
        var original = rgba.ToArray();
        using var image = Image.LoadPixelData<Rgba32>(rgba, 2, 1);
        using var output = new MemoryStream();
        image.SaveAsPng(output);
        var encoded = output.ToArray();
        var encodedOriginal = encoded.ToArray();
        var expected = new ImageAlphaFacts(any, soft);
        var token = TestContext.Current.CancellationToken;

        Assert.Equal(expected, ImageAlphaAnalyzer.Analyze(rgba, token));
        Assert.Equal(expected, ImageAlphaAnalyzer.AnalyzeEncoded(encoded, token));
        Assert.Equal(any, PngExporter.HasTransparentPixel(encoded, token));
        // Keep explicit coverage of the original one-argument compatibility entry point.
        Func<byte[], bool> legacyTransparency = PngExporter.HasTransparentPixel;
        Assert.Equal(any, legacyTransparency(encoded));
        Assert.Equal(original, rgba);
        Assert.Equal(encodedOriginal, encoded);
    }

    /// <summary>A cutout pixel does not stop a later fractional alpha from being reported.</summary>
    [Fact]
    public void CutoutBeforeFractionalPixelRetainsBothFacts()
    {
        byte[] rgba = [255, 0, 255, 0, 0, 255, 0, 255, 17, 34, 51, 128];

        Assert.Equal(new ImageAlphaFacts(true, true),
            ImageAlphaAnalyzer.Analyze(rgba, TestContext.Current.CancellationToken));
        Assert.Equal(new ImageAlphaFacts(false, false),
            ImageAlphaAnalyzer.Analyze([], TestContext.Current.CancellationToken));
    }

    /// <summary>Later-frame transparency remains excluded from facts even though the complete image is decoded.</summary>
    [Fact]
    public void EncodedFactsDescribeTheRootFrameOnly()
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(255, 0, 0, 255));
        using var later = new Image<Rgba32>(1, 1, new Rgba32(0, 0, 255, 128));
        image.Frames.AddFrame(later.Frames.RootFrame);
        using var output = new MemoryStream();
        image.SaveAsPng(output);
        var encoded = output.ToArray();
        using var readback = Image.Load<Rgba32>(encoded);
        Assert.Equal(2, readback.Frames.Count);
        Assert.Equal(128, readback.Frames[1][0, 0].A);

        var result = ImageAlphaAnalyzer.AnalyzeEncoded(encoded, TestContext.Current.CancellationToken);

        Assert.Equal(new ImageAlphaFacts(false, false), result);
        Assert.False(PngExporter.HasTransparentPixel(encoded, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Full-image alpha analysis preserves malformed later-frame rejection rather than silently selecting only the
    ///     root.
    /// </summary>
    [Fact]
    public void MalformedLaterFrameKeepsTheExistingFailure()
    {
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        encoded[39] = 0;

        Assert.Throws<InvalidDataException>(() =>
            ImageAlphaAnalyzer.AnalyzeEncoded(encoded, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            PngExporter.HasTransparentPixel(encoded, TestContext.Current.CancellationToken));
    }

    /// <summary>A decoder read can cancel alpha preparation without closing the borrowed source.</summary>
    [Fact]
    public void CancellationDuringEncodedReadPreservesSourceOwnership()
    {
        using var cancellation = new CancellationTokenSource();
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var original = encoded.ToArray();
        using var source = new ThumbnailCancelAfterReadStream(encoded, cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageAlphaAnalyzer.AnalyzeEncoded(source, cancellation.Token));

        Assert.True(source.ReadCount > 0);
        Assert.True(source.CanRead);
        Assert.Equal(original, encoded);
    }

    /// <summary>Pre-cancellation suppresses even empty scans and does not mutate encoded or decoded arrays.</summary>
    [Fact]
    public void PreCancellationPreservesBorrowedInput()
    {
        byte[] rgba = [17, 34, 51, 128];
        var original = rgba.ToArray();
        var encoded = ImageNormalizationFixture.TwoFrameGif();
        var encodedOriginal = encoded.ToArray();
        var canceled = new CancellationToken(true);

        Assert.ThrowsAny<OperationCanceledException>(() => ImageAlphaAnalyzer.Analyze(rgba, canceled));
        Assert.ThrowsAny<OperationCanceledException>(() => ImageAlphaAnalyzer.Analyze([], canceled));
        Assert.ThrowsAny<OperationCanceledException>(() => ImageAlphaAnalyzer.AnalyzeEncoded(encoded, canceled));
        Assert.Equal(original, rgba);
        Assert.Equal(encodedOriginal, encoded);
    }

    /// <summary>Incomplete RGBA pixels are rejected instead of silently ignoring trailing bytes.</summary>
    [Fact]
    public void IncompletePixelsCannotProduceFacts()
    {
        Assert.Throws<ArgumentException>(() =>
            ImageAlphaAnalyzer.Analyze(new byte[3], TestContext.Current.CancellationToken));
    }

    /// <summary>A complete static PNG is measured without staging a large unused encoded tail.</summary>
    [Fact]
    public void StaticPngAlphaDoesNotStageAnUnusedEncodedTail()
    {
        var token = TestContext.Current.CancellationToken;
        byte[] rgba = [17, 33, 65, 0, 200, 100, 50, 128];
        var encoded = PngExporter.Encode(new DecodedImage(2, 1, rgba), token);
        var original = encoded.ToArray();
        using var source = new ImageFrameReadCountStream(encoded, 32 * 1024 * 1024);

        Assert.Equal(new ImageAlphaFacts(true, true), ImageAlphaAnalyzer.AnalyzeEncoded(source, token));

        Assert.InRange(source.BytesRead, 1, 65536);
        Assert.True(source.CanRead);
        Assert.Equal(original, encoded);
    }

    /// <summary>Both a prefixed seekable image and a short-reading forward source retain borrowed input ownership.</summary>
    /// <param name="seekable">Whether the PNG begins after an unrelated prefix or arrives through a forward-only source.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StaticPngSupportsForwardAndNonzeroOriginInputs(bool seekable)
    {
        var token = TestContext.Current.CancellationToken;
        byte[] rgba = [17, 33, 65, 128];
        byte[] prefix = [1, 2, 3];
        var encoded = PngExporter.Encode(new DecodedImage(1, 1, rgba), token);
        using Stream source = seekable
            ? new MemoryStream(prefix.Concat(encoded).ToArray(), false)
            : new SourceReadForwardTestStream(encoded, 3);
        if (seekable)
        {
            source.Position = 3;
        }

        Assert.Equal(new ImageAlphaFacts(true, true), ImageAlphaAnalyzer.AnalyzeEncoded(source, token));
        Assert.True(source.CanRead);
        if (source is SourceReadForwardTestStream forward)
        {
            Assert.False(forward.IsDisposed);
        }
    }

    /// <summary>An invalid IEND CRC retains the original decoder's tolerance instead of becoming a native-only error.</summary>
    [Fact]
    public void UncheckedFinalCrcRetainsCompleteDecoderCompatibility()
    {
        var token = TestContext.Current.CancellationToken;
        byte[] rgba = [17, 33, 65, 128];
        var encoded = PngExporter.Encode(new DecodedImage(1, 1, rgba), token);
        encoded[^1] ^= 1;
        using var original = Image.Load<Rgba32>(encoded);
        Assert.Equal(128, original[0, 0].A);

        Assert.Equal(new ImageAlphaFacts(true, true), ImageAlphaAnalyzer.AnalyzeEncoded(encoded, token));
    }

    /// <summary>Root alpha is quantized exactly like the original RGBA8 decoder even for sixteen-bit edge samples.</summary>
    /// <param name="alpha">The literal unsigned sixteen-bit alpha sample.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(129)]
    [InlineData(65406)]
    [InlineData(65407)]
    [InlineData(65535)]
    public void SixteenBitAlphaRetainsRgba8Quantization(ushort alpha)
    {
        var png = Rgba16DdsFixture.Png(1, 1, 6, 16, [17, 33, 65, alpha]);
        using var original = Image.Load<Rgba32>(png);
        var value = original[0, 0].A;
        Assert.Equal(new ImageAlphaFacts(value < 255, value is > 0 and < 255),
            ImageAlphaAnalyzer.AnalyzeEncoded(png, TestContext.Current.CancellationToken));
    }

    /// <summary>Transparent keys are compared in their full big-endian sixteen-bit domain before alpha quantization.</summary>
    /// <param name="color">Gray or RGB without an explicit alpha channel.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void SixteenBitTransparentKeyRetainsCutoutFacts(int color)
    {
        ushort[] symmetric = color == 0 ? [0x1212] : [0x1212, 0x2323, 0x3434];
        ushort[] asymmetric = color == 0 ? [0x1201] : [0x1201, 0x2302, 0x3403];
        var adjacent = symmetric.ToArray();
        adjacent[0]++;
        Assert.Equal(symmetric[0] >> 8, adjacent[0] >> 8);
        (ushort[] Samples, ushort[] Key, bool Transparent, byte HistoricalAlpha)[] cases =
        [
            (symmetric, symmetric, true, 0),
            (asymmetric, asymmetric, true, 255),
            (adjacent, symmetric, false, 255)
        ];
        foreach (var sample in cases)
        {
            var png = Rgba16DdsFixture.Png(1, 1, color, 16, sample.Samples, sample.Key);
            var before = png.ToArray();
            // Independently inspect the literal key and inflated filter-zero row, without another image decoder.
            var marker = sample.Key.SelectMany(value => new[] { (byte)(value >> 8), (byte)value }).ToArray();
            Assert.Equal(16, png[24]);
            Assert.Equal(color, png[25]);
            Assert.Equal(marker.Length, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33)));
            Assert.True(png.AsSpan(37, 4).SequenceEqual("tRNS"u8));
            Assert.Equal(marker, png.AsSpan(41, marker.Length).ToArray());
            var dataOffset = 45 + marker.Length;
            var dataLength = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(dataOffset));
            Assert.True(png.AsSpan(dataOffset + 4, 4).SequenceEqual("IDAT"u8));
            using var packed = new MemoryStream(png, dataOffset + 8, dataLength, false);
            using var zlib =
                new System.IO.Compression.ZLibStream(packed, System.IO.Compression.CompressionMode.Decompress);
            byte[] expectedRow = [0, .. sample.Samples.SelectMany(value => new[] { (byte)(value >> 8), (byte)value })];
            var row = new byte[expectedRow.Length];
            zlib.ReadExactly(row);
            Assert.Equal(expectedRow, row);
            Assert.Equal(-1, zlib.ReadByte());

            Assert.Equal(new ImageAlphaFacts(sample.Transparent, false),
                ImageAlphaAnalyzer.AnalyzeEncoded(png, TestContext.Current.CancellationToken));
            Assert.Equal(before, png);
            // ImageSharp 3.1.12 reads sixteen-bit tRNS keys little-endian. Preserve that observed bug as history,
            // while requiring correct PNG transparency for asymmetric keys and rejecting low-bit-only collisions.
            using var original = Image.Load<Rgba32>(png);
            Assert.Equal(sample.HistoricalAlpha, original[0, 0].A);
        }
    }

    /// <summary>Alpha alone retains the historical missing-IEND tolerance after complete raster/control data.</summary>
    /// <param name="layout">Zero for static, one for participating default, two for excluded default.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CompleteRasterWithoutIendKeepsAlphaTolerance(int layout)
    {
        var complete = layout == 0
            ? Rgba16DdsFixture.Png(1, 1, 6, 8, [17, 33, 65, 128])
            : PngTextureFixture.Create(1, 1, 6, 8, [17, 33, 65, 128], animateRoot: layout == 1);
        var png = complete[..^12];
        using var original = Image.Load<Rgba32>(png);
        Assert.Equal(128, original[0, 0].A);
        var before = png.ToArray();
        using var source = new SourceReadBoundedTestStream([9, .. png], maximumRead: 3);
        source.Position = 1;
        Assert.Equal(new ImageAlphaFacts(true, true),
            ImageAlphaAnalyzer.AnalyzeEncoded(source, TestContext.Current.CancellationToken));
        Assert.Equal(1 + png.Length, source.Position);
        Assert.False(source.IsDisposed);
        Assert.Equal(before, png);
    }

    /// <summary>APNG fallback remains bounded by the actual IEND even when a seekable source has a huge unused tail.</summary>
    /// <param name="animateRoot">Whether the default image is also the animation's first frame.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimationAlphaDoesNotStageUnusedSeekableTail(bool animateRoot)
    {
        var png = PngTextureFixture.Create(1, 1, 6, 16, [17, 33, 65, 32768], animateRoot, 2);
        using var source = new ImageFrameReadCountStream(png, 32 * 1024 * 1024);
        Assert.Equal(new ImageAlphaFacts(true, true),
            ImageAlphaAnalyzer.AnalyzeEncoded(source, TestContext.Current.CancellationToken));
        Assert.InRange(source.BytesRead, 1, 65536);
        Assert.Equal(png.Length, source.Position);
        Assert.True(source.CanRead);
    }

    /// <summary>The original forward decoder consumes EOF; its replacement retains that extent without owning the input.</summary>
    [Fact]
    public void ForwardInputRetainsExistingEofConsumption()
    {
        byte[] encoded = [.. Rgba16DdsFixture.Png(1, 1, 6, 16, [17, 33, 65, 32768]), .. new byte[257]];
        using var originalSource = new SourceReadForwardTestStream(encoded, 3);
        using var original = Image.LoadAsync<Rgba32>(originalSource, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        Assert.Equal(encoded.Length, originalSource.BytesRead);
        using var source = new SourceReadForwardTestStream(encoded, 3);
        Assert.Equal(new ImageAlphaFacts(true, true),
            ImageAlphaAnalyzer.AnalyzeEncoded(source, TestContext.Current.CancellationToken));
        Assert.Equal(encoded.Length, source.BytesRead);
        Assert.False(source.IsDisposed);
        Assert.InRange(source.MaximumRequest, 1, 65536);
    }

    /// <summary>
    ///     Forward staging preserves original source failures and cancellation instead of converting them to image
    ///     errors.
    /// </summary>
    /// <param name="cancel">Whether a physical read cancels the request or throws an I/O error.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForwardReadFailureKeepsIdentityAndSourceOwnership(bool cancel)
    {
        var png = Rgba16DdsFixture.Png(1, 1, 6, 16, [17, 33, 65, 32768]);
        var expected = new IOException("Authored alpha input failure.");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var source = new SourceReadForwardTestStream(png, 3, () =>
        {
            if (!cancel)
            {
                throw expected;
            }

            cancellation.Cancel();
        });
        if (cancel)
        {
            var actual = Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageAlphaAnalyzer.AnalyzeEncoded(source, cancellation.Token));
            Assert.Equal(cancellation.Token, actual.CancellationToken);
        }
        else
        {
            Assert.Same(expected, Assert.Throws<IOException>(() =>
                ImageAlphaAnalyzer.AnalyzeEncoded(source, cancellation.Token)));
        }

        Assert.False(source.IsDisposed);
        Assert.Equal(3, source.BytesRead);
    }

    /// <summary>Native complete decoding preserves ordinary non-PNG root facts.</summary>
    /// <param name="format">One existing complete native frame route.</param>
    [Theory]
    [InlineData("JPEG")]
    [InlineData("TIFF")]
    [InlineData("GIF")]
    public void CompleteNativeFormatsRetainRootFacts(string format)
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(17, 33, 65, 0));
        using var encoded = new MemoryStream();
        switch (format)
        {
            case "JPEG": image.SaveAsJpeg(encoded); break;
            case "TIFF": image.SaveAsTiff(encoded); break;
            default: image.SaveAsGif(encoded); break;
        }

        var bytes = encoded.ToArray();
        using var original = Image.Load<Rgba32>(bytes);
        var alpha = original[0, 0].A;
        using var source = new SourceReadBoundedTestStream([9, 8, 7, .. bytes], maximumRead: 3);
        source.Position = 3;
        Assert.Equal(new ImageAlphaFacts(alpha < 255, alpha is > 0 and < 255),
            ImageAlphaAnalyzer.AnalyzeEncoded(source, TestContext.Current.CancellationToken));
        Assert.InRange(source.Position, 4L, source.Length);
        Assert.False(source.IsDisposed);
    }

    /// <summary>Later malformed APNG data is now refused even where the prior complete decoder accepted it.</summary>
    /// <param name="depth">The same eight/sixteen-bit participating-default fixture qualified by texture R3.</param>
    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    public void MalformedLaterPngIsRejectedDespiteHistoricalDecoderAcceptance(int depth)
    {
        var png = PngTextureFixture.Create(1, 1, 6, depth, [17, 33, 65, 0], animationFrames: 2,
            corruptPhysicalFrame: 1);
        var original = png.ToArray();
        Assert.Throws<InvalidDataException>(() =>
            ImageAlphaAnalyzer.AnalyzeEncoded(png, TestContext.Current.CancellationToken));
        Assert.Equal(original, png);
        var found = false;
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            if (png.AsSpan(offset + 4, 4).SequenceEqual("fdAT"u8))
            {
                Assert.Equal(new byte[] { 1, 2, 3 }, png.AsSpan(offset + 12, length - 4).ToArray());
                found = true;
            }

            offset += length + 12;
        }

        Assert.True(found);
        // Record only the already observed complete-decoder acceptance; no guessed frame-count assertion.
        using var historical = Image.Load<Rgba64>(png);
    }

    /// <summary>Malformed optional metadata retains the old full-decoder acceptance or public failure category.</summary>
    /// <param name="chunk">A profile or text chunk with an independently invalid zlib header.</param>
    [Theory]
    [InlineData("iCCP")]
    [InlineData("zTXt")]
    public void MalformedAncillaryMetadataKeepsFullDecodeDisposition(string chunk)
    {
        var ordinary = Rgba16DdsFixture.Png(1, 1, 6, 16, [17, 33, 65, 32768]);
        using var output = new MemoryStream();
        output.Write(ordinary.AsSpan(0, 33));
        WriteLiteralChunk(output, chunk, [65, 0, 0, 1, 2, 3]);
        output.Write(ordinary.AsSpan(33));
        var png = output.ToArray();
        ImageAlphaFacts expected = default;
        var originalFailure = Record.Exception(() =>
        {
            using var original = Image.Load<Rgba32>(png);
            var alpha = original[0, 0].A;
            expected = new ImageAlphaFacts(alpha < 255, alpha is > 0 and < 255);
        });
        if (originalFailure is null)
        {
            Assert.Equal(expected, ImageAlphaAnalyzer.AnalyzeEncoded(png, TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.IsAssignableFrom<ImageFormatException>(originalFailure);
            Assert.Throws<InvalidDataException>(() =>
                ImageAlphaAnalyzer.AnalyzeEncoded(png, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Serializes malformed metadata with a valid independent framing CRC.</summary>
    private static void WriteLiteralChunk(Stream output, string type, byte[] bytes)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, bytes.Length);
        output.Write(number);
        var name = Encoding.ASCII.GetBytes(type);
        output.Write(name);
        output.Write(bytes);
        uint crc = uint.MaxValue;
        foreach (var value in name.Concat(bytes))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0U : 0xedb88320U);
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
        output.Write(number);
    }
}
