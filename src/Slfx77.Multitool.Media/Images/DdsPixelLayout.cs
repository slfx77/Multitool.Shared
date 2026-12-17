// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Retains a validated DDS sample layout without owning encoded or decoded content.</summary>
/// <param name="FormatId">The exact source layout identity.</param>
/// <param name="BitsPerPixel">Stored bits per sample, including block-compression ratios and unused packed bits.</param>
/// <param name="Channels">The original channel organization before BC1 selector classification.</param>
/// <param name="Compression">BC1 through BC5, BC7, or none for uncompressed storage.</param>
/// <param name="BlockBytes">Eight or sixteen for block compression, otherwise zero.</param>
/// <param name="RedMask">
///     The packed red or luminance mask for layouts up to thirty-two bits. Wider sequential channels use
///     the format identity and zero masks.
/// </param>
/// <param name="GreenMask">The packed green mask.</param>
/// <param name="BlueMask">The packed blue mask.</param>
/// <param name="AlphaMask">The packed alpha mask.</param>
/// <param name="Luminance">Whether the red field supplies all three output color channels.</param>
/// <param name="ColorSpace">Explicit sRGB format metadata, otherwise unknown.</param>
internal readonly record struct DdsPixelLayout(
    string FormatId,
    int BitsPerPixel,
    string Channels,
    string Compression,
    int BlockBytes,
    uint RedMask = 0,
    uint GreenMask = 0,
    uint BlueMask = 0,
    uint AlphaMask = 0,
    bool Luminance = false,
    SceneColorSpace ColorSpace = SceneColorSpace.Unknown);
