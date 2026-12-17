// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Declares the complete existing material tables borrowed by application scene shaders.</summary>
/// <remarks>
///     Both tables use the same stable relative <see cref="NativeSceneTextureRole" /> slots. Applications choose
///     their own root-parameter indices and shader registers, retaining these contiguous table lengths.
///     Shared owns image decoding, uploads, color/data views, authored mips, sampler descriptions and retirement.
///     An absent binding has the existing white image/default sampler and remains absent in the source material.
///     Declaring these tables does not admit additional material or source rendering capabilities.
/// </remarks>
public static class NativeSceneMaterialLayout
{
    /// <summary>Number of contiguous texture SRVs in each selected material's prepared table.</summary>
    public const int TextureCount = 11;

    /// <summary>Number of contiguous sampler descriptors in that material's matching table.</summary>
    public const int SamplerCount = TextureCount;
}
