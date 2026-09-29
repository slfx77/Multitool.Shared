// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Describes one admitted two-dimensional DDS level zero without owning image payloads.</summary>
/// <remarks>
///     Header-only inspection describes the expected extent without validating payload presence.
///     Full inspection validates level zero only. A declared mip count neither verifies nor retains lower levels.
///     Alpha channel presence, actual BC1 selector use and declared alpha interpretation are distinct from material
///     blending.
/// </remarks>
public sealed class DdsImageInfo
{
    /// <summary>Retains already-validated dimensions, storage extent and source declarations.</summary>
    internal DdsImageInfo(int width, int height, uint declaredMipCount, bool hasMipCountFlag,
        int encodedOffset, int encodedLength, int rowPitch, DdsPixelLayout layout,
        string storedChannels, SceneAlphaMeaning alphaMode)
    {
        Width = width;
        Height = height;
        DeclaredMipCount = declaredMipCount;
        HasMipCountFlag = hasMipCountFlag;
        EncodedOffset = encodedOffset;
        EncodedLength = encodedLength;
        RowPitch = rowPitch;
        Layout = layout;
        StoredChannels = storedChannels;
        AlphaMode = alphaMode;
    }

    /// <summary>The positive level-zero width in texels.</summary>
    public int Width { get; }

    /// <summary>The positive level-zero height in texels.</summary>
    public int Height { get; }

    /// <summary>The raw mip count; zero means unspecified. This does not establish the presence of lower mip data.</summary>
    public uint DeclaredMipCount { get; }

    /// <summary>Whether DDSD_MIPMAPCOUNT was set; valid counts are retained even when this commonly omitted flag is absent.</summary>
    public bool HasMipCountFlag { get; }

    /// <summary>The byte offset of the original level-zero payload, including any DX10 header.</summary>
    public int EncodedOffset { get; }

    /// <summary>The exact admitted level-zero byte count, including packed row padding and partial-edge blocks.</summary>
    public int EncodedLength { get; }

    /// <summary>Bytes per packed scan line or row of compressed blocks.</summary>
    public int RowPitch { get; }

    /// <summary>A stable exact layout identity from <see cref="DdsImageFormatIds" />.</summary>
    public string FormatId => Layout.FormatId;

    /// <summary>Stored bits per texel, including unused packed bits; block formats report their nominal four or eight bits.</summary>
    public int BitsPerPixel => Layout.BitsPerPixel;

    /// <summary>
    ///     R, RG, RGB, RGBA, L, LA or A; BC1 reports possible alpha for header-only inspection, or measured visible alpha
    ///     for full inspection.
    /// </summary>
    public string StoredChannels { get; }

    /// <summary>Whether alpha is stored or possible; full BC1 inspection instead reports visible transparent selector use.</summary>
    public bool HasAlphaChannel => StoredChannels.Contains('A');

    /// <summary>BC1, BC2, BC3, BC4, BC5, BC7 or none; this describes storage without assigning game-specific interpretation.</summary>
    public string Compression => Layout.Compression;

    /// <summary>Explicit sRGB format metadata, otherwise unknown; legacy color space is never inferred.</summary>
    public SceneColorSpace ColorSpace => Layout.ColorSpace;

    /// <summary>The DX10 alpha interpretation, or unknown for legacy and undeclared modes; independent of channel absence.</summary>
    public SceneAlphaMeaning AlphaMode { get; }

    /// <summary>The immutable internal decoder layout; it contains only primitive metadata.</summary>
    internal DdsPixelLayout Layout { get; }
}
