// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Separates ordinary Principled transmission from source framebuffer blend equations.</summary>
internal static class BlendTransmission
{
    /// <summary>Checks whether an ordinary transmission factor or binding was explicitly supplied.</summary>
    /// <param name="material">The original material.</param>
    /// <returns>Whether the material carries either ordinary transmission field, including an inactive bound map.</returns>
    internal static bool IsDeclared(SceneMaterial material)
    {
        return HasSourceDeclaration(material) ||
               material.TransmissionFactor != 0 || material.TransmissionTexture is not null;
    }

    /// <summary>Identifies a source factor or exact source-layer occurrence requiring the new package construction protocol.</summary>
    internal static bool HasSourceDeclaration(SceneMaterial material)
    {
        return material.Source is { } source &&
               (source.TransmissionFactor is not null ||
                source.Layers.Any(static layer => layer.Role == SceneTextureLayerRole.Transmission));
    }

    /// <summary>Identifies combinations the importer cannot compose without changing another declared material behavior.</summary>
    /// <param name="material">The material whose ordinary transmission is being considered.</param>
    /// <returns>
    ///     A concrete unsupported reason, or null when the independent Principled path is implemented or no transmission
    ///     is declared.
    /// </returns>
    internal static string? Limitation(SceneMaterial material)
    {
        if (!IsDeclared(material))
        {
            return null;
        }

        if (material.Source is not null && !HasSourceDeclaration(material))
        {
            return
                "Ordinary transmission requires its factor and layers in the authoritative source material declaration.";
        }

        var factor = material.Source is { } declared ? declared.TransmissionFactor ?? 0 : material.TransmissionFactor;
        if (!float.IsFinite(factor) || factor < 0 || factor > 1)
        {
            return "Ordinary transmission factor must be finite and between zero and one.";
        }

        var maximum = (double)factor;
        foreach (var layer in material.Layers)
        {
            if (layer.Role != SceneTextureLayerRole.Transmission)
            {
                continue;
            }

            if (!SceneTextureLayerProjection.TryCreate(layer, 1, out var projection))
            {
                return "Transmission layers require independent unclamped red-channel replacement or modulation.";
            }

            var component = projection.GetComponent(0);
            maximum = (component.UsesSource ? maximum : 1) * component.Multiplier;
            if (!double.IsFinite(maximum) || component.Multiplier < 0 || maximum < 0 || maximum > 1)
            {
                return "Transmission layer output must remain within [0, 1] for every normalized red sample.";
            }
        }

        if (material.Source?.Unlit ?? material.Unlit)
        {
            return
                "Ordinary transmission requires a lit Principled surface; the unlit emission-only path cannot retain it.";
        }

        if ((material.Source?.LightingModel ?? material.LightingModel) != SceneLightingModel.MetallicRoughness)
        {
            return
                "Ordinary transmission currently requires metallic-roughness lighting; another lighting model would change its Principled factors.";
        }

        if (material.RenderState?.Blend?.Enabled == true)
        {
            return
                "Ordinary transmission cannot also apply an enabled source blend equation; their combined closure is not implemented.";
        }

        if (material.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive or SceneAlphaMode.Subtractive)
        {
            return
                "Ordinary transmission with portable Blend/Additive/Subtractive alpha requires a combined closure that is not implemented.";
        }

        return null;
    }

    /// <summary>
    ///     Rejects unsupported transmission before staging a Blender run while leaving metadata-only package inspection
    ///     available.
    /// </summary>
    /// <param name="document">The document whose material closure graphs will be constructed.</param>
    /// <param name="cancellationToken">Cancellation checked per material.</param>
    /// <exception cref="NotSupportedException">A material combines ordinary transmission with an unsupported closure.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    internal static void RequireSupported(ModelDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Limitation(document.Materials[index]) is { } limitation)
            {
                throw new NotSupportedException(FormattableString.Invariant($"Material {index}: {limitation}"));
            }
        }
    }
}
