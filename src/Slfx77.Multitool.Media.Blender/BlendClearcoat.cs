// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Admits the independent portable clearcoat graph without reinterpreting source-layer programs.</summary>
internal static class BlendClearcoat
{
    /// <summary>Includes explicit zero source factors and source layers even when the portable summary is absent.</summary>
    /// <param name="material">The immutable source material.</param>
    /// <returns>Whether either representation declares a coat.</returns>
    internal static bool IsDeclared(SceneMaterial material)
    {
        return material.HasClearcoat ||
               (material.Source is { } source && (source.ClearcoatFactor is not null ||
                                                  source.ClearcoatRoughnessFactor is not null ||
                                                  source.ClearcoatNormalScale is not null ||
                                                  source.Layers.Any(static layer =>
                                                      layer.Role is SceneTextureLayerRole.Clearcoat or
                                                          SceneTextureLayerRole.ClearcoatRoughness
                                                          or SceneTextureLayerRole.ClearcoatNormal)));
    }

    /// <summary>Identifies combinations that cannot retain the declared coat in the existing Principled graph.</summary>
    /// <param name="material">The immutable source material.</param>
    /// <returns>A concrete refusal, or null for an absent or supported coat.</returns>
    internal static string? Limitation(SceneMaterial material)
    {
        if (!IsDeclared(material))
        {
            return null;
        }

        if (material.Source is { } source)
        {
            if (source.ClearcoatFactor is null && source.ClearcoatRoughnessFactor is null &&
                source.ClearcoatNormalScale is null && !source.Layers.Any(static layer => layer.Role is
                    SceneTextureLayerRole.Clearcoat or SceneTextureLayerRole.ClearcoatRoughness
                    or SceneTextureLayerRole.ClearcoatNormal))
            {
                return "Clearcoat requires its factors and layers in the authoritative source declaration.";
            }

            if (SourceLayerLimitation(source, SceneTextureLayerRole.Clearcoat, 1, source.ClearcoatFactor ?? 0) is
                { } weight)
            {
                return weight;
            }

            if (SourceLayerLimitation(source, SceneTextureLayerRole.ClearcoatRoughness, 2,
                    source.ClearcoatRoughnessFactor ?? 0) is { } roughness)
            {
                return roughness;
            }

            if (SourceLayerLimitation(source, SceneTextureLayerRole.ClearcoatNormal, 7, 1) is { } normal)
            {
                return normal;
            }
        }

        if ((material.Source?.Unlit ?? material.Unlit) ||
            (material.Source?.LightingModel ?? material.LightingModel) != SceneLightingModel.MetallicRoughness)
        {
            return "Clearcoat requires a lit metallic-roughness Principled surface.";
        }

        if (material.RenderState?.Blend?.Enabled == true ||
            material.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive)
        {
            return "Clearcoat combined with framebuffer blending requires a closure that is not implemented.";
        }

        return null;
    }

    /// <summary>Admits one independent bounded layer per role, preserving its exact source occurrence and channel.</summary>
    /// <param name="source">The authoritative source program.</param>
    /// <param name="role">One coat role.</param>
    /// <param name="channels">The consumed RGBA mask.</param>
    /// <param name="factor">The initial accumulator.</param>
    /// <returns>A refusal, or null for the admitted source graph.</returns>
    private static string? SourceLayerLimitation(SceneMaterialSource source, SceneTextureLayerRole role, int channels,
        float factor)
    {
        if (!float.IsFinite(factor) || factor < 0 || factor > 1)
        {
            return "Clearcoat weight and roughness must be finite and between zero and one.";
        }

        var count = 0;
        foreach (var layer in source.Layers)
        {
            if (layer.Role != role)
            {
                continue;
            }

            if (++count > 1 || !SceneTextureLayerProjection.TryCreate(layer, channels, out var projection))
            {
                return "Clearcoat requires at most one independent unclamped identity-channel layer per role.";
            }

            for (var channel = 0; channel < 3; channel++)
            {
                if ((channels & (1 << channel)) == 0)
                {
                    continue;
                }

                var component = projection.GetComponent(channel);
                var maximum = (component.UsesSource ? factor : 1) * component.Multiplier;
#pragma warning disable S1244 // Exact unit projection is required: tolerance would admit altered normal samples.
                if (!double.IsFinite(maximum) || maximum < 0 || maximum > 1 ||
                    (role == SceneTextureLayerRole.ClearcoatNormal && component.Multiplier != 1))
#pragma warning restore S1244
                {
                    return "Clearcoat layers must retain bounded factors and an unscaled RGB normal sample.";
                }
            }
        }

        return null;
    }

    /// <summary>Refuses unsupported coat combinations before staging a native Blender process.</summary>
    /// <param name="document">The structurally admitted document.</param>
    /// <param name="cancellationToken">Cancellation checked before and during the material walk.</param>
    /// <exception cref="NotSupportedException">An authored coat cannot be drawn by the implemented material path.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    internal static void RequireSupported(ModelDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Limitation(document.Materials[index]) is { } limitation)
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Material {index}: {limitation}"));
            }
        }
    }
}
