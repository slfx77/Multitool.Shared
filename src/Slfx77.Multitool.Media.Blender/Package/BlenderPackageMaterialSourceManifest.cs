// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The exact reader-declared material factors and ordered layers, stored by the script as
///     <c>mt_material_source</c>.
/// </summary>
/// <param name="BaseColor">The source RGBA factor without clamping or color-space conversion.</param>
/// <param name="Unlit">The explicit source unlit declaration.</param>
/// <param name="LightingModel">The <c>SceneLightingModel</c> member name declared by the reader.</param>
/// <param name="Layers">Ordered layer occurrences, including repeated roles and bindings.</param>
/// <param name="AmbientColor">The exact ambient RGB factor, or null when undeclared.</param>
/// <param name="SpecularColor">The exact specular RGB factor, or null.</param>
/// <param name="Glossiness">The exact source glossiness, or null; never converted to roughness here.</param>
/// <param name="EmissiveColor">The exact emission RGB factor, or null.</param>
/// <param name="EmissiveMultiplier">The exact separate emission multiplier, or null; not applied to the color.</param>
/// <param name="IndexOfRefraction">The exact source index of refraction, or null.</param>
/// <param name="MetallicFactor">The exact metalness factor, or null.</param>
/// <param name="RoughnessFactor">The exact roughness factor, or null.</param>
/// <param name="SpecularFactor">The exact scalar specular factor, or null.</param>
/// <param name="NormalScale">The exact normal perturbation scale, or null.</param>
/// <param name="OcclusionStrength">The exact occlusion strength, or null.</param>
/// <param name="NormalGreen">The declared normal green convention, or null.</param>
/// <param name="TransmissionFactor">The exact ordinary transmission weight, or null when undeclared.</param>
/// <param name="ClearcoatFactor">The exact coat weight, or null when undeclared.</param>
/// <param name="ClearcoatRoughnessFactor">The exact coat roughness, or null when undeclared.</param>
/// <param name="ClearcoatNormalScale">The independent coat normal scale, or null when undeclared.</param>
public sealed record BlenderPackageMaterialSourceManifest(
    IReadOnlyList<float> BaseColor,
    bool Unlit,
    string LightingModel,
    IReadOnlyList<BlenderPackageTextureLayerManifest> Layers,
    IReadOnlyList<float>? AmbientColor,
    IReadOnlyList<float>? SpecularColor,
    float? Glossiness,
    IReadOnlyList<float>? EmissiveColor,
    float? EmissiveMultiplier,
    float? IndexOfRefraction,
    float? MetallicFactor,
    float? RoughnessFactor,
    float? SpecularFactor,
    float? NormalScale,
    float? OcclusionStrength,
    BlenderPackageNormalGreenManifest? NormalGreen,
    float? TransmissionFactor = null,
    float? ClearcoatFactor = null,
    float? ClearcoatRoughnessFactor = null,
    float? ClearcoatNormalScale = null);
