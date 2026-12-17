// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one source-bound animated affine plan shared by actual writing and fidelity resolution.</summary>
internal sealed class ModelGltfGrannySrtPlan
{
    /// <summary>Publishes completed private collections after bounded conversion or explicit refusal.</summary>
    internal ModelGltfGrannySrtPlan(Dictionary<int, ModelGltfAffineNode> recipes,
        List<ModelGltfGrannySrtTrack> tracks, List<ModelFidelityRow> rows, HashSet<int> targets)
    {
        Recipes = new ReadOnlyDictionary<int, ModelGltfAffineNode>(recipes);
        Tracks = tracks.AsReadOnly();
        Fidelity = rows.AsReadOnly();
        Targets = targets;
    }

    /// <summary>The merged static and animated rest recipes, ordered by unchanged original node index.</summary>
    internal IReadOnlyDictionary<int, ModelGltfAffineNode> Recipes { get; }

    /// <summary>Completed factor buffers, retaining all earlier evidence and original source owners.</summary>
    internal IReadOnlyList<ModelGltfGrannySrtTrack> Tracks { get; }

    /// <summary>Source-indexed local evidence, distinct from target runtime and hierarchy acceptance.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>Exact nodes requiring typed matrix playback, including implicit native world-composition policy.</summary>
    internal IReadOnlySet<int> Targets { get; }
}
