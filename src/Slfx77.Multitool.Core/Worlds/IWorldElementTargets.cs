// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Maps the 64-bit identities of world elements (<see cref="Maps.MapMarker.Id" />,
///     <see cref="WorldSceneInstance.Id" />) to the dense inspection occurrences of one domain, and back.
/// </summary>
/// <remarks>
///     A selection stays one source object across the 2D and 3D views through the element identity, while each view's
///     selection controller keeps its exact <see cref="InspectionTarget" /> in its own domain.
///     <para>
///         Implementations keep the full 64-bit identity in both directions: an occurrence is never derived by
///         narrowing or hashing an identity, so identities above <see cref="int.MaxValue" />, or sharing their low 32
///         bits (one source object placed twice with a fold index packed into the high bits), stay distinct. The mapping
///         is scoped to <see cref="Domain" />, whose source generation and document identity it inherits, and is stable
///         for the domain's lifetime: an occurrence that selection history may retain is never reassigned to another
///         element. A new document or source generation gets a new domain and a new bridge. Targets of any other
///         domain, including a stale domain of an earlier generation, and elements the bridge does not know are
///         rejected (the methods return false).
///     </para>
///     <para>
///         Streaming adapters resolve lazily: the two lookups answer one element at a time from the adapter's existing
///         index (for example, the occurrence is the element's position in the adapter's own reference array, sized into
///         the domain's target count up front), so no world needs to be materialized to bridge a click or a selection.
///         Documents whose elements are all materialized can use <see cref="Maps.MaterializedMarkerTargets" />.
///         Implementations must be safe for concurrent reads.
///     </para>
/// </remarks>
public interface IWorldElementTargets
{
    /// <summary>Gets the exact inspection domain whose occurrences this bridge produces.</summary>
    InspectionDomain Domain { get; }

    /// <summary>Finds the occurrence of an element.</summary>
    /// <param name="elementId">The element's full stable numeric identity.</param>
    /// <param name="target">The occurrence in <see cref="Domain" /> when found; otherwise null.</param>
    /// <returns>True when the element is selectable in this domain; false for an unknown element.</returns>
    bool TryGetTarget(ulong elementId, [NotNullWhen(true)] out InspectionTarget? target);

    /// <summary>Finds the element behind an occurrence.</summary>
    /// <param name="target">An occurrence, possibly of another or a stale domain.</param>
    /// <param name="elementId">The full element identity when found; otherwise zero.</param>
    /// <returns>False for a null target, another domain, or an occurrence that is not an element (such as a cell).</returns>
    bool TryGetElementId(InspectionTarget? target, out ulong elementId);
}
