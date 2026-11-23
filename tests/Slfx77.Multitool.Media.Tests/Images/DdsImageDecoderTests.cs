// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises DDS container admission and shared-decoder routing with independently written header fixtures.</summary>
public sealed class DdsImageDecoderTests
{
    /// <summary>Each admitted legacy block identity decodes the exact first surface without normal reconstruction.</summary>
    [Theory]
    [InlineData("DXT1", "BC1", "RGB", 8, 0)]
    [InlineData("DXT3", "BC2", "RGBA", 16, 0)]
    [InlineData("DXT5", "BC3", "RGBA", 16, 0)]
    [InlineData("ATI1", "BC4", "R", 8, 0)]
    [InlineData("BC4U", "BC4", "R", 8, 0)]
    [InlineData("ATI2", "BC5", "RG", 16, 128)]
    [InlineData("BC5U", "BC5", "RG", 16, 128)]
    public void LegacyBlockLayoutsRetainChannelsAndExactEdgePixels(string code, string compression,
        string channels, int blockBytes, int green)
    {
        var bytes = LegacyBlocks(code, 3, 2, Block(compression));
        var original = bytes.ToArray();

        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        var image = DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(3, info.Width);
        Assert.Equal(2, info.Height);
        Assert.Equal(128, info.EncodedOffset);
        Assert.Equal(blockBytes, info.EncodedLength);
        Assert.Equal(blockBytes, info.RowPitch);
        Assert.Equal(blockBytes / 2, info.BitsPerPixel);
        Assert.Equal(compression, info.Compression);
        Assert.Equal(channels, info.StoredChannels);
        Assert.Equal(SceneColorSpace.Unknown, info.ColorSpace);
        Assert.Equal(SceneAlphaMeaning.Unknown, info.AlphaMode);
        Assert.Equal(channels.Contains('A'), info.HasAlphaChannel);
        Assert.Equal(24, image.Pixels.Length);
        for (var offset = 0; offset < image.Pixels.Length; offset += 4)
        {
            Assert.Equal(new byte[] { 255, (byte)green, 0, 255 }, image.Pixels.Slice(offset, 4).ToArray());
        }

        Assert.Equal(original, bytes);
    }

    /// <summary>DX10 compressed mappings retain their exact format and explicit sRGB metadata without changing sample values.</summary>
    [Theory]
    [InlineData(71u, "BC1", false, DdsImageFormatIds.Bc1Unorm)]
    [InlineData(72u, "BC1", true, DdsImageFormatIds.Bc1Srgb)]
    [InlineData(74u, "BC2", false, DdsImageFormatIds.Bc2Unorm)]
    [InlineData(75u, "BC2", true, DdsImageFormatIds.Bc2Srgb)]
    [InlineData(77u, "BC3", false, DdsImageFormatIds.Bc3Unorm)]
    [InlineData(78u, "BC3", true, DdsImageFormatIds.Bc3Srgb)]
    [InlineData(80u, "BC4", false, DdsImageFormatIds.Bc4Unorm)]
    [InlineData(83u, "BC5", false, DdsImageFormatIds.Bc5Unorm)]
    public void Dx10BlockLayoutsKeepMetadataAndRawChannels(uint format, string compression, bool srgb, string formatId)
    {
        var bytes = Dx10(format, 4, 4, Block(compression));

        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        var image = DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(formatId, info.FormatId);
        Assert.Equal(148, info.EncodedOffset);
        Assert.Equal(compression, info.Compression);
        Assert.Equal(srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown, info.ColorSpace);
        Assert.Equal(new byte[] { 255, compression == "BC5" ? (byte)128 : (byte)0, 0, 255 },
            image.Pixels[..4].ToArray());
    }

