// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Markers kept by the adapter and queried by area, for sets too large to copy into a document.</summary>
/// <remarks>
///     A worldspace's placed references (millions on the largest worlds) stay in the adapter's own spatial index; the
///     view queries the visible area each frame and hit tests query a small area around the cursor, so nothing is
///     materialized beyond what is on screen. Queries are synchronous because they must be in-memory index lookups;
///     implementations must be safe for concurrent queries and should not allocate per returned marker. A source is
///     immutable for one <see cref="Generation" />; views drop cached results when the generation changes.
/// </remarks>
public interface IMapMarkerSource
{
    /// <summary>Gets the content generation; it changes whenever any query could return different markers.</summary>
    long Generation { get; }

    /// <summary>Gets the largest distance from any marker position to a corner of its footprint, in map units.</summary>
    /// <remarks>Hit tests widen their query area by this value so a large footprint is found from inside its far corner.</remarks>
    double MaximumFootprintRadius { get; }

    /// <summary>Appends every marker whose position lies inside an area, edges included.</summary>
    /// <param name="area">The map area to query.</param>
    /// <param name="results">The caller's reusable collection; existing items are kept.</param>
    /// <param name="cancellationToken">Cancels a long query.</param>
    /// <remarks>
    ///     Markers outside the area may also be appended, since views cull them again. The order must be stable
    ///     for one generation, because it breaks hit-test ties.
    /// </remarks>
    /// <exception cref="OperationCanceledException">The query was canceled.</exception>
    void Query(MapRectangle area, ICollection<MapMarker> results, CancellationToken cancellationToken = default);
}
