// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Serializes the common fixed DDS header for existing RGBA output and borrowed packed-pixel exports.</summary>
/// <remarks>
///     These fixed-size primitives do not validate dimensions, pitches or mip-chain consistency.
///     Their callers retain format admission and choose the exact declared single-level mip-count convention.
/// </remarks>
internal static class DdsHeaderWriter
{
    internal const int LegacyHeaderBytes = 128;
    private const int Dx10HeaderBytes = 148;

    /// <summary>Writes the legacy RGB-mask profile selected by the existing packed sixteen-bit exporter.</summary>
    /// <param name="destination">The borrowed header span; at least 128 bytes are required.</param>
    /// <param name="width">The original width serialized as its unchecked unsigned word.</param>
    /// <param name="height">The original height serialized as its unchecked unsigned word.</param>
    /// <param name="format">The exact supported mask profile, without pixel conversion.</param>
    /// <param name="mipMapCount">Counts above one declare mips; all other counts store the original zero convention.</param>
    /// <exception cref="ArgumentOutOfRangeException">The format is unsupported or the destination is too short.</exception>
    internal static void WritePacked16(Span<byte> destination, int width, int height, DdsPacked16Format format,
        int mipMapCount)
    {
        var layout = format switch
        {
            DdsPacked16Format.Argb1555 => new DdsPixelLayout(DdsImageFormatIds.RgbMasks, 16, "RGBA", "none", 0,
                0x7c00, 0x03e0, 0x001f, 0x8000),
            DdsPacked16Format.Rgb565 => new DdsPixelLayout(DdsImageFormatIds.RgbMasks, 16, "RGB", "none", 0,
                0xf800, 0x07e0, 0x001f),
            DdsPacked16Format.Argb4444 => new DdsPixelLayout(DdsImageFormatIds.RgbMasks, 16, "RGBA", "none", 0,
                0x0f00, 0x00f0, 0x000f, 0xf000),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        WriteLegacy(destination, width, height, unchecked((uint)(width * sizeof(ushort))),
            mipMapCount > 1 ? (uint)mipMapCount : 0, layout);
    }

    /// <summary>Writes the common header and exact legacy RGB-mask descriptor into borrowed storage.</summary>
    /// <param name="destination">The borrowed header span; its first 128 bytes are replaced.</param>
    /// <param name="width">The original width word, not validated by this primitive.</param>
    /// <param name="height">The original height word, not validated by this primitive.</param>
    /// <param name="pitch">The caller's exact encoded row-pitch word.</param>
    /// <param name="declaredMipCount">The exact count field; values above one also set mip flags/caps.</param>
    /// <param name="layout">The existing admitted RGB layout, including the exact pixel masks.</param>
    internal static void WriteLegacy(Span<byte> destination, int width, int height, uint pitch,
        uint declaredMipCount, DdsPixelLayout layout)
    {
        var header = destination[..LegacyHeaderBytes];
        WriteCommon(header, width, height, pitch, declaredMipCount);
        Write(header, 80, layout.AlphaMask == 0 ? 0x40u : 0x41u);
        Write(header, 88, (uint)layout.BitsPerPixel);
        Write(header, 92, layout.RedMask);
        Write(header, 96, layout.GreenMask);
        Write(header, 100, layout.BlueMask);
        Write(header, 104, layout.AlphaMask);
    }

    /// <summary>Writes the common DDS header and existing straight-alpha two-dimensional DX10 extension.</summary>
    /// <param name="destination">The borrowed header span; its first 148 bytes are replaced.</param>
    /// <param name="width">The original base width.</param>
    /// <param name="height">The original base height.</param>
    /// <param name="pitch">The caller's admitted row-pitch word.</param>
    /// <param name="declaredMipCount">The exact authored count field, including one for a sole RGBA level.</param>
    /// <param name="dxgiFormat">The existing admitted DXGI format identity.</param>
    internal static void WriteDx10(Span<byte> destination, int width, int height, uint pitch,
        uint declaredMipCount, uint dxgiFormat)
    {
        var header = destination[..Dx10HeaderBytes];
        header.Clear();
        WriteCommon(header, width, height, pitch, declaredMipCount);
        Write(header, 80, 4);
        Write(header, 84, 0x30315844);
        Write(header, 128, dxgiFormat);
        Write(header, 132, 3);
        Write(header, 140, 1);
        Write(header, 144, 1);
    }

    /// <summary>Writes fixed framing, dimensions, exact pitch/count and common caps for both pixel descriptors.</summary>
    /// <param name="destination">The borrowed fixed header, cleared before fields are written.</param>
    /// <param name="width">The original width serialized without dimension admission.</param>
    /// <param name="height">The original height serialized without dimension admission.</param>
    /// <param name="pitch">The exact caller-provided row-pitch word.</param>
    /// <param name="declaredMipCount">The exact count field controlling the existing mip flags/caps.</param>
    private static void WriteCommon(Span<byte> destination, int width, int height, uint pitch, uint declaredMipCount)
    {
        destination[..LegacyHeaderBytes].Clear();
        Write(destination, 0, 0x20534444);
        Write(destination, 4, 124);
        Write(destination, 8, declaredMipCount > 1 ? 0x2100fu : 0x100fu);
        Write(destination, 12, unchecked((uint)height));
        Write(destination, 16, unchecked((uint)width));
        Write(destination, 20, pitch);
        Write(destination, 28, declaredMipCount);
        Write(destination, 76, 32);
        Write(destination, 108, declaredMipCount > 1 ? 0x401008u : 0x1000u);
    }

    /// <summary>Writes one fixed little-endian field into admitted header storage.</summary>
    /// <param name="destination">The borrowed complete header.</param>
    /// <param name="offset">The constant byte offset within the admitted header.</param>
    /// <param name="value">The exact unsigned field value.</param>
    private static void Write(Span<byte> destination, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(destination[offset..], value);
    }
}
