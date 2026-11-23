// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Validates DDS container fields and maps explicit storage identities to pixel layouts.</summary>
internal static class DdsHeaderReader
{
    private const uint FourCcFlag = 0x4;
    private const uint RgbFlag = 0x40;
    private const uint AlphaPixelsFlag = 0x1;
    private const uint AlphaOnlyFlag = 0x2;
    private const uint LuminanceFlag = 0x20000;

    /// <summary>Reads only the declared header extension and admits the top extent against the source length.</summary>
    /// <param name="input">Borrowed stream currently at DDS magic, advanced past the header.</param>
    /// <param name="available">Source extent relative to DDS magic, including the header.</param>
    /// <param name="cancellationToken">Cancels every bounded read.</param>
    /// <param name="allowBc5Snorm">Explicit opt-in to signed BC5 header metadata; unsigned callers leave it false.</param>
    /// <returns>Parsed top-level layout without reading pixel data or lower levels.</returns>
    internal static DdsMipChainInfo ReadStreamHeader(Stream input, long available, CancellationToken cancellationToken,
        bool allowBc5Snorm = false)
    {
        Span<byte> bytes = stackalloc byte[148];
        DdsStreamReader.ReadExactly(input, bytes[..128], cancellationToken);
        var headerLength = 128;
        if ((Read(bytes, 80) & FourCcFlag) != 0 && Read(bytes, 84) == 0x30315844)
        {
            DdsStreamReader.ReadExactly(input, bytes[128..], cancellationToken);
            headerLength = 148;
        }

        return ReadHeader(bytes[..headerLength], available, allowBc5Snorm);
    }

