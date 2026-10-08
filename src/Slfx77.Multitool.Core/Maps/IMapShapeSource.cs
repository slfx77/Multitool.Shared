// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Vector shapes kept by the adapter and queried by area and scale, such as a worldspace's navigation meshes.</summary>
/// <remarks>
///     The scale lets the adapter return a summary (one rectangle per cell) when zoomed out and full geometry when
///     zoomed in. Sources should return the same <see cref="MapShape" /> instances for unchanged content, so views can
///     keep native geometry cached by reference. Queries are synchronous in-memory lookups and must be safe for
///     concurrent callers. A source is immutable for one <see cref="Generation" />.
/// </remarks>
public interface IMapShapeSource
{
    /// <summary>Gets the content generation; it changes whenever any query could return different shapes.</summary>
    long Generation { get; }

    /// <summary>Appends the shapes that may intersect an area at a view scale.</summary>
    /// <param name="area">The map area to query.</param>
    /// <param name="scale">The view scale in device-independent pixels per map unit, positive and finite.</param>
    /// <param name="results">The caller's reusable collection; existing items are kept.</param>
    /// <param name="cancellationToken">Cancels a long query.</param>
    /// <exception cref="OperationCanceledException">The query was canceled.</exception>
    void Query(MapRectangle area, double scale, ICollection<MapShape> results,
        CancellationToken cancellationToken = default);
}
