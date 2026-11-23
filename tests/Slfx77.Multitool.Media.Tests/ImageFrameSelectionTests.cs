// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit bounded frame selection with actual encoded images and independent pixel expectations.</summary>
public sealed class ImageFrameSelectionTests
{
    /// <summary>Animation frames retain composited colors, exact borrowed origin and independent returned storage.</summary>
    /// <param name="format">The real encoded animation format.</param>
    [Theory]
    [InlineData("gif")]
    [InlineData("png")]
    [InlineData("png-default")]
    [InlineData("webp")]
    public void AnimationFramesAreDistinctAndOwned(string format)
    {
        var encoded = Animation(format);
        var unchanged = encoded.ToArray();
        using var input = new MemoryStream();
        input.Write(new byte[17]);
        input.Write(encoded);
        input.Position = 17;
        var policy = new ImageFramePolicy(2, 2, 4, 48);
        var token = TestContext.Current.CancellationToken;

        var info = ImageFrameDecoder.InspectFrames(input, policy, token);
        Assert.Equal((2, 1, 2), (info.Width, info.Height, info.FrameCount));
        Assert.True(info.IsComplete);
        Assert.Null(info.Diagnostic);
        Assert.Equal(17, input.Position);
        var first = ImageFrameDecoder.DecodeFrame(input, 0, policy, token);
        var second = ImageFrameDecoder.DecodeFrame(input, 1, policy, token);

        Assert.Equal(17, input.Position);
        Assert.True(input.CanRead);
        Assert.Equal(unchanged, input.ToArray().AsSpan(17).ToArray());
        input.Dispose();
        Array.Clear(encoded);
        byte[] redRed = [255, 0, 0, 255, 255, 0, 0, 255];
        byte[] redBlue = [255, 0, 0, 255, 0, 0, 255, 255];
        Assert.Equal(redRed, first.Pixels.ToArray());
        Assert.Equal(redBlue, second.Pixels.ToArray());
    }

    /// <summary>Inter-frame metadata limits indexed WebP decoding to the preceding frame prefix.</summary>
    [Fact]
    public void WebpMetadataLayoutRetainsSafeEarlierPrefix()
    {
        using var input = new MemoryStream(Animation("webp-metadata"), false);
        var policy = new ImageFramePolicy(2, 2, 4, 48);
        var token = TestContext.Current.CancellationToken;
        var info = ImageFrameDecoder.InspectFrames(input, policy, token);
        Assert.Equal(1, info.FrameCount);
        Assert.Equal(ImageFrameInspectionStatus.UnsupportedLayout, info.Status);
        Assert.Contains("inter-frame metadata", info.Diagnostic);
        var first = ImageFrameDecoder.DecodeFrame(input, 0, policy, token);
        byte[] expected = [255, 0, 0, 255, 255, 0, 0, 255];
        Assert.Equal(expected, first.Pixels.ToArray());
        Assert.Throws<NotSupportedException>(() => ImageFrameDecoder.DecodeFrame(input, 1, policy, token));
        Assert.Equal(0, input.Position);
    }

