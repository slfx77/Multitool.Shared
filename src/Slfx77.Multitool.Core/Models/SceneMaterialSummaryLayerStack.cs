// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Projects a layer stack's base layer into ordinary material fields and reports everything else.</summary>
/// <remarks>
///     Only layer 0 can project, and only where the ordinary field reproduces it exactly: an unmasked base color
///     texture read through red, green and blue, tinted by a constant Multiply or an identity Lerp (alpha zero), or a
///     constant; a normal texture in the UnsignedXyz encoding or a flat constant; roughness and metalness as constants
///     or as one image read through green and blue; occlusion through red; coverage equal to the base color's alpha.
///     Every other feature yields an issue whose key starts with "layer-stack/", so a consumer that does not know the
///     prefix blocks on it or refuses the material.
/// </remarks>
internal static class SceneMaterialSummaryLayerStack
{
    private const string Layer0 = "layer-stack/layers/0/";

    private const string UnknownSpace = "A constant in an unknown color space has no defined value.";

    private const string Masked = "A masked input has no ordinary material field.";

    /// <summary>Projects the stack and records its limitations in a deterministic order.</summary>
    /// <param name="source">The source carrying the stack.</param>
    /// <param name="stack">The stack.</param>
    /// <param name="alphaMode">The portable alpha mode the render state selects.</param>
    /// <param name="issues">The material's collected limitations.</param>
    /// <returns>The projected ordinary fields.</returns>
    internal static Projection Project(SceneMaterialSource source, SceneMaterialLayerStack stack,
        SceneAlphaMode alphaMode, List<SceneMaterialSummaryIssue> issues)
    {
        if (source.Layers.Count != 0)
        {
            issues.Add(new SceneMaterialSummaryIssue("layer-stack/texture-program",
                "The source declares both a texture program and a layer stack; the stack defines the surface and scene validation rejects the pair."));
        }

        ReportSourceFactors(source, issues);
        var layer = stack.Layers[0];
        var (baseTexture, baseColor) = ProjectBaseColor(source, layer, issues);
        var (normalTexture, normalScale) = ProjectNormal(layer, issues);
        var (metallicRoughnessTexture, roughness, metalness) = ProjectMetallicRoughness(layer, issues);
        var occlusionTexture = ProjectOcclusion(layer, issues);
        ReportUnprojected(layer, issues);
        if (alphaMode != SceneAlphaMode.Opaque && !CoverageIsPortable(stack, layer, baseTexture))
        {
            issues.Add(new SceneMaterialSummaryIssue("layer-stack/opacity",
                "The stack's coverage is not the base color's alpha; it requires packing into the base color image or a layered lowering."));
        }

        ReportBlends(stack, issues);
        ReportUnused(stack, issues);
        foreach (var feature in stack.UntypedFeatures)
        {
            issues.Add(new SceneMaterialSummaryIssue("layer-stack/untyped/" + feature.Feature, feature.Description));
        }

        return new Projection
        {
            BaseTexture = baseTexture,
            BaseColor = baseColor,
            NormalTexture = normalTexture,
            NormalScale = normalScale,
            MetallicRoughnessTexture = metallicRoughnessTexture,
            Roughness = roughness,
            Metalness = metalness,
            OcclusionTexture = occlusionTexture
        };
    }

    /// <summary>Reports declared source channel factors, which have no defined combination with a stack.</summary>
    /// <param name="source">The source.</param>
    /// <param name="issues">The collected limitations.</param>
    private static void ReportSourceFactors(SceneMaterialSource source, List<SceneMaterialSummaryIssue> issues)
    {
        ReportSourceFactor(source.MetallicFactor is not null, "metallicFactor", issues);
        ReportSourceFactor(source.RoughnessFactor is not null, "roughnessFactor", issues);
        ReportSourceFactor(source.NormalScale is not null, "normalScale", issues);
        ReportSourceFactor(source.OcclusionStrength is not null, "occlusionStrength", issues);
        ReportSourceFactor(source.EmissiveColor is not null, "emissiveColor", issues);
        ReportSourceFactor(source.EmissiveMultiplier is not null, "emissiveMultiplier", issues);
        ReportSourceFactor(source.TransmissionFactor is not null, "transmissionFactor", issues);
    }

