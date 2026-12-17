using System.Runtime.CompilerServices;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Identifies one exact selectable occurrence within a stable inspection domain.</summary>
/// <remarks>
///     The provider maps this ordinal to original node/placement identity. Repeated content is
///     distinct; display labels, bare record IDs and reusable mesh indices do not define equality.
/// </remarks>
public sealed class InspectionTarget : IEquatable<InspectionTarget>
{
    /// <summary>Validates and retains one occurrence from the domain's immutable target mapping.</summary>
    /// <param name="domain">Exact source/catalog/provider domain.</param>
    /// <param name="occurrenceIndex">Zero-based provider occurrence ordinal.</param>
    /// <exception cref="ArgumentNullException">The domain is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The occurrence is outside the domain.</exception>
    public InspectionTarget(InspectionDomain domain, int occurrenceIndex)
    {
        ArgumentNullException.ThrowIfNull(domain);
        if ((uint)occurrenceIndex >= (uint)domain.TargetCount)
        {
            throw new ArgumentOutOfRangeException(nameof(occurrenceIndex));
        }

        Domain = domain;
        OccurrenceIndex = occurrenceIndex;
    }

    /// <summary>Gets the exact stable source and occurrence-mapping identity.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Gets the provider occurrence ordinal, independent of names and content reuse.</summary>
    public int OccurrenceIndex { get; }

    /// <summary>Compares domain reference identity and the exact occurrence ordinal.</summary>
    /// <param name="other">Target to compare, or null.</param>
    /// <returns>True only for the same domain and occurrence.</returns>
    public bool Equals(InspectionTarget? other)
    {
        return other is not null &&
               ReferenceEquals(Domain, other.Domain) && OccurrenceIndex == other.OccurrenceIndex;
    }

    /// <summary>Compares an object using the same exact target identity.</summary>
    /// <param name="obj">Object to compare.</param>
    /// <returns>True only when it is an equal inspection target.</returns>
    public override bool Equals(object? obj)
    {
        return obj is InspectionTarget other && Equals(other);
    }

    /// <summary>Hashes the identity for collections; the hash itself is not a source identifier.</summary>
    /// <returns>A hash consistent with exact target equality.</returns>
    public override int GetHashCode()
    {
        return HashCode.Combine(RuntimeHelpers.GetHashCode(Domain), OccurrenceIndex);
    }
}
