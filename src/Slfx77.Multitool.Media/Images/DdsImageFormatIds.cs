// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Stable, case-sensitive identities for DDS layouts admitted by <see cref="DdsImageDecoder" />.</summary>
public static class DdsImageFormatIds
{
    /// <summary>Legacy DXT1 blocks with visible-selector alpha classification.</summary>
    public const string Dxt1 = "dds.dxt1";

    /// <summary>Legacy DXT3 blocks with explicit four-bit alpha.</summary>
    public const string Dxt3 = "dds.dxt3";

    /// <summary>Legacy DXT5 blocks with interpolated alpha.</summary>
    public const string Dxt5 = "dds.dxt5";

    /// <summary>Legacy ATI1 unsigned single-channel blocks.</summary>
    public const string Ati1 = "dds.ati1";

    /// <summary>Legacy ATI2 unsigned two-channel blocks.</summary>
    public const string Ati2 = "dds.ati2";

    /// <summary>Legacy BC4U unsigned single-channel blocks.</summary>
    public const string Bc4U = "dds.bc4u";

    /// <summary>Legacy BC5U unsigned two-channel blocks.</summary>
    public const string Bc5U = "dds.bc5u";

    /// <summary>Legacy BC5S signed two-channel blocks, admitted only by explicit signed inspection and Float32 decoding.</summary>
    public const string Bc5S = "dds.bc5s";

    /// <summary>Legacy RGB or RGBA data interpreted through validated masks.</summary>
    public const string RgbMasks = "dds.rgb-masks";

    /// <summary>Legacy luminance, optionally with alpha, interpreted through validated masks.</summary>
    public const string LuminanceMasks = "dds.luminance-masks";

    /// <summary>Legacy alpha-only data interpreted through its validated mask.</summary>
    public const string AlphaMask = "dds.alpha-mask";

    /// <summary>DXGI 11: R16G16B16A16_UNORM, retaining sixteen-bit unsigned normalized components.</summary>
    public const string Rgba16Unorm = "dds.dxgi.r16g16b16a16-unorm";

    /// <summary>DXGI 28: R8G8B8A8_UNORM.</summary>
    public const string Rgba8Unorm = "dds.dxgi.r8g8b8a8-unorm";

    /// <summary>DXGI 29: R8G8B8A8_UNORM_SRGB.</summary>
    public const string Rgba8Srgb = "dds.dxgi.r8g8b8a8-unorm-srgb";

    /// <summary>DXGI 30: R8G8B8A8_UINT, retaining its eight-bit integer samples.</summary>
    public const string Rgba8Uint = "dds.dxgi.r8g8b8a8-uint";

    /// <summary>DXGI 49: R8G8_UNORM.</summary>
    public const string Rg8Unorm = "dds.dxgi.r8g8-unorm";

    /// <summary>DXGI 50: R8G8_UINT, retaining its eight-bit integer samples.</summary>
    public const string Rg8Uint = "dds.dxgi.r8g8-uint";

    /// <summary>DXGI 61: R8_UNORM.</summary>
    public const string R8Unorm = "dds.dxgi.r8-unorm";

    /// <summary>DXGI 62: R8_UINT, retaining its eight-bit integer samples.</summary>
    public const string R8Uint = "dds.dxgi.r8-uint";

    /// <summary>DXGI 65: A8_UNORM.</summary>
    public const string A8Unorm = "dds.dxgi.a8-unorm";

    /// <summary>DXGI 71: BC1_UNORM.</summary>
    public const string Bc1Unorm = "dds.dxgi.bc1-unorm";

    /// <summary>DXGI 72: BC1_UNORM_SRGB.</summary>
    public const string Bc1Srgb = "dds.dxgi.bc1-unorm-srgb";

    /// <summary>DXGI 74: BC2_UNORM.</summary>
    public const string Bc2Unorm = "dds.dxgi.bc2-unorm";

    /// <summary>DXGI 75: BC2_UNORM_SRGB.</summary>
    public const string Bc2Srgb = "dds.dxgi.bc2-unorm-srgb";

    /// <summary>DXGI 77: BC3_UNORM.</summary>
    public const string Bc3Unorm = "dds.dxgi.bc3-unorm";

    /// <summary>DXGI 78: BC3_UNORM_SRGB.</summary>
    public const string Bc3Srgb = "dds.dxgi.bc3-unorm-srgb";

    /// <summary>DXGI 80: BC4_UNORM.</summary>
    public const string Bc4Unorm = "dds.dxgi.bc4-unorm";

    /// <summary>DXGI 83: BC5_UNORM.</summary>
    public const string Bc5Unorm = "dds.dxgi.bc5-unorm";

    /// <summary>DXGI 84: BC5_SNORM, admitted only by explicit signed inspection and Float32 decoding.</summary>
    public const string Bc5Snorm = "dds.dxgi.bc5-snorm";

    /// <summary>DXGI 85: B5G6R5_UNORM.</summary>
    public const string Bgr565Unorm = "dds.dxgi.b5g6r5-unorm";

    /// <summary>DXGI 86: B5G5R5A1_UNORM.</summary>
    public const string Bgra5551Unorm = "dds.dxgi.b5g5r5a1-unorm";

    /// <summary>DXGI 87: B8G8R8A8_UNORM.</summary>
    public const string Bgra8Unorm = "dds.dxgi.b8g8r8a8-unorm";

    /// <summary>DXGI 88: B8G8R8X8_UNORM, with no alpha channel.</summary>
    public const string Bgrx8Unorm = "dds.dxgi.b8g8r8x8-unorm";

    /// <summary>DXGI 91: B8G8R8A8_UNORM_SRGB.</summary>
    public const string Bgra8Srgb = "dds.dxgi.b8g8r8a8-unorm-srgb";

    /// <summary>DXGI 93: B8G8R8X8_UNORM_SRGB, with no alpha channel.</summary>
    public const string Bgrx8Srgb = "dds.dxgi.b8g8r8x8-unorm-srgb";

    /// <summary>DXGI 98: BC7_UNORM.</summary>
    public const string Bc7Unorm = "dds.dxgi.bc7-unorm";

    /// <summary>DXGI 99: BC7_UNORM_SRGB.</summary>
    public const string Bc7Srgb = "dds.dxgi.bc7-unorm-srgb";

    /// <summary>DXGI 115: B4G4R4A4_UNORM.</summary>
    public const string Bgra4444Unorm = "dds.dxgi.b4g4r4a4-unorm";
}
