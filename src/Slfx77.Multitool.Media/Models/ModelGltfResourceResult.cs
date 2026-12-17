// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns compacted resource lists while reusing immutable image objects and their encoded payloads.</summary>
internal sealed class ModelGltfResourceResult
{
    /// <summary>Retains output material and resource snapshots after all bindings have been remapped.</summary>
    /// <param name="materials">Owned ordinary materials in their original material order.</param>
    /// <param name="images">Owned list of referenced immutable images in original resource order.</param>
    /// <param name="samplers">Owned list of referenced sampler values in original resource order.</param>
    internal ModelGltfResourceResult(IReadOnlyList<SceneMaterial> materials, IReadOnlyList<SceneImage> images,
        IReadOnlyList<SceneSampler> samplers)
    {
        Materials = materials;
        Images = images;
        Samplers = samplers;
    }

    /// <summary>The remapped ordinary materials, preserving material order and all non-resource fields.</summary>
    internal IReadOnlyList<SceneMaterial> Materials { get; }

    /// <summary>The used images in original index order; immutable payload objects are shared without copying bytes.</summary>
    internal IReadOnlyList<SceneImage> Images { get; }

    /// <summary>The used samplers in original index order, without collapsing distinct original identities.</summary>
    internal IReadOnlyList<SceneSampler> Samplers { get; }
}