    /// <summary>Reads the container header and validates level zero without reading or classifying pixel content.</summary>
    /// <param name="content">At least the legacy header and any declared DX10 header.</param>
    /// <param name="available">Source bytes remaining from DDS magic, including its header; null inspects declarations only.</param>
    /// <param name="allowBc5Snorm">Explicit opt-in to BC5S/DXGI84 metadata for the signed decoder.</param>
    /// <returns>A private header description containing only level zero; chain inspection admits lower levels separately.</returns>
    /// <exception cref="InvalidDataException">Header fields or level-zero storage are malformed or truncated.</exception>
    /// <exception cref="NotSupportedException">The surface or storage interpretation requires an explicit adapter.</exception>
    internal static DdsMipChainInfo ReadHeader(ReadOnlySpan<byte> content, long? available, bool allowBc5Snorm = false)
    {
        if (content.Length < 128 || !content[..4].SequenceEqual("DDS "u8) || Read(content, 4) != 124 ||
            Read(content, 76) != 32)
        {
            throw new InvalidDataException("DDS magic, header length or pixel-format length is invalid.");
        }

        var width = Dimension(Read(content, 16));
        var height = Dimension(Read(content, 12));
        var flags = Read(content, 8);
        var caps2 = Read(content, 112);
        if ((caps2 & 0x20FE00) != 0 || (flags & 0x800000) != 0 || Read(content, 24) > 1)
        {
            throw new NotSupportedException("DDS cubes and volumes require an explicit surface adapter.");
        }

        var mipCount = Read(content, 28);
        if (mipCount > 1 + BitOperations.Log2((uint)Math.Max(width, height)))
        {
            throw new InvalidDataException("DDS mip count exceeds the image's possible level count.");
        }

        var pixelFlags = Read(content, 80);
        var offset = 128;
        var alphaMode = SceneAlphaMeaning.Unknown;
        DdsPixelLayout layout;
        if ((pixelFlags & FourCcFlag) != 0)
        {
            var code = Read(content, 84);
            if (code == 0x30315844) // DX10
            {
                if (content.Length < 148)
                {
                    throw new InvalidDataException("The DDS DX10 header is truncated.");
                }

                if (Read(content, 132) != 3 || (Read(content, 136) & 0x4) != 0 || Read(content, 140) > 1)
                {
                    throw new NotSupportedException("DDS DX10 decoding requires one two-dimensional, non-cube image.");
                }

                if (Read(content, 140) == 0)
                {
                    throw new InvalidDataException("A DDS DX10 array size cannot be zero.");
                }

                var alpha = Read(content, 144);
                if ((alpha & ~7u) != 0 || (alpha & 7) > 4)
                {
                    throw new NotSupportedException("DDS DX10 alpha metadata contains unsupported reserved values.");
                }

                alphaMode = (alpha & 7) switch
                {
                    1 => SceneAlphaMeaning.Straight,
                    2 => SceneAlphaMeaning.Premultiplied,
                    3 => SceneAlphaMeaning.Opaque,
                    4 => SceneAlphaMeaning.Auxiliary,
                    _ => SceneAlphaMeaning.Unknown
                };
                var format = Read(content, 128);
                layout = allowBc5Snorm && format == 84
                    ? Block(DdsImageFormatIds.Bc5Snorm, "BC5", 16, "RG")
                    : DxgiLayout(format);
                offset = 148;
            }
            else
            {
                layout = allowBc5Snorm && code == 0x53354342
                    ? Block(DdsImageFormatIds.Bc5S, "BC5", 16, "RG")
                    : LegacyBlocks(code);
            }
        }
        else
        {
            layout = LegacyMasks(content, pixelFlags);
        }

        var tightPitch = layout.BlockBytes == 0
            ? (long)width * (layout.BitsPerPixel / 8)
            : ((long)width + 3) / 4 * layout.BlockBytes;
        // Compressed linear-size declarations are frequently unreliable. Block layout defines their actual pitch.
        // For packed data, honor a nonzero explicitly flagged pitch and validate it before consuming row padding.
        var pitch = layout.BlockBytes == 0 && (flags & 0x8) != 0 && Read(content, 20) != 0
            ? Read(content, 20)
            : tightPitch;
        var rows = layout.BlockBytes == 0 ? height : ((long)height + 3) / 4;
        if (pitch < tightPitch || pitch > long.MaxValue / rows)
        {
            throw new InvalidDataException("DDS pitch is smaller than its pixel row or exceeds supported limits.");
        }

        var length = pitch * rows;
        if (available is { } extent && (offset > extent || length > extent - offset))
        {
            throw new InvalidDataException("The DDS level-zero payload is truncated or exceeds supported limits.");
        }

        return new DdsMipChainInfo(mipCount, (flags & 0x20000) != 0, layout, alphaMode,
            [new DdsMipLevelInfo(0, width, height, pitch, offset, length)]);
    }

    /// <summary>Validates the legacy pixel family and contiguous non-overlapping masks before interpreting storage.</summary>
    private static DdsPixelLayout LegacyMasks(ReadOnlySpan<byte> content, uint flags)
    {
        if ((flags & ~(RgbFlag | LuminanceFlag | AlphaOnlyFlag | AlphaPixelsFlag)) != 0)
        {
            throw new NotSupportedException(
                "DDS palette, YUV, signed or other legacy pixel flags require an explicit adapter.");
        }

        var kind = flags & (RgbFlag | LuminanceFlag | AlphaOnlyFlag);
        if (kind is not (RgbFlag or LuminanceFlag or AlphaOnlyFlag))
        {
            throw new NotSupportedException(
                "DDS pixels must declare exactly one supported RGB, luminance or alpha family.");
        }

        var bits = Read(content, 88);
        if (bits is not (8 or 16 or 24 or 32))
        {
            throw new NotSupportedException("Legacy DDS packed pixels require 8, 16, 24 or 32 bits.");
        }

        var red = Read(content, 92);
        var green = Read(content, 96);
        var blue = Read(content, 100);
        var alpha = Read(content, 104);
        var hasAlpha = (flags & (AlphaPixelsFlag | AlphaOnlyFlag)) != 0;
        if (hasAlpha != (alpha != 0))
        {
            throw new InvalidDataException("DDS alpha flags and the alpha mask disagree.");
        }

        if ((kind == RgbFlag && (red == 0 || green == 0 || blue == 0)) ||
            (kind == LuminanceFlag && (red == 0 || green != 0 || blue != 0)) ||
            (kind == AlphaOnlyFlag && (red != 0 || green != 0 || blue != 0)))
        {
            throw new InvalidDataException("DDS component masks do not match their declared pixel family.");
        }

        ValidateMasks((int)bits, red, green, blue, alpha);
        var format = kind switch
        {
            RgbFlag => DdsImageFormatIds.RgbMasks,
            LuminanceFlag => DdsImageFormatIds.LuminanceMasks,
            _ => DdsImageFormatIds.AlphaMask
        };
        var channels = kind switch
        {
            RgbFlag when hasAlpha => "RGBA",
            RgbFlag => "RGB",
            LuminanceFlag when hasAlpha => "LA",
            LuminanceFlag => "L",
            _ => "A"
        };
        return new DdsPixelLayout(format, (int)bits, channels, "none", 0, red, green, blue, alpha,
            kind == LuminanceFlag);
    }

