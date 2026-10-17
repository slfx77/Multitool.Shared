// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>How many queued tile arrivals one upload tick takes, decided from their byte counts alone.</summary>
/// <remarks>
///     A tick takes arrivals from the head of the queue while it has taken fewer than <see cref="MaximumTiles" /> and the
///     next one keeps its bytes within <see cref="MaximumBytes" />, but always takes at least one, so a tile larger than
///     the byte budget still uploads, alone, instead of stalling the queue. The defaults are Bethesda Multitool's World
///     tab's: 48 tiles or 24 MiB per tick. Counting tiles as well as bytes bounds a tick's native calls when tiles are
///     small; a byte-only budget would upload 60 quarter-MiB tiles at once. The timer that runs the ticks keeps running
///     only while arrivals remain queued. This file names no Win2D, XAML or map type, so the portable WinUI tests link it.
/// </remarks>
internal sealed class MapTileUploadBudget
{
    /// <summary>The default most tiles one tick uploads.</summary>
    internal const int DefaultMaximumTiles = 48;

    /// <summary>The default most bytes one tick uploads, unless its first tile alone is larger.</summary>
    internal const long DefaultMaximumBytes = 24L << 20;

    /// <summary>Retains validated limits.</summary>
    /// <param name="maximumTiles">The positive most tiles one tick uploads.</param>
    /// <param name="maximumBytes">The positive most bytes one tick uploads, unless its first tile alone is larger.</param>
    /// <exception cref="ArgumentOutOfRangeException">A limit is not positive.</exception>
    internal MapTileUploadBudget(int maximumTiles, long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumTiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        MaximumTiles = maximumTiles;
        MaximumBytes = maximumBytes;
    }

    /// <summary>Gets the World tab's budget: 48 tiles or 24 MiB per tick.</summary>
    internal static MapTileUploadBudget Default { get; } = new(DefaultMaximumTiles, DefaultMaximumBytes);

    /// <summary>Gets the most tiles one tick uploads.</summary>
    internal int MaximumTiles { get; }

    /// <summary>Gets the most bytes one tick uploads, unless its first tile alone is larger.</summary>
    internal long MaximumBytes { get; }

    /// <summary>Plans one tick over the queue as it stands.</summary>
    /// <param name="queuedBytes">The byte count of every queued arrival, head first; each non-negative.</param>
    /// <returns>How many arrivals to upload from the head, and whether the timer keeps running afterwards.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A byte count is negative.</exception>
    internal TickPlan Plan(IReadOnlyList<long> queuedBytes)
    {
        ArgumentNullException.ThrowIfNull(queuedBytes);
        var uploads = 0;
        long bytes = 0;
        while (uploads < queuedBytes.Count && uploads < MaximumTiles)
        {
            var next = queuedBytes[uploads];
            if (next < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(queuedBytes));
            }

            if (uploads > 0 && next > MaximumBytes - bytes)
            {
                break;
            }

            bytes += next;
            uploads++;
        }

        return new TickPlan(uploads, bytes, uploads < queuedBytes.Count);
    }

    /// <summary>One tick's plan.</summary>
    /// <param name="Uploads">How many arrivals to upload from the head of the queue.</param>
    /// <param name="Bytes">Their bytes.</param>
    /// <param name="TimerRuns">Whether arrivals remain queued afterwards, so the timer keeps running; otherwise it stops.</param>
    internal readonly record struct TickPlan(int Uploads, long Bytes, bool TimerRuns);
}
