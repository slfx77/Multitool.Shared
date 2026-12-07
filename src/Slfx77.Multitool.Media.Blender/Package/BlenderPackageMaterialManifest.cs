// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The full document material row: portable fields, every binding, the exact source values and the render state.</summary>
/// <param name="Name">The material label, stored as <c>mt_name</c>.</param>
/// <param name="BaseColor">The portable RGBA factor.</param>
/// <param name="Texture">The base-color binding, or null.</param>
/// <param name="AlphaMode">The <c>SceneAlphaMode</c> member name already selected by the reader.</param>
/// <param name="AlphaCutoff">The mask threshold.</param>
/// <param name="DoubleSided">Whether both faces are visible.</param>
/// <param name="Unlit">Whether lighting is baked into the surface.</param>
/// <param name="LightingModel">The <c>SceneLightingModel</c> member name.</param>
/// <param name="NormalTexture">The tangent-space normal binding, or null.</param>
/// <param name="NormalScale">The normal perturbation strength.</param>
/// <param name="MetallicRoughnessTexture">The packed metallic-roughness binding, or null.</param>
/// <param name="MetallicFactor">The metalness multiplier.</param>
/// <param name="RoughnessFactor">The roughness multiplier.</param>
/// <param name="IndexOfRefraction">The dielectric index of refraction, or zero for the glTF effective-infinity convention.</param>
/// <param name="SpecularTexture">The specular strength binding read from alpha, or null.</param>
/// <param name="SpecularFactor">The specular strength multiplier.</param>
/// <param name="SpecularColorTexture">The dielectric specular color binding, or null.</param>
/// <param name="SpecularColorFactor">Linear RGB multipliers for dielectric specular color.</param>
/// <param name="OcclusionTexture">The ambient-occlusion binding read from red, or null.</param>
/// <param name="OcclusionStrength">The occlusion strength.</param>
/// <param name="EmissiveTexture">The emissive binding, or null.</param>
/// <param name="EmissiveFactor">The linear RGB emission multipliers.</param>
/// <param name="EmissiveStrength">The multiplier applied to linear emission after its factor and texture.</param>
/// <param name="Source">The exact source factors and ordered layers, or null for a portable-only material.</param>
/// <param name="RenderState">The exact source render state, or null when undeclared.</param>
/// <param name="Extras">The material's object-shaped extras JSON verbatim, or null.</param>
/// <param name="TransmissionFactor">Ordinary dielectric transmission weight, independent of source blend equations.</param>
/// <param name="TransmissionTexture">
///     Optional linear-red multiplier for ordinary transmission, with its own sampling
///     identity.
/// </param>
/// <param name="ClearcoatFactor">
///     The independent coat weight, multiplied by the optional linear-red texture; null for an
///     absent coat.
/// </param>
/// <param name="ClearcoatRoughnessFactor">
///     The coat roughness, multiplied by the optional linear-green texture; null for an
///     absent coat.
/// </param>
/// <param name="ClearcoatTexture">The independent linear-red coat binding, or null.</param>
/// <param name="ClearcoatRoughnessTexture">The independent linear-green coat roughness binding, or null.</param>
/// <param name="ClearcoatNormalTexture">The independent tangent-space coat normal binding, or null.</param>
/// <param name="ClearcoatNormalScale">The coat normal's tangent-plane perturbation scale; null for an absent coat.</param>
/// <param name="BlendAlphaCutoff">
///     The declared blend cutoff of a Blend, Additive or Subtractive surface, or null when undeclared.
/// </param>
public sealed record BlenderPackageMaterialManifest(
    string Name,
    IReadOnlyList<float> BaseColor,
    BlenderPackageTextureBindingManifest? Texture,
    string AlphaMode,
    float AlphaCutoff,
    bool DoubleSided,
    bool Unlit,
    string LightingModel,
    BlenderPackageTextureBindingManifest? NormalTexture,
    float NormalScale,
    BlenderPackageTextureBindingManifest? MetallicRoughnessTexture,
    float MetallicFactor,
    float RoughnessFactor,
    float IndexOfRefraction,
    BlenderPackageTextureBindingManifest? SpecularTexture,
    float SpecularFactor,
    BlenderPackageTextureBindingManifest? SpecularColorTexture,
    IReadOnlyList<float> SpecularColorFactor,
    BlenderPackageTextureBindingManifest? OcclusionTexture,
    float OcclusionStrength,
    BlenderPackageTextureBindingManifest? EmissiveTexture,
    IReadOnlyList<float> EmissiveFactor,
    float EmissiveStrength,
    BlenderPackageMaterialSourceManifest? Source,
    BlenderPackageRenderStateManifest? RenderState,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras,
    float TransmissionFactor = 0,
    BlenderPackageTextureBindingManifest? TransmissionTexture = null,
    float? ClearcoatFactor = null,
    float? ClearcoatRoughnessFactor = null,
    BlenderPackageTextureBindingManifest? ClearcoatTexture = null,
    BlenderPackageTextureBindingManifest? ClearcoatRoughnessTexture = null,
    BlenderPackageTextureBindingManifest? ClearcoatNormalTexture = null,
    float? ClearcoatNormalScale = null,
    float? BlendAlphaCutoff = null);
