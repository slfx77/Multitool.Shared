// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Preserves an animation's declared accumulation root without inferring root-motion behavior or name binding.</summary>
public sealed class SceneAnimationAccumulationRoot
{
    /// <summary>Retains an exact resolved node, an unresolved original name, or both with their supplied evidence.</summary>
    /// <param name="nodeIndex">The exact document node when resolved; null leaves the declaration unbound.</param>
    /// <param name="sourceName">The original source name, retained without trimming, normalization or lookup.</param>
    /// <param name="provenance">The evidence category for the supplied root interpretation.</param>
    /// <param name="evidence">Optional exact evidence text, including empty text.</param>
    /// <exception cref="ArgumentOutOfRangeException">A supplied node index is negative or provenance is undefined.</exception>
    /// <exception cref="ArgumentException">Neither a node reference nor an original name is supplied.</exception>
    /// <remarks>
    ///     The containing document validates the node's upper bound. An unresolved name never selects a
    ///     matching display label, even when only one such node exists. This declaration does not move geometry.
    /// </remarks>
    public SceneAnimationAccumulationRoot(int? nodeIndex = null, string? sourceName = null,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (nodeIndex is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        if (nodeIndex is null && sourceName is null)
        {
            throw new ArgumentException(
                "An accumulation-root declaration requires a node reference or original source name.",
                nameof(sourceName));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        NodeIndex = nodeIndex;
        SourceName = sourceName;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The resolved document node, or null when no exact binding has been established.</summary>
    public int? NodeIndex { get; }

    /// <summary>The original name, including empty text, or null when it was not supplied.</summary>
    public string? SourceName { get; }

    /// <summary>The supplied evidence category; it does not resolve an absent node reference.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The original interpretation evidence, retained without rewriting.</summary>
    public string? Evidence { get; }

    /// <summary>Rebases only an established node reference when its source document is placed into another document.</summary>
    /// <param name="nodeOffset">The nonnegative first output index of the source node domain.</param>
    /// <returns>A rebased declaration, or this unchanged declaration when its name remains unresolved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    /// <exception cref="OverflowException">The rebased reference exceeds the Int32 domain.</exception>
    internal SceneAnimationAccumulationRoot WithNodeOffset(int nodeOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeOffset);
        return NodeIndex is { } node
            ? new SceneAnimationAccumulationRoot(checked(node + nodeOffset), SourceName, Provenance, Evidence)
            : this;
    }
}
