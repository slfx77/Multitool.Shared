// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Processing.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks signed palette mathematics, exact format admission and bounded borrowed-source decoding.</summary>
public sealed class DdsBc5SnormTests
{
    /// <summary>Both containers decode independent signed lanes using all eight selectors and preserve original bytes.</summary>
    /// <param name="dx10">Whether the header uses DXGI84 rather than the BC5S FourCC.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedSelectorsPreserveDataDomainAndOwnedPixels(bool dx10)
    {
        var block = Block(100, -33, -128, 64, pixel => pixel % 8, pixel => 7 - pixel % 8);
        byte[] bytes = [.. Header(4, 4, dx10), .. block];
        var original = bytes.ToArray();
        var token = TestContext.Current.CancellationToken;
        var metadata = DdsImageDecoder.InspectBc5Snorm(bytes, token);
        var image = DdsImageDecoder.DecodeRgbaFloat(bytes, 256, token);
        using var stream = new DdsMipReadStream(bytes.Length + 7, (7, bytes)) { Position = 7, MaximumRead = 3 };
        var streamed = DdsImageDecoder.DecodeRgbaFloat(stream, 256, token);

        // Independently expanded rational tables, evaluated with decimal arithmetic before the Float32 assertion.
        decimal[] red = [100m / 127, -33m / 127, 567m / 889, 434m / 889, 301m / 889, 168m / 889, 35m / 889, -98m / 889];
        decimal[] green = [-1, 64m / 127, -444m / 635, -253m / 635, -62m / 635, 129m / 635, -1, 1];
        for (var pixel = 0; pixel < 16; pixel++)
        {
            AssertPixel(image, pixel, (float)red[pixel % 8], (float)green[7 - pixel % 8]);
        }

        Assert.Equal(dx10 ? DdsImageFormatIds.Bc5Snorm : DdsImageFormatIds.Bc5S, metadata.FormatId);
        Assert.Equal("RG", metadata.StoredChannels);
        Assert.Equal("BC5", metadata.Compression);
        Assert.Equal(8, metadata.BitsPerPixel);
        Assert.Equal(image.Pixels.ToArray(), streamed.Pixels.ToArray());
        Assert.Equal(original, bytes);
        Assert.Equal(7, stream.Position);
        Assert.False(stream.Disposed);
        bytes.AsSpan().Clear();
        AssertPixel(image, 0, (float)red[0], 1);
        Assert.Equal(image.Pixels.ToArray(), streamed.Pixels.ToArray());
    }

    /// <summary>Palette mode compares original signed bytes even when both endpoint values clamp to minus one.</summary>
    [Fact]
    public void Minus128ClampingDoesNotChangeStoredEndpointOrdering()
    {
        byte[] bytes = [.. Header(4, 4, false), .. Block(-127, -128, -128, -127, p => p % 8, p => p % 8)];
        var image = DdsImageDecoder.DecodeRgbaFloat(bytes, 256, TestContext.Current.CancellationToken);
        for (var pixel = 0; pixel < 16; pixel++)
        {
            AssertPixel(image, pixel, -1, pixel % 8 == 7 ? 1 : -1);
        }
    }

    /// <summary>The shared source-equation kernel requires exact separate buffers and leaves them untouched on early refusal.</summary>
    [Fact]
    public void BlockKernelHasExplicitBufferAndPrecisionBoundaries()
    {
        var block = Block(100, -33, -128, 64, p => p % 8, p => 7 - p % 8);
        var original = block.ToArray();
        var output = Enumerable.Repeat(double.NaN, 64).ToArray();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => Bc5SnormBlockDecoder.Decode(block.AsSpan(0, 15), output, token));
        Assert.Throws<ArgumentException>(() => Bc5SnormBlockDecoder.Decode(block, output.AsSpan(0, 63), token));
        Assert.Throws<ArgumentException>(() => Bc5SnormBlockDecoder.Decode(
            MemoryMarshal.AsBytes(output.AsSpan())[..16], output, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => Bc5SnormBlockDecoder.Decode(block, output, cancellation.Token));
        Assert.All(output, value => Assert.True(double.IsNaN(value)));

        Bc5SnormBlockDecoder.Decode(block, output, token);
        decimal[] red = [100m / 127, -33m / 127, 567m / 889, 434m / 889, 301m / 889, 168m / 889, 35m / 889, -98m / 889];
        decimal[] green = [-1, 64m / 127, -444m / 635, -253m / 635, -62m / 635, 129m / 635, -1, 1];
        for (var pixel = 0; pixel < 16; pixel++)
        {
            Assert.InRange(Math.Abs(output[pixel * 4] - (double)red[pixel % 8]), 0, Math.ScaleB(1d, -53));
            Assert.InRange(Math.Abs(output[pixel * 4 + 1] - (double)green[7 - pixel % 8]), 0, Math.ScaleB(1d, -53));
            Assert.Equal(0d, output[pixel * 4 + 2]);
            Assert.Equal(1d, output[pixel * 4 + 3]);
        }

        Assert.Equal(original, block);
    }

