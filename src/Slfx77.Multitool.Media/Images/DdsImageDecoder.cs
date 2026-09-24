// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Inspects and decodes bounded level-zero DDS images through shared block and packed-pixel implementations.</summary>
/// <remarks>Supports one two-dimensional image. Cubes, volumes, arrays, typeless/signed/floating-point formats,
/// BC6/BC7 and ambiguous numeric FourCC variants remain explicitly unsupported. sRGB samples are not linearized.
/// Header layout and flag tolerances follow Microsoft's DDS_HEADER, DDS_PIXELFORMAT, DDS_HEADER_DXT10 and
/// DDS programming guide. No application rendering rules, normal reconstruction or imported decoder code are included.</remarks>
public static class DdsImageDecoder
{
    private const uint FourCcFlag = 0x4;
    private const uint RgbFlag = 0x40;
    private const uint AlphaPixelsFlag = 0x1;
    private const uint AlphaOnlyFlag = 0x2;
    private const uint LuminanceFlag = 0x20000;

    /// <summary>Validates headers and the exact level-zero extent without decoding or copying image pixels.</summary>
    /// <param name="content">The complete borrowed DDS bytes, unchanged throughout inspection; trailing levels may be present.</param>
    /// <param name="cancellationToken">Cancels before inspection, during the bounded BC1 block scan and before return.</param>
    /// <returns>Encoded metadata and BC1 visible-selector classification without retaining the borrowed bytes.</returns>
    /// <exception cref="InvalidDataException">Headers, dimensions, masks, pitch or the level-zero payload are malformed.</exception>
    /// <exception cref="NotSupportedException">The surface or sample layout is outside the explicitly supported set.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    public static DdsImageInfo Inspect(ReadOnlySpan<byte> content, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (content.Length < 128 || !content[..4].SequenceEqual("DDS "u8) || Read(content, 4) != 124 || Read(content, 76) != 32)
            throw new InvalidDataException("DDS magic, header length or pixel-format length is invalid.");
        var width = Dimension(Read(content, 16));
        var height = Dimension(Read(content, 12));
        var flags = Read(content, 8);
        var caps2 = Read(content, 112);
        if ((caps2 & 0x20FE00) != 0 || (flags & 0x800000) != 0 || Read(content, 24) > 1)
            throw new NotSupportedException("DDS cubes and volumes require an explicit surface adapter.");
        var mipCount = Read(content, 28);
        if (mipCount > 1 + BitOperations.Log2((uint)Math.Max(width, height)))
            throw new InvalidDataException("DDS mip count exceeds the image's possible level count.");
        var pixelFlags = Read(content, 80);
        var offset = 128;
        var alphaMode = SceneAlphaMeaning.Unknown;
        DdsPixelLayout layout;
        if ((pixelFlags & FourCcFlag) != 0)
        {
            var code = Read(content, 84);
            if (code == 0x30315844) // DX10
            {
                if (content.Length < 148) throw new InvalidDataException("The DDS DX10 header is truncated.");
                if (Read(content, 132) != 3 || (Read(content, 136) & 0x4) != 0 || Read(content, 140) > 1)
                    throw new NotSupportedException("DDS DX10 decoding requires one two-dimensional, non-cube image.");
                if (Read(content, 140) == 0) throw new InvalidDataException("A DDS DX10 array size cannot be zero.");
                var alpha = Read(content, 144);
                if ((alpha & ~7u) != 0 || (alpha & 7) > 4)
                    throw new NotSupportedException("DDS DX10 alpha metadata contains unsupported reserved values.");
                alphaMode = (alpha & 7) switch
                {
                    1 => SceneAlphaMeaning.Straight,
                    2 => SceneAlphaMeaning.Premultiplied,
                    3 => SceneAlphaMeaning.Opaque,
                    4 => SceneAlphaMeaning.Auxiliary,
                    _ => SceneAlphaMeaning.Unknown
                };
                layout = DxgiLayout(Read(content, 128));
                offset = 148;
            }
            else layout = LegacyBlocks(code);
        }
        else layout = LegacyMasks(content, pixelFlags);