    /// <summary>Reports one declared source channel factor.</summary>
    /// <param name="declared">Whether the source declares the factor.</param>
    /// <param name="factor">The factor's dump name.</param>
    /// <param name="issues">The collected limitations.</param>
    private static void ReportSourceFactor(bool declared, string factor, List<SceneMaterialSummaryIssue> issues)
    {
        if (declared)
        {
            issues.Add(new SceneMaterialSummaryIssue("layer-stack/source-factors/" + factor,
                "This source factor has no defined combination with the layer stack's channel; the ordinary field takes the stack's value."));
        }
    }

    /// <summary>Projects layer 0's base color.</summary>
    /// <param name="source">The source, whose BaseColor multiplies the stack's.</param>
    /// <param name="layer">Layer 0.</param>
    /// <param name="issues">The collected limitations.</param>
    /// <returns>The base texture and factor.</returns>
    private static (SceneTextureBinding? Texture, Vector4 Factor) ProjectBaseColor(SceneMaterialSource source,
        SceneMaterialLayer layer, List<SceneMaterialSummaryIssue> issues)
    {
        if (layer.Find(SceneMaterialLayerInputRole.BaseColor) is not { } input)
        {
            return (null, source.BaseColor);
        }

        if (input.Mask is not null)
        {
            return Unavailable(issues, Layer0 + "base-color/mask", source.BaseColor, Masked);
        }

        var tint = layer.Tint;
        if (tint is not null && (tint.VertexColor is not null ||
                                 (tint.Operation == SceneMaterialLayerTintOperation.Lerp && !tint.Color.W.Equals(0f))))
        {
            return Unavailable(issues, Layer0 + "tint", source.BaseColor,
                "A vertex tint or an interpolating tint has no ordinary base-color factor; the base texture is not projected.");
        }

        var multiply = tint is { Operation: SceneMaterialLayerTintOperation.Multiply } ? tint.Color : Vector4.One;
        if (input.Sample.Swizzle is { } swizzle)
        {
            return IsColorIdentity(swizzle)
                ? (input.Sample.Binding, Factor(source.BaseColor, multiply, 1, 1, 1))
                : Unavailable(issues, Layer0 + "base-color", source.BaseColor,
                    "Channel selection requires an explicitly derived base color image.");
        }

        if (input.Sample.ValueSpace == SceneColorSpace.Unknown)
        {
            return Unavailable(issues, Layer0 + "base-color", source.BaseColor, UnknownSpace);
        }

        var value = SceneMaterialLayerStackEvaluator.ConstantValue(input.Sample);
        return (null, Factor(source.BaseColor, multiply, value[0], value[1], value[2]));
    }

    /// <summary>Multiplies the source factor's red, green and blue by the tint and a constant, rounding once.</summary>
    /// <param name="factor">The source's exact BaseColor; its alpha is kept.</param>
    /// <param name="tint">The constant Multiply tint, or one.</param>
    /// <param name="red">The constant's linear red, or one.</param>
    /// <param name="green">The constant's linear green, or one.</param>
    /// <param name="blue">The constant's linear blue, or one.</param>
    /// <returns>The projected factor.</returns>
    private static Vector4 Factor(Vector4 factor, Vector4 tint, double red, double green, double blue)
    {
        return new Vector4(SceneBlendTerm.ToSingle(factor.X * red * tint.X),
            SceneBlendTerm.ToSingle(factor.Y * green * tint.Y),
            SceneBlendTerm.ToSingle(factor.Z * blue * tint.Z), factor.W);
    }

    /// <summary>Projects layer 0's normal.</summary>
    /// <param name="layer">Layer 0.</param>
    /// <param name="issues">The collected limitations.</param>
    /// <returns>The normal texture and the layer's normal scale.</returns>
    private static (SceneTextureBinding? Texture, float Scale) ProjectNormal(SceneMaterialLayer layer,
        List<SceneMaterialSummaryIssue> issues)
    {
        var scale = layer.NormalScale;
        if (layer.Find(SceneMaterialLayerInputRole.Normal) is not { } input)
        {
            return (null, scale);
        }

        if (input.Sample.Swizzle is { } swizzle)
        {
            if (input.NormalEncoding == SceneNormalEncoding.UnsignedXyz && IsColorIdentity(swizzle))
            {
                return (input.Sample.Binding, scale);
            }

            issues.Add(input.NormalEncoding == SceneNormalEncoding.UnsignedXyz
                ? new SceneMaterialSummaryIssue(Layer0 + "normal",
                    "Channel selection requires an explicitly derived normal image.")
                : new SceneMaterialSummaryIssue(Layer0 + "normal-encoding",
                    "A two-component normal encoding requires normal-map preparation."));
            return (null, scale);
        }

        if (input.Sample.ValueSpace == SceneColorSpace.Unknown)
        {
            issues.Add(new SceneMaterialSummaryIssue(Layer0 + "normal", UnknownSpace));
        }
        else if (!IsFlat(input, scale))
        {
            issues.Add(new SceneMaterialSummaryIssue(Layer0 + "normal",
                "A constant tilted normal has no ordinary material field."));
        }

        return (null, scale);
    }

