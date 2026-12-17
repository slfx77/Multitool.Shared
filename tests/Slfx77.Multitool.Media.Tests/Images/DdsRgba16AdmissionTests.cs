// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks wide DDS metadata admission without allowing eight-bit consumers to narrow its samples.</summary>
public sealed class DdsRgba16AdmissionTests
{
    /// <summary>Inspection reads only headers and restores the caller's offset while describing every eight-byte texel.</summary>
    [Fact]
    public void MetadataRetainsWideChannelsAndBorrowedPosition()
    {
        var header = Header();
        using var stream = new DdsMipReadStream(7 + 148 + 168, (7, header)) { Position = 7 };
        var chain = DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken);

        Assert.Equal(DdsImageFormatIds.Rgba16Unorm, chain.FormatId);
        Assert.Equal(64, chain.BitsPerPixel);
        Assert.Equal("none", chain.Compression);
        Assert.Equal(SceneAlphaMeaning.Straight, chain.AlphaMode);
        Assert.Equal(new long[] { 148, 276, 308 }, chain.Levels.Select(level => level.EncodedOffset));
        Assert.Equal(new long[] { 128, 32, 8 }, chain.Levels.Select(level => level.EncodedLength));
        Assert.Equal(new long[] { 32, 16, 8 }, chain.Levels.Select(level => level.RowPitch));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.Equal(7, stream.Position);
        Assert.False(stream.Disposed);
    }

    /// <summary>RGBA8 APIs reject narrowing while the model writer admits separate precision-preserving PNG preparation.</summary>
    [Fact]
    public void NarrowConsumersRequireAnExplicitPrecisionPath()
    {
        byte[] bytes = [.. Header(), .. new byte[168]];
        var token = TestContext.Current.CancellationToken;
        Assert.Equal("RGBA", DdsImageDecoder.Inspect(bytes, token).StoredChannels);
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.Decode(bytes, cancellationToken: token));
        using var stream = new DdsMipReadStream(bytes.Length + 5, (5, bytes)) { Position = 5 };
        Assert.Throws<NotSupportedException>(() => DdsImageDecoder.DecodeLevel(stream, 2, cancellationToken: token));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.Equal(5, stream.Position);
        Assert.False(stream.Disposed);

        var image = new SceneImage("wide", new SceneImageSource("DDS",
            new SceneTextureDescriptor(4, 4, bitsPerPixel: 64), new SceneImagePayload("DDS", bytes)));
        var plan = ModelGltfImages.Plan(image, 0, token);
        Assert.True(plan.IsSupported);
        Assert.False(plan.CanPreparePixels);
        Assert.Equal("image.dds-higher-precision", plan.PixelLimitationCode);
    }

    /// <summary>Similar-width integer, signed, floating-point and typeless layouts are not aliases for UNORM.</summary>
    /// <param name="format">A neighboring DXGI format whose interpretation is unsupported.</param>
    [Theory]
    [InlineData(9u)]
    [InlineData(10u)]
    [InlineData(12u)]
    [InlineData(13u)]
    [InlineData(14u)]
    public void NeighboringFormatsRemainUnsupported(uint format)
    {
        var header = Header();
        Write(header, 128, format);
        using var stream = new DdsMipReadStream(316, (0, header));
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>A missing final wide channel byte invalidates the chain without reading its pixel payload.</summary>
    [Fact]
    public void TruncatedWideMipDoesNotPassAdmission()
    {
        using var stream = new DdsMipReadStream(315, (0, Header()));
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.InspectMipChain(stream, TestContext.Current.CancellationToken));
        Assert.Equal(148, stream.Reads.Sum(read => read.Count));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Creates an independent DX10 header for a four-by-four, two-by-two, one-by-one straight RGBA16 chain.</summary>
    /// <returns>Only the 148 header bytes, with no pixel allocations.</returns>
    private static byte[] Header()
    {
        var bytes = new byte[148];
        "DDS "u8.CopyTo(bytes);
        Write(bytes, 4, 124);
        Write(bytes, 8, 0x2100F);
        Write(bytes, 12, 4);
        Write(bytes, 16, 4);
        Write(bytes, 20, 32);
        Write(bytes, 28, 3);
        Write(bytes, 76, 32);
        Write(bytes, 80, 4);
        "DX10"u8.CopyTo(bytes.AsSpan(84));
        Write(bytes, 108, 0x401008);
        Write(bytes, 128, 11);
        Write(bytes, 132, 3);
        Write(bytes, 140, 1);
        Write(bytes, 144, 1);
        return bytes;
    }

    /// <summary>Writes one independent little-endian DDS header field.</summary>
    /// <param name="bytes">The test-owned header.</param>
    /// <param name="offset">The documented field offset.</param>
    /// <param name="value">The exact field value.</param>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }
}
