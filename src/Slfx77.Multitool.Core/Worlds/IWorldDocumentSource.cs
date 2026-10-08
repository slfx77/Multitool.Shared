// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>A world catalog source that also loads the map and the scene of each of its entries.</summary>
/// <remarks>
///     The generation rules of <see cref="IWorldCatalogSource" /> apply: a host compares
///     <see cref="IWorldCatalogSource.CurrentGeneration" /> with the entry's generation before and after loading and
///     discards stale results. Implementations must observe cancellation, must not block the calling thread on I/O and
///     may be called again after a canceled load. A host loads the map first and the scene only when the 3D view is
///     first shown, and may cache either per entry.
/// </remarks>
public interface IWorldDocumentSource : IWorldCatalogSource
{
    /// <summary>Loads the two-dimensional map of an entry.</summary>
    /// <param name="entry">An entry of the current catalog.</param>
    /// <param name="cancellationToken">Cancels the load; no partial map is returned.</param>
    /// <returns>The map presentation, or null when the entry has no map.</returns>
    /// <exception cref="OperationCanceledException">The load was canceled.</exception>
    ValueTask<WorldMapPresentation?> LoadMapAsync(WorldEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Loads the three-dimensional scene of an entry.</summary>
    /// <param name="entry">An entry of the current catalog.</param>
    /// <param name="cancellationToken">Cancels the load; no partial scene is returned.</param>
    /// <returns>The scene presentation, or null when the entry has no scene.</returns>
    /// <exception cref="OperationCanceledException">The load was canceled.</exception>
    ValueTask<WorldScenePresentation?> LoadSceneAsync(WorldEntry entry,
        CancellationToken cancellationToken = default);
}
