// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>World scene content streamed by grid cell, for worlds too large to place in one document.</summary>
/// <remarks>
///     A view loads the chunks within a load radius of the camera, nearest first, and releases those that fall far
///     outside it. The source never materializes the whole world: <see cref="QueryChunks" /> is an index lookup and
///     <see cref="LoadChunkAsync" /> builds or returns one cached chunk. A consumer renderer with its own per-cell
///     caches may ignore the chunks and stream from the same cells directly; the grid and keys stay shared. Sources must
///     accept concurrent loads and observe cancellation. A source is immutable for one <see cref="Generation" />.
/// </remarks>
public interface IWorldSceneChunkSource
{
    /// <summary>Gets the content generation; chunks of any other generation are stale.</summary>
    long Generation { get; }

    /// <summary>Gets the chunk layout in the scene's map coordinates, usually the same grid as the 2D map's cells.</summary>
    MapGrid Grid { get; }

    /// <summary>Gets the default load radius in chunks, measured as the larger of the column and row distance.</summary>
    int DefaultLoadRadius { get; }

    /// <summary>Appends the cells that have content and touch an area.</summary>
    /// <param name="area">The map area, usually a square of the load radius around the camera.</param>
    /// <param name="results">The caller's reusable collection; existing items are kept.</param>
    /// <param name="cancellationToken">Cancels a long query.</param>
    /// <exception cref="OperationCanceledException">The query was canceled.</exception>
    void QueryChunks(MapRectangle area, ICollection<MapGridCell> results,
        CancellationToken cancellationToken = default);

    /// <summary>Builds or returns the content of one cell.</summary>
    /// <param name="cell">A cell reported by <see cref="QueryChunks" />.</param>
    /// <param name="cancellationToken">Cancels the build; no partial chunk is returned.</param>
    /// <returns>The chunk, or null when the cell has no content.</returns>
    /// <exception cref="OperationCanceledException">The build was canceled.</exception>
    ValueTask<WorldSceneChunk?> LoadChunkAsync(MapGridCell cell, CancellationToken cancellationToken = default);
}
