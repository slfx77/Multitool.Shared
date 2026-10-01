// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns the destination parent and executed local factors for one node with an independently stored source world.</summary>
/// <remarks>This contract supplies no source local matrix or source multiplication policy. Factor envelopes must
/// already include destination local evaluation and storage. Factors are ordered child to parent; the last factor
/// composes with the original parent first. Construction takes O(factors) time and space, capped at sixteen factors.</remarks>
public sealed class SceneHierarchyDestinationNode
{
    /// <summary>Copies a complete bounded destination factor chain without inventing source-local evidence.</summary>
    /// <param name="parentIndex">An original destination node index, or null for a root; traversal ordering is unrestricted.</param>
    /// <param name="destinationFactors">One through sixteen immutable finite affine runtime envelopes, in child-to-parent order.</param>
    /// <exception cref="ArgumentNullException">The factor list is null.</exception>
    /// <exception cref="ArgumentException">A factor is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The factor count is outside the bounded domain.</exception>
    /// <remarks>Parent range and cycle checks occur when the complete destination hierarchy is certified.</remarks>
    public SceneHierarchyDestinationNode(int? parentIndex, IReadOnlyList<SceneAffineMatrixEnvelope> destinationFactors)
    {
        ArgumentNullException.ThrowIfNull(destinationFactors);
        if (destinationFactors.Count is < 1 or > SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode)
            throw new ArgumentOutOfRangeException(nameof(destinationFactors));
        var factors = new SceneAffineMatrixEnvelope[destinationFactors.Count];
        for (var index = 0; index < factors.Length; index++)
            factors[index] = destinationFactors[index] ??
                throw new ArgumentException("A destination hierarchy factor is null.", nameof(destinationFactors));
        ParentIndex = parentIndex;
        DestinationFactors = Array.AsReadOnly(factors);
    }

    /// <summary>The original destination parent identity, before any appended helper factors.</summary>
    public int? ParentIndex { get; }

    /// <summary>The immutable actual local factor envelopes, ordered from child to parent.</summary>
    public IReadOnlyList<SceneAffineMatrixEnvelope> DestinationFactors { get; }
}