    /// <summary>Checks mask range, contiguity and disjoint storage without allocating a channel table.</summary>
    private static void ValidateMasks(int bits, uint red, uint green, uint blue, uint alpha)
    {
        var valid = bits == 32 ? uint.MaxValue : (1u << bits) - 1;
        Span<uint> masks = [red, green, blue, alpha];
        uint used = 0;
        foreach (var mask in masks)
        {
            if (mask == 0)
            {
                continue;
            }

            var shifted = mask >> BitOperations.TrailingZeroCount(mask);
            if ((mask & ~valid) != 0 || (mask & used) != 0 || (shifted & ((ulong)shifted + 1)) != 0)
            {
                throw new InvalidDataException(
                    "DDS component masks must be contiguous, disjoint and within the stored pixel.");
            }

            used |= mask;
        }
    }

    /// <summary>Recognizes only unambiguous unsigned legacy FourCC layouts.</summary>
    private static DdsPixelLayout LegacyBlocks(uint code)
    {
        return code switch
        {
            0x31545844 => Block(DdsImageFormatIds.Dxt1, "BC1", 8, "RGB"),
            0x33545844 => Block(DdsImageFormatIds.Dxt3, "BC2", 16, "RGBA"),
            0x35545844 => Block(DdsImageFormatIds.Dxt5, "BC3", 16, "RGBA"),
            0x31495441 => Block(DdsImageFormatIds.Ati1, "BC4", 8, "R"),
            0x32495441 => Block(DdsImageFormatIds.Ati2, "BC5", 16, "RG"),
            0x55344342 => Block(DdsImageFormatIds.Bc4U, "BC4", 8, "R"),
            0x55354342 => Block(DdsImageFormatIds.Bc5U, "BC5", 16, "RG"),
            _ => throw new NotSupportedException("This DDS FourCC is not a supported unsigned block layout.")
        };
    }

