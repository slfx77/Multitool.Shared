// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains original-index draw/resource selections without scanning or cloning geometry or images.</summary>
internal sealed class ModelGltfDrawPlan
{
    /// <summary>Freezes source-index mappings and exact original resource lists produced by draw selection.</summary>
    /// <param name="source">The original immutable source document.</param>
    /// <param name="layers">The exact document-bound layer decision used for reachability.</param>
    /// <param name="meshMap">Original mesh to output index, with minus one for omitted meshes.</param>
    /// <param name="materialMap">Original material to output index, with minus one for omitted materials.</param>
    /// <param name="imageMap">
    ///     Original image to prepared index, with minus one for images unused by bindings or admitted
    ///     recipes.
    /// </param>
    /// <param name="primitives">Kept original primitive indices at each original mesh index.</param>
    /// <param name="nodeMeshes">Nullable output mesh binding at each original node index.</param>
    /// <param name="meshes">Kept original mesh indices in source order.</param>
    /// <param name="materials">Kept original material indices in source order.</param>
    /// <param name="images">Sampled and recipe-input original image indices in source order.</param>
    /// <param name="limitation">An unresolved layer or morph-animation limitation, or null.</param>
    /// <param name="fidelity">Bounded exact-index omission and limitation evidence.</param>
    internal ModelGltfDrawPlan(ModelDocument source, ModelGltfLayerPlan layers, int[] meshMap, int[] materialMap,
        int[] imageMap, IReadOnlyList<int>[] primitives, int?[] nodeMeshes, IReadOnlyList<int> meshes,
        IReadOnlyList<int> materials, IReadOnlyList<int> images, string? limitation,
        IReadOnlyList<ModelFidelityRow> fidelity)
    {
        Source = source;
        Layers = layers;
        MeshMap = Array.AsReadOnly(meshMap);
        MaterialMap = Array.AsReadOnly(materialMap);
        ImageMap = Array.AsReadOnly(imageMap);
        KeptPrimitiveIndices = Array.AsReadOnly(primitives);
        NodeMeshIndices = Array.AsReadOnly(nodeMeshes);
        UsedMeshIndices = meshes;
        UsedMaterialIndices = materials;
        UsedImageIndices = images;
        Limitation = limitation;
        Fidelity = fidelity;
    }

    /// <summary>The exact original document retaining source ownership and identities.</summary>
    internal ModelDocument Source { get; }

    /// <summary>The exact layer decision from which scene reachability was computed.</summary>
    internal ModelGltfLayerPlan Layers { get; }

    /// <summary>Original mesh to output index, or minus one when omitted.</summary>
    internal IReadOnlyList<int> MeshMap { get; }

    /// <summary>Original material to output index, or minus one when unused.</summary>
    internal IReadOnlyList<int> MaterialMap { get; }

    /// <summary>
    ///     Original image to prepared index, or minus one when unused by ordinary bindings and recognized recipes; final
    ///     compaction removes unsampled originals.
    /// </summary>
    internal IReadOnlyList<int> ImageMap { get; }

    /// <summary>Original primitive ordinals retained within each original mesh; unused meshes have empty lists.</summary>
    internal IReadOnlyList<IReadOnlyList<int>> KeptPrimitiveIndices { get; }

    /// <summary>Nullable output mesh index for each unchanged source node index.</summary>
    internal IReadOnlyList<int?> NodeMeshIndices { get; }

    /// <summary>Kept original mesh indices in their original order.</summary>
    internal IReadOnlyList<int> UsedMeshIndices { get; }

    /// <summary>Kept original material indices in their original order.</summary>
    internal IReadOnlyList<int> UsedMaterialIndices { get; }

    /// <summary>Sampled and recipe-input original image indices in their original order.</summary>
    internal IReadOnlyList<int> UsedImageIndices { get; }

    /// <summary>Whether selection can retain existing layer and morph-animation semantics.</summary>
    internal bool IsSupported => Limitation is null;

    /// <summary>Whether any selected ordinary instance has at least one Render-purpose primitive.</summary>
    internal bool HasDrawableGeometry => UsedMeshIndices.Count != 0;

    /// <summary>The explicit unresolved layer or morph-track reason, or null.</summary>
    internal string? Limitation { get; }

    /// <summary>Exact source-index omissions without payload allocation or source-native interpretation.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
