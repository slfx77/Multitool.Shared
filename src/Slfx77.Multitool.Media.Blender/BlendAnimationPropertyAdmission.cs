// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Qualifies actual native property destinations and counts their material-variant fanout.</summary>
internal static class BlendAnimationPropertyAdmission
{
    /// <summary>Refuses source properties for which the existing native material graph has no implementation.</summary>
    /// <param name="document">The structurally validated source owning the target.</param>
    /// <param name="target">An exact node, material or source-layer occurrence.</param>
    /// <returns>A missing rendering capability, or null when a native destination is implemented.</returns>
    internal static string? Unsupported(ModelDocument document, ScenePropertyTarget target)
    {
        if (target.Kind == ScenePropertyKind.NodeVisibility)
        {
            return null;
        }

        if (target.Kind == ScenePropertyKind.MaterialAmbientColor)
        {
            return
                "Ambient-color animation requires a native source-lighting implementation; preserving metadata alone is not playback.";
        }

        var material = document.Materials[target.Index];
        if (target.LayerIndex >= 0 && material.Layers[target.LayerIndex].Role == SceneTextureLayerRole.Transmission &&
            BlendTransmission.Limitation(material) is { } transmissionFailure)
        {
            return transmissionFailure;
        }

        if (target.Kind == ScenePropertyKind.MaterialSpecularColor &&
            (material.Unlit || (material.Source?.LightingModel ?? material.LightingModel) ==
                SceneLightingModel.Lambert))
        {
            return "Specular-color animation requires a lit material graph with an implemented specular response.";
        }

        if (target.Kind == ScenePropertyKind.MaterialSpecularColor &&
            material.RenderState?.Blend is { Enabled: true } blend &&
            BlendGraphCompiler.Compile(blend) is { Class: BlendGraphClass.Affine } recipe &&
            !BlendAdmission.DrawsLitClosure(recipe))
        {
            return
                "Specular-color animation requires a blend the importer draws through the lit closure; this blend draws the unlit color, which has no specular response.";
        }

        if (target.LayerIndex >= 0 && material.Layers[target.LayerIndex].Role is
                SceneTextureLayerRole.Parallax or SceneTextureLayerRole.Environment
                or SceneTextureLayerRole.EnvironmentMask)
        {
            return "This animated texture-layer role has no wired native Blender sampling implementation.";
        }

        return null;
    }

    /// <summary>Counts the importer's distinct color-domain/storage variants without scanning vertex payloads.</summary>
    /// <param name="document">The validated material and primitive domains.</param>
    /// <param name="token">Cancels primitive and material traversal.</param>
    /// <returns>One through four native node-tree owners for each material, including unused materials.</returns>
    internal static int[] MaterialFanouts(ModelDocument document, CancellationToken token)
    {
        var masks = new int[document.Materials.Count];
        foreach (var mesh in document.Meshes)
        foreach (var primitive in mesh.Primitives)
        {
            token.ThrowIfCancellationRequested();
            if (primitive.MaterialIndex is not { } material)
            {
                continue;
            }

            var primary = BlendPrimaryColor.Stream(primitive);
            var encoding = primary is null ? primitive.ColorEncoding : BlendPrimaryColor.Encoding(primary);
            var linear = primary?.ColorSpace == SceneColorSpace.Linear;
            var slot = (linear ? 2 : 0) + (encoding == SceneColorEncoding.UnsignedByteNormalized ? 1 : 0);
            masks[material] |= 1 << slot;
        }

        for (var material = 0; material < masks.Length; material++)
        {
            token.ThrowIfCancellationRequested();
            masks[material] = Math.Max(1, BitOperations.PopCount((uint)masks[material]));
        }

        return masks;
    }
}
