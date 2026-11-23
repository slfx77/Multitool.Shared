// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Describes identical feature declarations over an exact set of source targets.</summary>
/// <param name="Row">The common declaration, with the largest known observed error and an original representative target.</param>
/// <param name="TargetCount">Number of original rows represented, never the width of a sparse enclosing interval.</param>
/// <param name="Ranges">
///     Ordered, inclusive and disjoint ranges: morph-target ordinals within the row's original primitive for a
///     morph-target group, otherwise target indices (the mesh index of a primitive group, whose primitive index is fixed).
/// </param>
/// <param name="NormalProvenance">The common source-normal provenance of a primitive group's targets, or null.</param>
/// <param name="DescriptionValues">
///     For an element group whose descriptions differ only in SHA-256 tokens: each target's tokens, in target order, that
///     fill the <see cref="ModelGltfFidelitySummary.HashPlaceholder" /> slots of <see cref="Row" />'s description; else
///     null.
/// </param>
internal sealed record ModelGltfFidelityGroup(
    ModelFidelityRow Row,
    int TargetCount,
    IReadOnlyList<(int First, int Last)> Ranges,
    SceneNormalProvenance? NormalProvenance = null,
    IReadOnlyList<IReadOnlyList<string>>? DescriptionValues = null)
{
    /// <summary>Whether the ranges are target indices (an element group) rather than morph-target ordinals.</summary>
    internal bool IsElementGroup => Row.Target.Kind != SceneElementKind.MorphTarget;
}
