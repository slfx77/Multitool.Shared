// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Retains texture occurrences needed by material animation without merging maps that share an image.</summary>
internal static class GlbAnimatedMaterialReader
{
    /// <summary>Finds materials needing independently animated texture transforms in one bounded channel scan.</summary>
    /// <param name="context">The original JSON, cancellation scope and construction budget.</param>
    /// <returns>Original material indices; the animation reader subsequently validates complete pointer grammar.</returns>
    internal static HashSet<int> FindTextureMaterials(GlbImportContext context)
    {
        var result = new HashSet<int>();
        foreach (var animation in GlbJson.Array(context.Root, "animations"))
        foreach (var channel in GlbJson.Array(animation, "channels"))
        {
            context.Check();
            if (!channel.TryGetProperty("target", out var target) ||
                !target.TryGetProperty("extensions", out var extensions) ||
                !extensions.TryGetProperty(GlbPropertyAnimationReader.ExtensionName, out var extension) ||
                !extension.TryGetProperty("pointer", out var pointerValue) ||
                pointerValue.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var pointer = pointerValue.GetString()!;
            const string prefix = "/materials/";
            if (!pointer.StartsWith(prefix, StringComparison.Ordinal) ||
                !pointer.Contains("/extensions/KHR_texture_transform/", StringComparison.Ordinal))
            {
                continue;
            }

            var end = pointer.IndexOf('/', prefix.Length);
            if (end < 0 || !int.TryParse(pointer.AsSpan(prefix.Length, end - prefix.Length),
                    NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index < 0 ||
                result.Contains(index))
            {
                continue;
            }

            context.Budget.Add(64);
            result.Add(index);
        }

        return result;
    }

    /// <summary>Builds exact source layers from standard glTF map roles and portable factors.</summary>
    /// <param name="material">The already interpreted glTF surface, including supported native presentation metadata.</param>
    /// <param name="context">Cancellation and construction limits for this import.</param>
    /// <returns>The same appearance with stable per-role layer identities for property tracks.</returns>
    internal static SceneMaterial RetainLayers(SceneMaterial material, GlbImportContext context)
    {
        var layers = new List<SceneTextureLayer>();
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
        foreach (var role in GlbPropertyAnimationReader.TextureRoles)
        {
            context.Check();
            var binding = Binding(material, role);
            if (binding is null)
            {
                continue;
            }

            context.Budget.Add(512);
            layers.Add(new SceneTextureLayer(role, binding.Value, SceneTextureSwizzle.Identity,
                multiply, multiply, Vector4.One, Vector4.One));
        }

        var source = new SceneMaterialSource(material.BaseColor, material.Unlit, material.LightingModel, layers,
            specularColor: material.SpecularColorFactor, emissiveColor: material.EmissiveFactor,
            emissiveMultiplier: material.EmissiveStrength, indexOfRefraction: material.IndexOfRefraction,
            metallicFactor: material.MetallicFactor, roughnessFactor: material.RoughnessFactor,
            specularFactor: material.SpecularFactor, normalScale: material.NormalScale,
            occlusionStrength: material.OcclusionStrength,
            transmissionFactor: material.TransmissionFactor != 0 || material.TransmissionTexture is not null
                ? material.TransmissionFactor
                : null,
            clearcoatFactor: material.HasClearcoat ? material.ClearcoatFactor : null,
            clearcoatRoughnessFactor: material.HasClearcoat ? material.ClearcoatRoughnessFactor : null,
            clearcoatNormalScale: material.HasClearcoat ? material.ClearcoatNormalScale : null);
        return SceneMaterial.FromSource(material.Name, source, RenderState(material), material.ExtrasJson);
    }

    /// <summary>Resolves the portable binding for one known glTF role, preserving identical map occurrences separately.</summary>
    private static SceneTextureBinding? Binding(SceneMaterial material, SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => material.Texture,
            SceneTextureLayerRole.Normal => material.NormalTexture,
            SceneTextureLayerRole.Specular => material.SpecularTexture,
            SceneTextureLayerRole.SpecularColor => material.SpecularColorTexture,
            SceneTextureLayerRole.Glow => material.EmissiveTexture,
            SceneTextureLayerRole.Occlusion => material.OcclusionTexture,
            SceneTextureLayerRole.MetallicRoughness => material.MetallicRoughnessTexture,
            SceneTextureLayerRole.Transmission => material.TransmissionTexture,
            SceneTextureLayerRole.Clearcoat => material.ClearcoatTexture,
            SceneTextureLayerRole.ClearcoatRoughness => material.ClearcoatRoughnessTexture,
            SceneTextureLayerRole.ClearcoatNormal => material.ClearcoatNormalTexture,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }

    /// <summary>Declares the standard alpha and winding rules needed to reproduce the imported material summary.</summary>
    private static SceneRenderState RenderState(SceneMaterial material)
    {
        var sourceAlpha = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
        var inverseAlpha = new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);
        var subtractive = material.AlphaMode == SceneAlphaMode.Subtractive;
        var destination = material.AlphaMode is SceneAlphaMode.Additive or SceneAlphaMode.Subtractive
            ? SceneBlendTerm.One
            : inverseAlpha;
        var enabled = material.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive;
        var color = new SceneBlendEquation(enabled ? sourceAlpha : SceneBlendTerm.One,
            enabled ? destination : SceneBlendTerm.Zero,
            subtractive ? SceneBlendOperation.ReverseSubtract : SceneBlendOperation.Add);
        var alpha = subtractive
            ? new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One)
            : new SceneBlendEquation(SceneBlendTerm.One, enabled ? destination : SceneBlendTerm.Zero);
        var blend = new SceneBlendState(color, alpha, enabled);
        return new SceneRenderState(blend,
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, material.AlphaCutoff,
                enabled: material.AlphaMode == SceneAlphaMode.Mask),
            cull: material.DoubleSided ? SceneCullMode.None : SceneCullMode.Back,
            frontFace: SceneFaceWinding.CounterClockwise);
    }
}
