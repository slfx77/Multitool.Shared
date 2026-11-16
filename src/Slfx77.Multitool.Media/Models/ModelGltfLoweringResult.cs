// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains the derived strict document and resolved original-indexed fidelity report.</summary>
/// <param name="Document">The independently prepared output graph, with no original opaque payloads.</param>
/// <param name="Fidelity">The resolved feature report for the original source document.</param>
/// <param name="PropertyChannels">
///     Lowered numeric pointer channels carrying original clip and compacted material
///     identities.
/// </param>
/// <param name="VisibilityChannels">Lowered node-visibility pointer channels carrying original clip and node identities.</param>
/// <param name="AnimationMap">Exact original-to-prepared and original-to-final clip ordinals retained during lowering.</param>
internal sealed record ModelGltfLoweringResult(
    ModelDocument Document,
    ModelFidelityReport Fidelity,
    IReadOnlyList<ModelGltfPropertyChannel> PropertyChannels,
    IReadOnlyList<ModelGltfVisibilityChannel> VisibilityChannels,
    ModelGltfAnimationMap AnimationMap)
{
    /// <summary>Final factors after any native resampling; absent when the original admission factors remain unchanged.</summary>
    internal ModelGltfGrannySrtPlan? GrannySrt { get; init; }

    /// <summary>Original skin ordinal for each compacted prepared palette, before optional layer-instance fanout.</summary>
    internal IReadOnlyList<int> SkinSourceIndices { get; init; } = [];

    /// <summary>The borrowed exact original document when this result was produced by model-writer lowering.</summary>
    internal ModelDocument? SourceDocument { get; init; }
}
