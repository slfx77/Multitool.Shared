// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Identifies the original model node behind one selected direct or composed scene node.</summary>
/// <remarks>
///     This retains immutable metadata only. It does not authorize navigation, acquire a source lease,
///     resolve a filesystem path or make a saved inspection observation current.
/// </remarks>
public sealed class ModelInspectionSource
{
    /// <summary>Retains the source indices after the resolver validates the exact source and placement mapping.</summary>
    /// <param name="document">The original source model, independent of the composed document.</param>
    /// <param name="sourceNodeIndex">The original node index within that source model.</param>
    /// <param name="placementIdentity">The exact composed placement identity, or null for a direct model.</param>
    /// <param name="composedNodeIndex">The node index in the currently inspected document.</param>
    internal ModelInspectionSource(ModelDocument document, int sourceNodeIndex, string? placementIdentity,
        int composedNodeIndex)
    {
        Document = document;
        SourceNodeIndex = sourceNodeIndex;
        PlacementIdentity = placementIdentity;
        ComposedNodeIndex = composedNodeIndex;
    }

    /// <summary>Gets the exact original model whose node and source declarations are being inspected.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the original node index; its mesh and skin references belong to Document.</summary>
    public int SourceNodeIndex { get; }

    /// <summary>Gets the exact placement identity, or null when the inspected document is already the original model.</summary>
    public string? PlacementIdentity { get; }

    /// <summary>Gets the selected node index in the inspected direct or composed document.</summary>
    public int ComposedNodeIndex { get; }
}
