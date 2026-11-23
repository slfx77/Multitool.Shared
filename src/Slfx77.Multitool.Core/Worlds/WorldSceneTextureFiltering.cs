// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Presents a world model's textures point sampled: every sampler's minification and magnification filters become
///     <see cref="SceneTextureFilter.Nearest" />, so each texel is drawn from the image's full-resolution level as a
///     hard-edged square, the way the classic software renderers drew their textures.
/// </summary>
/// <remarks>
///     This is a presentation choice of the world view (its faithful texture filtering setting), not the lowering of a
///     source form: sampler order, wrap modes and every material binding are kept, so only how texels are interpolated
///     changes. A mipmapped minification filter becomes <see cref="SceneTextureFilter.Nearest" /> as well, which leaves
///     the
///     native renderer at the image's top level (a sampler without explicit mip filtering admits level 0 only); distant
///     surfaces then alias as they did in those renderers. Draw distance and lighting are not touched. The model is
///     returned as the same instance when it has no sampler or every sampler is already point sampled. O(samplers);
///     shares every node, mesh, material and image, and loads nothing.
/// </remarks>
public static class WorldSceneTextureFiltering
{
    /// <summary>Point samples every texture of a model.</summary>
    /// <param name="document">The model.</param>
    /// <param name="cancellationToken">Checked before and after the samplers are rewritten.</param>
    /// <returns>The model with every sampler Nearest/Nearest, or the same instance when nothing changes.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled.</exception>
    public static ModelDocument PointSample(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var samplers = document.Samplers;
        if (samplers.All(IsPointSampled))
        {
            return document;
        }

        var pointed = new SceneSampler[samplers.Count];
        for (var index = 0; index < pointed.Length; index++)
        {
            pointed[index] = samplers[index] with
            {
                MinFilter = SceneTextureFilter.Nearest, MagFilter = SceneTextureFilter.Nearest, Anisotropy = null
            };
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelDocument(document.SourceFormat, document.Name, document.Scenes, document.Nodes,
                document.Meshes, document.Materials, document.Images, pointed, document.Animations,
                document.DefaultSceneIndex, document.SourceIdentity, document.ExtrasJson, document.Skins,
                document.Diagnostics, document.Units, document.SourceBasis, document.NativeStates, document.LayerSets,
                document.Palettes, document.Cameras)
            { SourceProvenance = document.SourceProvenance, ReflectedFaces = document.ReflectedFaces };
    }

    /// <summary>Whether a sampler already draws its texels point sampled from the top level.</summary>
    /// <param name="sampler">The sampler.</param>
    /// <returns>True when both filters are <see cref="SceneTextureFilter.Nearest" />.</returns>
    public static bool IsPointSampled(SceneSampler sampler)
    {
        return sampler is
            { MinFilter: SceneTextureFilter.Nearest, MagFilter: SceneTextureFilter.Nearest, Anisotropy: null };
    }
}
