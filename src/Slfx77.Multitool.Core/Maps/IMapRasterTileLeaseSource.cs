// SPDX-License-Identifier: 0BSD

using System.Buffers;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Optionally transfers one owned tile buffer to a consumer that can retire it explicitly.</summary>
/// <remarks>
///     The inherited borrowed route remains valid and returns equivalent dimensions, bounds, alpha and pixels.
///     It cannot return a rental that is immediately released. This route uses the supplied request-scoped allocator;
///     implementations must not dispose or retain that allocator beyond the request, or substitute an unreported cache.
///     The producer owns each rental until a successfully constructed lease transfers it. On failure, cancellation or
///     null output, dispose every rental still owned locally. After returning a lease, neither source cancellation nor
///     source disposal may reclaim its memory: only its receiving consumer may release it. Published pixels must be fully
///     initialized and immutable; the producer must stop accessing them before transfer.
/// </remarks>
public interface IMapRasterTileLeaseSource : IMapRasterTileSource
{
    /// <summary>Builds one tile in borrowed allocator storage and transfers its successful lease to the caller.</summary>
    /// <param name="key">An existing tile of one of the source's levels.</param>
    /// <param name="buffers">The caller's request-scoped allocator, borrowed only until this operation returns.</param>
    /// <param name="cancellationToken">Cancels construction; no partial tile may be published.</param>
    /// <returns>The caller-owned lease, or null for a tile with no content.</returns>
    /// <exception cref="ArgumentNullException">The allocator is null.</exception>
    /// <exception cref="OperationCanceledException">Construction was canceled.</exception>
    /// <remarks>
    ///     The caller owns any returned lease even when cancellation wins concurrently with return, and must dispose it
    ///     when rejecting the tile. Disposing the allocator's request facade does not invalidate outstanding rentals.
    /// </remarks>
    ValueTask<MapRasterTileLease?> LoadTileLeaseAsync(MapTileKey key, MemoryPool<byte> buffers,
        CancellationToken cancellationToken = default);
}