    /// <summary>
    ///     Metadata and selected decoding read only buffered image prefixes rather than copying a large unused encoded
    ///     tail.
    /// </summary>
    /// <param name="operation">The public metadata or image operation to exercise.</param>
    [Theory]
    [InlineData("fits")]
    [InlineData("decode")]
    [InlineData("frame")]
    [InlineData("inspect-static")]
    public void SeekableInputIsNotCopiedInFull(string operation)
    {
        using var image = new Image<Rgba32>(1, 1, new Rgba32(255, 0, 0, 255));
        using var encoded = new MemoryStream();
        if (operation == "inspect-static")
        {
            image.SaveAsBmp(encoded);
        }
        else
        {
            image.SaveAsPng(encoded);
        }

        using var input = new ImageFrameReadCountStream(encoded.ToArray(), 1024 * 1024);
        var token = TestContext.Current.CancellationToken;
        var policy = new ImageFramePolicy(1, 1, 2, 16);
        switch (operation)
        {
            case "fits": Assert.True(ImageFrameDecoder.Fits(input, 1, 1, token)); break;
            case "decode": _ = ImageFrameDecoder.Decode(input, 1, 1, token); break;
            case "frame": _ = ImageFrameDecoder.DecodeFrame(input, 0, policy, token); break;
            case "inspect-static":
                Assert.Equal(1, ImageFrameDecoder.InspectFrames(input, policy, token).FrameCount); break;
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }

        Assert.InRange(input.BytesRead, 1, input.Length / 2);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>
    ///     Uniform classic TIFF pages honor byte order and a nonzero encoded origin without reading an invalid later
    ///     directory.
    /// </summary>
    /// <param name="littleEndian">Whether the TIFF uses Intel rather than Motorola byte order.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TiffSelectedPrefixMasksOnlyItsFinalPointer(bool littleEndian)
    {
        var encoded = Tiff(littleEndian, 1);
        using var input = new MemoryStream();
        input.Write(new byte[11]);
        input.Write(encoded);
        input.Position = 11;
        var policy = new ImageFramePolicy(2, 2, 4, 32);
        var token = TestContext.Current.CancellationToken;
        var info = ImageFrameDecoder.InspectFrames(input, policy, token);
        Assert.Equal(2, info.FrameCount);
        Assert.True(info.IsComplete);

        // A future IFD must not be followed when explicitly decoding this two-page prefix.
        input.Position = 11 + 232;
        input.Write([255, 255, 255, 255]);
        input.Position = 11;
        var before = input.ToArray();
        var first = ImageFrameDecoder.DecodeFrame(input, 0, policy, token);
        var second = ImageFrameDecoder.DecodeFrame(input, 1, policy, token);

        Assert.Equal(11, input.Position);
        Assert.Equal(before, input.ToArray());
        byte[] black = [0, 0, 0, 255];
        byte[] white = [255, 255, 255, 255];
        Assert.Equal(black, first.Pixels.ToArray());
        Assert.Equal(white, second.Pixels.ToArray());
        Assert.Throws<EndOfStreamException>(() => ImageFrameDecoder.InspectFrames(input, policy, token));
        Assert.Equal(11, input.Position);
    }

    /// <summary>Unequal TIFF pages retain only the safe prefix, while BigTIFF is explicitly unsupported.</summary>
    [Fact]
    public void UnsupportedPageGeometryIsReportedBeforePixels()
    {
        var policy = new ImageFramePolicy(4, 4, 4, 128);
        var token = TestContext.Current.CancellationToken;
        using var input = new MemoryStream(Tiff(true, 2), false);
        var info = ImageFrameDecoder.InspectFrames(input, policy, token);
        Assert.Equal(1, info.FrameCount);
        Assert.Equal(ImageFrameInspectionStatus.UnsupportedLayout, info.Status);
        Assert.False(info.IsComplete);
        Assert.NotNull(info.Diagnostic);
        Assert.Throws<NotSupportedException>(() => ImageFrameDecoder.DecodeFrame(input, 1, policy, token));
        Assert.Equal(0, input.Position);

        byte[] bigTiff = [73, 73, 43, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        using var large = new MemoryStream(bigTiff, false);
        var unsupported = ImageFrameDecoder.InspectFrames(large, policy, token);
        Assert.Equal(ImageFrameInspectionStatus.UnsupportedLayout, unsupported.Status);
        Assert.Equal(0, unsupported.FrameCount);
        Assert.Equal(0, large.Position);
    }

    /// <summary>Frame-count and aggregate pixel budgets report an admitted prefix without claiming a complete total.</summary>
    /// <param name="frames">The explicit frame limit.</param>
    /// <param name="bytes">The budget for prefix frames, scratch canvas and returned pixels.</param>
    /// <param name="count">The independently expected selectable count.</param>
    /// <param name="status">The limiting policy.</param>
    [Theory]
    [InlineData(1, 64, 1, ImageFrameInspectionStatus.FrameLimit)]
    [InlineData(4, 24, 1, ImageFrameInspectionStatus.MemoryLimit)]
    [InlineData(4, 23, 0, ImageFrameInspectionStatus.MemoryLimit)]
    public void ExplicitLimitsBoundSelectablePrefix(int frames, long bytes, int count,
        ImageFrameInspectionStatus status)
    {
        using var input = new MemoryStream(Animation("gif"), false);
        var policy = new ImageFramePolicy(2, 2, frames, bytes);
        var info = ImageFrameDecoder.InspectFrames(input, policy, TestContext.Current.CancellationToken);
        Assert.Equal(count, info.FrameCount);
        Assert.Equal(status, info.Status);
        Assert.False(info.IsComplete);
        Assert.NotNull(info.Diagnostic);
        Assert.Equal(0, input.Position);
    }

    /// <summary>Absent indices and insufficient pixel storage reject selected decoding without advancing the source.</summary>
    [Fact]
    public void SelectedIndexAndBudgetAreEnforced()
    {
        using var input = new MemoryStream(Animation("gif"), false);
        var token = TestContext.Current.CancellationToken;
        var enough = new ImageFramePolicy(2, 2, 4, 64);
        var shortBudget = new ImageFramePolicy(2, 2, 4, 24);
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageFrameDecoder.DecodeFrame(input, -1, enough, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageFrameDecoder.DecodeFrame(input, 2, enough, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageFrameDecoder.DecodeFrame(input, 4, enough, token));
        Assert.Throws<NotSupportedException>(() => ImageFrameDecoder.DecodeFrame(input, 1, shortBudget, token));
        Assert.Equal(0, input.Position);
    }

    /// <summary>Malformed later GIF geometry cannot invalidate existing tolerant first-frame APIs or explicit frame zero.</summary>
    [Fact]
    public void MalformedTailDoesNotChangeFirstFrameCompatibility()
    {
        byte[] bytes =
        [
            71, 73, 70, 56, 57, 97, 1, 0, 1, 0, 128, 0, 0, 255, 0, 0, 0, 0, 255,
            44, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 68, 1, 0,
            44, 0, 0, 0, 0, 0, 0, 1, 0, 0, 2, 2, 76, 1, 0, 59
        ];
        using var input = new MemoryStream(bytes, false);
        var token = TestContext.Current.CancellationToken;
        var policy = new ImageFramePolicy(1, 1, 4, 24);
        Assert.True(ImageFrameDecoder.Fits(input, 1, 1, token));
        var existing = ImageFrameDecoder.Decode(input, 1, 1, token);
        var selected = ImageFrameDecoder.DecodeFrame(input, 0, policy, token);
        Assert.Equal(existing.Pixels.ToArray(), selected.Pixels.ToArray());
        Assert.Throws<InvalidDataException>(() => ImageFrameDecoder.InspectFrames(input, policy, token));
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Cancellation during a physical read restores the input and never publishes a partial census or image.</summary>
    /// <param name="inspect">Whether to test structural discovery rather than indexed decoding.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CanceledReadRestoresBorrowedInput(bool inspect)
    {
        using var canceled = new CancellationTokenSource();
        using var input = new ThumbnailCancelAfterReadStream(Animation("gif"), canceled);
        var policy = new ImageFramePolicy(2, 2, 4, 64);
        if (inspect)
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageFrameDecoder.InspectFrames(input, policy, canceled.Token));
        }
        else
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ImageFrameDecoder.DecodeFrame(input, 1, policy, canceled.Token));
        }

        Assert.True(input.ReadCount > 0);
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }

