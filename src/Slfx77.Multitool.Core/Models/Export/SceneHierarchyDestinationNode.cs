// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns the destination parent and executed local factors for one node with an independently stored source world.</summary>
/// <remarks>
///     This contract supplies no source local matrix or source multiplication policy. Factor envelopes must
///     already include destination local evaluation and storage. Factors are ordered child to parent; the last factor
///     composes with the original parent first. Construction takes O(factors) time and space, capped at sixteen factors.
/// </remarks>
public sealed class SceneHierarchyDestinationNode
{
    /// <summary>Copies a complete bounded destination factor chain without inventing source-local evidence.</summary>
    /// <param name="parentIndex">An original destination node index, or null for a root; traversal ordering is unrestricted.</param>
    /// <param name="destinationFactors">
    ///     One through sixteen immutable finite affine runtime envelopes, in child-to-parent
    ///     order.
    /// </param>
    /// <exception cref="ArgumentNullException">The factor list is null.</exception>
    /// <exception cref="ArgumentException">A factor is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The factor count is outside the bounded domain.</exception>
    /// <remarks>Parent range and cycle checks occur when the complete destination hierarchy is certified.</remarks>
    public SceneHierarchyDestinationNode(int? parentIndex, IReadOnlyList<SceneAffineMatrixEnvelope> destinationFactors)
        : this(parentIndex, destinationFactors, null)
    {
    }

    /// <summary>Retains optional motion from the same emitted local factors after their complete runtime admission.</summary>
    /// <param name="parentIndex">The unchanged compact parent identity.</param>
    /// <param name="destinationFactors">Completed actual factor images, ordered child to parent.</param>
    /// <param name="motion">Matching qualified motion owners, or null when any factor lacks smooth evidence.</param>
    /// <remarks>
    ///     Motion must describe these exact factors over one common output-time window. It never replaces
    ///     their original finite-domain admission. Copies O(factors) references, capped at sixteen.
    /// </remarks>
    public SceneHierarchyDestinationNode(int? parentIndex, IReadOnlyList<SceneAffineMatrixEnvelope> destinationFactors,
        IReadOnlyList<SceneTrsLocalMotion>? motion)
    {
        ArgumentNullException.ThrowIfNull(destinationFactors);
        if (destinationFactors.Count is < 1 or > SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationFactors));
        }

        var factors = new SceneAffineMatrixEnvelope[destinationFactors.Count];
        for (var index = 0; index < factors.Length; index++)
        {
            factors[index] = destinationFactors[index] ??
                             throw new ArgumentException("A destination hierarchy factor is null.",
                                 nameof(destinationFactors));
        }

        ParentIndex = parentIndex;
        DestinationFactors = Array.AsReadOnly(factors);
        if (motion is not null)
        {
            if (motion.Count != factors.Length)
            {
                throw new ArgumentException("Every factor requires matching motion.", nameof(motion));
            }

            var retained = new SceneTrsLocalMotion[motion.Count];
            for (var index = 0; index < retained.Length; index++)
            {
                retained[index] = motion[index] ??
                                  throw new ArgumentException("A factor motion is null.", nameof(motion));
            }

            Motion = Array.AsReadOnly(retained);
        }
    }

    /// <summary>The original destination parent identity, before any appended helper factors.</summary>
    public int? ParentIndex { get; }

    /// <summary>The immutable actual local factor envelopes, ordered from child to parent.</summary>
    public IReadOnlyList<SceneAffineMatrixEnvelope> DestinationFactors { get; }

    /// <summary>Optional same-window derivative evidence for the unchanged executed factors.</summary>
    internal IReadOnlyList<SceneTrsLocalMotion>? Motion { get; }
}
