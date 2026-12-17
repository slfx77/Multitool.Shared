// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Identifies the stable relative slots in Shared's prepared material texture and sampler tables.</summary>
/// <remarks>
///     Color roles have sRGB views. Data roles have UNORM views without a transfer-function conversion.
///     Original image and sampler identities remain distinct. Absent bindings use Shared's white image/default
///     sampler; consult material binding presence rather than treating a fallback as an authored normal map.
/// </remarks>
public enum NativeSceneTextureRole
{
    /// <summary>Base-color sRGB texture and its sampler; TEXCOORD0.</summary>
    BaseColor = 0,

    /// <summary>Linear tangent-space normal texture and sampler; TEXCOORD1.</summary>
    Normal = 1,

    /// <summary>Linear occlusion texture and sampler; TEXCOORD2.</summary>
    Occlusion = 2,

    /// <summary>Linear packed metallic/roughness texture and sampler; TEXCOORD3.</summary>
    MetallicRoughness = 3,

    /// <summary>Linear specular-strength texture and sampler; TEXCOORD4.</summary>
    Specular = 4,

    /// <summary>Emissive sRGB texture and sampler; TEXCOORD5.</summary>
    Emissive = 5,

    /// <summary>Specular-color sRGB texture and sampler; TEXCOORD6.</summary>
    SpecularColor = 6,

    /// <summary>Linear transmission texture and sampler; TEXCOORD7.</summary>
    Transmission = 7,

    /// <summary>Linear clearcoat-strength texture and sampler; TEXCOORD8.</summary>
    Clearcoat = 8,

    /// <summary>Linear clearcoat-roughness texture and sampler; TEXCOORD9.</summary>
    ClearcoatRoughness = 9,

    /// <summary>Linear clearcoat normal texture and sampler; TEXCOORD10.</summary>
    ClearcoatNormal = 10
}
