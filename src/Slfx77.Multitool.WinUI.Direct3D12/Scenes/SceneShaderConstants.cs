using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Exact 52-DWORD root-constant payload for native Lambert and metallic-roughness surfaces.</summary>
/// <remarks>
///     The renderer supplies finite, coherent values. The matrix uses System.Numerics row-vector
///     order; light direction is already normalized by the renderer. No intensity, color conversion,
///     normalization or material fallback is introduced by this value type.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly struct SceneShaderConstants
{
    /// <summary>The exact root-constant count, independent of descriptor-table parameters.</summary>
    internal const uint DwordCount = 52;

    /// <summary>The exact native constant payload size.</summary>
    internal const int ByteLength = 208;

    /// <summary>Copies one coherent draw's matrix, material, explicit light and normal-admission flags.</summary>
    /// <param name="viewProjection">World-to-clip row-vector matrix, copied without transposition.</param>
    /// <param name="baseColor">Linear RGBA material factor multiplied by vertex color and sampled texture.</param>
    /// <param name="lightDirectionAndIntensity">Normalized direction toward the light in XYZ; explicit intensity in W.</param>
    /// <param name="ambientColor">Explicit linear RGB ambient contribution; the supplied W is ignored.</param>
    /// <param name="flags">
    ///     Authored alpha mode 0/1/2/3 or internal blend-fragment mode 4 (opaque only)/5 (soft only),
    ///     mask cutoff, unlit 0/1 and normal mode: authored 0, undefined 1, surface-derived 2.
    /// </param>
    /// <param name="maps">
    ///     Normal basis (0 disabled, 1 authored, 2 derivatives), normal XY scale, occlusion enabled and
    ///     strength.
    /// </param>
    /// <param name="pbr">Encoded lighting/IOR, metalness, roughness and dielectric specular strength.</param>
    /// <param name="view">Eye position with W=1 for perspective, or direction toward the viewer with W=0 for orthographic.</param>
    /// <param name="emission">
    ///     Linear emissive RGB and map bits: metallic-roughness 1, specular strength 2, emissive 4,
    ///     specular color 8.
    /// </param>
    /// <param name="specularColor">Linear dielectric specular color, defaulting to white; red occupies ambient W.</param>
    /// <param name="transmissionFactor">Fraction of dielectric diffuse energy transmitted through the thin surface.</param>
    internal SceneShaderConstants(Matrix4x4 viewProjection, Vector4 baseColor,
        Vector4 lightDirectionAndIntensity, Vector4 ambientColor, Vector4 flags, Vector4 maps = default,
        Vector4 pbr = default, Vector4 view = default, Vector4 emission = default, Vector3? specularColor = null,
        float transmissionFactor = 0)
    {
        ViewProjection = viewProjection;
        BaseColor = baseColor;
        LightDirectionAndIntensity = lightDirectionAndIntensity;
        var color = specularColor ?? Vector3.One;
        AmbientColor = new Vector4(ambientColor.X, ambientColor.Y, ambientColor.Z, color.X);
        Flags = flags;
        Maps = maps;
        Pbr = pbr;
        View = view;
        Emission = emission;
        SpecularColorGB = new Vector2(color.Y, color.Z);
        TransmissionFactor = transmissionFactor;
        Padding = 0;
    }

    /// <summary>Selects the normal basis for this primitive and retains the material's map strengths.</summary>
    /// <param name="material">Selected material, or null for the unmapped default surface.</param>
    /// <param name="primitive">Validated geometry; flat surfaces ignore authored tangents.</param>
    /// <returns>Normal basis mode, XY scale, occlusion enabled and occlusion strength.</returns>
    /// <remarks>
    ///     Derivative mode uses the current deformed position and the normal map's selected UVs.
    ///     It does not generate stored tangents or change exported geometry. Time and auxiliary space are constant.
    /// </remarks>
    internal static Vector4 CreateMapFlags(SceneMaterial? material, ScenePrimitive primitive)
    {
        return new Vector4(
            material?.NormalTexture is null ? 0 :
            primitive.NormalMode == SceneNormalMode.Flat || primitive.Tangents is null ? 2 : 1,
            material?.NormalScale ?? 1, material?.OcclusionTexture is null ? 0 : 1,
            material?.OcclusionStrength ?? 1);
    }

    /// <summary>Packs the selected material's lighting profile and factors without increasing the root payload.</summary>
    /// <param name="material">Validated material, or null for the default Lambert surface.</param>
    /// <returns>
    ///     Zero for Lambert or the PBR index of refraction (minus one for its special zero value),
    ///     followed by metallic, roughness and specular factors.
    /// </returns>
    /// <remarks>
    ///     Positive IOR values are copied exactly; the negative sentinel distinguishes infinite IOR
    ///     from Lambert. No normalization or arithmetic rounding is applied. Time and space are constant.
    /// </remarks>
    internal static Vector4 CreatePbrFlags(SceneMaterial? material)
    {
        return new Vector4(
            material?.LightingModel == SceneLightingModel.MetallicRoughness
                ? material.IndexOfRefraction == 0 ? -1 : material.IndexOfRefraction
                : 0,
            material?.MetallicFactor ?? 0, material?.RoughnessFactor ?? 1, material?.SpecularFactor ?? 1);
    }

    /// <summary>Encodes the coherent pose's normal policy without changing the root-constant layout.</summary>
    /// <param name="status">The sampled normal status; unsupported statuses disable direct lighting.</param>
    /// <returns>Zero for authored or unlit, two for current-surface derivatives, or one for undefined normals.</returns>
    internal static float CreateNormalFlag(SceneNormalStatus status)
    {
        return status switch
        {
            SceneNormalStatus.Defined or SceneNormalStatus.Unlit => 0,
            SceneNormalStatus.SurfaceDerived => 2,
            _ => 1
        };
    }

    /// <summary>Row-major matrix at byte offset zero, occupying sixteen DWORDs.</summary>
    internal readonly Matrix4x4 ViewProjection;

    /// <summary>Linear RGBA material factor at byte offset sixty-four.</summary>
    internal readonly Vector4 BaseColor;

    /// <summary>World light direction and explicit intensity at byte offset eighty.</summary>
    internal readonly Vector4 LightDirectionAndIntensity;

    /// <summary>Linear ambient RGB and specular color red at byte offset ninety-six.</summary>
    internal readonly Vector4 AmbientColor;

    /// <summary>Authored alpha or internal blend-fragment mode, cutoff, unlit and normal flags at byte offset 112.</summary>
    internal readonly Vector4 Flags;

    /// <summary>Normal basis mode/scale and occlusion enable/strength at byte offset one hundred twenty-eight.</summary>
    internal readonly Vector4 Maps;

    /// <summary>Encoded lighting/IOR and metallic/roughness/specular factors at byte offset 144.</summary>
    internal readonly Vector4 Pbr;

    /// <summary>View position or direction, with perspective flag, at byte offset 160.</summary>
    internal readonly Vector4 View;

    /// <summary>Linear emission and additional map-enable bits at byte offset 176.</summary>
    internal readonly Vector4 Emission;

    /// <summary>Linear specular color green and blue at byte offset 192, keeping the root signature within 64 DWORDs.</summary>
    internal readonly Vector2 SpecularColorGB;

    /// <summary>Thin-surface transmission factor at byte offset 200; independent of alpha coverage.</summary>
    internal readonly float TransmissionFactor;

    /// <summary>Zero alignment lane completing the final HLSL constant vector.</summary>
    internal readonly float Padding;
}
