// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models.Composition;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Resolves an exact inspected node to its original source without guessing from shared meshes or labels.</summary>
public static class ModelInspectionSourceResolver
{
    /// <summary>Checks the current source identity and maps one direct node or uniquely owned composition node range.</summary>
    /// <param name="document">The exact immutable document adopted by the current inspector.</param>
    /// <param name="composition">Its retained composition mapping, or null for a direct model document.</param>
    /// <param name="domain">The inspector's current domain, or null when inspection is unavailable.</param>
    /// <param name="target">The selected occurrence in that exact domain, or null without a selection.</param>
    /// <param name="selectedNodeIndex">The current provider's node mapping for that target; never its occurrence ordinal.</param>
    /// <param name="expectedSourceIdentity">The current owner's opaque source identity, compared by reference.</param>
    /// <param name="expectedGeneration">The current owner's source generation.</param>
    /// <param name="source">The original source and placement on success; otherwise null.</param>
    /// <returns>False for missing, stale, foreign, out-of-range or helper selections; true for one exact source node.</returns>
    /// <remarks>
    ///     The caller must obtain the domain, target and mapped node together from its current inspector and
    ///     recheck request lifetime before using the result. This method cannot authenticate saved observations or
    ///     reconstruct the provider's opaque target-to-node table. Composition helpers have no original node and
    ///     are rejected. Shared mesh/material ranges and equal source labels never select a placement.
    ///     Work is O(placements) with O(1) auxiliary storage; direct documents require constant work.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The document or expected source identity is null.</exception>
    public static bool TryResolve(ModelDocument document, ModelCompositionResult? composition,
        InspectionDomain? domain, InspectionTarget? target, int? selectedNodeIndex,
        object expectedSourceIdentity, long expectedGeneration, out ModelInspectionSource? source)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(expectedSourceIdentity);
        source = null;
        if (domain is null || target is null || !ReferenceEquals(target.Domain, domain) ||
            !ReferenceEquals(domain.CatalogIdentity, document) ||
            !ReferenceEquals(domain.SourceIdentity, expectedSourceIdentity) ||
            domain.SourceGeneration != expectedGeneration ||
            selectedNodeIndex is not { } selected || (uint)selected >= (uint)document.Nodes.Count)
        {
            return false;
        }

        if (composition is null)
        {
            source = new ModelInspectionSource(document, selected, null, selected);
            return true;
        }

        if (!ReferenceEquals(composition.Document, document))
        {
            return false;
        }

        ModelCompositionMap? owner = null;
        foreach (var placement in composition.Placements)
        {
            if (selected < placement.NodeOffset ||
                (long)selected - placement.NodeOffset >= placement.Placement.Model.Nodes.Count)
            {
                continue;
            }

            if (owner is not null)
            {
                return false;
            }

            owner = placement;
        }

        if (owner is null)
        {
            return false;
        }

        source = new ModelInspectionSource(owner.Placement.Model, selected - owner.NodeOffset,
            owner.Placement.Identity, selected);
        return true;
    }
}
