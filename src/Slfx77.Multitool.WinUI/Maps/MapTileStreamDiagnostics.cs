// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>A snapshot of the map's tile streaming counters, for the world viewer probe.</summary>
/// <remarks>
///     Counters run from the streamer's last reset: a new document, a cleared map, an unmount, a new device, a draw error
///     or new streaming options; a DPI change does not reset them. Current values (in flight, queued, cached, pinned, cap,
///     the timer, the last tick and the last frame) describe the moment of the snapshot; <see cref="InFlight" /> is not
///     zeroed by a reset, because the loads a reset cancels still hold their workers until they end. Stand-in draws count
///     the missing tiles drawn from another level, by that level's distance in density rank from the level being drawn:
///     index 0 is one level away. A stand-in from the pinned level is counted only under
///     <see cref="PinnedStandInDraws" />. Internal: the map control exposes it to the world viewer probe.
/// </remarks>
internal sealed record MapTileStreamDiagnostics
{
    /// <summary>Gets whether the map is presenting, so tiles stream.</summary>
    internal bool Active { get; init; }

    /// <summary>Gets the tile loads started.</summary>
    internal long Loads { get; init; }

    /// <summary>Gets the loads canceled because their tile left the margin, the generation changed or the map deactivated.</summary>
    internal long Cancels { get; init; }

    /// <summary>Gets the tiles that failed to load or upload; none is retried until its source's generation changes.</summary>
    internal long Failures { get; init; }

    /// <summary>Gets the message of the last failure, or null.</summary>
    internal string? LastFailure { get; init; }

    /// <summary>
    ///     Gets the loads still running across the streamer, canceled ones and those of retired layers included; a reset
    ///     does not zero it.
    /// </summary>
    internal int InFlight { get; init; }

    /// <summary>Gets the loaded tiles waiting for an upload tick.</summary>
    internal int Queued { get; init; }

    /// <summary>Gets the upload ticks run.</summary>
    internal long Ticks { get; init; }

    /// <summary>Gets the ticks that found nothing queued; the timer stops when the queue empties, so this stays zero.</summary>
    internal long EmptyTicks { get; init; }

    /// <summary>Gets the tiles the last tick uploaded.</summary>
    internal int LastTickUploads { get; init; }

    /// <summary>Gets the bytes the last tick uploaded.</summary>
    internal long LastTickBytes { get; init; }

    /// <summary>Gets the most tiles one tick uploaded.</summary>
    internal int LargestTickUploads { get; init; }

    /// <summary>Gets the most bytes one tick uploaded.</summary>
    internal long LargestTickBytes { get; init; }

    /// <summary>Gets the straight-alpha tiles premultiplied on the UI thread; workers convert them, so this stays zero.</summary>
    internal long UiThreadConversions { get; init; }

    /// <summary>Gets the straight-alpha tiles premultiplied on workers.</summary>
    internal long WorkerConversions { get; init; }

    /// <summary>Gets the cached tiles, empty ones included.</summary>
    internal int CachedTiles { get; init; }

    /// <summary>Gets the GPU bytes of the cached tiles, pins included.</summary>
    internal long CachedBytes { get; init; }

    /// <summary>Gets the GPU bytes of the pinned tiles.</summary>
    internal long PinnedBytes { get; init; }

    /// <summary>Gets the sum of the caps of the tiled layers drawn in the last frame; each such layer has a cap of its own.</summary>
    internal long CapBytes { get; init; }

    /// <summary>Gets the most a layer's cache bytes exceeded that layer's cap after an upload; zero when never.</summary>
    internal long LargestCapOvershootBytes { get; init; }

    /// <summary>Gets the visible tiles the last frame found missing.</summary>
    internal int LastFrameMissingTiles { get; init; }

    /// <summary>Gets the missing tiles drawn from a finer level, by distance; index 0 is the next finer level.</summary>
    internal IReadOnlyList<long> FinerStandInDraws { get; init; } = [];

    /// <summary>Gets the missing tiles drawn from a coarser level other than the pinned one, by distance.</summary>
    internal IReadOnlyList<long> CoarserStandInDraws { get; init; } = [];

    /// <summary>Gets the missing tiles drawn from the pinned level.</summary>
    internal long PinnedStandInDraws { get; init; }

    /// <summary>Gets whether the upload timer runs.</summary>
    internal bool TimerRunning { get; init; }

    /// <summary>Gets the generation 2 garbage collections since the reset.</summary>
    internal long Gen2Collections { get; init; }
}
