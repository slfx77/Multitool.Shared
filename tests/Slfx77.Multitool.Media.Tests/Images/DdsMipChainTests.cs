// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks authored DDS mip extents, selected-only reads and borrowed lifetime using small independent fixtures.</summary>
public sealed class DdsMipChainTests
{
    private static readonly int[] HalvedAxisSizes = [8, 4, 2, 1];

    /// <summary>Metadata reads only the DX10 header and preserves the embedded DDS origin and exact source declarations.</summary>
    [Fact]
    public void InspectionReadsOnlyHeadersAndRestoresEmbeddedOrigin()
    {
        var header = Header(8, 4, 3, 148);
        Write(header, 8, 0x20000);
        Write(header, 80, 4);
        "DX10"u8.CopyTo(header.AsSpan(84));
        Write(header, 128, 72);
        Write(header, 132, 3);
        Write(header, 140, 1);
        Write(header, 144, 3);
        using var stream = new DdsMipReadStream(11 + 148 + 32, (11, header)) { Position = 11, MaximumRead = 7 };

        var info = DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken);

        Assert.Equal(11, stream.Position);
        Assert.False(stream.Disposed);
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.All(stream.Reads, read => Assert.InRange(read.Offset + read.Count, 11, 159));
        Assert.Equal(3u, info.DeclaredMipCount);
        Assert.True(info.HasMipCountFlag);
        Assert.Equal(SceneColorSpace.Srgb, info.ColorSpace);
        Assert.Equal(SceneAlphaMeaning.Opaque, info.AlphaMode);
        Assert.Equal(DdsImageFormatIds.Bc1Srgb, info.FormatId);
        Assert.Equal(new[] { (0, 8, 4, 16L, 148L, 16L), (1, 4, 2, 8L, 164L, 8L), (2, 2, 1, 8L, 172L, 8L) },
            info.Levels.Select(level => (level.Level, level.Width, level.Height, level.RowPitch, level.EncodedOffset,
                level.EncodedLength)));
    }

    /// <summary>Each block family decodes the selected authored bytes while never reading the larger preceding level.</summary>
    [Theory]
    [InlineData("DXT1", 0, 255, 0)]
    [InlineData("DXT3", 0, 255, 0)]
    [InlineData("DXT5", 0, 255, 0)]
    [InlineData("ATI1", 37, 0, 0)]
    [InlineData("ATI2", 37, 91, 0)]
    public void SelectedBlockLevelUsesItsOwnPayload(string code, int red, int green, int blue)
    {
        var blockBytes = code is "DXT1" or "ATI1" ? 8 : 16;
        var header = BlockHeader(9, 5, 3, code);
        var selected = Block(code, true);
        using var stream = new DdsMipReadStream(128 + 8 * blockBytes, (0, header), (128 + 6 * blockBytes, selected));

        var image = DdsImageDecoder.DecodeLevel(stream, 1, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(4, image.Width);
        Assert.Equal(2, image.Height);
        for (var pixel = 0; pixel < 8; pixel++)
        {
            Assert.Equal(new byte[] { (byte)red, (byte)green, (byte)blue, 255 },
                image.Pixels.Slice(pixel * 4, 4).ToArray());
        }

        Assert.Equal(128 + blockBytes, stream.Reads.Sum(read => read.Count));
        Assert.All(stream.Reads.Where(read => read.Offset >= 128),
            read => Assert.InRange(read.Offset, 128 + 6 * blockBytes, 128 + 7 * blockBytes - 1));
        Assert.Equal(0, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Packed lower levels use the existing nearest-integer component normalization and tight declared extents.</summary>
    [Fact]
    public void PackedLevelsPreserveDecoderArithmeticAndTopApiParity()
    {
        var header = PackedHeader(4, 2, 3, 16);
        Write(header, 92, 0xF800);
        Write(header, 96, 0x07E0);
        Write(header, 100, 0x001F);
        byte[] bytes = [.. header, .. new byte[16], 0, 0x18, 0xE0, 3, 0x1F, 0];
        using var stream = new DdsMipReadStream(bytes.Length, (0, bytes));
        var original = bytes.ToArray();

        var image = DdsImageDecoder.DecodeLevel(stream, 1, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 25, 0, 0, 255, 0, 125, 0, 255 }, image.Pixels.ToArray());
        Assert.Equal(
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray(),
            DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: TestContext.Current.CancellationToken).Pixels
                .ToArray());
        Assert.Equal(original, bytes);
        Assert.Equal(0, stream.Position);
    }

    /// <summary>An axis already at one remains one while the other dimension reaches its smallest authored level.</summary>
    [Theory]
    [InlineData(1, 8)]
    [InlineData(8, 1)]
    public void OneTexelAxesDoNotDisappear(int width, int height)
    {
        var header = PackedHeader(width, height, 4, 32);
        using var stream = new DdsMipReadStream(188, (0, header), (184, new byte[] { 9, 8, 7, 6 }));
        var info = DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken);
        Assert.Equal(new long[] { 128, 160, 176, 184 }, info.Levels.Select(level => level.EncodedOffset));
        Assert.Equal(HalvedAxisSizes, info.Levels.Select(level => Math.Max(level.Width, level.Height)));
        Assert.All(info.Levels, level => Assert.Equal(1, Math.Min(level.Width, level.Height)));
        Assert.Equal(new byte[] { 9, 8, 7, 6 },
            DdsImageDecoder.DecodeLevel(stream, 3, cancellationToken: TestContext.Current.CancellationToken).Pixels
                .ToArray());
    }

    /// <summary>Unspecified mip counts do not infer extra levels from trailing bytes.</summary>
    [Fact]
    public void ZeroCountEstablishesOnlyTopLevel()
    {
        var header = PackedHeader(2, 1, 0, 32);
        using var stream = new DdsMipReadStream(256, (0, header));
        var info = DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken);
        Assert.Single(info.Levels);
        Assert.Equal(0u, info.DeclaredMipCount);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsImageDecoder.DecodeLevel(stream, 1, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>New chain inspection rejects missing declared levels without changing the legacy top-only API.</summary>
    [Fact]
    public void TruncatedChainRetainsLegacyTopLevelCompatibility()
    {
        byte[] bytes = [.. BlockHeader(4, 4, 3, "DXT1"), .. Block("DXT1", true)];
        Assert.Equal(3u, DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken).DeclaredMipCount);
        Assert.Equal(64,
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.Length);
        using var stream = new DdsMipReadStream(bytes.Length + 5, (5, bytes)) { Position = 5 };
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken));
        Assert.Equal(5, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Single-level row padding is skipped without reading or allocating it; multi-level alignment is not guessed.</summary>
    [Fact]
    public void PaddingIsSkippedButAmbiguousChainsAreRejected()
    {
        const int pitch = 16 * 1024 * 1024;
        var header = PackedHeader(1, 2, 1, 24);
        Write(header, 8, 8);
        Write(header, 20, pitch);
        using var stream = new DdsMipReadStream(128L + 2L * pitch, (0, header),
            (128, new byte[] { 1, 2, 3 }), (128L + pitch, new byte[] { 4, 5, 6 }));

        var image = DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 1, 2, 3, 255, 4, 5, 6, 255 }, image.Pixels.ToArray());
        Assert.Equal(134, stream.Reads.Sum(read => read.Count));
        Assert.InRange(stream.MaximumRequest, 1, 128);
        Write(header, 28, 2);
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>
    ///     A tiny authored mip after more than two gigabytes is addressable without buffering or decoding preceding
    ///     levels.
    /// </summary>
    [Fact]
    public void LargeOffsetsDoNotRequireLargePayloadAllocations()
    {
        const int width = 1 << 29;
        const long payloadLength = ((1L << 30) - 1) * 4;
        var header = PackedHeader(width, 1, 30, 32);
        using var stream = new DdsMipReadStream(128 + payloadLength, (0, header),
            (128 + payloadLength - 4, new byte[] { 3, 5, 7, 11 }));
        var info = DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken);
        Assert.True(info.Levels[^1].EncodedOffset > int.MaxValue);
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: TestContext.Current.CancellationToken));
        stream.Reads.Clear();

        var image = DdsImageDecoder.DecodeLevel(stream, 29, 4, TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 3, 5, 7, 11 }, image.Pixels.ToArray());
        Assert.Equal(132, stream.Reads.Sum(read => read.Count));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Tile boundaries and partial block rows copy into their correct output rows with bounded read requests.</summary>
    [Fact]
    public void WideBlockRowsAreReadAsBoundedTiles()
    {
        const int width = 5001;
        const int blocksWide = (width + 3) / 4;
        var payload = new byte[blocksWide * 16 * 2];
        for (var row = 0; row < 2; row++)
        for (var block = 0; block < blocksWide; block++)
        {
            Block("DXT5", row == 0).CopyTo(payload, (row * blocksWide + block) * 16);
        }

        var header = BlockHeader(width, 5, 1, "DXT5");
        using var stream = new DdsMipReadStream(128 + payload.Length, (0, header), (128, payload));

        var image = DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: TestContext.Current.CancellationToken);

        Assert.InRange(stream.MaximumRequest, 1, 16 * 1024);
        Assert.Equal(128 + payload.Length, stream.Reads.Sum(read => read.Count));
        for (var y = 0; y < 5; y++)
        {
            foreach (var x in new[] { 0, 4095, 4096, width - 1 })
            {
                Assert.Equal(y < 4 ? new byte[] { 0, 255, 0, 255 } : new byte[] { 255, 0, 0, 255 },
                    image.Pixels.Slice((y * width + x) * 4, 4).ToArray());
            }
        }
    }

    /// <summary>Cancellation immediately after a header or pixel read restores the borrowed source before propagating.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAfterSourceReadRestoresOwnership(bool duringPixels)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var header = PackedHeader(1, 1, 1, 32);
        using var stream = new DdsMipReadStream(139, (7, header)) { Position = 7, MaximumRead = 5 };
        stream.AfterRead = () =>
        {
            if (!duringPixels || stream.Reads[^1].Offset >= 135)
            {
                cancellation.Cancel();
            }
        };

        Assert.Throws<OperationCanceledException>(() =>
            DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: cancellation.Token));

        Assert.Equal(7, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Budget, absent-level, premature end and read failures do not leave a borrowed cursor or dispose its source.</summary>
    [Fact]
    public void FailuresRetainBorrowedSourceAndReadBudgets()
    {
        var header = PackedHeader(2, 1, 1, 32);
        using var stream = new DdsMipReadStream(141, (5, header)) { Position = 5 };
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.DecodeLevel(stream, 0, 7, TestContext.Current.CancellationToken));
        Assert.Equal(128, stream.Reads.Sum(read => read.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsImageDecoder.DecodeLevel(stream, -1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsImageDecoder.DecodeLevel(stream, 0, 0, TestContext.Current.CancellationToken));
        stream.ReadableLength = 135;
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.DecodeLevel(stream, 0, cancellationToken: TestContext.Current.CancellationToken));
        stream.AfterRead = () => throw new IOException("Fixture read failure.");
        Assert.Throws<IOException>(() =>
            DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken));
        Assert.Equal(5, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>Unsupported surface kinds remain explicit in the new metadata API instead of becoming mip chains.</summary>
    [Theory]
    [InlineData(112, 0x200u)]
    [InlineData(24, 2u)]
    [InlineData(140, 2u)]
    public void UnsupportedSurfacesRemainRejected(int offset, uint value)
    {
        var header = Header(1, 1, 1, 148);
        Write(header, 80, 4);
        "DX10"u8.CopyTo(header.AsSpan(84));
        Write(header, 128, 28);
        Write(header, 132, 3);
        Write(header, 140, 1);
        Write(header, offset, value);
        using var stream = new DdsMipReadStream(152, (0, header));
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Writes minimal documented DDS header fields without using production serializers.</summary>
    private static byte[] Header(int width, int height, uint levels, int size = 128)
    {
        var bytes = new byte[size];
        "DDS "u8.CopyTo(bytes);
        Write(bytes, 4, 124);
        Write(bytes, 12, (uint)height);
        Write(bytes, 16, (uint)width);
        Write(bytes, 28, levels);
        Write(bytes, 76, 32);
        return bytes;
    }

    /// <summary>Adds an explicit legacy block identity to an independently written header.</summary>
    private static byte[] BlockHeader(int width, int height, uint levels, string code)
    {
        var bytes = Header(width, height, levels);
        Write(bytes, 80, 4);
        Encoding.ASCII.GetBytes(code, bytes.AsSpan(84, 4));
        return bytes;
    }

    /// <summary>Builds little-endian RGB or RGBA masks; sixteen-bit tests replace its channel masks explicitly.</summary>
    private static byte[] PackedHeader(int width, int height, uint levels, int bits)
    {
        var bytes = Header(width, height, levels);
        Write(bytes, 80, bits == 32 ? 0x41u : 0x40u);
        Write(bytes, 88, (uint)bits);
        Write(bytes, 92, 0xFF);
        Write(bytes, 96, 0xFF00);
        Write(bytes, 100, bits >= 24 ? 0xFF0000u : 0);
        Write(bytes, 104, bits == 32 ? 0xFF000000u : 0);
        return bytes;
    }

    /// <summary>Produces constant RGB565 color or independent BC4/BC5 channel samples with full alpha.</summary>
    private static byte[] Block(string code, bool green)
    {
        var bytes = new byte[code is "DXT1" or "ATI1" ? 8 : 16];
        if (code is "ATI1" or "ATI2")
        {
            bytes[0] = 37;
            if (code == "ATI2")
            {
                bytes[8] = 91;
            }
        }
        else
        {
            var offset = code == "DXT1" ? 0 : 8;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), green ? (ushort)0x07E0 : (ushort)0xF800);
            if (code == "DXT3")
            {
                bytes.AsSpan(0, 8).Fill(255);
            }

            if (code == "DXT5")
            {
                bytes[0] = 255;
            }
        }

        return bytes;
    }

    /// <summary>Writes a little-endian fixture header field.</summary>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }
}
