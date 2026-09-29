// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The source texture declarations retained without decoding; unknown values stay null rather than being
///     inferred.
/// </summary>
/// <param name="Width">The declared base width, or null.</param>
/// <param name="Height">The declared base height, or null.</param>
/// <param name="Depth">The declared base depth, or null.</param>
/// <param name="ArrayLayers">The source array-layer count, or null.</param>
/// <param name="IsCube">The explicit cube declaration, or null when unknown.</param>
/// <param name="MipLevels">Ordered global mip declarations; omitted levels are not synthesized.</param>
/// <param name="PixelFormatNamespace">The exact source format namespace (FourCC, DXGI, Xenos, GS, …), or null.</param>
/// <param name="PixelFormatCode">The exact source format code, or null.</param>
/// <param name="BitsPerPixel">The source bits per pixel, or null.</param>
/// <param name="Channels">The <c>SceneTextureChannels</c> member name.</param>
/// <param name="Compression">The exact compression description, or null.</param>
/// <param name="ColorSpace">The <c>SceneColorSpace</c> member name declared for the samples.</param>
/// <param name="ColorSpaceProvenance">The <c>SceneValueProvenance</c> member name for that declaration.</param>
/// <param name="ColorSpaceEvidence">The reader's exact evidence, or null.</param>
/// <param name="AlphaMeaning">The <c>SceneAlphaMeaning</c> member name.</param>
/// <param name="Layout">The exact storage-layout description, or null.</param>
public sealed record BlenderPackageTextureDescriptorManifest(
    int? Width,
    int? Height,
    int? Depth,
    int? ArrayLayers,
    bool? IsCube,
    IReadOnlyList<BlenderPackageTextureMipManifest> MipLevels,
    string? PixelFormatNamespace,
    string? PixelFormatCode,
    double? BitsPerPixel,
    string Channels,
    string? Compression,
    string ColorSpace,
    string ColorSpaceProvenance,
    string? ColorSpaceEvidence,
    string AlphaMeaning,
    string? Layout);
