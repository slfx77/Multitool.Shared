// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one source-bound animated affine plan shared by actual writing and fidelity resolution.</summary>
internal sealed class ModelGltfGrannySrtPlan
{
    /// <summary>Publishes completed private collections after bounded conversion or explicit refusal.</summary>
    internal ModelGltfGrannySrtPlan(Dictionary<int, ModelGltfAffineNode> recipes,
        List<ModelGltfGrannySrtTrack> tracks, List<ModelFidelityRow> rows, HashSet<int> targets,
        ModelDocument? source = null)
    {
        Recipes = new ReadOnlyDictionary<int, ModelGltfAffineNode>(recipes);
        Tracks = tracks.AsReadOnly();
        Fidelity = rows.AsReadOnly();
        Targets = targets;
        SourceAnimations = source?.Animations;
    }

    /// <summary>Publishes replacement track ownership while sharing unchanged immutable helper topology and fidelity.</summary>
    /// <param name="previous">The retained plan whose rest recipes and source targets are unchanged.</param>
    /// <param name="tracks">Exclusively owned replacement track list, including untouched original track references.</param>
    private ModelGltfGrannySrtPlan(ModelGltfGrannySrtPlan previous, List<ModelGltfGrannySrtTrack> tracks)
    {
        Recipes = previous.Recipes;
        Tracks = tracks.AsReadOnly();
        Fidelity = previous.Fidelity;
        Targets = previous.Targets;
        SourceAnimations = previous.SourceAnimations;
    }

    /// <summary>The merged static and animated rest recipes, ordered by unchanged original node index.</summary>
    internal IReadOnlyDictionary<int, ModelGltfAffineNode> Recipes { get; }

    /// <summary>Completed factor buffers, retaining all earlier evidence and original source owners.</summary>
    internal IReadOnlyList<ModelGltfGrannySrtTrack> Tracks { get; }

    /// <summary>Source-indexed local evidence, distinct from target runtime and hierarchy acceptance.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>Exact nodes requiring typed matrix playback, including implicit native world-composition policy.</summary>
    internal IReadOnlySet<int> Targets { get; }

    /// <summary>Exact immutable original clip owners, including clocks, required before native refinement.</summary>
    internal IReadOnlyList<SceneAnimation>? SourceAnimations { get; }

    /// <summary>Creates a new track snapshot without changing this plan or copying source controls and helper recipes.</summary>
    /// <param name="tracks">Exclusively owned bounded replacement list transferred by the refiner.</param>
    /// <returns>The independently retained plan with the same topology and fidelity owners.</returns>
    internal ModelGltfGrannySrtPlan WithTracks(List<ModelGltfGrannySrtTrack> tracks)
    {
        return new ModelGltfGrannySrtPlan(this, tracks);
    }
}
