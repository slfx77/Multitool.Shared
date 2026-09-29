// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Describes identical morph-feature declarations over an exact set of source targets.</summary>
/// <param name="Row">The common declaration, with the largest known observed error and an original representative target.</param>
/// <param name="TargetCount">Number of original rows represented, never the width of a sparse enclosing interval.</param>
/// <param name="Ranges">Ordered, inclusive and disjoint morph-target ranges within the row's original primitive.</param>
internal sealed record ModelGltfFidelityGroup(
    ModelFidelityRow Row,
    int TargetCount,
    IReadOnlyList<(int First, int Last)> Ranges);