    /// <summary>Partial right/bottom blocks consume the original four-wide selector grid without moving valid texels.</summary>
    [Fact]
    public void ClippedBlocksKeepTheirOriginalSelectorCoordinates()
    {
        var blocks = Enumerable.Range(0, 4)
            .SelectMany(block => Block(127, -127, -127, 127, p => (p + block) % 8, p => (p * 3 + block) % 8))
            .ToArray();
        byte[] bytes = [.. Header(5, 5, false), .. blocks];
        var image = DdsImageDecoder.DecodeRgbaFloat(bytes, 400, TestContext.Current.CancellationToken);
        float[] red =
        [
            1, -1, (float)(5m / 7), (float)(3m / 7), (float)(1m / 7), (float)(-1m / 7), (float)(-3m / 7),
            (float)(-5m / 7)
        ];
        float[] green = [-1, 1, -0.6f, -0.2f, 0.2f, 0.6f, -1, 1];
        for (var y = 0; y < 5; y++)
        for (var x = 0; x < 5; x++)
        {
            var block = y / 4 * 2 + x / 4;
            var selectorPosition = y % 4 * 4 + x % 4;
            AssertPixel(image, y * 5 + x, red[(selectorPosition + block) % 8],
                green[(selectorPosition * 3 + block) % 8]);
        }
    }

