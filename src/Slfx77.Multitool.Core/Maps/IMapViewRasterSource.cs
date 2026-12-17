// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Renders a raster for exactly what a view shows, such as a top-down render of a world's 3D models.</summary>
/// <remarks>
///     Unlike tiles, the result depends on the requested area, size and filters, so views request it again after a
///     significant pan or zoom, at most one request in flight, and again while the previous result was incomplete.
///     Settings the request does not carry (lighting, time of day) belong to the source, which changes its
///     <see cref="Generation" /> when they change.
/// </remarks>
public interface IMapViewRasterSource
{
    /// <summary>Gets the content generation; a result of any other generation is stale.</summary>
    long Generation { get; }

    /// <summary>Renders the requested area.</summary>
    /// <param name="request">The area, size and filters to render.</param>
    /// <param name="cancellationToken">Cancels rendering; no partial result is returned.</param>
    /// <returns>The rendered raster, or null when the source has nothing to show for the request.</returns>
    /// <exception cref="OperationCanceledException">Rendering was canceled.</exception>
    ValueTask<MapViewRaster?> RenderAsync(MapViewRasterRequest request, CancellationToken cancellationToken = default);
}