    /// <summary>Only in-bounds selectors in level zero contribute to BC1 alpha classification.</summary>
    [Fact]
    public void Bc1InspectionIgnoresEdgePaddingAndOtherMipSelectors()
    {
        byte[] level = [0, 0, 0, 0, 0xFC, 0xFF, 0xFF, 0xFF];
        var bytes = LegacyBlocks("DXT1", 1, 1, level);
        Assert.Equal("RGB", DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken).StoredChannels);
        Assert.Equal(new byte[] { 0, 0, 0, 255 },
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray());
        bytes[132] = 0xFF;
        Assert.Equal("RGBA", DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken).StoredChannels);
        Assert.Equal(new byte[] { 0, 0, 0, 0 },
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray());

        var baseLevel = Block("BC1");
        var lowerLevel = new byte[8];
        lowerLevel[4] = 3;
        var chain = LegacyBlocks("DXT1", 4, 4, [.. baseLevel, .. lowerLevel]);
        Write(chain, 28, 3); // Declares two lower levels, but only one is present.
        var chainInfo = DdsImageDecoder.Inspect(chain, TestContext.Current.CancellationToken);
        Assert.Equal(3u, chainInfo.DeclaredMipCount);
        Assert.False(chainInfo.HasMipCountFlag);
        Assert.Equal(8, chainInfo.EncodedLength);
        Assert.Equal("RGB", chainInfo.StoredChannels);
        Assert.Equal(64,
            DdsImageDecoder.Decode(chain, cancellationToken: TestContext.Current.CancellationToken).Pixels.Length);
    }

    /// <summary>Packed masks support compact source channels, alpha and byte orders through the shared packed decoder.</summary>
    [Theory]
    [InlineData(16, 0xF800u, 0x07E0u, 0x001Fu, 0u, 0xF800u, 255, 0, 0, 255)]
    [InlineData(16, 0x7C00u, 0x03E0u, 0x001Fu, 0x8000u, 0x83E0u, 0, 255, 0, 255)]
    [InlineData(16, 0x0F00u, 0x00F0u, 0x000Fu, 0xF000u, 0x4123u, 17, 34, 51, 68)]
    [InlineData(24, 0xFF0000u, 0xFF00u, 0xFFu, 0u, 0x010203u, 1, 2, 3, 255)]
    [InlineData(32, 0xFFu, 0xFF00u, 0xFF0000u, 0xFF000000u, 0x04030201u, 1, 2, 3, 4)]
    [InlineData(32, 0xFF0000u, 0xFF00u, 0xFFu, 0u, 0x99010203u, 1, 2, 3, 255)]
    public void LegacyRgbMasksPreserveComponentLayout(int bits, uint red, uint green, uint blue,
        uint alpha, uint pixel, int expectedRed, int expectedGreen, int expectedBlue, int expectedAlpha)
    {
        var bytes = Packed(1, 1, bits, 0x40u | (alpha == 0 ? 0u : 1u), red, green, blue, alpha, Pixel(pixel, bits / 8));

        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        var image = DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(DdsImageFormatIds.RgbMasks, info.FormatId);
        Assert.Equal(alpha == 0 ? "RGB" : "RGBA", info.StoredChannels);
        Assert.Equal(new[] { (byte)expectedRed, (byte)expectedGreen, (byte)expectedBlue, (byte)expectedAlpha },
            image.Pixels.ToArray());
    }

    /// <summary>Luminance replicates into RGB while alpha-only data supplies zero color and its original alpha.</summary>
    [Theory]
    [InlineData(8, 0x20000u, 0xFFu, 0u, 0x32u, "L", 50, 255)]
    [InlineData(16, 0x20001u, 0xFFu, 0xFF00u, 0x8032u, "LA", 50, 128)]
    [InlineData(8, 0x20001u, 0x0Fu, 0xF0u, 0x21u, "LA", 17, 34)]
    [InlineData(8, 2u, 0u, 0xFFu, 0x55u, "A", 0, 85)]
    public void LuminanceAndAlphaMasksRetainStoredOrganization(int bits, uint flags, uint luminance,
        uint alpha, uint pixel, string channels, int expectedColor, int expectedAlpha)
    {
        var bytes = Packed(1, 1, bits, flags, luminance, 0, 0, alpha, Pixel(pixel, bits / 8));

        Assert.Equal(channels, DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken).StoredChannels);
        Assert.Equal(new[] { (byte)expectedColor, (byte)expectedColor, (byte)expectedColor, (byte)expectedAlpha },
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray());
    }

    /// <summary>
    ///     Explicit packed row padding is consumed without affecting neighboring pixels or requiring omitted legacy
    ///     flags.
    /// </summary>
    [Fact]
    public void RowPitchAndMinimalHeaderFlagsRemainSupported()
    {
        var bytes = Packed(1, 2, 24, 0x40, 0xFF0000, 0xFF00, 0xFF, 0, [3, 2, 1, 0xEE, 6, 5, 4, 0xFF]);
        Write(bytes, 8, 8); // Only DDSD_PITCH; common caps/pixel-format flags are intentionally absent.
        Write(bytes, 20, 4);
        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        Assert.Equal(4, info.RowPitch);
        Assert.Equal(8, info.EncodedLength);
        Assert.Equal(new byte[] { 1, 2, 3, 255, 4, 5, 6, 255 },
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray());

        var compressed = LegacyBlocks("DXT1", 4, 4, Block("BC1"));
        Write(compressed, 8, 0x80000);
        Write(compressed, 20, uint.MaxValue); // An unreliable compressed linear-size field does not define block rows.
        Assert.Equal(8, DdsImageDecoder.Inspect(compressed, TestContext.Current.CancellationToken).RowPitch);
        Assert.Equal(64,
            DdsImageDecoder.Decode(compressed, cancellationToken: TestContext.Current.CancellationToken).Pixels.Length);
    }

    /// <summary>DX10 byte channels preserve UNORM/UINT bytes, BGRA ordering and explicitly absent X-channel alpha.</summary>
    [Theory]
    [InlineData(28u, 4, "RGBA", 1, 2, 3, 4)]
    [InlineData(29u, 4, "RGBA", 1, 2, 3, 4)]
    [InlineData(30u, 4, "RGBA", 1, 2, 3, 4)]
    [InlineData(49u, 2, "RG", 1, 2, 0, 255)]
    [InlineData(50u, 2, "RG", 1, 2, 0, 255)]
    [InlineData(61u, 1, "R", 1, 0, 0, 255)]
    [InlineData(62u, 1, "R", 1, 0, 0, 255)]
    [InlineData(65u, 1, "A", 0, 0, 0, 1)]
    [InlineData(87u, 4, "RGBA", 3, 2, 1, 4)]
    [InlineData(88u, 4, "RGB", 3, 2, 1, 255)]
    [InlineData(91u, 4, "RGBA", 3, 2, 1, 4)]
    [InlineData(93u, 4, "RGB", 3, 2, 1, 255)]
    public void Dx10ByteLayoutsPreserveChannelSamples(uint format, int byteCount, string channels,
        int red, int green, int blue, int alpha)
    {
        var bytes = Dx10(format, 1, 1, new byte[] { 1, 2, 3, 4 }.AsSpan(0, byteCount).ToArray());
        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        Assert.Equal(channels, info.StoredChannels);
        Assert.Equal(channels.Contains('A'), info.HasAlphaChannel);
        Assert.Equal(new[] { (byte)red, (byte)green, (byte)blue, (byte)alpha },
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray());
        Assert.Equal(format is 29 or 91 or 93 ? SceneColorSpace.Srgb : SceneColorSpace.Unknown, info.ColorSpace);
    }

    /// <summary>Supported DX10 sixteen-bit formats use the documented masks instead of assuming eight-bit channels.</summary>
    [Theory]
    [InlineData(85u, 0xF800u, 255, 0, 0, 255)]
    [InlineData(86u, 0x83E0u, 0, 255, 0, 255)]
    [InlineData(115u, 0x4123u, 17, 34, 51, 68)]
    public void Dx10PackedLayoutsPreserveBitfields(uint format, uint pixel, int red, int green, int blue, int alpha)
    {
        var bytes = Dx10(format, 1, 1, Pixel(pixel, 2));
        Assert.Equal(new[] { (byte)red, (byte)green, (byte)blue, (byte)alpha },
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels.ToArray());
    }

    /// <summary>Declared alpha meaning remains independent of channel presence and never silently changes stored samples.</summary>
    [Theory]
    [InlineData(0u, SceneAlphaMeaning.Unknown)]
    [InlineData(1u, SceneAlphaMeaning.Straight)]
    [InlineData(2u, SceneAlphaMeaning.Premultiplied)]
    [InlineData(3u, SceneAlphaMeaning.Opaque)]
    [InlineData(4u, SceneAlphaMeaning.Auxiliary)]
    public void Dx10AlphaMeaningIsExplicitAndPremultipliedOrCustomDecodeIsUnsupported(uint alphaMode,
        SceneAlphaMeaning expected)
    {
        var bytes = Dx10(28, 1, 1, [1, 2, 3, 4]);
        Write(bytes, 144, alphaMode);
        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        Assert.Equal(expected, info.AlphaMode);
        Assert.True(info.HasAlphaChannel);
        if (alphaMode is 2 or 4)
        {
            Assert.Throws<NotSupportedException>(() =>
                DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Equal(new byte[] { 1, 2, 3, 4 },
                DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken).Pixels
                    .ToArray());
        }
    }

    /// <summary>Typeless, signed, floating-point, BC6 and unknown DXGI storage never fall through to UNORM decoding.</summary>
    [Theory]
    [InlineData(27u)]
    [InlineData(31u)]
    [InlineData(32u)]
    [InlineData(54u)]
    [InlineData(70u)]
    [InlineData(79u)]
    [InlineData(81u)]
    [InlineData(82u)]
    [InlineData(84u)]
    [InlineData(95u)]
    [InlineData(97u)]
    [InlineData(999u)]
    public void UnsupportedDxgiLayoutsAreNotReinterpreted(uint format)
    {
        var bytes = Dx10(format, 4, 4, new byte[64]);
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Unsupported legacy signed and premultiplied forms remain explicit rather than selecting a similar block
    ///     layout.
    /// </summary>
    [Theory]
    [InlineData("BC4S")]
    [InlineData("BC5S")]
    [InlineData("DXT2")]
    [InlineData("DXT4")]
    public void UnsupportedLegacyBlocksFailExplicitly(string code)
    {
        var bytes = LegacyBlocks(code, 4, 4, new byte[16]);
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Cube faces, volume flags and DX10 arrays or dimensions cannot be mistaken for a single 2D surface.</summary>
    [Theory]
    [InlineData(112, 0x200u)]
    [InlineData(112, 0x400u)]
    [InlineData(112, 0x200000u)]
    [InlineData(24, 2u)]
    [InlineData(8, 0x800000u)]
    [InlineData(132, 2u)]
    [InlineData(132, 4u)]
    [InlineData(136, 4u)]
    [InlineData(140, 2u)]
    public void NonTwoDimensionalSurfacesRequireAnAdapter(int offset, uint value)
    {
        var bytes = Dx10(28, 1, 1, [1, 2, 3, 4]);
        Write(bytes, offset, value);
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed structural fields and insufficient encoded data fail before a decoded array can be allocated.</summary>
    [Theory]
    [InlineData(0, 0u)]
    [InlineData(4, 123u)]
    [InlineData(76, 31u)]
    [InlineData(16, 0u)]
    [InlineData(12, 0u)]
    [InlineData(16, uint.MaxValue)]
    [InlineData(28, 32u)]
    [InlineData(140, 0u)]
    public void InvalidHeadersFailBeforeAllocation(int offset, uint value)
    {
        var bytes = Dx10(28, 1, 1, [1, 2, 3, 4]);
        Write(bytes, offset, value);
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Overlapping, discontiguous, out-of-storage and contradictory-alpha masks are rejected without pixel
    ///     allocation.
    /// </summary>
    [Theory]
    [InlineData(96, 0xF800u)]
    [InlineData(92, 0xA800u)]
    [InlineData(92, 0x10000u)]
    [InlineData(104, 0x80000000u)]
    public void InvalidMasksFailBeforeAllocation(int offset, uint value)
    {
        var bytes = Packed(1, 1, 16, 0x40, 0xF800, 0x7E0, 0x1F, 0, [0, 0]);
        Write(bytes, offset, value);
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Inspection retains valid high-precision storage without silently narrowing its samples to RGBA8.</summary>
    [Fact]
    public void Luminance16RemainsInspectableWithoutLossyDecode()
    {
        var bytes = Packed(1, 1, 16, 0x20000, 0xFFFF, 0, 0, 0, [0x34, 0x12]);
        var info = DdsImageDecoder.Inspect(bytes, TestContext.Current.CancellationToken);
        Assert.Equal(16, info.BitsPerPixel);
        Assert.Equal("L", info.StoredChannels);
        Assert.Equal(2, info.EncodedLength);
        Assert.Throws<NotSupportedException>(() =>
            DdsImageDecoder.Decode(bytes, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Truncation, undersized pitch, invalid budgets and canceled work return no partial image.</summary>
    [Fact]
    public void ExtentsBudgetsAndCancellationAreChecked()
    {
        var bytes = LegacyBlocks("DXT1", 4, 4, Block("BC1"));
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Decode(bytes.AsSpan(0, 127), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => DdsImageDecoder.Decode(bytes.AsSpan(0, bytes.Length - 1),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Decode(bytes, 63, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsImageDecoder.Decode(bytes, 0, TestContext.Current.CancellationToken));
        var dx10 = Dx10(28, 1, 1, [1, 2, 3, 4]);
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Inspect(dx10.AsSpan(0, 147), TestContext.Current.CancellationToken));
        var packed = Packed(2, 1, 24, 0x40, 0xFF0000, 0xFF00, 0xFF, 0, new byte[6]);
        Write(packed, 8, 8);
        Write(packed, 20, 5);
        Assert.Throws<InvalidDataException>(() =>
            DdsImageDecoder.Decode(packed, cancellationToken: TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => DdsImageDecoder.Inspect(bytes, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            DdsImageDecoder.Decode(bytes, cancellationToken: cancellation.Token));
    }

    /// <summary>Builds minimal legacy block headers without relying on application DDS writers.</summary>
    private static byte[] LegacyBlocks(string code, int width, int height, byte[] payload)
    {
        var bytes = Header(width, height, 128, payload);
        Write(bytes, 80, 4);
        Encoding.ASCII.GetBytes(code, bytes.AsSpan(84, 4));
        return bytes;
    }

    /// <summary>Builds a single two-dimensional DX10 source with all optional header flags omitted.</summary>
    private static byte[] Dx10(uint format, int width, int height, byte[] payload)
    {
        var bytes = Header(width, height, 148, payload);
        Write(bytes, 80, 4);
        "DX10"u8.CopyTo(bytes.AsSpan(84, 4));
        Write(bytes, 128, format);
        Write(bytes, 132, 3);
        Write(bytes, 140, 1);
        return bytes;
    }

    /// <summary>Builds legacy masks independently from the shared packed decoder's shift/width representation.</summary>
    private static byte[] Packed(int width, int height, int bits, uint flags, uint red, uint green, uint blue,
        uint alpha, byte[] payload)
    {
        var bytes = Header(width, height, 128, payload);
        Write(bytes, 80, flags);
        Write(bytes, 88, (uint)bits);
        Write(bytes, 92, red);
        Write(bytes, 96, green);
        Write(bytes, 100, blue);
        Write(bytes, 104, alpha);
        return bytes;
    }

    /// <summary>Allocates only a small test container and places its exact supplied payload after the selected header.</summary>
    private static byte[] Header(int width, int height, int headerLength, byte[] payload)
    {
        var bytes = new byte[headerLength + payload.Length];
        "DDS "u8.CopyTo(bytes);
        Write(bytes, 4, 124);
        Write(bytes, 12, (uint)height);
        Write(bytes, 16, (uint)width);
        Write(bytes, 76, 32);
        payload.CopyTo(bytes, headerLength);
        return bytes;
    }

    /// <summary>Creates one all-red block, with a raw green channel of 128 for BC5 and full alpha where stored.</summary>
    private static byte[] Block(string compression)
    {
        var bytes = new byte[compression is "BC1" or "BC4" ? 8 : 16];
        if (compression is "BC4" or "BC5")
        {
            bytes[0] = 255;
            if (compression == "BC5")
            {
                bytes[8] = 128;
            }
        }
        else
        {
            var colorOffset = compression == "BC1" ? 0 : 8;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(colorOffset), 0xF800);
            if (compression == "BC2")
            {
                bytes.AsSpan(0, 8).Fill(255);
            }

            if (compression == "BC3")
            {
                bytes[0] = 255;
            }
        }

        return bytes;
    }

    /// <summary>Serializes the requested low-order pixel bytes independently from the decoder.</summary>
    private static byte[] Pixel(uint value, int byteCount)
    {
        var bytes = new byte[byteCount];
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)(value >> (index * 8));
        }

        return bytes;
    }

    /// <summary>Writes one documented little-endian header field into a test-owned container.</summary>
    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }
}
