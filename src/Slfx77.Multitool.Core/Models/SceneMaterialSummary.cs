using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Derives ordinary material fields while retaining exact source values and explicit projection limitations.</summary>
/// <remarks>
///     This summary is not a writer plan or renderer admission. Source material, render state and
///     every layer remain attached, and legacy consumers require an explicit lowering step. Algebraic map
///     projection assumes normalized sampled channels; image formats, transfer functions, raster state and
///     complete lighting fidelity are checked by the consuming writer independently. A layer stack projects its
///     base layer where an ordinary field reproduces it exactly and reports every other feature under a key that
///     starts with "layer-stack/"; a texture layer whose coordinates are generated per view or whose sample has a
///     per-vertex factor or a clamp never projects into an ordinary binding.
/// </remarks>
public sealed class SceneMaterialSummary
{
    /// <summary>Retains one derived material and owns the ordered derivation limitations.</summary>
    private SceneMaterialSummary(SceneMaterial material, SceneMaterialAlphaSummary alpha,
        List<SceneMaterialSummaryIssue> issues)
    {
        Material = material;
        Alpha = alpha;
        Issues = issues.AsReadOnly();
    }

    /// <summary>The ordinary fields and their unchanged exact source declaration.</summary>
    public SceneMaterial Material { get; }

    /// <summary>The independent alpha-algebra result, including absent or unavailable mappings.</summary>
    public SceneMaterialAlphaSummary Alpha { get; }

    /// <summary>Known projection limitations, not an exhaustive writer fidelity classification.</summary>
    public IReadOnlyList<SceneMaterialSummaryIssue> Issues { get; }

    /// <summary>Computes the shared material summary without decoding images, baking layers or modifying source values.</summary>
    /// <param name="name">The original display label.</param>
    /// <param name="source">The owned exact factors and layer sequence.</param>
    /// <param name="renderState">Optional exact source raster and blending declarations.</param>
    /// <param name="extrasJson">Optional object-shaped source extras, retained in the result.</param>
    /// <returns>A deterministic source-retaining material and its explicit derivation limitations.</returns>
    /// <exception cref="ArgumentNullException">The name or source is null.</exception>
    /// <exception cref="ArgumentException">Extras are not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Extras are malformed JSON.</exception>
    public static SceneMaterialSummary Derive(string name, SceneMaterialSource source,
        SceneRenderState? renderState = null, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(source);
        var issues = new List<SceneMaterialSummaryIssue>();
        if (source.RequiredPreparation is { } requirement)
        {
            issues.Add(new SceneMaterialSummaryIssue("source-preparation",
                $"{requirement.Code}: {requirement.Reason}"));
        }

        var alpha = SceneMaterialAlphaSummary.Derive(renderState);
        // A blend declared with an enabled alpha test has no single portable mode; the native rule reads it as that
        // blend with a cutoff. Its exactness replaces the summary's, which can never be exact for the pair.
        var blendTest = SceneNativeAlphaRule.Derive(renderState);
        var tested = blendTest.Mode is not null;
        if (tested ? !blendTest.IsExact : !alpha.IsExact)
        {
            issues.Add(new SceneMaterialSummaryIssue("render-state/alpha", tested ? blendTest.Reason : alpha.Reason));
        }

        var alphaMode = blendTest.Mode ?? alpha.Mode ?? SceneAlphaMode.Opaque;
        var stack = source.LayerStack is { } layered
            ? SceneMaterialSummaryLayerStack.Project(source, layered, alphaMode, issues)
            : null;
        var (baseMap, baseFactor) = stack is not null
            ? (stack.BaseTexture, stack.BaseColor)
            : SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.BaseColor, source.BaseColor, 15, true,
                issues);
        for (var index = 0; index < source.Layers.Count; index++)
        {
            var role = source.Layers[index].Role;
            if (role is SceneTextureLayerRole.Detail or SceneTextureLayerRole.Dark or SceneTextureLayerRole.Decal)
            {
                baseMap = null;
                baseFactor = source.BaseColor;
                issues.Add(new SceneMaterialSummaryIssue($"layers/{index}",
                    "The ordered base-color layer stack requires image baking or a layered material implementation."));
            }
            else if (role is SceneTextureLayerRole.Parallax or SceneTextureLayerRole.Environment or
                     SceneTextureLayerRole.EnvironmentMask or SceneTextureLayerRole.LightMap)
            {
                issues.Add(new SceneMaterialSummaryIssue($"layers/{index}",
                    "This role has no equivalent ordinary material field; the original layer remains available to the writer."));
            }

            if (source.Layers[index].CoordinateGenerator is not null)
            {
                issues.Add(new SceneMaterialSummaryIssue($"layers/{index}",
                    "This layer's coordinates are generated per view; no ordinary binding samples them, and the generator remains available to the writer."));
            }

            if (source.Layers[index].VertexFactor is not null)
            {
                issues.Add(new SceneMaterialSummaryIssue($"layers/{index}",
                    "This layer's sample is multiplied by a per-vertex factor that no ordinary binding expresses."));
            }

            if (source.Layers[index].ClampSample)
            {
                issues.Add(new SceneMaterialSummaryIssue($"layers/{index}",
                    "This layer clamps its sample to [0, 1], which no ordinary binding expresses."));
            }
        }

