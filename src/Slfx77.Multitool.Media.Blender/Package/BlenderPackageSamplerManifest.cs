// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One document sampling policy; the script builds a per-axis wrap group from it.</summary>
/// <param name="WrapU">The <c>SceneTextureWrap</c> member name for U.</param>
/// <param name="WrapV">The <c>SceneTextureWrap</c> member name for V.</param>
/// <param name="MinFilter">The <c>SceneTextureFilter</c> member name for minification.</param>
/// <param name="MagFilter">The <c>SceneTextureFilter</c> member name for magnification.</param>
/// <param name="UsesMipmaps">Whether minification or authored anisotropy explicitly requires mip levels.</param>
public sealed record BlenderPackageSamplerManifest(
    string WrapU,
    string WrapV,
    string MinFilter,
    string MagFilter,
    bool UsesMipmaps)
{
    /// <summary>Null when absent; a present request can retain an unspecified numerical maximum.</summary>
    public BlenderPackageAnisotropyManifest? Anisotropy { get; init; }
}