    /// <summary>Whether a constant normal decodes to the flat direction, which needs no normal map.</summary>
    /// <param name="input">A constant normal input in a known space.</param>
    /// <param name="scale">The layer's normal scale.</param>
    /// <returns>True when X and Y are zero and Z is positive.</returns>
    private static bool IsFlat(SceneMaterialLayerInput input, float scale)
    {
        var (x, y, z) = SceneMaterialLayerStackEvaluator.DecodeNormal(
            SceneMaterialLayerStackEvaluator.ConstantValue(input.Sample), input.NormalEncoding, scale);
        return x.Equals(0d) && y.Equals(0d) && z > 0;
    }

    /// <summary>Projects layer 0's roughness and metalness.</summary>
    /// <param name="layer">Layer 0.</param>
    /// <param name="issues">The collected limitations.</param>
    /// <returns>The packed texture and the two factors.</returns>
    private static (SceneTextureBinding? Texture, float Roughness, float Metalness) ProjectMetallicRoughness(
        SceneMaterialLayer layer, List<SceneMaterialSummaryIssue> issues)
    {
        var roughnessInput = layer.Find(SceneMaterialLayerInputRole.Roughness);
        var metalnessInput = layer.Find(SceneMaterialLayerInputRole.Metalness);
        var roughness = Scalar(roughnessInput, "roughness", 1, issues);
        var metalness = Scalar(metalnessInput, "metalness", 0, issues);
        var roughnessMap = MapBinding(roughnessInput);
        var metalnessMap = MapBinding(metalnessInput);
        if (roughnessMap is null && metalnessMap is null)
        {
            return (null, roughness, metalness);
        }

        if (roughnessMap is { } rough && roughnessInput!.Sample.Swizzle!.Red == SceneTextureChannel.Green)
        {
            // Without a metalness map glTF multiplies the map's blue by a zero factor, so only zero metalness is exact.
            if (metalnessMap is null && metalnessInput?.Mask is null && metalness.Equals(0f))
            {
                return (rough, 1, 0);
            }

            if (metalnessMap == rough && metalnessInput!.Sample.Swizzle!.Red == SceneTextureChannel.Blue)
            {
                return (rough, 1, 1);
            }
        }

        issues.Add(new SceneMaterialSummaryIssue(Layer0 + "orm",
            "Separate or differently selected roughness and metalness maps require packing into one image read through green and blue."));
        return (null, roughness, metalness);
    }

    /// <summary>Reads a scalar input's projectable constant, reporting masks and unknown spaces.</summary>
    /// <param name="input">The optional input.</param>
    /// <param name="key">The issue key's role segment.</param>
    /// <param name="absent">The stack's portable default for an absent role.</param>
    /// <param name="issues">The collected limitations.</param>
    /// <returns>The constant's X, or the default for an absent, textured, masked or unknown input.</returns>
    private static float Scalar(SceneMaterialLayerInput? input, string key, float absent,
        List<SceneMaterialSummaryIssue> issues)
    {
        if (input is null)
        {
            return absent;
        }

        if (input.Mask is not null)
        {
            issues.Add(new SceneMaterialSummaryIssue(Layer0 + key + "/mask", Masked));
            return absent;
        }

        if (input.Sample.Swizzle is not null)
        {
            return absent;
        }

        if (input.Sample.ValueSpace != SceneColorSpace.Unknown)
        {
            return SceneBlendTerm.ToSingle(SceneMaterialLayerStackEvaluator.ConstantValue(input.Sample)[0]);
        }

        issues.Add(new SceneMaterialSummaryIssue(Layer0 + key, UnknownSpace));
        return absent;
    }