        var (normalMap, _) = stack is not null
            ? (stack.NormalTexture, Vector4.One)
            : SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.Normal, Vector4.One, 7, false, issues);
        if (normalMap is not null && source.NormalGreen?.Green == SceneNormalGreen.Down)
        {
            issues.Add(new SceneMaterialSummaryIssue("normal-green",
                "The source's downward green convention requires explicit normal-map interpretation or conversion."));
        }

        var (specularMap, specular) = SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.Specular,
            new Vector4(source.SpecularFactor ?? 1), 8, true, issues);
        var (specularColorMap, specularColor) = SceneMaterialSummaryLayers.Project(source,
            SceneTextureLayerRole.SpecularColor,
            new Vector4(source.SpecularColor ?? Vector3.One, 1), 7, true, issues);
        var (metallicMap, metallic) = stack is not null
            ? (stack.MetallicRoughnessTexture, new Vector4(1, stack.Roughness, stack.Metalness, 1))
            : SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.MetallicRoughness,
                new Vector4(1, source.RoughnessFactor ?? 1, source.MetallicFactor ?? 0, 1), 6, true, issues);
        var (occlusionMap, _) = stack is not null
            ? (stack.OcclusionTexture, Vector4.One)
            : SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.Occlusion, Vector4.One, 1, false,
                issues);
        var (transmissionMap, transmission) = stack is not null
            ? ((SceneTextureBinding?)null, Vector4.Zero)
            : SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.Transmission,
                new Vector4(source.TransmissionFactor ?? 0), 1, true, issues);
        var (clearcoatMap, clearcoat) = SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.Clearcoat,
            new Vector4(source.ClearcoatFactor ?? 0), 1, true, issues);
        var (clearcoatRoughnessMap, clearcoatRoughness) = SceneMaterialSummaryLayers.Project(source,
            SceneTextureLayerRole.ClearcoatRoughness,
            new Vector4(source.ClearcoatRoughnessFactor ?? 0), 2, true, issues);
        var (clearcoatNormalMap, _) = SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.ClearcoatNormal,
            Vector4.One, 7, false, issues);
        var (emissiveMap, emissive) = stack is not null
            ? ((SceneTextureBinding?)null, new Vector4(0, 0, 0, 1))
            : SceneMaterialSummaryLayers.Project(source, SceneTextureLayerRole.Glow,
                new Vector4(source.EmissiveColor ?? Vector3.Zero, 1), 7, true, issues);
        if (emissiveMap is not null && source.EmissiveColor is null)
        {
            issues.Add(new SceneMaterialSummaryIssue("emissive-color",
                "The source has a glow layer without a declared emission color; the zero summary is not an inferred engine default."));
        }

        // A stack's emission is its own channel; a declared source emission factor is reported, not applied.
        var multiplier = stack is not null ? 1 : source.EmissiveMultiplier ?? 1;
        var emission = Emission(new Vector3(emissive.X, emissive.Y, emissive.Z), multiplier, issues);

        var lighting = source.LightingModel;
        if (lighting is SceneLightingModel.Phong or SceneLightingModel.BlinnPhong)
        {
            lighting = SceneLightingModel.MetallicRoughness;
            issues.Add(new SceneMaterialSummaryIssue("lighting-model",
                "The source specular lighting response needs an independently bounded PBR conversion; the roughness fallback does not establish fidelity."));
        }

        if (source.Glossiness is not null)
        {
            issues.Add(new SceneMaterialSummaryIssue("glossiness",
                "Authored glossiness remains independent of roughness; no source-model conversion has been selected."));
        }

        if (source.AmbientColor is not null)
        {
            issues.Add(new SceneMaterialSummaryIssue("ambient-color",
                "Ambient color has no independent ordinary PBR material factor."));
        }

        var ior = source.IndexOfRefraction ?? 1.5f;
        if (ior != 0 && ior < 1)
        {
            issues.Add(new SceneMaterialSummaryIssue("index-of-refraction",
                "The original index of refraction is outside the ordinary material domain; the summary uses 1.5."));
            ior = 1.5f;
        }

        var material = new SceneMaterial(name, UnitColor(baseFactor, "base-color", issues), baseMap,
            alphaMode, alpha.Cutoff ?? .5f,
            renderState?.Cull == SceneCullMode.None || (renderState?.Cull is null &&
                                                        renderState?.Stencil?.DrawMode == SceneStencilDrawMode.Both),
            source.Unlit, extrasJson)
        {
            Source = source,
            RenderState = renderState,
            BlendAlphaCutoff = blendTest.Cutoff,
            LightingModel = lighting,
            NormalTexture = normalMap,
            NormalScale = stack?.NormalScale ?? source.NormalScale ?? 1,
            SpecularTexture = specularMap,
            SpecularFactor = Unit(specular.W, "specular-factor", issues),
            SpecularColorTexture = specularColorMap,
            SpecularColorFactor = Nonnegative(new Vector3(specularColor.X, specularColor.Y, specularColor.Z),
                "specular-color", issues),
            MetallicRoughnessTexture = metallicMap,
            MetallicFactor = Unit(metallic.Z, "metallic-factor", issues),
            RoughnessFactor = Unit(metallic.Y, "roughness-factor", issues),
            TransmissionTexture = transmissionMap,
            TransmissionFactor = Unit(transmission.X, "transmission-factor", issues),
            ClearcoatTexture = clearcoatMap,
            ClearcoatFactor = Unit(clearcoat.X, "clearcoat-factor", issues),
            ClearcoatRoughnessTexture = clearcoatRoughnessMap,
            ClearcoatRoughnessFactor = Unit(clearcoatRoughness.Y, "clearcoat-roughness-factor", issues),
            ClearcoatNormalTexture = clearcoatNormalMap,
            ClearcoatNormalScale = source.ClearcoatNormalScale ?? 1,
            OcclusionTexture = occlusionMap,
            OcclusionStrength = Unit(stack is not null ? 1 : source.OcclusionStrength ?? 1, "occlusion-strength",
                issues),
            EmissiveTexture = emissiveMap,
            EmissiveFactor = emission.Color,
            EmissiveStrength = emission.Strength,
            IndexOfRefraction = ior
        };
        return new SceneMaterialSummary(material, alpha, issues);
    }

    /// <summary>Checks independently supplied legacy fields against the one shared source projection.</summary>
    /// <param name="actual">The material being validated.</param>
    /// <param name="expected">The independently derived summary from its own exact source and render state.</param>
    /// <returns>Whether every ordinary appearance field agrees without a numeric tolerance or ignored map.</returns>
    internal static bool Matches(SceneMaterial actual, SceneMaterial expected)
    {
#pragma warning disable S1244 // This is exact source/summary agreement, not numerical convergence or visual similarity.
        return actual.BaseColor == expected.BaseColor && actual.Texture == expected.Texture &&
               actual.AlphaMode == expected.AlphaMode && actual.AlphaCutoff == expected.AlphaCutoff &&
               actual.BlendAlphaCutoff == expected.BlendAlphaCutoff &&
               actual.DoubleSided == expected.DoubleSided && actual.Unlit == expected.Unlit &&
               actual.LightingModel == expected.LightingModel && actual.NormalTexture == expected.NormalTexture &&
               actual.NormalScale == expected.NormalScale &&
               actual.MetallicRoughnessTexture == expected.MetallicRoughnessTexture &&
               actual.MetallicFactor == expected.MetallicFactor && actual.RoughnessFactor == expected.RoughnessFactor &&
               actual.IndexOfRefraction == expected.IndexOfRefraction &&
               actual.SpecularTexture == expected.SpecularTexture &&
               actual.TransmissionFactor == expected.TransmissionFactor &&
               actual.TransmissionTexture == expected.TransmissionTexture &&
               actual.ClearcoatFactor == expected.ClearcoatFactor &&
               actual.ClearcoatRoughnessFactor == expected.ClearcoatRoughnessFactor &&
               actual.ClearcoatTexture == expected.ClearcoatTexture &&
               actual.ClearcoatRoughnessTexture == expected.ClearcoatRoughnessTexture &&
               actual.ClearcoatNormalTexture == expected.ClearcoatNormalTexture &&
               actual.ClearcoatNormalScale == expected.ClearcoatNormalScale &&
               actual.SpecularFactor == expected.SpecularFactor &&
               actual.SpecularColorTexture == expected.SpecularColorTexture &&
               actual.SpecularColorFactor == expected.SpecularColorFactor &&
               actual.OcclusionTexture == expected.OcclusionTexture &&
               actual.OcclusionStrength == expected.OcclusionStrength &&
               actual.EmissiveTexture == expected.EmissiveTexture &&
               actual.EmissiveFactor == expected.EmissiveFactor && actual.EmissiveStrength == expected.EmissiveStrength;
#pragma warning restore S1244
    }

    /// <summary>Clips only the derived ordinary base factor and records the loss; exact source channels are unchanged.</summary>
    private static Vector4 UnitColor(Vector4 value, string feature, List<SceneMaterialSummaryIssue> issues)
    {
        var result = Vector4.Clamp(value, Vector4.Zero, Vector4.One);
        if (result != value)
        {
            issues.Add(new SceneMaterialSummaryIssue(feature,
                "The ordinary color factor clips source channels outside [0,1]; writer lowering must account for the original values."));
        }

        return result;
    }

    /// <summary>Constrains a derived portable scalar without rewriting its source value.</summary>
    private static float Unit(float value, string feature, List<SceneMaterialSummaryIssue> issues)
    {
        var result = Math.Clamp(value, 0, 1);
        if (result != value)
        {
            issues.Add(new SceneMaterialSummaryIssue(feature,
                "The ordinary factor clips a source scalar outside [0,1]."));
        }

        return result;
    }

    /// <summary>Retains HDR reflectance while recording source values outside the ordinary nonnegative domain.</summary>
    private static Vector3 Nonnegative(Vector3 value, string feature, List<SceneMaterialSummaryIssue> issues)
    {
        var result = Vector3.Max(value, Vector3.Zero);
        if (result != value)
        {
            issues.Add(new SceneMaterialSummaryIssue(feature,
                "Negative source channels have no equivalent nonnegative ordinary factor."));
        }

        return result;
    }

    /// <summary>Splits nonnegative HDR emission into a unit color and strength with explicit rounding and overflow limits.</summary>
    /// <param name="color">Derived RGB emission after any supported map factors.</param>
    /// <param name="multiplier">The independently retained source emission multiplier.</param>
    /// <param name="issues">The current projection limitations.</param>
    /// <returns>Finite ordinary emission fields; source color and multiplier remain separate.</returns>
    private static (Vector3 Color, float Strength) Emission(Vector3 color, float multiplier,
        List<SceneMaterialSummaryIssue> issues)
    {
        color = Nonnegative(color, "emissive-color", issues);
        if (multiplier < 0)
        {
            issues.Add(new SceneMaterialSummaryIssue("emissive-multiplier",
                "Negative source emission has no equivalent ordinary emission strength."));
            multiplier = 0;
        }

        var scale = MathF.Max(1, MathF.Max(color.X, MathF.Max(color.Y, color.Z)));
        var strength = (double)scale * multiplier;
        if (scale != 1)
        {
            issues.Add(new SceneMaterialSummaryIssue("emissive-color",
                "HDR emission is split between normalized RGB and strength with Float32 rounding; the original factors are retained."));
        }

        if (strength > float.MaxValue)
        {
            issues.Add(new SceneMaterialSummaryIssue("emissive-multiplier",
                "The combined emission multiplier exceeds the finite portable strength domain."));
            strength = float.MaxValue;
        }

        return (color / scale, (float)strength);
    }
}