    /// <summary>Wide images preserve span/stream parity through tile boundaries while source read requests stay bounded.</summary>
    [Fact]
    public void StreamReadsAreBoundedAcrossWideAndPartialTiles()
    {
        const int width = 4097;
        const int height = 5;
        var blocks = Enumerable.Range(0, 1025 * 2)
            .SelectMany(block => Block(127, -127, -127, 127, p => (p + block) % 8, p => (p * 3 + block) % 8))
            .ToArray();
        byte[] bytes = [.. Header(width, height, true), .. blocks];
        using var stream = new DdsMipReadStream(bytes.Length + 11, (11, bytes)) { Position = 11, MaximumRead = 7919 };
        var token = TestContext.Current.CancellationToken;
        var image = DdsImageDecoder.DecodeRgbaFloat(stream, width * height * 16L, token);
        var spanImage = DdsImageDecoder.DecodeRgbaFloat(bytes, width * height * 16L, token);
        Assert.Equal(spanImage.Pixels.ToArray(), image.Pixels.ToArray());
        Assert.Equal(16 * 1024, stream.MaximumRequest);
        Assert.Equal(bytes.Length, stream.Reads.Sum(read => read.Count));
        Assert.Equal(11, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Signed metadata is explicit and never makes generic inspection or unsigned decoders accept the sample domain.</summary>
    /// <param name="dx10">The signed container spelling.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsignedEntryPointsStillRejectSignedStorage(bool dx10)
    {
        byte[] bytes = [.. Header(1, 1, dx10), .. new byte[16]];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.Inspect(bytes, token));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.InspectHeader(bytes, token));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.Decode(bytes, cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeRgba16(bytes, cancellationToken: token));
        using var stream = new DdsMipReadStream(bytes.Length, (0, bytes));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.InspectMipChain(stream, token));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: token));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Only the two explicit signed-BC5 identities enter the Float32 decoder; neighboring storage stays distinct.</summary>
    /// <param name="dx10">Whether the mutated identity is DXGI or FourCC.</param>
    /// <param name="format">A similar but unsupported identity.</param>
    [Theory]
    [InlineData(true, 83u)]
    [InlineData(true, 82u)]
    [InlineData(true, 81u)]
    [InlineData(true, 31u)]
    [InlineData(false, 0x55354342u)]
    [InlineData(false, 0x53344342u)]
    public void OtherNumericDomainsAreNotSignedBc5Aliases(bool dx10, uint format)
    {
        byte[] bytes = [.. Header(4, 4, dx10), .. new byte[64]];
        Write(bytes, dx10 ? 128 : 84, format);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.InspectBc5Snorm(bytes, token));
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeRgbaFloat(bytes, cancellationToken: token));
    }

    /// <summary>Top-only decoding permits absent tails, while complete-chain admission does not invent missing levels.</summary>
    [Fact]
    public void MipInspectionAndSelectedReadsKeepIndependentExtentRules()
    {
        byte[] top = [.. Header(8, 4, false, 4), .. new byte[32]];
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(512, DdsImageDecoder.DecodeRgbaFloat(top, 512, token).Pixels.Length);
        using var missing = new DdsMipReadStream(top.Length, (0, top));
        Assert.Equal(512, DdsImageDecoder.DecodeRgbaFloat(missing, 512, token).Pixels.Length);
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.InspectBc5SnormMipChain(missing, token));
        Assert.Equal(0, missing.Position);

        var last = Block(127, -127, -127, 127, _ => 0, _ => 1);
        using var complete = new DdsMipReadStream(7 + 128 + 80, (7, Header(8, 4, false, 4)), (7 + 192, last))
            { Position = 7 };
        var chain = DdsImageDecoder.InspectBc5SnormMipChain(complete, token);
        Assert.Equal(new long[] { 128, 160, 176, 192 }, chain.Levels.Select(level => level.EncodedOffset));
        Assert.Equal(new long[] { 32, 16, 16, 16 }, chain.Levels.Select(level => level.EncodedLength));
        Assert.Equal(128, complete.Reads.Sum(read => read.Count));
        complete.Reads.Clear();
        var image = DdsImageDecoder.DecodeRgbaFloatLevel(complete, 3, 16, token);
        AssertPixel(image, 0, 1, 1);
        Assert.Equal(144, complete.Reads.Sum(read => read.Count));
        Assert.Equal(7 + 192, complete.Reads[^1].Offset);
        Assert.Equal(7, complete.Position);
        Assert.False(complete.Disposed);
        Assert.Throws<ArgumentOutOfRangeException>(() => DdsImageDecoder.DecodeRgbaFloatLevel(complete, 4, 16, token));
    }

    /// <summary>Large untouched levels retain 64-bit extents while a tiny selected level reads only its own block.</summary>
    [Fact]
    public void SelectedMipBeyondFourGiBDoesNotAllocateSkippedLevels()
    {
        // Levels 0..14 sum 4^16 + ... + 4^2 bytes; levels 15 and 16 each occupy one 16-byte block.
        const long lastOffset = 5_726_623_200;
        var last = Block(-127, 127, 127, -127, _ => 0, _ => 0);
        using var stream = new DdsMipReadStream(13 + lastOffset + 16,
            (13, Header(65536, 65536, false, 17)), (13 + lastOffset, last)) { Position = 13 };
        var token = TestContext.Current.CancellationToken;
        var image = DdsImageDecoder.DecodeRgbaFloatLevel(stream, 16, 16, token);
        AssertPixel(image, 0, -1, 1);
        Assert.Equal(144, stream.Reads.Sum(read => read.Count));
        Assert.Equal(13 + lastOffset, stream.Reads[^1].Offset);
        Assert.Equal(13, stream.Position);
        stream.Reads.Clear();
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgbaFloat(stream, long.MaxValue, token));
        Assert.Equal(128, stream.Reads.Sum(read => read.Count));
        Assert.Equal(13, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Insufficient output budgets reject before payload reads; late source faults preserve exception and ownership.</summary>
    [Fact]
    public void BudgetsAndReadFailuresDoNotPublishOrLoseBorrowedSources()
    {
        byte[] bytes = [.. Header(1, 1, true), .. new byte[16]];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => DdsImageDecoder.DecodeRgbaFloat(bytes, 0, token));
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgbaFloat(bytes, 15, token));
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.DecodeRgbaFloat(bytes.AsSpan(0, bytes.Length - 1), 16, token));
        using var stream = new DdsMipReadStream(bytes.Length + 3, (3, bytes)) { Position = 3 };
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgbaFloat(stream, 15, token));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.Equal(3, stream.Position);
        stream.ReadableLength = stream.Length - 1;
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.DecodeRgbaFloat(stream, 16, token));
        Assert.Equal(3, stream.Position);
        stream.ReadableLength = stream.Length;
        var failure = new IOException("Original read failure.");
        stream.AfterRead = () => throw failure;
        Assert.Same(failure, Assert.Throws<IOException>(() => DdsImageDecoder.DecodeRgbaFloat(stream, 16, token)));
        Assert.Equal(3, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Invalid surface and alpha declarations cannot bypass the shared header admission through the signed API.</summary>
    /// <param name="offset">Header field offset.</param>
    /// <param name="value">Unsupported declaration.</param>
    [Theory]
    [InlineData(112, 0x200u)]
    [InlineData(24, 2u)]
    [InlineData(132, 4u)]
    [InlineData(136, 4u)]
    [InlineData(140, 2u)]
    [InlineData(144, 2u)]
    [InlineData(144, 4u)]
    public void UnsupportedSurfaceOrAlphaIsRefused(int offset, uint value)
    {
        byte[] bytes = [.. Header(1, 1, true), .. new byte[16]];
        Write(bytes, offset, value);
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.DecodeRgbaFloat(bytes, 16, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed dimensions, header lengths and mip declarations are rejected before output allocation.</summary>
    /// <param name="offset">Header field offset.</param>
    /// <param name="value">Invalid declaration.</param>
    [Theory]
    [InlineData(4, 123u)]
    [InlineData(76, 31u)]
    [InlineData(12, 0u)]
    [InlineData(16, 0u)]
    [InlineData(28, 3u)]
    [InlineData(140, 0u)]
    public void MalformedHeadersAreRefused(int offset, uint value)
    {
        byte[] bytes = [.. Header(1, 1, true), .. new byte[16]];
        Write(bytes, offset, value);
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.DecodeRgbaFloat(bytes, 16, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation before access or after header/payload reads returns no image and restores source position.</summary>
    /// <param name="afterReads">Zero cancels before access; other values cancel after that read count.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void CancellationPreservesBorrowedPosition(int afterReads)
    {
        byte[] bytes = [.. Header(4, 4, true), .. new byte[16]];
        using var cancellation = new CancellationTokenSource();
        using var stream = new DdsMipReadStream(bytes.Length + 5, (5, bytes)) { Position = 5 };
        stream.AfterRead = () =>
        {
            if (stream.Reads.Count == afterReads)
            {
                cancellation.Cancel();
            }
        };
        if (afterReads == 0)
        {
            cancellation.Cancel();
        }

        Assert.Throws<OperationCanceledException>(() =>
            DdsImageDecoder.DecodeRgbaFloat(stream, 256, cancellation.Token));
        Assert.Equal(afterReads, stream.Reads.Count);
        Assert.Equal(5, stream.Position);
        Assert.False(stream.Disposed);
        Assert.Throws<OperationCanceledException>(() =>
            DdsImageDecoder.DecodeRgbaFloat(bytes, 256, cancellation.Token));
    }

    /// <summary>Writes an independently specified single-surface BC5 header, optionally declaring authored lower levels.</summary>
    private static byte[] Header(int width, int height, bool dx10, uint mips = 1)
    {
        var result = new byte[dx10 ? 148 : 128];
        "DDS "u8.CopyTo(result);
        Write(result, 4, 124);
        Write(result, 8, 0x21007);
        Write(result, 12, (uint)height);
        Write(result, 16, (uint)width);
        Write(result, 28, mips);
        Write(result, 76, 32);
        Write(result, 80, 4);
        (dx10 ? "DX10"u8 : "BC5S"u8).CopyTo(result.AsSpan(84));
        Write(result, 108, 0x1000);
        if (dx10)
        {
            Write(result, 128, 84);
            Write(result, 132, 3);
            Write(result, 140, 1);
        }

        return result;
    }

    /// <summary>Writes the two endpoint pairs and selector planes independently of the production decoder.</summary>
    private static byte[] Block(int red0, int red1, int green0, int green1, Func<int, int> red, Func<int, int> green)
    {
        var result = new byte[16];
        result[0] = unchecked((byte)red0);
        result[1] = unchecked((byte)red1);
        result[8] = unchecked((byte)green0);
        result[9] = unchecked((byte)green1);
        for (var pixel = 0; pixel < 16; pixel++)
        for (var bit = 0; bit < 3; bit++)
        {
            var destinationBit = pixel * 3 + bit;
            result[2 + destinationBit / 8] |= (byte)(((red(pixel) >> bit) & 1) << (destinationBit % 8));
            result[10 + destinationBit / 8] |= (byte)(((green(pixel) >> bit) & 1) << (destinationBit % 8));
        }

        return result;
    }

    /// <summary>Checks the exact stored Float32 lanes, including absent-channel defaults.</summary>
    private static void AssertPixel(LinearRgbaImage image, int index, float red, float green)
    {
        var bytes = image.Pixels.Span.Slice(index * 16, 16);
        Assert.Equal(red, BinaryPrimitives.ReadSingleLittleEndian(bytes));
        Assert.Equal(green, BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]));
        Assert.Equal(0f, BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));
        Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(bytes[12..]));
    }

    /// <summary>Stores one independent little-endian header field.</summary>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }
}
