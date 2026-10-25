// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using ImageMagick;
using SixLabors.ImageSharp;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks forced native frame decoding against authored pixels, physical prefix bounds and source ownership.</summary>
public sealed class NativeImageFrameDecoderTests
{
    /// <summary>A caller-selected JPEG decoder cannot silently accept a valid PNG signature.</summary>
    [Fact]
    public void ForcedWrongFormatRejectsWithoutSniffingOrClosingSource()
    {
        byte[] original = [0xCC, .. GrayPng(false)];
        using var source = new ImageFrameBoundaryTestStream(original);
        source.Position = 1;

        Assert.Throws<InvalidImageContentException>(() => ImageFrameDecoder.DecodeFirstFrame(source, "JPEG",
            validateCompleteImage: false, skipMetadata: true, TestContext.Current.CancellationToken));

        AssertBorrowed(source);
        Assert.Equal(original, source.ToArray());
    }

    /// <summary>Only complete-image validation traverses a damaged descriptor after an independently encoded GIF root.</summary>
    [Fact]
    public void GifFirstFrameSurvivesMalformedLaterDescriptorButCompleteValidationFails()
    {
        // Two-color table and clear-per-pixel three-bit LZW codes: clear, red, clear, blue, end.
        byte[] gif = [.. "GIF89a"u8, 2, 0, 1, 0, 0x80, 0, 0, 255, 0, 0, 0, 0, 255,
            0x2C, 0, 0, 0, 0, 2, 0, 1, 0, 0, 2, 2, 0x04, 0x53, 0, 0x2C, 0];
        using var source = new ImageFrameBoundaryTestStream([0xCC, .. gif]);
        source.Position = 1;

        var first = ImageFrameDecoder.DecodeFirstFrame(source, "GIF", validateCompleteImage: false,
            skipMetadata: false, TestContext.Current.CancellationToken);

        Assert.Equal((2, 1), (first.Width, first.Height));
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 }, first.Pixels.ToArray());
        AssertBorrowed(source);
        Assert.Throws<EndOfStreamException>(() => ImageFrameDecoder.DecodeFirstFrame(source, "GIF",
            validateCompleteImage: true, skipMetadata: false, TestContext.Current.CancellationToken));
        AssertBorrowed(source);
    }

    /// <summary>First-frame APNG stops at the next control header without reading its malformed body or CRC.</summary>
    /// <param name="invalidDimensions">Corrupts later dimensions with a valid CRC, otherwise corrupts only that CRC.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApngFirstFrameHonorsPhysicalUnselectedControlBoundary(bool invalidDimensions)
    {
        var encoded = DamagedLaterApng(invalidDimensions, out var boundary);
        using var source = new ImageFrameBoundaryTestStream([0xCC, .. encoded], boundary + 1);
        source.Position = 1;

        var first = ImageFrameDecoder.DecodeFirstFrame(source, "PNG", validateCompleteImage: false,
            skipMetadata: true, TestContext.Current.CancellationToken);

        Assert.Equal((1, 1), (first.Width, first.Height));
        Assert.Equal(new byte[] { 20, 40, 60, 128 }, first.Pixels.ToArray());
        Assert.Equal(0, source.BlockedReadAttempts);
        Assert.InRange(source.FurthestReadEnd, 1, boundary + 1L);
        AssertBorrowed(source);
        using var complete = new ImageFrameBoundaryTestStream([0xCC, .. encoded]);
        complete.Position = 1;
        Assert.Throws<InvalidImageContentException>(() => ImageFrameDecoder.DecodeFirstFrame(complete, "PNG",
            validateCompleteImage: true, skipMetadata: true, TestContext.Current.CancellationToken));
        AssertBorrowed(complete);
        Assert.Equal(encoded, complete.ToArray().AsSpan(1).ToArray());
    }

    /// <summary>An actual short-read source fault escapes with its original identity and borrowed origin.</summary>
    [Fact]
    public void OriginalSourceIOExceptionRemainsOperational()
    {
        var expected = new IOException("Original image source read failed.");
        using var source = new ImageFrameBoundaryTestStream([0xCC, .. GrayPng(false)], 12, expected);
        source.Position = 1;

        var actual = Assert.Throws<IOException>(() => ImageFrameDecoder.DecodeFirstFrame(source, "PNG",
            validateCompleteImage: false, skipMetadata: true, TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.True(source.ReadCount > 0);
        Assert.Equal(1, source.BlockedReadAttempts);
        AssertBorrowed(source);
    }

    /// <summary>Pre-cancellation performs no reads, and cancellation after a real read preserves the original token.</summary>
    [Fact]
    public void CancellationBeforeAndDuringReadRestoresBorrowedSource()
    {
        foreach (var duringRead in new[] { false, true })
        {
            // The callback borrows Cancel; this using scope disposes the source before its token owner on every path.
#pragma warning disable CA2000
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
#pragma warning restore CA2000
            using var source = new ImageFrameBoundaryTestStream([0xCC, .. GrayPng(false)],
                afterRead: duringRead ? cancellation.Cancel : null);
            source.Position = 1;
            if (!duringRead)
            {
                cancellation.Cancel();
            }

            var actual = Assert.ThrowsAny<OperationCanceledException>(() => ImageFrameDecoder.DecodeFirstFrame(source,
                "PNG", validateCompleteImage: false, skipMetadata: true, cancellation.Token));

            Assert.Equal(cancellation.Token, actual.CancellationToken);
            Assert.Equal(duringRead, source.ReadCount > 0);
            AssertBorrowed(source);
        }
    }

    /// <summary>Linear gamma and a valid linear gray ICC profile never transform the authored straight-alpha samples.</summary>
    [Fact]
    public void TaggedPngRetainsNumericSamplesWithAndWithoutMetadata()
    {
        var encoded = GrayPng(true);
        foreach (var skipMetadata in new[] { false, true })
        {
            using var source = new ImageFrameBoundaryTestStream([0xCC, .. encoded]);
            source.Position = 1;

            var frame = ImageFrameDecoder.DecodeFirstFrame(source, "PNG", validateCompleteImage: false,
                skipMetadata, TestContext.Current.CancellationToken);

            Assert.Equal((1, 1), (frame.Width, frame.Height));
            Assert.Equal(new byte[] { 64, 64, 64, 128 }, frame.Pixels.ToArray());
            AssertBorrowed(source);
            Assert.Equal(encoded, source.ToArray().AsSpan(1).ToArray());
        }
    }

    /// <summary>Unprofiled YCCK converts subtractive endpoint patches into RGB without an inferred ICC profile.</summary>
    [Fact]
    public void UnprofiledYcckUsesNativeSubtractiveEndpointPolicy()
    {
        var encoded = YcckJpeg();
        Assert.Equal((byte)2, AdobeTransform(encoded));
        using var source = new ImageFrameBoundaryTestStream([0xCC, .. encoded]);
        source.Position = 1;

        var frame = ImageFrameDecoder.DecodeFirstFrame(source, "JPEG", validateCompleteImage: true,
            skipMetadata: false, TestContext.Current.CancellationToken);

        Assert.Equal((96, 16), (frame.Width, frame.Height));
        byte[][] expected = [[255, 255, 255], [0, 0, 0], [255, 0, 0], [0, 255, 0], [0, 0, 255], [0, 255, 255]];
        for (var patch = 0; patch < expected.Length; patch++)
        {
            var pixel = frame.Pixels.Span.Slice((8 * frame.Width + patch * 16 + 8) * 4, 4);
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.InRange(Math.Abs(pixel[channel] - expected[patch][channel]), 0, 3);
            }
            Assert.Equal((byte)255, pixel[3]);
        }
        AssertBorrowed(source);
        Assert.Equal(encoded, source.ToArray().AsSpan(1).ToArray());
    }

    /// <summary>Independent uncompressed CMYK samples convert to exact RGB endpoints without a JPEG encoding seam.</summary>
    [Fact]
    public void UnprofiledCmykTiffUsesExactSubtractiveEndpoints()
    {
        var encoded = CmykTiff();
        using var source = new ImageFrameBoundaryTestStream([0xCC, .. encoded]);
        source.Position = 1;

        var frame = ImageFrameDecoder.DecodeFirstFrame(source, "TIFF", validateCompleteImage: true,
            skipMetadata: false, TestContext.Current.CancellationToken);

        Assert.Equal((6, 1), (frame.Width, frame.Height));
        Assert.Equal(new byte[]
        {
            255, 255, 255, 255, 0, 0, 0, 255, 255, 0, 0, 255,
            0, 255, 0, 255, 0, 0, 255, 255, 0, 255, 255, 255
        }, frame.Pixels.ToArray());
        AssertBorrowed(source);
        Assert.Equal(encoded, source.ToArray().AsSpan(1).ToArray());
    }

    /// <summary>A tiny canvas with large valid deflate padding does not stage its compressed payload in managed memory.</summary>
    [Fact]
    public void PaddedDeflateUsesBorrowedCompressedRanges()
    {
        var token = TestContext.Current.CancellationToken;
        var policy = new ImageFramePolicy(1, 1, 1, 12);
        using (var warm = new MemoryStream(GrayPng(false), false))
        {
            _ = ImageFrameDecoder.DecodeFrame(warm, 0, policy, token);
        }
        var encoded = PaddedGrayPng();
        using var source = new ImageFrameBoundaryTestStream([0xCC, .. encoded]);
        source.Position = 1;

        var before = GC.GetAllocatedBytesForCurrentThread();
        var frame = ImageFrameDecoder.DecodeFrame(source, 0, policy, token);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(new byte[] { 64, 64, 64, 128 }, frame.Pixels.ToArray());
        Assert.InRange(allocated, 0, encoded.Length / 2);
        AssertBorrowed(source);
        Assert.Equal(encoded, source.ToArray().AsSpan(1).ToArray());
    }

    /// <summary>PNM remains a single-image format even if an unselected concatenated image declares huge dimensions.</summary>
    [Fact]
    public void CompletePnmKeepsSingleImageBoundary()
    {
        byte[] first = [.. "P6\n# bounded first image\n1 1\n255\n"u8, 20, 40, 60];
        byte[] original = [0xCC, .. first, .. "P6\n2147483647 2147483647\n255\n"u8];
        using var source = new ImageFrameBoundaryTestStream(original, first.Length + 1);
        source.Position = 1;

        var frame = ImageFrameDecoder.DecodeFirstFrame(source, "PBM", validateCompleteImage: true,
            skipMetadata: false, TestContext.Current.CancellationToken);

        Assert.Equal((1, 1), (frame.Width, frame.Height));
        Assert.Equal(new byte[] { 20, 40, 60, 255 }, frame.Pixels.ToArray());
        Assert.Equal(0, source.BlockedReadAttempts);
        Assert.InRange(source.FurthestReadEnd, 1, first.Length + 1L);
        AssertBorrowed(source);
        Assert.Equal(original, source.ToArray());
    }

    /// <summary>Authors valid zlib with six MiB of empty stored blocks followed by one exact gray-alpha row.</summary>
    /// <returns>A one-pixel PNG whose large compressed extent is independent of its decoded storage.</returns>
    private static byte[] PaddedGrayPng()
    {
        const int emptyBlocks = 1_200_000;
        var compressed = new byte[2 + emptyBlocks * 5 + 5 + 3 + 4];
        compressed[0] = 0x78;
        compressed[1] = 0x01;
        var offset = 2;
        for (var index = 0; index < emptyBlocks; index++, offset += 5)
        {
            // Nonfinal, byte-aligned stored block, LEN=0 and NLEN=65535.
            compressed[offset + 3] = 0xFF;
            compressed[offset + 4] = 0xFF;
        }
        compressed[offset++] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(compressed.AsSpan(offset), 3);
        BinaryPrimitives.WriteUInt16LittleEndian(compressed.AsSpan(offset + 2), 0xFFFC);
        offset += 4;
        compressed[offset++] = 0;
        compressed[offset++] = 64;
        compressed[offset++] = 128;
        // Adler-32 of the authored filter byte, gray and alpha: s1=193, s2=259.
        BinaryPrimitives.WriteUInt32BigEndian(compressed.AsSpan(offset), (259u << 16) | 193u);
        using var output = new MemoryStream();
        PngHeader(output, 4);
        WriteChunk(output, "IDAT", compressed);
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Checks that decoding restored the encoded origin without retiring its caller-owned cursor.</summary>
    /// <param name="source">The instrumented source whose image begins after one sentinel byte.</param>
    private static void AssertBorrowed(ImageFrameBoundaryTestStream source)
    {
        Assert.Equal(1, source.Position);
        Assert.Equal(0, source.DisposeAttempts);
        Assert.True(source.CanRead);
    }

    /// <summary>Authors exact gray and alpha samples, optionally declaring linear gamma and a linear gray ICC profile.</summary>
    /// <param name="tagged">Whether to include both color metadata declarations.</param>
    /// <returns>A complete one-pixel gray-alpha PNG with numeric samples 64 and 128.</returns>
    private static byte[] GrayPng(bool tagged)
    {
        using var output = new MemoryStream();
        PngHeader(output, 4);
        if (tagged)
        {
            WriteChunk(output, "gAMA", [0, 1, 0x86, 0xA0]);
            WriteChunk(output, "iCCP", [.. "Linear gray\0\0"u8, .. Deflate(LinearGrayProfile())]);
        }
        WriteChunk(output, "IDAT", Deflate([0, 64, 128]));
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Authors an RGBA APNG with exact first pixels and independent damage in the second control chunk.</summary>
    /// <param name="invalidDimensions">Selects zero width with a valid CRC instead of an invalid CRC.</param>
    /// <param name="boundary">The exclusive byte offset of the second control's eight-byte envelope header.</param>
    /// <returns>The complete encoded fixture including the deliberately damaged unselected control.</returns>
    private static byte[] DamagedLaterApng(bool invalidDimensions, out int boundary)
    {
        using var output = new MemoryStream();
        PngHeader(output, 6);
        WriteChunk(output, "acTL", [0, 0, 0, 2, 0, 0, 0, 0]);
        WriteChunk(output, "fcTL", FrameControl(0));
        WriteChunk(output, "IDAT", Deflate([0, 20, 40, 60, 128]));
        boundary = checked((int)output.Position + 8);
        var control = FrameControl(1);
        if (invalidDimensions)
        {
            BinaryPrimitives.WriteUInt32BigEndian(control.AsSpan(4), 0);
        }
        WriteChunk(output, "fcTL", control, corruptCrc: !invalidDimensions);
        WriteChunk(output, "fdAT", [0, 0, 0, 2, .. Deflate([0, 0, 0, 255, 255])]);
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Writes the common PNG signature and one-pixel eight-bit header.</summary>
    /// <param name="output">The independent fixture destination.</param>
    /// <param name="colorType">The authored PNG gray-alpha or RGBA type.</param>
    private static void PngHeader(Stream output, byte colorType)
    {
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        WriteChunk(output, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, colorType, 0, 0, 0]);
    }

    /// <summary>Authors a full-canvas one-pixel APNG control with source replacement and no disposal.</summary>
    /// <param name="sequence">The exact APNG sequence counter.</param>
    /// <returns>The twenty-six control bytes with a one-hundredth-second delay.</returns>
    private static byte[] FrameControl(uint sequence)
    {
        var bytes = new byte[26];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, sequence);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(22), 100);
        return bytes;
    }

    /// <summary>Authors a valid ICC v2 gray display profile with D50 white and an identity tone curve.</summary>
    /// <returns>Independent ICC bytes whose application would change a linear gray sample into sRGB.</returns>
    private static byte[] LinearGrayProfile()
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
        (string Name, byte[] Data)[] tags = [("desc", description),
            ("cprt", [.. "text\0\0\0\0Authored test data\0"u8]), ("wtpt", white), ("kTRC", curve)];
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

    /// <summary>Authors constant subtractive patches using the existing native YCCK JPEG fixture pattern.</summary>
    /// <returns>A JPEG whose Adobe transform is checked separately before any production decode.</returns>
    private static byte[] YcckJpeg()
    {
        byte[][] inks = [[0, 0, 0, 0], [0, 0, 0, 255], [0, 255, 255, 0], [255, 0, 255, 0], [255, 255, 0, 0], [255, 0, 0, 0]];
        var pixels = new byte[96 * 16 * 4];
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 96; x++)
            {
                inks[x / 16].CopyTo(pixels, (y * 96 + x) * 4);
            }
        }
        var settings = new PixelReadSettings(96, 16, StorageType.Char, "CMYK");
        settings.ReadSettings.ColorSpace = ColorSpace.CMYK;
        using var image = new MagickImage();
        image.ReadPixels(pixels, settings);
        image.Quality = 100;
        image.Settings.SetDefine(MagickFormat.Jpeg, "sampling-factor", "1x1");
        using var output = new MemoryStream();
        image.Write(output, MagickFormat.Jpeg);
        return output.ToArray();
    }

    /// <summary>Authors one little-endian TIFF IFD and six uncompressed, interleaved eight-bit CMYK endpoint pixels.</summary>
    /// <returns>A separated-color TIFF with explicit CMYK InkSet and no profile or native encoder dependency.</returns>
    private static byte[] CmykTiff()
    {
        const uint bitsOffset = 146;
        const uint pixelOffset = bitsOffset + 8;
        (ushort Tag, ushort Type, uint Count, uint Value)[] entries =
        [
            (256, 4, 1, 6), (257, 4, 1, 1), (258, 3, 4, bitsOffset),
            (259, 3, 1, 1), (262, 3, 1, 5), (273, 4, 1, pixelOffset),
            (277, 3, 1, 4), (278, 4, 1, 1), (279, 4, 1, 24),
            (284, 3, 1, 1), (332, 3, 1, 1)
        ];
        var bytes = new byte[pixelOffset + 24];
        "II"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), 42);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 8);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), (ushort)entries.Length);
        for (var index = 0; index < entries.Length; index++)
        {
            var entry = bytes.AsSpan(10 + index * 12, 12);
            BinaryPrimitives.WriteUInt16LittleEndian(entry, entries[index].Tag);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[2..], entries[index].Type);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[4..], entries[index].Count);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], entries[index].Value);
        }
        // The zero-initialized next-IFD pointer terminates this sole page before its four bits-per-sample words.
        for (var channel = 0; channel < 4; channel++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan((int)bitsOffset + channel * 2), 8);
        }
        byte[] inks = [0, 0, 0, 0, 0, 0, 0, 255, 0, 255, 255, 0,
            255, 0, 255, 0, 255, 255, 0, 0, 255, 0, 0, 0];
        inks.CopyTo(bytes, (int)pixelOffset);
        return bytes;
    }

    /// <summary>Inspects APP14 so a native fixture encoder cannot silently replace YCCK with RGB or CMYK.</summary>
    /// <param name="jpeg">The newly authored small JPEG.</param>
    /// <returns>The declared Adobe transform byte.</returns>
    private static byte AdobeTransform(byte[] jpeg)
    {
        Assert.Equal((byte)0xFF, jpeg[0]);
        Assert.Equal((byte)0xD8, jpeg[1]);
        var offset = 2;
        while (offset < jpeg.Length)
        {
            Assert.Equal((byte)0xFF, jpeg[offset++]);
            var marker = jpeg[offset++];
            if (marker is 0xDA or 0xD9)
            {
                break;
            }
            var length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset));
            var payload = jpeg.AsSpan(offset + 2, length - 2);
            if (marker == 0xEE && payload.StartsWith("Adobe"u8))
            {
                return payload[11];
            }
            offset += length;
        }
        throw new InvalidDataException("The authored JPEG has no Adobe transform marker.");
    }

    /// <summary>Compresses only tiny independent fixture rows or profile bytes using the platform zlib writer.</summary>
    /// <param name="bytes">The authored uncompressed fixture content.</param>
    /// <returns>A complete zlib payload.</returns>
    private static byte[] Deflate(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(bytes);
        }
        return output.ToArray();
    }

    /// <summary>Writes a PNG chunk with independently calculated CRC and optional deliberate checksum damage.</summary>
    /// <param name="output">The independent fixture destination.</param>
    /// <param name="type">The four ASCII chunk type bytes.</param>
    /// <param name="data">The authored payload.</param>
    /// <param name="corruptCrc">Whether to invert one bit of the otherwise correct CRC.</param>
    private static void WriteChunk(Stream output, string type, byte[] data, bool corruptCrc = false)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)data.Length);
        output.Write(number);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        uint crc = 0xFFFFFFFF;
        foreach (var value in typeBytes.Concat(data))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0);
            }
        }
        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc ^ (corruptCrc ? 1u : 0u));
        output.Write(number);
    }
}