    /// <summary>The binding of an unmasked texture input.</summary>
    /// <param name="input">The optional input.</param>
    /// <returns>The binding, or null for an absent, constant or masked input.</returns>
    private static SceneTextureBinding? MapBinding(SceneMaterialLayerInput? input)
    {
        return input is { Mask: null } ? input.Sample.Binding : null;
    }

    /// <summary>Projects layer 0's occlusion.</summary>
    /// <param name="layer">Layer 0.</param>
    /// <param name="issues">The collected limitations.</param>
    /// <returns>The occlusion texture read through red, or null.</returns>
    private static SceneTextureBinding? ProjectOcclusion(SceneMaterialLayer layer,
        List<SceneMaterialSummaryIssue> issues)
    {
        if (layer.Find(SceneMaterialLayerInputRole.Occlusion) is not { } input)
        {
            return null;
        }

        if (input.Mask is not null)
        {
            issues.Add(new SceneMaterialSummaryIssue(Layer0 + "occlusion/mask", Masked));
            return null;
        }

        if (input.Sample.Swizzle is { } swizzle)
        {
            if (swizzle.Red == SceneTextureChannel.Red)
            {
                return input.Sample.Binding;
            }

            issues.Add(new SceneMaterialSummaryIssue(Layer0 + "occlusion",
                "Channel selection requires an explicitly derived occlusion image read through red."));
            return null;
        }

        if (input.Sample.ValueSpace == SceneColorSpace.Unknown)
        {
            issues.Add(new SceneMaterialSummaryIssue(Layer0 + "occlusion", UnknownSpace));
        }
        else if (BitConverter.DoubleToInt64Bits(SceneMaterialLayerStackEvaluator.ConstantValue(input.Sample)[0]) !=
                 BitConverter.DoubleToInt64Bits(1d))
        {
            issues.Add(new SceneMaterialSummaryIssue(Layer0 + "occlusion",
                "A constant occlusion other than one has no ordinary material field."));
        }

        return null;
    }

    /// <summary>Reports layer 0's inputs that no ordinary field carries.</summary>
    /// <param name="layer">Layer 0.</param>
    /// <param name="issues">The collected limitations.</param>
    private static void ReportUnprojected(SceneMaterialLayer layer, List<SceneMaterialSummaryIssue> issues)
    {
        for (var index = 0; index < layer.Inputs.Count; index++)
        {
            var key = layer.Inputs[index].Role switch
            {
                SceneMaterialLayerInputRole.Height => "height",
                SceneMaterialLayerInputRole.Emissive => "emissive",
                SceneMaterialLayerInputRole.Transmission => "transmission",
                SceneMaterialLayerInputRole.Other => string.Create(CultureInfo.InvariantCulture, $"other/{index}"),
                _ => null
            };
            if (key is not null)
            {
                issues.Add(new SceneMaterialSummaryIssue(Layer0 + key,
                    "This input has no ordinary material field; the original stays available to the writer."));
            }
        }
    }

    /// <summary>Whether the stack's coverage equals the portable coverage, the base factor's alpha times the texture's.</summary>
    /// <param name="stack">The stack.</param>
    /// <param name="layer">Layer 0.</param>
    /// <param name="baseTexture">The projected base color texture, or null.</param>
    /// <returns>True when the portable alpha reproduces the stack's coverage exactly.</returns>
    private static bool CoverageIsPortable(SceneMaterialLayerStack stack, SceneMaterialLayer layer,
        SceneTextureBinding? baseTexture)
    {
        if (stack.Opacity is { } opacity)
        {
            if (opacity.SourceLayer != 0 || opacity.Vertex is not null || opacity.VertexShift is not null ||
                opacity.Remap != SceneMaterialLayerMaskRemap.Identity)
            {
                return false;
            }
        }
        else if (stack.Blends.Any(static blend =>
                     blend.Channels.Any(static channel => channel.Channel == SceneMaterialLayerChannel.Opacity)))
        {
            return false;
        }

        if (layer.Find(SceneMaterialLayerInputRole.Opacity) is not { } input)
        {
            return baseTexture is null;
        }

        if (input.Mask is not null)
        {
            return false;
        }

        if (input.Sample.Swizzle is { } swizzle)
        {
            return baseTexture is { } texture && input.Sample.Binding == texture &&
                   swizzle.Red == SceneTextureChannel.Alpha;
        }

        return baseTexture is null && input.Sample.ValueSpace != SceneColorSpace.Unknown &&
               BitConverter.DoubleToInt64Bits(SceneMaterialLayerStackEvaluator.ConstantValue(input.Sample)[0]) ==
               BitConverter.DoubleToInt64Bits(1d);
    }

