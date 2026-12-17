// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>The map's tile streaming limits: workers, margin, upload budget and cache bounds.</summary>
/// <remarks>
///     <see cref="Default" /> is the world viewer plan's S3.7a rule: max(1, processors - 2) workers, a one-tile margin, at
///     most 48 tiles or 24 MiB uploaded per 33 ms tick, and a cache cap from <see cref="MapTileCachePolicy" /> between 32
///     and 256 MiB for each visible tiled layer, every such layer having a cache and a cap of its own. Internal: the world
///     viewer probe reads and adjusts it through the map control.
/// </remarks>
internal sealed record MapTileStreamingOptions
{
    /// <summary>Gets the default limits.</summary>
    internal static MapTileStreamingOptions Default { get; } = new();

    /// <summary>Gets the most tile loads in flight at once; default max(1, processors - 2).</summary>
    internal int WorkerCount { get; init; } = Math.Max(1, Environment.ProcessorCount - 2);

    /// <summary>Gets this streamer's maximum idle array capacity, shared by sources and conversions; not an active-memory cap.</summary>
    internal long MaximumRetainedTileBufferBytes { get; init; } = 48L << 20;

    /// <summary>Gets this streamer's maximum idle array count; zero disables retention.</summary>
    internal int MaximumRetainedTileBuffers { get; init; } = 64;

    /// <summary>Gets the ring of tiles requested around the visible ones; default one tile.</summary>
    internal int MarginTiles { get; init; } = MapTileCachePolicy.MarginTiles;

    /// <summary>Gets the most tiles one upload tick takes; default 48.</summary>
    internal int UploadMaximumTiles { get; init; } = MapTileUploadBudget.DefaultMaximumTiles;

    /// <summary>Gets the most bytes one upload tick takes, unless its first tile alone is larger; default 24 MiB.</summary>
    internal long UploadMaximumBytes { get; init; } = MapTileUploadBudget.DefaultMaximumBytes;

    /// <summary>Gets the upload tick's interval; default 33 ms.</summary>
    internal TimeSpan UploadInterval { get; init; } = TimeSpan.FromMilliseconds(33);

    /// <summary>Gets the smallest cap of one tiled layer's cache; default 32 MiB.</summary>
    internal long MinimumCacheBytes { get; init; } = MapTileCachePolicy.MinimumCapBytes;

    /// <summary>Gets the largest cap of one tiled layer's cache; default 256 MiB.</summary>
    internal long MaximumCacheBytes { get; init; } = MapTileCachePolicy.MaximumCapBytes;

    /// <summary>Gets the most entries one layer's cache holds, tiles known to be empty included; default 16,384.</summary>
    internal int MaximumCachedTiles { get; init; } = 16_384;

    /// <summary>
    ///     Gets the most tiles one layer plans in a frame, visible and margin; a level needing more is replaced by a
    ///     coarser one, as when its bytes exceed the cap; default 4,096.
    /// </summary>
    internal int MaximumPlannedTiles { get; init; } = 4096;

    /// <summary>Rejects limits outside their ranges.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A limit is out of range.</exception>
    internal void Validate()
    {
        // Each check names the property through its caller-argument expression.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(WorkerCount);
        ArgumentOutOfRangeException.ThrowIfNegative(MarginTiles);
        ArgumentOutOfRangeException.ThrowIfNegative(MaximumRetainedTileBufferBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(MaximumRetainedTileBuffers);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(UploadMaximumTiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(UploadMaximumBytes);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(UploadInterval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MinimumCacheBytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumCacheBytes, MinimumCacheBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumCachedTiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumPlannedTiles);
    }
}