    /// <summary>
    ///     Maps documented DXGI values without treating typeless, SNORM, floating-point or signed integer storage as
    ///     UNORM.
    /// </summary>
    private static DdsPixelLayout DxgiLayout(uint format)
    {
        return format switch
        {
            11 => new DdsPixelLayout(DdsImageFormatIds.Rgba16Unorm, 64, "RGBA", "none", 0),
            28 => Packed(DdsImageFormatIds.Rgba8Unorm, 32, "RGBA", 0xFF, 0xFF00, 0xFF0000, 0xFF000000),
            29 => Packed(DdsImageFormatIds.Rgba8Srgb, 32, "RGBA", 0xFF, 0xFF00, 0xFF0000, 0xFF000000, true),
            30 => Packed(DdsImageFormatIds.Rgba8Uint, 32, "RGBA", 0xFF, 0xFF00, 0xFF0000, 0xFF000000),
            49 => Packed(DdsImageFormatIds.Rg8Unorm, 16, "RG", 0xFF, 0xFF00),
            50 => Packed(DdsImageFormatIds.Rg8Uint, 16, "RG", 0xFF, 0xFF00),
            61 => Packed(DdsImageFormatIds.R8Unorm, 8, "R", 0xFF),
            62 => Packed(DdsImageFormatIds.R8Uint, 8, "R", 0xFF),
            65 => Packed(DdsImageFormatIds.A8Unorm, 8, "A", alpha: 0xFF),
            71 => Block(DdsImageFormatIds.Bc1Unorm, "BC1", 8, "RGB"),
            72 => Block(DdsImageFormatIds.Bc1Srgb, "BC1", 8, "RGB", true),
            74 => Block(DdsImageFormatIds.Bc2Unorm, "BC2", 16, "RGBA"),
            75 => Block(DdsImageFormatIds.Bc2Srgb, "BC2", 16, "RGBA", true),
            77 => Block(DdsImageFormatIds.Bc3Unorm, "BC3", 16, "RGBA"),
            78 => Block(DdsImageFormatIds.Bc3Srgb, "BC3", 16, "RGBA", true),
            80 => Block(DdsImageFormatIds.Bc4Unorm, "BC4", 8, "R"),
            83 => Block(DdsImageFormatIds.Bc5Unorm, "BC5", 16, "RG"),
            85 => Packed(DdsImageFormatIds.Bgr565Unorm, 16, "RGB", 0xF800, 0x7E0, 0x1F),
            86 => Packed(DdsImageFormatIds.Bgra5551Unorm, 16, "RGBA", 0x7C00, 0x3E0, 0x1F, 0x8000),
            87 => Packed(DdsImageFormatIds.Bgra8Unorm, 32, "RGBA", 0xFF0000, 0xFF00, 0xFF, 0xFF000000),
            88 => Packed(DdsImageFormatIds.Bgrx8Unorm, 32, "RGB", 0xFF0000, 0xFF00, 0xFF),
            91 => Packed(DdsImageFormatIds.Bgra8Srgb, 32, "RGBA", 0xFF0000, 0xFF00, 0xFF, 0xFF000000, true),
            93 => Packed(DdsImageFormatIds.Bgrx8Srgb, 32, "RGB", 0xFF0000, 0xFF00, 0xFF, srgb: true),
            98 => Block(DdsImageFormatIds.Bc7Unorm, "BC7", 16, "RGBA"),
            99 => Block(DdsImageFormatIds.Bc7Srgb, "BC7", 16, "RGBA", true),
            115 => Packed(DdsImageFormatIds.Bgra4444Unorm, 16, "RGBA", 0xF00, 0xF0, 0xF, 0xF000),
            _ => throw new NotSupportedException(
                "This DDS DXGI format is not an implemented unsigned two-dimensional image layout.")
        };
    }

    /// <summary>Builds a fixed block descriptor with explicit channels and optional sRGB metadata.</summary>
    private static DdsPixelLayout Block(string id, string compression, int blockBytes, string channels,
        bool srgb = false)
    {
        return new DdsPixelLayout(id, blockBytes / 2, channels, compression, blockBytes,
            ColorSpace: srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown);
    }

    /// <summary>Builds a documented fixed packed descriptor without inferring a transfer function from UNORM storage.</summary>
    private static DdsPixelLayout Packed(string id, int bits, string channels, uint red = 0, uint green = 0,
        uint blue = 0, uint alpha = 0, bool srgb = false)
    {
        return new DdsPixelLayout(id, bits, channels, "none", 0, red, green, blue, alpha,
            ColorSpace: srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown);
    }

    /// <summary>Admits a DDS unsigned dimension without wrapping into a negative managed index.</summary>
    private static int Dimension(uint value)
    {
        return value is 0 or > int.MaxValue
            ? throw new InvalidDataException("DDS dimensions must be positive supported integers.")
            : (int)value;
    }

    /// <summary>Reads a little-endian header field after its containing header extent has been validated.</summary>
    private static uint Read(ReadOnlySpan<byte> content, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(content[offset..]);
    }
}
