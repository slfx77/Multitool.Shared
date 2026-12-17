// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The influence lanes the Blender package writes for one skinned primitive, and what the writer changed to reach
///     them (<see cref="BlendSkinLaneLowering" />).
/// </summary>
/// <param name="Source">The document's own lanes.</param>
/// <param name="Emitted">
///     The lanes the package writes; the same instance as <paramref name="Source" /> when nothing
///     changed.
/// </param>
/// <param name="SignedVertices">
///     Vertices, ascending, whose signed lanes were written as zero and whose positive lanes were
///     rescaled to sum to one.
/// </param>
/// <param name="WeldedVertices">Welded copies, ascending, that take their source point's first copy's lanes.</param>
/// <param name="MaximumDroppedWeight">The largest total magnitude of the signed lanes dropped from one vertex.</param>
/// <param name="MaximumTransfer">
///     The largest weight by which a welded copy's lanes differ from its first copy's, moved
///     between two joints.
/// </param>
/// <param name="MaximumMovedWeight">
///     The largest skin weight the written lanes move between joints on one changed vertex:
///     over the vertex's joints, the larger of the summed increases and the summed decreases from its source lanes
///     (per-joint
///     sums, applied as stored) to its written lanes divided by their sum (as Blender divides). At any pose the vertex
///     moves by
///     at most this weight times the largest distance between the positions its joints' matrices give it, plus its source
///     sum's deviation from one (inside the admitted tolerance, reported by the weight-sum rows) times its distance from
///     the
///     origin; it is the pose-independent bound when no clip is measured. 0 when nothing changed.
/// </param>
/// <param name="Refusal">
///     The animated admission's refusal text for the first vertex, in vertex order, whose lanes cannot be
///     admitted, or null when every vertex is admitted.
/// </param>
internal sealed record BlendSkinPrimitiveLanes(
    SceneSkinInfluences Source,
    SceneSkinInfluences Emitted,
    IReadOnlyList<int> SignedVertices,
    IReadOnlyList<int> WeldedVertices,
    double MaximumDroppedWeight,
    double MaximumTransfer,
    double MaximumMovedWeight,
    string? Refusal)
{
    /// <summary>Whether any emitted lane differs from the document's.</summary>
    internal bool IsLowered => SignedVertices.Count != 0 || WeldedVertices.Count != 0;

    /// <summary>The vertices whose emitted lanes differ from the document's, ascending and distinct.</summary>
    internal IReadOnlyList<int> ChangedVertices =>
        SignedVertices.Concat(WeldedVertices).Distinct().Order().ToArray();
}
