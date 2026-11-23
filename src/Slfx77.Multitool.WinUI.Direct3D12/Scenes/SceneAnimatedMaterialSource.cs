// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits the exact source-material subset whose animated factors and layer identities match native maps.</summary>
/// <remarks>
///     Only exact alpha state, ordinary counterclockwise back-face or disabled culling, and unique,
///     untinted modulation maps are supported. Opaque/masked draw ordering is admitted separately for the selected scene.
///     Other source raster state, material approximation and ordered
///     layer programs still require explicit lowering.
/// </remarks>
internal static class SceneAnimatedMaterialSource
{
    /// <summary>Prevents property-enabled pose validation from admitting unsupported source material interpretation.</summary>
    /// <param name="material">The selected immutable material, whether or not it has its own property tracks.</param>
    /// <param name="materialIndex">Original material identity used in refusal diagnostics.</param>
    /// <exception cref="NotSupportedException">Source factors, layer programs or raster state need native lowering.</exception>
    internal static void Validate(SceneMaterial material, int materialIndex)
    {
        ArgumentNullException.ThrowIfNull(material);
        var source = material.Source;
        if (source is null)
        {
            if (material.RenderState is { } raster && !IsPresentationOnly(raster))
            {
                throw Unsupported(materialIndex, "source render state requires explicit native interpretation");
            }

            return;
        }

        if (source.RequiredPreparation is { } preparation)
        {
            throw Unsupported(materialIndex, $"source preparation [{preparation.Code}]: {preparation.Reason}");
        }

        var state = material.RenderState;
        if (state is null || state.Depth is not null || state.Stencil is not null ||
            state.Cull is not (null or SceneCullMode.None or SceneCullMode.Back) ||
            state.FrontFace is not (null or SceneFaceWinding.CounterClockwise) ||
            state.VertexColorUse is not null ||
            state.ViewAngleOpacity is not null || !SceneMaterialAlphaSummary.Derive(state).IsExact)
        {
            throw Unsupported(materialIndex,
                "source render state requires exact alpha state and ordinary counterclockwise back-face or disabled culling without other raster declarations except admitted draw ordering");
        }

        var summary = SceneMaterialSummary.Derive(material.Name, source, state, material.ExtrasJson);
        if (summary.Issues.Count != 0)
        {
            throw Unsupported(materialIndex,
                $"source material lowering for {summary.Issues[0].Feature}: {summary.Issues[0].Description}");
        }
#pragma warning disable S1244 // Animation reuses these scalars only when the original and lowered declarations agree exactly.
        if (source.BaseColor != material.BaseColor ||
            (source.SpecularColor ?? material.SpecularColorFactor) != material.SpecularColorFactor ||
            (source.EmissiveColor ?? material.EmissiveFactor) != material.EmissiveFactor ||
            (source.EmissiveMultiplier ?? material.EmissiveStrength) != material.EmissiveStrength ||
            (source.ClearcoatFactor ?? 0) != material.ClearcoatFactor ||
            (source.ClearcoatRoughnessFactor ?? 0) != material.ClearcoatRoughnessFactor ||
            (source.ClearcoatNormalScale ?? 1) != material.ClearcoatNormalScale)
        {
            throw Unsupported(materialIndex,
                "source factors differ from their portable defaults and require animated factor lowering");
        }
#pragma warning restore S1244
        for (var index = 0; index < source.Layers.Count; index++)
        {
            var layer = source.Layers[index];
            var binding = Binding(material, layer.Role);
            if (binding is null || ResolveLayer(material, binding, layer.Role) != index)
            {
                throw Unsupported(materialIndex, $"source layer {index} has no unique native map occurrence");
            }

            if (layer.Swizzle != SceneTextureSwizzle.Identity || layer.Constant != Vector4.One ||
                layer.ResultScale != Vector4.One || layer.ClampResult || !Modulates(layer))
            {
                throw Unsupported(materialIndex, $"source layer {index} requires texture-program lowering");
            }
        }
    }

    /// <summary>Allows a portable surface to declare separately admitted ordering and view-depth adjustment.</summary>
    /// <param name="state">The exact source state; none of its other declarations can be inferred from portable fields.</param>
    /// <returns>True only for explicit presentation state with no other raster or color interpretation.</returns>
    private static bool IsPresentationOnly(SceneRenderState state)
    {
        return (state.DrawOrder is not null || state.ViewDepthOffset is not null) && state.Blend is null &&
               state.AlphaTest is null &&
               state.Depth is null && state.Stencil is null && state.Cull is null && state.FrontFace is null &&
               state.VertexColorUse is null && state.ViewAngleOpacity is null;
    }

