// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns document-bound static visibility decisions without copying geometry or changing source indices.</summary>
internal sealed class ModelGltfLayerPlan
{
    /// <summary>Retains the exact source, immutable export selection, and bounded derived scene and node decisions.</summary>
    /// <param name="source">The exact source object required by application.</param>
    /// <param name="selection">The immutable requested layer policy.</param>
    /// <param name="scenes">Original scene membership and optional per-layer alternatives.</param>
    /// <param name="nodes">One visibility/child decision at every original node index.</param>
    /// <param name="limitation">An unsupported shared-node variant reason, or null.</param>
    /// <param name="fidelity">Bounded rows retaining exact layer IDs and defaults.</param>
    internal ModelGltfLayerPlan(ModelDocument source, ModelLayerSelection selection,
        IReadOnlyList<ModelGltfLayerScene> scenes, IReadOnlyList<ModelGltfLayerNode> nodes,
        string? limitation, IReadOnlyList<ModelFidelityRow> fidelity)
    {
        Source = source;
        Selection = selection;
        Scenes = scenes;
        Nodes = nodes;
        Limitation = limitation;
        Fidelity = fidelity;
    }

    /// <summary>The exact original document, including unchanged source layer IDs, members, and defaults.</summary>
    internal ModelDocument Source { get; }

    /// <summary>The requested immutable layer policy.</summary>
    internal ModelLayerSelection Selection { get; }

    /// <summary>Produced scene definitions with exact source-scene and layer identities.</summary>
    internal IReadOnlyList<ModelGltfLayerScene> Scenes { get; }

    /// <summary>One preparation decision per source node; conflicting instance choices use their resource union here.</summary>
    internal IReadOnlyList<ModelGltfLayerNode> Nodes { get; }

    /// <summary>Per-choice source decisions when one source hierarchy requires distinct output instances.</summary>
    internal IReadOnlyList<ModelGltfLayerChoice> InstanceChoices { get; init; } = [];

    /// <summary>Whether shared nodes or bounded independent instances can express every requested scene.</summary>
    internal bool IsSupported => Limitation is null;

    /// <summary>The explicit unresolved hierarchy or morph-target limitation, or null.</summary>
    internal string? Limitation { get; }

    /// <summary>Static selection handling and source-layer metadata; runtime toggling is not claimed.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>
    ///     Exact unselected exclusive layer ID per eligible original node; other suppression reasons remain unsupported
    ///     for morph tracks.
    /// </summary>
    internal IReadOnlyList<string?> UnselectedExclusiveLayers { get; init; } = [];
}
