// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains original clip weight and accumulation-root declarations separately from runtime layer selection.</summary>
/// <remarks>
///     These fields describe source policy. They neither multiply <see cref="SceneAnimationLayer.Weight" />
///     nor choose a blend or root-motion algorithm. Consumers must explicitly account for declarations they cannot
///     implement.
/// </remarks>
public sealed class SceneAnimationSourcePolicy
{
    /// <summary>Copies source declarations without clamping values or inventing an absent weight or root.</summary>
    /// <param name="weight">Optional finite authored weight, including signed and out-of-unit-range values.</param>
    /// <param name="accumulationRoot">Optional resolved or unresolved source accumulation-root declaration.</param>
    /// <param name="provenance">The evidence category for the source-policy interpretation.</param>
    /// <param name="evidence">Optional exact source or interpretation evidence.</param>
    /// <exception cref="ArgumentOutOfRangeException">The weight is nonfinite or provenance is undefined.</exception>
    public SceneAnimationSourcePolicy(float? weight = null, SceneAnimationAccumulationRoot? accumulationRoot = null,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (weight is { } value && !float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        Weight = weight;
        AccumulationRoot = accumulationRoot;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The original finite clip weight, or null for an absent declaration; this is not a runtime layer weight.</summary>
    public float? Weight { get; }

    /// <summary>The exact source accumulation-root declaration, without an implicit name lookup or motion extraction.</summary>
    public SceneAnimationAccumulationRoot? AccumulationRoot { get; }

    /// <summary>The supplied evidence category for this interpretation.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The exact evidence text, or null when absent.</summary>
    public string? Evidence { get; }

    /// <summary>Preserves the weight and evidence while rebasing an exact accumulation-root reference.</summary>
    /// <param name="nodeOffset">The nonnegative first output index of the source node domain.</param>
    /// <returns>A policy with its bound root rebased, or this policy when no bound root exists.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    /// <exception cref="OverflowException">A rebased root exceeds the Int32 domain.</exception>
    internal SceneAnimationSourcePolicy WithNodeOffset(int nodeOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeOffset);
        return AccumulationRoot is { NodeIndex: not null } root
            ? new SceneAnimationSourcePolicy(Weight, root.WithNodeOffset(nodeOffset), Provenance, Evidence)
            : this;
    }
}
