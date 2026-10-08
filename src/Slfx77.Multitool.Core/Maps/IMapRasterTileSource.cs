// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A raster layer streamed as tiles at several resolutions, built by the adapter only when a view needs them.</summary>
/// <remarks>
///     This is how a world map avoids materializing its terrain: the view picks a level for its current scale, requests
///     the tiles touching the viewport plus a margin, nearest first, and caches each by (source, generation, key) under
///     its own memory budget, evicting the least recently used. It may draw a coarser cached tile while a finer one
///     loads. Implementations must accept concurrent requests from several workers, observe cancellation (requests for
///     tiles that left the viewport are canceled), and return a raster whose bounds are the tile's bounds.
///     <see cref="Generation" /> changes when the content changes, for example after a color-scheme or lighting setting
///     changes; views then discard tiles of older generations.
/// </remarks>
public interface IMapRasterTileSource
{
    /// <summary>Gets the content generation; cached tiles of any other generation are stale.</summary>
    long Generation { get; }

    /// <summary>Gets the available resolutions, indexed by <see cref="MapTileKey.Level" />.</summary>
    IReadOnlyList<MapTileLevel> Levels { get; }

    /// <summary>Chooses the level to draw at a view density.</summary>
    /// <param name="pixelsPerMapUnit">The output pixels per map unit the view needs.</param>
    /// <returns>An index into <see cref="Levels" />.</returns>
    /// <remarks>
    ///     The adapter owns this policy so it can keep its own thresholds, such as switching to a whole-world overview
    ///     below a density; <see cref="MapTileLevel.SelectCoveringLevel" /> is the default rule.
    /// </remarks>
    int SelectLevel(double pixelsPerMapUnit);

    /// <summary>Builds one tile.</summary>
    /// <param name="key">An existing tile of one of the levels.</param>
    /// <param name="cancellationToken">Cancels the build; no partial tile is returned.</param>
    /// <returns>The tile raster, or null when the tile has no content (for example a cell without water).</returns>
    /// <exception cref="OperationCanceledException">The build was canceled.</exception>
    ValueTask<MapRaster?> LoadTileAsync(MapTileKey key, CancellationToken cancellationToken = default);
}
