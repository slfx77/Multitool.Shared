// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Admits an explicit scalar channel through independent scalar-alpha conversion without relaxing source
///     summaries.
/// </summary>
/// <remarks>
///     Only a unique specular layer with ordinary scalar-times-sample algebra is considered.
///     Core remains strict: its unchanged source summary cannot express a non-alpha scalar
///     selector.
///     The writer-local candidate substitutes alpha only after retaining the original channel for required pixel
///     preparation.
/// </remarks>
internal static class ModelGltfNormalCompanion
{
    /// <summary>Derives ordinary factors while preserving the declared companion channel as an executable pixel requirement.</summary>
    /// <param name="original">The original material, whose source layers and metadata remain unchanged.</param>
    /// <param name="packedLayer">
    ///     The exact specular layer occurrence needing scalar-alpha preparation, or null for ordinary or unsupported
    ///     programs.
    /// </param>
    /// <param name="channel">The original scalar selector; meaningful only when a layer is returned.</param>
    /// <param name="token">Cancels bounded source-layer traversal and publication.</param>
    /// <returns>A strict original summary or an explicit writer-local scalar candidate; null without source form.</returns>
    internal static SceneMaterialSummary? Derive(SceneMaterial original, out int? packedLayer,
        out SceneTextureChannel channel, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(original);
        token.ThrowIfCancellationRequested();
        packedLayer = null;
        channel = SceneTextureChannel.Alpha;
        if (original.Source is not { } source)
        {
            return null;
        }

        var summary = SceneMaterialSummary.Derive(original.Name, source, original.RenderState);
        var selected = -1;
        for (var index = 0; index < source.Layers.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Layers[index].Role != SceneTextureLayerRole.Specular)
            {
                continue;
            }

            if (selected >= 0)
            {
                return summary;
            }

            selected = index;
        }

        if (selected < 0 || source.Layers[selected].Swizzle.Alpha == SceneTextureChannel.Alpha)
        {
            return summary;
        }

        var layer = source.Layers[selected];
        var layers = source.Layers.ToArray();
        layers[selected] = WithAlphaSelector(layer);
        var candidate =
            SceneMaterialSummary.Derive(original.Name, CopyWithLayers(source, layers), original.RenderState);
        var feature = "layers/" + selected;
        if (candidate.Material.SpecularTexture != layer.Binding ||
            candidate.Issues.Any(issue => issue.Feature == feature))
        {
            return summary;
        }

        token.ThrowIfCancellationRequested();
        packedLayer = selected;
        channel = layer.Swizzle.Alpha;
        return candidate;
    }

    /// <summary>Substitutes only the selector satisfied by separate scalar pixel preparation.</summary>
    /// <param name="layer">The exact original scalar occurrence; binding and algebra remain unchanged.</param>
    /// <returns>A writer-local alpha-channel projection, never a replacement source declaration.</returns>
    internal static SceneTextureLayer WithAlphaSelector(SceneTextureLayer layer)
    {
        return new SceneTextureLayer(layer.Role, layer.Binding,
            new SceneTextureSwizzle(layer.Swizzle.Red, layer.Swizzle.Green, layer.Swizzle.Blue,
                SceneTextureChannel.Alpha),
            layer.ColorOp, layer.AlphaOp, layer.ResultScale, layer.Constant, layer.ClampResult);
    }

    /// <summary>Copies every declared factor and convention while replacing only the private candidate's layer sequence.</summary>
    /// <param name="source">The unchanged original source values.</param>
    /// <param name="layers">The writer-local sequence with one consumed scalar selector routed to alpha.</param>
    /// <returns>A separate source value used only to reuse Core's existing exact scalar algebra.</returns>
    private static SceneMaterialSource CopyWithLayers(SceneMaterialSource source,
        IReadOnlyList<SceneTextureLayer> layers)
    {
        return new SceneMaterialSource(source.BaseColor, source.Unlit, source.LightingModel, layers,
            source.AmbientColor,
            source.SpecularColor, source.Glossiness, source.EmissiveColor, source.EmissiveMultiplier,
            source.IndexOfRefraction, source.MetallicFactor, source.RoughnessFactor, source.SpecularFactor,
            source.NormalScale, source.OcclusionStrength, source.NormalGreen, source.RequiredPreparation,
            source.TransmissionFactor, source.ClearcoatFactor, source.ClearcoatRoughnessFactor,
            source.ClearcoatNormalScale);
    }
}
