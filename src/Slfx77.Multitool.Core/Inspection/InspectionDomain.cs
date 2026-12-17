namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Stable reference identity for one source, catalog, provider and selectable-target mapping.</summary>
/// <remarks>
///     Camera, sample and visibility changes invalidate queries without replacing this domain.
///     Identity objects are borrowed markers, not owned leases or expiring geometry buffers. A new domain
///     object represents a new binding even when its fields contain equal values.
/// </remarks>
public sealed class InspectionDomain
{
    /// <summary>Retains an exact source generation and immutable provider-defined occurrence mapping.</summary>
    /// <param name="sourceIdentity">Opaque source identity; names and paths are insufficient.</param>
    /// <param name="sourceGeneration">Nonnegative generation within that source identity.</param>
    /// <param name="catalogIdentity">Exact immutable document or catalog identity.</param>
    /// <param name="providerIdentity">Opaque identity of the provider interpreting the catalog.</param>
    /// <param name="granularityIdentity">Opaque object/primitive selection-policy identity.</param>
    /// <param name="targetCount">Number of provider-enumerated selectable occurrences.</param>
    /// <exception cref="ArgumentNullException">An identity is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Generation or target count is negative.</exception>
    public InspectionDomain(object sourceIdentity, long sourceGeneration, object catalogIdentity,
        object providerIdentity, object granularityIdentity, int targetCount)
    {
        ArgumentNullException.ThrowIfNull(sourceIdentity);
        ArgumentNullException.ThrowIfNull(catalogIdentity);
        ArgumentNullException.ThrowIfNull(providerIdentity);
        ArgumentNullException.ThrowIfNull(granularityIdentity);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceGeneration);
        ArgumentOutOfRangeException.ThrowIfNegative(targetCount);
        SourceIdentity = sourceIdentity;
        SourceGeneration = sourceGeneration;
        CatalogIdentity = catalogIdentity;
        ProviderIdentity = providerIdentity;
        GranularityIdentity = granularityIdentity;
        TargetCount = targetCount;
    }

    /// <summary>Gets the borrowed opaque source identity.</summary>
    public object SourceIdentity { get; }

    /// <summary>Gets the exact source generation retained by this binding.</summary>
    public long SourceGeneration { get; }

    /// <summary>Gets the exact immutable document or catalog identity.</summary>
    public object CatalogIdentity { get; }

    /// <summary>Gets the provider identity interpreting this target mapping.</summary>
    public object ProviderIdentity { get; }

    /// <summary>Gets the target-granularity policy identity.</summary>
    public object GranularityIdentity { get; }

    /// <summary>Gets the size of the immutable occurrence mapping owned by the provider.</summary>
    public int TargetCount { get; }
}