        var tightPitch = layout.BlockBytes == 0 ? (long)width * (layout.BitsPerPixel / 8) :
            ((long)width + 3) / 4 * layout.BlockBytes;
        // Compressed linear-size declarations are frequently unreliable. Block layout defines their actual pitch.
        // For packed data, honor a nonzero explicitly flagged pitch and validate it before consuming row padding.
        var pitch = layout.BlockBytes == 0 && (flags & 0x8) != 0 && Read(content, 20) != 0
            ? Read(content, 20) : tightPitch;
        var rows = layout.BlockBytes == 0 ? height : ((long)height + 3) / 4;
        if (pitch < tightPitch || pitch > int.MaxValue)
            throw new InvalidDataException("DDS pitch is smaller than its pixel row or exceeds supported limits.");
        var length = checked(pitch * rows);
        if (length > content.Length - offset)
            throw new InvalidDataException("The DDS level-zero payload is truncated or exceeds supported span limits.");
        var channels = layout.Compression == "BC1"
            ? Bc1BlockInspector.UsesTransparency(content.Slice(offset, (int)length), width, height, cancellationToken) ? "RGBA" : "RGB"
            : layout.Channels;
        cancellationToken.ThrowIfCancellationRequested();
        return new(width, height, mipCount, (flags & 0x20000) != 0, offset, (int)length, (int)pitch, layout, channels, alphaMode);
    }

    /// <summary>Decodes only the admitted level zero into a new bounded RGBA8 buffer, leaving all source bytes unchanged.</summary>
    /// <param name="content">Borrowed DDS bytes containing a complete level zero; later mip levels are not decoded.</param>
    /// <param name="maximumDecodedBytes">The positive inclusive decoded allocation limit, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels inspection, allocation admission and bounded decoder work.</param>
    /// <returns>Top-left-origin RGBA8 samples without sRGB conversion, alpha rewriting or game-specific reconstruction.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">Input is malformed or its decoded image exceeds the budget or managed array limit.</exception>
    /// <exception cref="NotSupportedException">The layout, a component wider than eight bits, premultiplied alpha or custom fourth-channel interpretation needs explicit lowering.</exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; no partial image is returned.</exception>
    /// <remarks>DX10 opaque metadata is retained by inspection but does not overwrite stored alpha samples.
    /// Legacy/unknown alpha uses the conventional straight interpretation. Luminance is copied to RGB; missing color
    /// channels become zero and absent alpha becomes 255. UINT8 retains exact integer bytes rather than normalizing a wider domain.
    /// Packed fields below eight bits are expanded using nearest-integer normalization; fields above eight bits are rejected
    /// until a higher-precision output contract can retain them.</remarks>
    public static DecodedImage Decode(ReadOnlySpan<byte> content, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var info = Inspect(content, cancellationToken);
        if (info.AlphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
            throw new NotSupportedException("DDS premultiplied or custom alpha requires explicit interpretation before RGBA decoding.");
        var pixels = content.Slice(info.EncodedOffset, info.EncodedLength);
        return info.Compression switch
        {
            "BC1" => S3tcDecoder.Decode(pixels, info.Width, info.Height, S3tcFormat.Bc1PunchThroughAlpha, maximumDecodedBytes, cancellationToken),
            "BC2" => S3tcDecoder.Decode(pixels, info.Width, info.Height, S3tcFormat.Bc2, maximumDecodedBytes, cancellationToken),
            "BC3" => S3tcDecoder.Decode(pixels, info.Width, info.Height, S3tcFormat.Bc3, maximumDecodedBytes, cancellationToken),
            "BC4" => Bc4Bc5Decoder.Decode(pixels, info.Width, info.Height, Bc4Bc5Format.Bc4Unorm, maximumDecodedBytes, cancellationToken),
            "BC5" => Bc4Bc5Decoder.Decode(pixels, info.Width, info.Height, Bc4Bc5Format.Bc5Unorm, maximumDecodedBytes, cancellationToken),
            _ => DecodePacked(pixels, info, maximumDecodedBytes, cancellationToken)
        };
    }

    /// <summary>Maps admitted masks to the existing packed decoder, duplicating luminance only in output channel routing.</summary>
    private static DecodedImage DecodePacked(ReadOnlySpan<byte> pixels, DdsImageInfo info, long maximumDecodedBytes,
        CancellationToken cancellationToken)
    {
        var layout = info.Layout;
        Span<uint> masks = [layout.RedMask, layout.Luminance ? layout.RedMask : layout.GreenMask,
            layout.Luminance ? layout.RedMask : layout.BlueMask, layout.AlphaMask];
        Span<int> shifts = stackalloc int[4];
        Span<int> bits = stackalloc int[4];
        for (var index = 0; index < masks.Length; index++)
        {
            shifts[index] = masks[index] == 0 ? 0 : BitOperations.TrailingZeroCount(masks[index]);
            bits[index] = BitOperations.PopCount(masks[index]);
            if (bits[index] > 8)
                throw new NotSupportedException("DDS components wider than eight bits require a higher-precision output contract.");
        }
        return PackedPixelDecoder.Decode(pixels, info.Width, info.Height, info.RowPitch, layout.BitsPerPixel / 8,
            shifts, bits, maximumDecodedBytes, cancellationToken);
    }

    /// <summary>Validates the legacy pixel family and contiguous non-overlapping masks before interpreting storage.</summary>
    private static DdsPixelLayout LegacyMasks(ReadOnlySpan<byte> content, uint flags)
    {
        if ((flags & ~(RgbFlag | LuminanceFlag | AlphaOnlyFlag | AlphaPixelsFlag)) != 0)
            throw new NotSupportedException("DDS palette, YUV, signed or other legacy pixel flags require an explicit adapter.");
        var kind = flags & (RgbFlag | LuminanceFlag | AlphaOnlyFlag);
        if (kind is not (RgbFlag or LuminanceFlag or AlphaOnlyFlag))
            throw new NotSupportedException("DDS pixels must declare exactly one supported RGB, luminance or alpha family.");
        var bits = Read(content, 88);
        if (bits is not (8 or 16 or 24 or 32))
            throw new NotSupportedException("Legacy DDS packed pixels require 8, 16, 24 or 32 bits.");
        var red = Read(content, 92);
        var green = Read(content, 96);
        var blue = Read(content, 100);
        var alpha = Read(content, 104);
        var hasAlpha = (flags & (AlphaPixelsFlag | AlphaOnlyFlag)) != 0;
        if (hasAlpha != (alpha != 0))
            throw new InvalidDataException("DDS alpha flags and the alpha mask disagree.");
        if (kind == RgbFlag && (red == 0 || green == 0 || blue == 0) ||
            kind == LuminanceFlag && (red == 0 || green != 0 || blue != 0) ||
            kind == AlphaOnlyFlag && (red != 0 || green != 0 || blue != 0))
            throw new InvalidDataException("DDS component masks do not match their declared pixel family.");
        ValidateMasks((int)bits, red, green, blue, alpha);
        return new(kind == RgbFlag ? DdsImageFormatIds.RgbMasks : kind == LuminanceFlag
                ? DdsImageFormatIds.LuminanceMasks : DdsImageFormatIds.AlphaMask,
            (int)bits, kind == RgbFlag ? hasAlpha ? "RGBA" : "RGB" : kind == LuminanceFlag
                ? hasAlpha ? "LA" : "L" : "A", "none", 0, red, green, blue, alpha, kind == LuminanceFlag);
    }

    /// <summary>Checks mask range, contiguity and disjoint storage without allocating a channel table.</summary>
    private static void ValidateMasks(int bits, uint red, uint green, uint blue, uint alpha)
    {
        var valid = bits == 32 ? uint.MaxValue : (1u << bits) - 1;
        Span<uint> masks = [red, green, blue, alpha];
        uint used = 0;
        foreach (var mask in masks)
        {
            if (mask == 0) continue;
            var shifted = mask >> BitOperations.TrailingZeroCount(mask);
            if ((mask & ~valid) != 0 || (mask & used) != 0 || ((ulong)shifted & ((ulong)shifted + 1)) != 0)
                throw new InvalidDataException("DDS component masks must be contiguous, disjoint and within the stored pixel.");
            used |= mask;
        }
    }

    /// <summary>Recognizes only unambiguous unsigned legacy FourCC layouts.</summary>
    private static DdsPixelLayout LegacyBlocks(uint code) => code switch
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

    /// <summary>Maps documented DXGI values without treating typeless, SNORM, floating-point or signed integer storage as UNORM.</summary>
    private static DdsPixelLayout DxgiLayout(uint format) => format switch
    {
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
        115 => Packed(DdsImageFormatIds.Bgra4444Unorm, 16, "RGBA", 0xF00, 0xF0, 0xF, 0xF000),
        _ => throw new NotSupportedException("This DDS DXGI format is not an implemented unsigned two-dimensional image layout.")
    };

    /// <summary>Builds a fixed block descriptor with explicit channels and optional sRGB metadata.</summary>
    private static DdsPixelLayout Block(string id, string compression, int blockBytes, string channels, bool srgb = false) =>
        new(id, blockBytes / 2, channels, compression, blockBytes,
            ColorSpace: srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown);

    /// <summary>Builds a documented fixed packed descriptor without inferring a transfer function from UNORM storage.</summary>
    private static DdsPixelLayout Packed(string id, int bits, string channels, uint red = 0, uint green = 0,
        uint blue = 0, uint alpha = 0, bool srgb = false) =>
        new(id, bits, channels, "none", 0, red, green, blue, alpha,
            ColorSpace: srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown);

    /// <summary>Admits a DDS unsigned dimension without wrapping into a negative managed index.</summary>
    private static int Dimension(uint value) => value is 0 or > int.MaxValue
        ? throw new InvalidDataException("DDS dimensions must be positive supported integers.") : (int)value;

    /// <summary>Reads a little-endian header field after its containing header extent has been validated.</summary>
    private static uint Read(ReadOnlySpan<byte> content, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(content[offset..]);
}
