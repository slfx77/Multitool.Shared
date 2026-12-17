// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Defines the existing Float32 posed-vertex ABI borrowed by native scene draw routes at input slot zero.</summary>
/// <remarks>
///     Offsets are bytes from the start of each vertex. Position, normal and tangent directions contain three
///     Float32 components, color contains four, and each texture coordinate contains two. Additional source
///     attribute slots retain their independently declared encodings and strides; they do not extend this layout.
/// </remarks>
public static class NativeSceneVertexLayout
{
    /// <summary>The complete input-assembler stride, in bytes.</summary>
    public const int Stride = 152;

    /// <summary>Byte offset of the three-component posed world position.</summary>
    public const int PositionOffset = 0;

    /// <summary>Byte offset of the three-component posed world normal.</summary>
    public const int NormalOffset = 12;

    /// <summary>Byte offset of the four-component linear RGBA vertex color.</summary>
    public const int ColorOffset = 24;

    /// <summary>Byte offset of the two-component base-color texture coordinates.</summary>
    public const int BaseColorTexCoordOffset = 40;

    /// <summary>Byte offset of the three-component authored world tangent.</summary>
    public const int TangentOffset = 48;

    /// <summary>Byte offset of the three-component authored world bitangent.</summary>
    public const int BitangentOffset = 60;

    /// <summary>Byte offset of the two-component normal-map texture coordinates.</summary>
    public const int NormalTexCoordOffset = 72;

    /// <summary>Byte offset of the two-component occlusion texture coordinates.</summary>
    public const int OcclusionTexCoordOffset = 80;

    /// <summary>Byte offset of the two-component metallic-roughness texture coordinates.</summary>
    public const int MetallicRoughnessTexCoordOffset = 88;

    /// <summary>Byte offset of the two-component specular-strength texture coordinates.</summary>
    public const int SpecularTexCoordOffset = 96;

    /// <summary>Byte offset of the two-component emissive texture coordinates.</summary>
    public const int EmissiveTexCoordOffset = 104;

    /// <summary>Byte offset of the two-component specular-color texture coordinates.</summary>
    public const int SpecularColorTexCoordOffset = 112;

    /// <summary>Byte offset of the two-component transmission texture coordinates.</summary>
    public const int TransmissionTexCoordOffset = 120;

    /// <summary>Byte offset of the two-component clearcoat-strength texture coordinates.</summary>
    public const int ClearcoatTexCoordOffset = 128;

    /// <summary>Byte offset of the two-component clearcoat-roughness texture coordinates.</summary>
    public const int ClearcoatRoughnessTexCoordOffset = 136;

    /// <summary>Byte offset of the two-component clearcoat-normal texture coordinates.</summary>
    public const int ClearcoatNormalTexCoordOffset = 144;
}
