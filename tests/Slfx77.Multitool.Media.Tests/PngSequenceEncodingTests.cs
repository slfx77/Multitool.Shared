// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks complete PNG sequence output against independent decoded samples and authored chunk controls.</summary>
public sealed class PngSequenceEncodingTests
{
    /// <summary>Every sixteen-bit frame and unreduced timing fraction survives without an external animation encoder.</summary>
    /// <returns>Completion after independent PNG decoding and direct control checks.</returns>
    [Fact]
    public async Task CompleteAnimationRetainsWordsTimingAndRepeatCount()
    {
        var sequence = new PngImageSequence
        {
            Width = 1,
            Height = 1,
            BitsPerSample = 16,
            SourceBitDepth = 16,
            SourceColorType = 6,
            HasAnimation = true,
            AnimateRootFrame = true,
            RepeatCount = 7
        };
        byte[] first = [0x34, 0x12, 0x78, 0x56, 0xbc, 0x9a, 0xff, 0xff];
        byte[] second = [1, 0, 2, 0, 3, 0, 1, 0x80];
        sequence.Frames.Add(new PngImageFrame { Pixels = first, DelayNumerator = 6, DelayDenominator = 60 });
        sequence.Frames.Add(new PngImageFrame { Pixels = second, DelayNumerator = 13, DelayDenominator = 0 });
        using var output = new MemoryStream();

        await RawPngEncoder.EncodeSequenceAsync(sequence, 6, 16, output, TestContext.Current.CancellationToken);

        var bytes = output.ToArray();
        using var decoded = Image.Load<Rgba64>(bytes);
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(new Rgba64(0x1234, 0x5678, 0x9abc, 0xffff), decoded.Frames[0][0, 0]);
        Assert.Equal(new Rgba64(1, 2, 3, 0x8001), decoded.Frames[1][0, 0]);
        var chunks = Chunks(bytes);
        var animation = Assert.Single(chunks, chunk => chunk.Type == "acTL").Data;
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(animation));
        Assert.Equal(7u, BinaryPrimitives.ReadUInt32BigEndian(animation.AsSpan(4)));
        var controls = chunks.Where(chunk => chunk.Type == "fcTL").ToArray();
        Assert.Equal((ushort)6, BinaryPrimitives.ReadUInt16BigEndian(controls[0].Data.AsSpan(20)));
        Assert.Equal((ushort)60, BinaryPrimitives.ReadUInt16BigEndian(controls[0].Data.AsSpan(22)));
        Assert.Equal((ushort)13, BinaryPrimitives.ReadUInt16BigEndian(controls[1].Data.AsSpan(20)));
        Assert.Equal((ushort)0, BinaryPrimitives.ReadUInt16BigEndian(controls[1].Data.AsSpan(22)));
        Assert.All(controls, control => Assert.Equal((byte)0, control.Data[25]));
        Assert.True(output.CanWrite);
        Assert.Equal((byte)0x34, first[0]);
        Assert.Equal((byte)1, second[0]);
    }

    /// <summary>An excluded default image stays before animation control and cannot become an extra animation frame.</summary>
    /// <returns>Completion after independent frame and chunk-order checks.</returns>
    [Fact]
    public async Task SeparateDefaultImageRemainsExcluded()
    {
        var sequence = new PngImageSequence
        {
            Width = 1,
            Height = 1,
            BitsPerSample = 8,
            SourceBitDepth = 8,
            SourceColorType = 6,
            HasAnimation = true,
            AnimateRootFrame = false,
            RepeatCount = 1
        };
        sequence.Frames.Add(new PngImageFrame { Pixels = [255, 0, 0, 255] });
        sequence.Frames.Add(
            new PngImageFrame { Pixels = [0, 0, 255, 255], DelayNumerator = 11, DelayDenominator = 100 });
        using var output = new MemoryStream();

        await RawPngEncoder.EncodeSequenceAsync(sequence, 6, 8, output, TestContext.Current.CancellationToken);

        var bytes = output.ToArray();
        var chunks = Chunks(bytes);
        Assert.True(chunks.FindIndex(chunk => chunk.Type == "IDAT") < chunks.FindIndex(chunk => chunk.Type == "fcTL"));
        Assert.Equal(1u,
            BinaryPrimitives.ReadUInt32BigEndian(Assert.Single(chunks, chunk => chunk.Type == "acTL").Data));
        using var decoded = Image.Load<Rgba32>(bytes);
        Assert.False(decoded.Metadata.GetPngMetadata().AnimateRootFrame);
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(new Rgba32(255, 0, 0, 255), decoded.Frames[0][0, 0]);
        Assert.Equal(new Rgba32(0, 0, 255, 255), decoded.Frames[1][0, 0]);
    }

    /// <summary>Grayscale sixteen-bit output retains sample low bits and does not replace gray metadata with RGB defaults.</summary>
    /// <returns>Completion after grayscale samples and authored metadata are independently checked.</returns>
    [Fact]
    public async Task GrayWordsDensityGammaAndTextRemainExact()
    {
        var sequence = new PngImageSequence
        {
            Width = 1,
            Height = 1,
            BitsPerSample = 16,
            SourceBitDepth = 16,
            SourceColorType = 0
        };
        sequence.Frames.Add(new PngImageFrame { Pixels = [0x34, 0x12, 0x34, 0x12, 0x34, 0x12, 255, 255] });
        byte[] gamma = [0, 0, 0xb1, 0x8f];
        byte[] density = [0, 0, 0x2e, 0x23, 0, 0, 0x17, 0x12, 1];
        var text = Encoding.UTF8.GetBytes("Comment\0authored text");
        sequence.Metadata.Add(("gAMA", gamma));
        sequence.Metadata.Add(("pHYs", density));
        sequence.Metadata.Add(("tEXt", text));
        sequence.MetadataAfterImageData.Add(2);
        using var output = new MemoryStream();

        await RawPngEncoder.EncodeSequenceAsync(sequence, 0, 16, output, TestContext.Current.CancellationToken);

        var bytes = output.ToArray();
        Assert.Equal((byte)16, bytes[24]);
        Assert.Equal((byte)0, bytes[25]);
        using var decoded = Image.Load<L16>(bytes);
        Assert.Equal((ushort)0x1234, decoded[0, 0].PackedValue);
        var chunks = Chunks(bytes);
        Assert.Equal(gamma, Assert.Single(chunks, chunk => chunk.Type == "gAMA").Data);
        Assert.Equal(density, Assert.Single(chunks, chunk => chunk.Type == "pHYs").Data);
        Assert.Equal(text, Assert.Single(chunks, chunk => chunk.Type == "tEXt").Data);
        Assert.True(chunks.FindIndex(chunk => chunk.Type == "tEXt") >
                    chunks.FindLastIndex(chunk => chunk.Type == "IDAT"));
    }

    /// <summary>Deliberate eight-bit processing expands back into sixteen-bit storage without inventing low-order precision.</summary>
    /// <returns>Completion after independently decoding the expanded sample words.</returns>
    [Fact]
    public async Task QuantizedStorageCanRetainSixteenBitContainer()
    {
        var sequence = new PngImageSequence
        {
            Width = 1,
            Height = 1,
            BitsPerSample = 8,
            SourceBitDepth = 16,
            SourceColorType = 6
        };
        sequence.Frames.Add(new PngImageFrame { Pixels = [0x12, 0x34, 0x56, 0x78] });
        using var output = new MemoryStream();

        await RawPngEncoder.EncodeSequenceAsync(sequence, 6, 16, output, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba64>(output.ToArray());
        Assert.Equal(new Rgba64(0x1212, 0x3434, 0x5656, 0x7878), decoded[0, 0]);
    }

    /// <summary>A canceled physical write stops encoding while leaving borrowed output and owned canvases accessible.</summary>
    /// <returns>Completion after the exact cancellation token and owners are checked.</returns>
    [Fact]
    public async Task CancellationRetainsBorrowedOutputAndFrames()
    {
        var sequence = new PngImageSequence { Width = 1, Height = 1, BitsPerSample = 8 };
        byte[] pixels = [1, 2, 3, 255];
        sequence.Frames.Add(new PngImageFrame { Pixels = pixels });
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var output = new PngCancelAfterWriteStream(cancellation);

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RawPngEncoder.EncodeSequenceAsync(sequence, 6, 8, output, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.True(output.CanWrite);
        Assert.True(output.Length > 0);
        Assert.Same(pixels, sequence.Frames[0].Pixels);
    }

    /// <summary>Reads only the test output's length-framed chunks, independently of the production PNG writer.</summary>
    /// <param name="png">A small complete PNG produced by the tested encoder.</param>
    /// <returns>Owned test chunk payloads in physical order.</returns>
    private static List<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        var chunks = new List<(string Type, byte[] Data)>();
        var offset = 8;
        while (offset < png.Length)
        {
            var count = checked((int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset)));
            chunks.Add((Encoding.ASCII.GetString(png, offset + 4, 4), png.AsSpan(offset + 8, count).ToArray()));
            offset = checked(offset + count + 12);
        }

        Assert.Equal(png.Length, offset);
        return chunks;
    }
}
