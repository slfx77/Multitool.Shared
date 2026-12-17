// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Separates executable primitive support from measured geometry and unresolved color-shading evidence.</summary>
internal sealed class ModelGltfPrimitivePlan
{
    /// <summary>Retains combined immutable rows and explicit geometry/color admission failures.</summary>
    /// <param name="fidelity">The exact geometry-then-color rows, with original targets and unique feature keys.</param>
    /// <param name="limitation">The combined executable limitations, or null when both lowerers are supported.</param>
    internal ModelGltfPrimitivePlan(IReadOnlyList<ModelFidelityRow> fidelity, string? limitation)
    {
        Fidelity = fidelity;
        Limitation = limitation;
    }

    /// <summary>Combined original-indexed geometry and color evidence, including pending shading measurements.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>Whether geometry and selected primary-color application are supported before any image preparation.</summary>
    internal bool IsSupported => Limitation is null;

    /// <summary>The explicit executable failure, independent of fidelity row reason-code spelling.</summary>
    internal string? Limitation { get; }
}
