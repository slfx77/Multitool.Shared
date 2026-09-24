// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Separates ordinary Principled transmission from source framebuffer blend equations.</summary>
internal static class BlendTransmission
{
    /// <summary>Checks whether an ordinary transmission factor or binding was explicitly supplied.</summary>
    /// <param name="material">The original material.</param>
    /// <returns>Whether the material carries either ordinary transmission field, including an inactive bound map.</returns>
    internal static bool IsDeclared(SceneMaterial material) => material.TransmissionFactor != 0 || material.TransmissionTexture is not null;

    /// <summary>Identifies combinations the importer cannot compose without changing another declared material behavior.</summary>
    /// <param name="material">The material whose ordinary transmission is being considered.</param>
    /// <returns>A concrete unsupported reason, or null when the independent Principled path is implemented or no transmission is declared.</returns>
    internal static string? Limitation(SceneMaterial material)
    {
        if (!IsDeclared(material)) return null;
        if (material.Source is not null)
            return "Ordinary transmission cannot be combined with an unlowered source material declaration.";
        if (material.Unlit)
            return "Ordinary transmission requires a lit Principled surface; the unlit emission-only path cannot retain it.";
        if (material.LightingModel != SceneLightingModel.MetallicRoughness)
            return "Ordinary transmission currently requires metallic-roughness lighting; another lighting model would change its Principled factors.";
        if (material.RenderState?.Blend?.Enabled == true)
            return "Ordinary transmission cannot also apply an enabled source blend equation; their combined closure is not implemented.";
        if (material.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive)
            return "Ordinary transmission with portable Blend/Additive alpha requires a combined closure that is not implemented.";
        return null;
    }

    /// <summary>Rejects unsupported transmission before staging a Blender run while leaving metadata-only package inspection available.</summary>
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
                throw new NotSupportedException(FormattableString.Invariant($"Material {index}: {limitation}"));
        }
    }
}