    /// <summary>Reports every blend, naming its layer and rule.</summary>
    /// <param name="stack">The stack.</param>
    /// <param name="issues">The collected limitations.</param>
    private static void ReportBlends(SceneMaterialLayerStack stack, List<SceneMaterialSummaryIssue> issues)
    {
        for (var index = 0; index < stack.Blends.Count; index++)
        {
            var blend = stack.Blends[index];
            issues.Add(new SceneMaterialSummaryIssue(
                string.Create(CultureInfo.InvariantCulture, $"layer-stack/blends/{index}"),
                string.Create(CultureInfo.InvariantCulture,
                    $"Blend {index} mixes layer {blend.LayerIndex} by rule '{blend.Rule.Id}' ({blend.Rule.Provenance}); its result has no ordinary material field and requires a layered lowering.")));
        }
    }

    /// <summary>Reports upper layers that no blend and no coverage declaration references.</summary>
    /// <param name="stack">The stack.</param>
    /// <param name="issues">The collected limitations.</param>
    private static void ReportUnused(SceneMaterialLayerStack stack, List<SceneMaterialSummaryIssue> issues)
    {
        var used = stack.Blends.Select(static blend => blend.LayerIndex).ToHashSet();
        if (stack.Opacity is { } opacity)
        {
            used.Add(opacity.SourceLayer);
        }

        for (var index = 1; index < stack.Layers.Count; index++)
        {
            if (!used.Contains(index))
            {
                issues.Add(new SceneMaterialSummaryIssue(
                    string.Create(CultureInfo.InvariantCulture, $"layer-stack/layers/{index}/unused"),
                    "This layer is referenced by no blend and no coverage declaration and contributes nothing."));
            }
        }
    }

    /// <summary>Whether a swizzle passes red, green and blue through unchanged.</summary>
    /// <param name="swizzle">The swizzle.</param>
    /// <returns>True for an identity on the color channels.</returns>
    private static bool IsColorIdentity(SceneTextureSwizzle swizzle)
    {
        return swizzle is
        {
            Red: SceneTextureChannel.Red, Green: SceneTextureChannel.Green, Blue: SceneTextureChannel.Blue
        };
    }

    /// <summary>Records one limitation and returns the source's unchanged base factor.</summary>
    /// <param name="issues">The collected limitations.</param>
    /// <param name="feature">The issue key.</param>
    /// <param name="factor">The source's exact BaseColor.</param>
    /// <param name="reason">The limitation.</param>
    /// <returns>No texture and the unchanged factor.</returns>
    private static (SceneTextureBinding? Texture, Vector4 Factor) Unavailable(List<SceneMaterialSummaryIssue> issues,
        string feature, Vector4 factor, string reason)
    {
        issues.Add(new SceneMaterialSummaryIssue(feature, reason));
        return (null, factor);
    }

    /// <summary>The ordinary fields a stack's base layer projects to.</summary>
    internal sealed class Projection
    {
        /// <summary>The base color texture, or null.</summary>
        internal SceneTextureBinding? BaseTexture { get; init; }

        /// <summary>The base color factor.</summary>
        internal Vector4 BaseColor { get; init; }

        /// <summary>The normal texture, or null.</summary>
        internal SceneTextureBinding? NormalTexture { get; init; }

        /// <summary>The normal scale.</summary>
        internal float NormalScale { get; init; }

        /// <summary>The packed metallic-roughness texture, or null.</summary>
        internal SceneTextureBinding? MetallicRoughnessTexture { get; init; }

        /// <summary>The roughness factor.</summary>
        internal float Roughness { get; init; }

        /// <summary>The metalness factor.</summary>
        internal float Metalness { get; init; }

        /// <summary>The occlusion texture, or null.</summary>
        internal SceneTextureBinding? OcclusionTexture { get; init; }
    }
}
