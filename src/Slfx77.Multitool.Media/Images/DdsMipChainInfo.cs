// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Header metadata and validated extents for one authored two-dimensional DDS mip chain.</summary>
/// <remarks>
///     Inspection reads only headers. It does not classify BC1 alpha selectors, decode texels, generate missing
///     levels or infer a packed lower-level row alignment from unrelated trailing bytes. Lower packed rows are tight;
///     padded multi-level packed sources require an explicit source adapter.
/// </remarks>
public sealed class DdsMipChainInfo
{
    /// <summary>Retains the validated header interpretation and privately owned immutable level descriptions.</summary>
    /// <param name="declaredMipCount">The original count; zero leaves only the top level established.</param>
    /// <param name="hasMipCountFlag">Whether DDSD_MIPMAPCOUNT was present.</param>
    /// <param name="layout">The admitted sample layout, without game-specific interpretation.</param>
    /// <param name="alphaMode">The original DX10 alpha declaration or unknown for a legacy header.</param>
    /// <param name="levels">New, privately owned level descriptors in authored order.</param>
    internal DdsMipChainInfo(uint declaredMipCount, bool hasMipCountFlag, DdsPixelLayout layout,
        SceneAlphaMeaning alphaMode, DdsMipLevelInfo[] levels)
    {
        DeclaredMipCount = declaredMipCount;
        HasMipCountFlag = hasMipCountFlag;
        Layout = layout;
        AlphaMode = alphaMode;
        Levels = Array.AsReadOnly(levels);
    }

    /// <summary>The positive level-zero width in texels.</summary>
    public int Width => Levels[0].Width;

    /// <summary>The positive level-zero height in texels.</summary>
    public int Height => Levels[0].Height;

    /// <summary>The original count; zero means unspecified and establishes only level zero.</summary>
    public uint DeclaredMipCount { get; }

    /// <summary>Whether DDSD_MIPMAPCOUNT was set; valid counts are retained when the flag is omitted.</summary>
    public bool HasMipCountFlag { get; }

    /// <summary>The exact source storage identity from <see cref="DdsImageFormatIds" />.</summary>
    public string FormatId => Layout.FormatId;

    /// <summary>Stored packed bits or the nominal four/eight bits per texel for compressed blocks.</summary>
    public int BitsPerPixel => Layout.BitsPerPixel;

    /// <summary>BC1 through BC5, BC7, or none for packed samples.</summary>
    public string Compression => Layout.Compression;

    /// <summary>Explicit sRGB metadata, otherwise unknown; samples are not color-converted.</summary>
    public SceneColorSpace ColorSpace => Layout.ColorSpace;

    /// <summary>The declared alpha interpretation, independent of actual alpha usage and material blending.</summary>
    public SceneAlphaMeaning AlphaMode { get; }

    /// <summary>Every established authored level, with source-relative offsets and no retained source owner.</summary>
    public IReadOnlyList<DdsMipLevelInfo> Levels { get; }

    /// <summary>The immutable internal storage descriptor used by the existing shared pixel decoders.</summary>
    internal DdsPixelLayout Layout { get; }
}