    /// <summary>Creates two independently specified composited canvas images using ordinary format encoders.</summary>
    private static byte[] Animation(string format)
    {
        using var image = new Image<Rgba32>(2, 1, new Rgba32(255, 0, 0, 255));
        using var next = new Image<Rgba32>(2, 1);
        next[0, 0] = new Rgba32(255, 0, 0, 255);
        next[1, 0] = new Rgba32(0, 0, 255, 255);
        image.Frames.AddFrame(next.Frames.RootFrame);
        using var encoded = new MemoryStream();
        switch (format)
        {
            case "gif": image.SaveAsGif(encoded); break;
            case "png":
            case "png-default":
                image.Metadata.GetPngMetadata().AnimateRootFrame = format == "png";
                foreach (var frame in image.Frames)
                {
                    frame.Metadata.GetPngMetadata().BlendMethod = PngBlendMethod.Source;
                }

                image.SaveAsPng(encoded);
                break;
            case "webp":
            case "webp-metadata":
                image.SaveAsWebp(encoded, new WebpEncoder { FileFormat = WebpFileFormatType.Lossless });
                break;
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }

        var bytes = encoded.ToArray();
        return format == "webp-metadata" ? AddWebpMetadata(bytes) : bytes;
    }

    /// <summary>Inserts a nonempty XMP packet between actual WebP frames to distinguish frames from decoder loop iterations.</summary>
    private static byte[] AddWebpMetadata(byte[] source)
    {
        var position = 12;
        while (position + 8 <= source.Length)
        {
            var length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(position + 4)));
            var end = checked(position + 8 + length + (length & 1));
            if (source.AsSpan(position, 4).SequenceEqual("ANMF"u8))
            {
                var packet =
                    "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"/></x:xmpmeta>"u8;
                var chunkLength = 8 + packet.Length + (packet.Length & 1);
                var result = new byte[source.Length + chunkLength];
                source.AsSpan(0, end).CopyTo(result);
                "XMP "u8.CopyTo(result.AsSpan(end));
                BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(end + 4), (uint)packet.Length);
                packet.CopyTo(result.AsSpan(end + 8));
                source.AsSpan(end).CopyTo(result.AsSpan(end + chunkLength));
                result[20] |= 4; // VP8X advertises the added XMP payload.
                BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)result.Length - 8);
                return result;
            }

            position = end;
        }

        throw new InvalidDataException("Fixture encoder omitted its animation frames.");
    }

    /// <summary>Writes two minimal uncompressed grayscale TIFF pages with fixed, independently known IFD offsets.</summary>
    private static byte[] Tiff(bool littleEndian, ushort secondWidth)
    {
        var bytes = new byte[237 + secondWidth];
        bytes[0] = bytes[1] = littleEndian ? (byte)'I' : (byte)'M';
        Write16(bytes.AsSpan(2), 42, littleEndian);
        Write32(bytes.AsSpan(4), 8, littleEndian);
        WritePage(bytes, 8, 1, 236, 122, littleEndian);
        WritePage(bytes, 122, secondWidth, 237, 0, littleEndian);
        bytes.AsSpan(237).Fill(255);
        return bytes;
    }

    /// <summary>Writes a classic TIFF IFD with inline scalar fields and a single grayscale strip.</summary>
    private static void WritePage(byte[] bytes, int offset, ushort width, uint pixelOffset, uint next,
        bool littleEndian)
    {
        Write16(bytes.AsSpan(offset), 9, littleEndian);
        ushort[] tags = [256, 257, 258, 259, 262, 273, 277, 278, 279];
        uint[] values = [width, 1, 8, 1, 1, pixelOffset, 1, 1, width];
        for (var i = 0; i < tags.Length; i++)
        {
            var field = bytes.AsSpan(offset + 2 + i * 12, 12);
            var isOffset = tags[i] == 273;
            Write16(field, tags[i], littleEndian);
            Write16(field[2..], isOffset ? (ushort)4 : (ushort)3, littleEndian);
            Write32(field[4..], 1, littleEndian);
            if (isOffset)
            {
                Write32(field[8..], values[i], littleEndian);
            }
            else
            {
                Write16(field[8..], (ushort)values[i], littleEndian);
            }
        }

        Write32(bytes.AsSpan(offset + 110), next, littleEndian);
    }

    /// <summary>Writes one fixture scalar in the chosen TIFF byte order.</summary>
    private static void Write16(Span<byte> target, ushort value, bool littleEndian)
    {
        if (littleEndian)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(target, value);
        }
        else
        {
            BinaryPrimitives.WriteUInt16BigEndian(target, value);
        }
    }

    /// <summary>Writes one fixture offset in the chosen TIFF byte order.</summary>
    private static void Write32(Span<byte> target, uint value, bool littleEndian)
    {
        if (littleEndian)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(target, value);
        }
        else
        {
            BinaryPrimitives.WriteUInt32BigEndian(target, value);
        }
    }
}