    /// <summary>Maps a native map to its unique source-role occurrence, retaining ordinal identity across equal bindings.</summary>
    /// <param name="material">The immutable material retaining the ordered source layers.</param>
    /// <param name="binding">The native map's exact image, sampler, coordinate set and rest transform.</param>
    /// <param name="role">The native map's declared source role, independent of binding equality.</param>
    /// <returns>The original layer ordinal, or minus one for an absent map or a material without source layers.</returns>
    /// <exception cref="NotSupportedException">The map has no unique matching occurrence in its source role.</exception>
    internal static int ResolveLayer(SceneMaterial material, SceneTextureBinding? binding, SceneTextureLayerRole role)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (material.Source is null || binding is null)
        {
            return -1;
        }

        var found = -1;
        for (var index = 0; index < material.Layers.Count; index++)
        {
            if (material.Layers[index].Role != role)
            {
                continue;
            }

            if (found >= 0)
            {
                throw new NotSupportedException($"Native texture role {role} has multiple source layer occurrences.");
            }

            found = index;
        }

        if (found < 0 || Binding(material, role) != binding || material.Layers[found].Binding != binding)
        {
            throw new NotSupportedException($"Native texture role {role} has no exact source layer binding.");
        }

        return found;
    }

    /// <summary>Selects the eleven shader maps without assigning unsupported source roles a fallback.</summary>
    /// <param name="material">The source-retaining portable material summary.</param>
    /// <param name="role">The exact declared source purpose.</param>
    /// <returns>The corresponding native map, or null when absent or unsupported.</returns>
    private static SceneTextureBinding? Binding(SceneMaterial material, SceneTextureLayerRole role)
    {
        return role switch
        {
            SceneTextureLayerRole.BaseColor => material.Texture,
            SceneTextureLayerRole.Normal => material.NormalTexture,
            SceneTextureLayerRole.Occlusion => material.OcclusionTexture,
            SceneTextureLayerRole.MetallicRoughness => material.MetallicRoughnessTexture,
            SceneTextureLayerRole.Specular => material.SpecularTexture,
            SceneTextureLayerRole.Glow => material.EmissiveTexture,
            SceneTextureLayerRole.SpecularColor => material.SpecularColorTexture,
            SceneTextureLayerRole.Transmission => material.TransmissionTexture,
            SceneTextureLayerRole.Clearcoat => material.ClearcoatTexture,
            SceneTextureLayerRole.ClearcoatRoughness => material.ClearcoatRoughnessTexture,
            SceneTextureLayerRole.ClearcoatNormal => material.ClearcoatNormalTexture,
            _ => null
        };
    }

    /// <summary>Requires sample-times-accumulator algebra in every channel consumed by this native role.</summary>
    /// <param name="layer">The immutable source equation and native map role.</param>
    /// <returns>Whether all consumed channels are unclamped independent modulation.</returns>
    private static bool Modulates(SceneTextureLayer layer)
    {
        var mask = layer.Role switch
        {
            SceneTextureLayerRole.BaseColor => 15,
            SceneTextureLayerRole.Occlusion or SceneTextureLayerRole.Transmission
                or SceneTextureLayerRole.Clearcoat => 1,
            SceneTextureLayerRole.ClearcoatRoughness => 2,
            SceneTextureLayerRole.MetallicRoughness => 6,
            SceneTextureLayerRole.Specular => 8,
            _ => 7
        };
        if (!SceneTextureLayerProjection.TryCreate(layer, mask, out var projection))
        {
            return false;
        }

        for (var channel = 0; channel < 4; channel++)
        {
            if ((mask & (1 << channel)) == 0)
            {
                continue;
            }

            var component = projection.GetComponent(channel);
            if (!component.UsesSource || component.Multiplier != 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Names the selected material and the precise source interpretation still needed.</summary>
    /// <param name="materialIndex">The original selected material identity.</param>
    /// <param name="reason">The concrete unsupported source operation.</param>
    /// <returns>An explicit native-admission failure.</returns>
    private static NotSupportedException Unsupported(int materialIndex, string reason)
    {
        return new NotSupportedException($"Native scene material {materialIndex} requires {reason}.");
    }
}
