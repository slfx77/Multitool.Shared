// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>An adapter that lists the worlds of one loaded source, stamped with the source generation.</summary>
/// <remarks>
///     A generation changes whenever the adapter's underlying source is replaced or reloaded. A catalog, and every
///     entry, document or chunk derived from it, is stale once its generation differs from
///     <see cref="CurrentGeneration" />; hosts compare generations before publishing results and discard stale ones.
///     Implementations must observe cancellation, must not block the calling thread on I/O, and may be called again
///     after a canceled load.
/// </remarks>
public interface IWorldCatalogSource
{
    /// <summary>Gets the generation of the source as currently loaded.</summary>
    long CurrentGeneration { get; }

    /// <summary>Builds the complete catalog of the current generation.</summary>
    /// <param name="cancellationToken">Cancels enumeration; no partial catalog is returned.</param>
    /// <returns>An immutable catalog whose <see cref="WorldCatalog.SourceGeneration" /> is the generation it describes.</returns>
    /// <exception cref="OperationCanceledException">The load was canceled.</exception>
    ValueTask<WorldCatalog> LoadCatalogAsync(CancellationToken cancellationToken = default);
}
