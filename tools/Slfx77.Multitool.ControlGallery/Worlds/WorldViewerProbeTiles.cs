// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Diagnostics;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;
using Windows.Graphics.DirectX;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Maps;
using Slfx77.Multitool.WinUI.Worlds;
using MapLayer = Slfx77.Multitool.Core.Maps.MapLayer;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>
///     The world viewer probe's tile streaming check (world-viewer plan S3.7a): a streamed synthetic tile source drawn
///     through the map control, the streamer's diagnostics read after each scripted step.
/// </summary>
/// <remarks>
///     <para>
///         The source covers the probe's 8,192-unit world with six levels: 512-pixel tiles at 1, 0.5, 0.25, 0.125 and
///         0.0625 pixels a unit (16, 8, 4, 2 and 1 across; the last is the pinned level, one 1 MiB tile) and one
///         256-pixel tile at 0.03125. It selects the coarsest covering level. Every tile is a deterministic pattern (a
///         hue per level, a 64-pixel checker, a dark border so tile edges show), takes 5 ms to build on the worker that
///         asks for it, and is returned <see cref="MapRasterAlpha.Straight" /> for every 5th tile of a level (by its
///         row-major index), else <see cref="MapRasterAlpha.Premultiplied" />; all are opaque, so both declarations mean
///         the same pixels. A tile faults when its level times 1,000 plus its index is 16 modulo 17, every 17th tile,
///         except on the finest level, whose tiles the zoom-out step must find all cached: tiles 2, 19, 36 and 53 of the
///         0.5 level and tile 5 of the 0.25 level fault, never the pinned tile. The source reports
///         <see cref="MapTileSourceState.Building" /> until the probe makes it ready, and its loads wait until it is not
///         building; it raises <see cref="IMapTileSourceStatus.StatusChanged" /> on a worker thread, as the contract
///         allows.
///     </para>
///     <para>
///         Steps and checks: the status line starts with "Streamed tiles: building" while nothing is cached; reporting a
///         failure shows its reason; ready clears the prefix and the pinned tile (1 MiB) loads. The streamer is then
///         reset through its options, the view settles at 0.52 device pixels a unit (the finest level, about 1.9x
///         shrunk, every visible tile cached), and a scripted zoom-out to 0.48 selects the 0.5 level at about 1x: the
///         missing tiles of the first frames must be drawn from the finer level (stand-in draws at distance one), never
///         from the pin. Settled there, the faulted tile is counted and the control is not in its error state. A 10 s
///         scripted pan at 0.75 device pixels a unit follows, counting generation 2 collections (pooling moves up from
///         S3.7b at more than one a second). Then, over the whole entry (the reset zeroes the counters, so those read
///         just before it are added back: the larger peak of the two sides, the sum of the counts): no tick uploaded more
///         than 48 tiles or 24 MiB, no cache exceeded its cap, straight tiles were converted on workers and none on the
///         UI thread, no tick found the queue empty and the timer is stopped when idle. Finally the map is deactivated:
///         once the canceled loads have settled (none in flight, the queue empty, the timer stopped) the GPU tile bytes
///         equal the pinned bytes and stay so; reactivated, the map streams again. Loads in flight are counted across the
///         streamer and a reset does not zero them, so every wait for none in flight also waits for the canceled loads
///         of a reset to end.
///     </para>
/// </remarks>
internal static class WorldViewerProbeTiles
{
    /// <summary>The tile streaming entry's identity.</summary>
    internal const string EntryId = "tiles";

    /// <summary>The tiled layer's identity.</summary>
    internal const string LayerId = "tiles";

    /// <summary>The tiled layer's label, which the status line shows.</summary>
    internal const string LayerLabel = "Streamed tiles";

    /// <summary>The finest level, the zoom-out step's finer level, on which no tile faults.</summary>
    private const int FinestLevel = 0;

    /// <summary>The pinned level's one tile, 512 x 512 RGBA.</summary>
    private const long PinnedBytes = 512 * 512 * 4;

    /// <summary>The most tiles one upload tick may take.</summary>
    private const int TickTiles = 48;

    /// <summary>The most bytes one upload tick may take, unless its one tile is larger.</summary>
    private const long TickBytes = 24L << 20;

    /// <summary>The device pixels a unit the zoom-out step starts at: the finest level about 1.9x shrunk.</summary>
    private const double BeforeStep = .52;

    /// <summary>The device pixels a unit the zoom-out step ends at: the 0.5 level about 1x.</summary>
    private const double AfterStep = .48;

    /// <summary>The device pixels a unit of the scripted pan: the finest level about 1.3x shrunk.</summary>
    private const double PanDensity = .75;

    /// <summary>The pan circle's radius in units.</summary>
    private const double PanRadius = 1500;

    /// <summary>The most generation 2 collections a second before tile buffer pooling moves up from S3.7b.</summary>
    private const double Gen2PerSecondBound = 1;

    /// <summary>The map center every step looks at.</summary>
    private static readonly MapPoint Center =
        new(WorldViewerProbeSource.WorldSize / 2, WorldViewerProbeSource.WorldSize / 2);

    /// <summary>How long the frames after the zoom-out step are watched.</summary>
    private static readonly TimeSpan StepWatch = TimeSpan.FromMilliseconds(300);

    /// <summary>How long a deactivated map is watched for late arrivals.</summary>
    private static readonly TimeSpan InactiveWatch = TimeSpan.FromMilliseconds(500);

    /// <summary>How long the scripted pan runs.</summary>
    private static readonly TimeSpan PanDuration = TimeSpan.FromSeconds(10);

    /// <summary>How long one circle of the pan takes.</summary>
    private static readonly TimeSpan PanPeriod = TimeSpan.FromSeconds(5);

    /// <summary>Builds the tile streaming entry's one layer, around a new source that reports building.</summary>
    /// <returns>The layers.</returns>
    internal static MapLayer[] Layers()
    {
        return [new MapLayer(LayerId, LayerLabel, [], []) { TileSource = new Source() }];
    }

    /// <summary>Opens the tile streaming entry and runs every step and check.</summary>
    /// <param name="host">The probe's world viewer host.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The stage.</returns>
    internal static async Task CheckAsync(WorldViewerHost host, WorldViewerProbeTrace trace)
    {
        var opened = await host.SelectEntryAsync(EntryId);
        var map = host.Map;
        var laidOut = await WorldViewerProbeWindow.WaitUntilAsync(() => map.ViewState is not null);
        var source = map.Document?.Layers.FirstOrDefault(static layer =>
            string.Equals(layer.Id, LayerId, StringComparison.Ordinal))?.TileSource as Source;
        var status = WorldViewerProbeWindow.Find<TextBlock>(host, "Map.Coordinates");
        if (!opened || !laidOut || source is null || status is null)
        {
            trace.Check("tiles-entry-opens", false,
                Invariant($"opened={opened}; laidOut={laidOut}; source={source is not null}; status={status is not null}"));
            return;
        }

        trace.Check("tiles-entry-opens", true, Invariant($"{source.Levels.Count} levels"));
        await CheckStatusAsync(map, source, status, trace);
        var beforeRestart = await CheckZoomOutAsync(map, trace);
        await CheckPanAsync(map, trace);
        CheckCounters(beforeRestart, map.TileDiagnostics, trace);
        await CheckDeactivationAsync(map, trace);
        await CheckAggregateAsync(map, trace);
        await CheckOwnedSourceParityAsync(trace);
        CheckUploadPoisonReuse(trace);
        await CheckOwnedRetirementAsync(trace);
    }

    /// <summary>The status line: building while nothing is cached, a failure's reason, then cleared when ready.</summary>
    /// <param name="map">The map.</param>
    /// <param name="source">The entry's source.</param>
    /// <param name="status">The map's status line.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The step.</returns>
    private static async Task CheckStatusAsync(MapPreviewControl map, Source source, TextBlock status,
        WorldViewerProbeTrace trace)
    {
        var building = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            status.Text.StartsWith(LayerLabel + ": building", StringComparison.Ordinal));
        var cached = map.TileDiagnostics.CachedTiles;
        trace.Check("tiles-status-shows-building", building && cached == 0,
            Invariant($"status={status.Text}; cached={cached}"));

        const string reason = "Synthetic build failure.";
        source.SetState(MapTileSourceState.Failed, reason);
        var failed = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            status.Text.StartsWith(LayerLabel + ": failed: " + reason, StringComparison.Ordinal));
        trace.Check("tiles-status-shows-failure-reason", failed, Invariant($"status={status.Text}"));

        source.SetState(MapTileSourceState.Ready, null);
        var ready = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            !status.Text.StartsWith(LayerLabel, StringComparison.Ordinal) &&
            map.TileDiagnostics.PinnedBytes == PinnedBytes);
        var diagnostics = map.TileDiagnostics;
        trace.Check("tiles-status-clears-and-pin-loads-when-ready", ready,
            Invariant($"status={status.Text}; pinned={diagnostics.PinnedBytes}; cached={diagnostics.CachedTiles}; loads={source.Loads}"));
    }

    /// <summary>
    ///     The scripted zoom-out: from the finest level settled at about 1.9x shrink to the 0.5 level at about 1x, whose
    ///     missing tiles must stand in from the finer level, not the pin; then the faulted tile, counted, without an error.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The counters read just before the step restarted the streamer, which zeroes them.</returns>
    private static async Task<MapTileStreamDiagnostics> CheckZoomOutAsync(MapPreviewControl map,
        WorldViewerProbeTrace trace)
    {
        var devicePixelsPerDip = map.XamlRoot?.RasterizationScale ?? 1;
        // Restarting the streamer through its options forgets every tile the fit view loaded, so the step's coarser
        // level has never been requested. The restart zeroes the counters, so the stage so far is read first and
        // CheckCounters adds it back; it does not zero the loads in flight, so the idle wait below also waits for the
        // loads it canceled to end.
        var beforeRestart = map.TileDiagnostics;
        map.TileStreaming = map.TileStreaming with { };
        map.TrySetView(Center, BeforeStep / devicePixelsPerDip);
        var settled = await WaitIdleAsync(map, true);
        var before = map.TileDiagnostics;
        map.TrySetView(Center, AfterStep / devicePixelsPerDip);
        await Task.Delay(StepWatch);
        var after = map.TileDiagnostics;
        var finer = At(after.FinerStandInDraws, 0) - At(before.FinerStandInDraws, 0);
        var pinned = after.PinnedStandInDraws - before.PinnedStandInDraws;
        var coarser = after.CoarserStandInDraws.Sum() - before.CoarserStandInDraws.Sum();
        trace.Check("tiles-zoom-out-stands-in-from-the-finer-level", settled && finer > 0 && pinned == 0,
            Invariant(
                $"settled={settled}; before: cached={before.CachedTiles} missing={before.LastFrameMissingTiles}; after {StepWatch.TotalMilliseconds:0} ms: finer-by-one={finer}; coarser={coarser}; pinned={pinned}; scale={devicePixelsPerDip:0.###} device pixels a DIP"));

        var stepSettled = await WaitIdleAsync(map, false);
        var faulted = map.TileDiagnostics;
        var canvas = WorldViewerProbeWindow.Find<FrameworkElement>(map, "Map.Viewport");
        trace.Check("tiles-faults-counted-without-error",
            stepSettled && faulted.Failures > 0 && canvas is { Visibility: Visibility.Visible } &&
            faulted.LastFailure == Source.FaultMessage,
            Invariant(
                $"settled={stepSettled}; failures={faulted.Failures}; last={faulted.LastFailure}; missing={faulted.LastFrameMissingTiles}; canvas={canvas?.Visibility}"));
        return beforeRestart;
    }

    /// <summary>A 10 s scripted pan at the finest level, counting generation 2 collections.</summary>
    /// <param name="map">The map.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The step.</returns>
    private static async Task CheckPanAsync(MapPreviewControl map, WorldViewerProbeTrace trace)
    {
        var devicePixelsPerDip = map.XamlRoot?.RasterizationScale ?? 1;
        var scale = PanDensity / devicePixelsPerDip;
        map.TrySetView(Center, scale);
        var before = map.TileDiagnostics;
        var started = Stopwatch.GetTimestamp();
        var frames = await PanAsync(map, scale);
        var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        var after = map.TileDiagnostics;
        var collections = after.Gen2Collections - before.Gen2Collections;
        var rate = collections / seconds;
        trace.Check("tiles-gen2-collections-during-pan",
            frames > 0 && after.FrameId > before.FrameId && after.Loads > before.Loads && rate <= Gen2PerSecondBound,
            Invariant(
                $"gen2={collections} in {seconds:0.0} s ({rate:0.00} a second; above {Gen2PerSecondBound:0} a second, pooled tile buffers move up from S3.7b); frames={frames}; native-frame={before.FrameId}->{after.FrameId}; loads={after.Loads - before.Loads}; cancels={after.Cancels - before.Cancels}; uploads in the last tick={after.LastTickUploads}"));
        trace.Check("tiles-owned-pool-reuses-during-same-pan",
            after.PoolSourceRents > before.PoolSourceRents && after.PoolReuses > before.PoolReuses &&
            after.PoolIdleBytes <= map.TileStreaming.MaximumRetainedTileBufferBytes &&
            after.PoolIdleArrays <= map.TileStreaming.MaximumRetainedTileBuffers && after.FailedOwnerReleases == 0,
            Invariant($"source-rents={after.PoolSourceRents - before.PoolSourceRents}; scratch-rents={after.PoolScratchRents - before.PoolScratchRents}; new-arrays={after.PoolAllocatedArrays - before.PoolAllocatedArrays}; allocated-bytes={after.PoolAllocatedBytes - before.PoolAllocatedBytes}; reuses={after.PoolReuses - before.PoolReuses}; live-capacity={after.PoolLiveBytes}; idle-capacity={after.PoolIdleBytes}; idle-arrays={after.PoolIdleArrays}; R={after.InFlight}; W={after.ActualWorkers}; failed-release={after.FailedOwnerReleases}"));
    }

    /// <summary>
    ///     The counters over the whole stage, both sides of the zoom-out step's streamer restart: tick budgets, the cap,
    ///     worker conversions and the timer. Peaks take the larger side, counts the sum of both; the cache's bytes against
    ///     its cap is a check of the current state.
    /// </summary>
    /// <param name="beforeRestart">The counters read just before the restart, which zeroed them.</param>
    /// <param name="current">The counters now, gathered since the restart.</param>
    /// <param name="trace">The receipt.</param>
    private static void CheckCounters(MapTileStreamDiagnostics beforeRestart, MapTileStreamDiagnostics current,
        WorldViewerProbeTrace trace)
    {
        var tickUploads = Math.Max(beforeRestart.LargestTickUploads, current.LargestTickUploads);
        var tickBytes = Math.Max(beforeRestart.LargestTickBytes, current.LargestTickBytes);
        var overshoot = Math.Max(beforeRestart.LargestCapOvershootBytes, current.LargestCapOvershootBytes);
        var uiConversions = beforeRestart.UiThreadConversions + current.UiThreadConversions;
        var workerConversions = beforeRestart.WorkerConversions + current.WorkerConversions;
        var emptyTicks = beforeRestart.EmptyTicks + current.EmptyTicks;
        var ticks = beforeRestart.Ticks + current.Ticks;
        trace.Check("tiles-upload-ticks-within-budget",
            tickUploads <= TickTiles && (tickBytes <= TickBytes || tickUploads == 1),
            Invariant(
                $"largest tick: {tickUploads} tiles, {tickBytes} bytes (before the restart {beforeRestart.LargestTickUploads} tiles, {beforeRestart.LargestTickBytes} bytes; since {current.LargestTickUploads} tiles, {current.LargestTickBytes} bytes); ticks={ticks}"));
        trace.Check("tiles-cache-within-cap", overshoot == 0 && current.CachedBytes <= current.CapBytes,
            Invariant(
                $"cached={current.CachedBytes} of cap {current.CapBytes}; largest overshoot={overshoot} (before the restart {beforeRestart.LargestCapOvershootBytes}; since {current.LargestCapOvershootBytes}); pinned={current.PinnedBytes}"));
        trace.Check("tiles-straight-tiles-converted-on-workers", uiConversions == 0 && workerConversions > 0,
            Invariant(
                $"worker={workerConversions}; UI thread={uiConversions} (before the restart: worker={beforeRestart.WorkerConversions}; UI thread={beforeRestart.UiThreadConversions})"));
        trace.Check("tiles-timer-runs-only-while-queued",
            emptyTicks == 0 && current.TimerRunning == (current.Queued > 0),
            Invariant(
                $"empty ticks={emptyTicks} of {ticks} (before the restart {beforeRestart.EmptyTicks} of {beforeRestart.Ticks}); running={current.TimerRunning}"));
    }

    /// <summary>
    ///     Deactivation keeps only the pins once the canceled loads settle, nothing arrives while inactive, and
    ///     reactivation streams again.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="trace">The receipt.</param>
    /// <returns>The step.</returns>
    private static async Task CheckDeactivationAsync(MapPreviewControl map, WorldViewerProbeTrace trace)
    {
        var busy = map.TileDiagnostics;
        map.SetPresentationActive(false);
        var settled = await WorldViewerProbeWindow.WaitUntilAsync(() => map.TileDiagnostics is
            { InFlight: 0, Queued: 0, TimerRunning: false });
        var inactive = map.TileDiagnostics;
        trace.Check("tiles-owned-deactivation-releases-pool-owners", settled && inactive.ActualWorkers == 0 &&
            inactive.PendingCompletions == 0 && inactive.PoolLiveBytes == 0 && inactive.PoolIdleBytes == 0 &&
            inactive.FailedOwnerReleases == 0 && inactive.CancellationFailures == 0,
            Invariant($"R={inactive.InFlight}; W={inactive.ActualWorkers}; mailbox={inactive.PendingCompletions}; live-capacity={inactive.PoolLiveBytes}; idle-capacity={inactive.PoolIdleBytes}; failed-release={inactive.FailedOwnerReleases}; cancellation-failures={inactive.CancellationFailures}"));
        trace.Check("tiles-deactivation-keeps-only-the-pins",
            settled && !inactive.Active && inactive.CachedBytes == inactive.PinnedBytes &&
            inactive.PinnedBytes == PinnedBytes,
            Invariant(
                $"settled={settled}; before: cached={busy.CachedBytes} in flight={busy.InFlight}; after: cached={inactive.CachedBytes} pinned={inactive.PinnedBytes} tiles={inactive.CachedTiles}"));
        await Task.Delay(InactiveWatch);
        var later = map.TileDiagnostics;
        trace.Check("tiles-nothing-arrives-while-inactive",
            later.CachedBytes == later.PinnedBytes && later.Queued == 0 && !later.TimerRunning &&
            later.Loads == inactive.Loads,
            Invariant($"cached={later.CachedBytes}; queued={later.Queued}; loads={later.Loads - inactive.Loads}"));

        map.SetPresentationActive(true);
        map.TrySetView(Center, map.ViewState?.Scale ?? 1);
        var streaming = await WorldViewerProbeWindow.WaitUntilAsync(() =>
            map.TileDiagnostics.CachedBytes > map.TileDiagnostics.PinnedBytes);
        trace.Check("tiles-reactivation-streams-again", streaming && map.TileDiagnostics.Active,
            Invariant($"cached={map.TileDiagnostics.CachedBytes}; loads={map.TileDiagnostics.Loads}"));
    }

    /// <summary>Waits until no load runs, nothing is queued and, optionally, the last frame missed no visible tile.</summary>
    /// <param name="map">The map.</param>
    /// <param name="complete">Whether every visible tile must be cached as well.</param>
    /// <returns>Whether the streamer settled in time.</returns>
    private static Task<bool> WaitIdleAsync(MapPreviewControl map, bool complete)
    {
        return WorldViewerProbeWindow.WaitUntilAsync(() => map.TileDiagnostics is { InFlight: 0, Queued: 0, TimerRunning: false } idle &&
                                                           idle.PinnedBytes == PinnedBytes &&
                                                           (!complete || idle.LastFrameMissingTiles == 0));
    }

    /// <summary>Pans the view around the center once every 5 s for 10 s, one step per composition frame.</summary>
    /// <param name="map">The map.</param>
    /// <param name="scale">The view scale kept throughout.</param>
    /// <returns>The frames seen.</returns>
    private static async Task<int> PanAsync(MapPreviewControl map, double scale)
    {
        var frames = 0;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = Stopwatch.GetTimestamp();
        EventHandler<object> onRendering = (_, _) =>
        {
            if (completion.Task.IsCompleted)
            {
                return;
            }

            frames++;
            var elapsed = Stopwatch.GetElapsedTime(started);
            if (elapsed >= PanDuration)
            {
                completion.TrySetResult();
                return;
            }

            var angle = 2 * Math.PI * elapsed.TotalSeconds / PanPeriod.TotalSeconds;
            map.TrySetView(new MapPoint(Center.X + PanRadius * Math.Cos(angle), Center.Y + PanRadius * Math.Sin(angle)),
                scale);
        };
        CompositionTarget.Rendering += onRendering;
        try
        {
            await Task.WhenAny(completion.Task, Task.Delay(PanDuration + PanDuration));
        }
        finally
        {
            CompositionTarget.Rendering -= onRendering;
        }

        return frames;
    }

    /// <summary>Checks the existing per-source policy with exact, deliberately unequal native allocations.</summary>
    /// <param name="map">The real map control.</param>
    /// <param name="trace">The probe receipt.</param>
    /// <returns>The aggregate residency stage.</returns>
    private static async Task CheckAggregateAsync(MapPreviewControl map, WorldViewerProbeTrace trace)
    {
        var original = map.Document;
        if (original is null)
        {
            trace.Check("tiles-multi-source-opens", false, "The preceding tile document is absent.");
            return;
        }

        const long cap = 5L << 20;
        const long aBytes = 4L * 512 * 512 * 4 + 256 * 256 * 4;
        const long bBytes = 4L * 256 * 256 * 4 + 128 * 128 * 4;
        const long cBytes = 4L * 128 * 128 * 4 + 64 * 64 * 4;
        const long aPin = 256 * 256 * 4;
        const long bPin = 128 * 128 * 4;
        const long cPin = 64 * 64 * 4;
        const long pins = aPin + bPin + cPin;
        var a = new AggregateSource(512, 0);
        var b = new AggregateSource(256, 1);
        var c = new AggregateSource(128, 2);
        var options = map.TileStreaming;
        var bounds = new MapRectangle(0, 0, WorldViewerProbeSource.WorldSize, WorldViewerProbeSource.WorldSize);
        try
        {
            // Probe-only limits. Production defaults and the per-source contract are unchanged.
            map.TileStreaming = options with { MinimumCacheBytes = cap, MaximumCacheBytes = cap };
            var sourceRentsBefore = map.TileDiagnostics.PoolSourceRents;
            map.SetDocument(new MapDocument(original.Domain, original.Coordinates, bounds,
            [
                new MapLayer("aggregate-a", "Aggregate A", [], []) { TileSource = a },
                new MapLayer("aggregate-b", "Aggregate B", [], []) { TileSource = b },
                new MapLayer("aggregate-c", "Aggregate C", [], []) { TileSource = c },
                new MapLayer("aggregate-a-alias", "Aggregate A alias", [], [], false) { TileSource = a }
            ]));
            map.FrameArea(bounds);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-opens", aBytes + bBytes + cBytes,
                    pins, 15, cap * 3, a, b, c)) return;

            // C was actually loaded before it is hidden, so its retained pin must be charged.
            map.SetLayerVisibility("aggregate-c", false);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-hidden-pin-counted",
                    aBytes + bBytes + cPin, pins, 11, cap * 2, a, b, c)) return;
            var two = map.TileDiagnostics;
            trace.Check("tiles-owned-multi-source-shares-idle-cap", two.PoolSourceRents - sourceRentsBefore == 15 &&
                two.PoolIdleBytes <= options.MaximumRetainedTileBufferBytes && two.PoolIdleArrays <= options.MaximumRetainedTileBuffers &&
                two.PoolLiveBytes == 0 && two.FailedOwnerReleases == 0,
                Invariant($"source-rents={two.PoolSourceRents - sourceRentsBefore}; idle-capacity={two.PoolIdleBytes}; idle-arrays={two.PoolIdleArrays}; live-capacity={two.PoolLiveBytes}; failed-release={two.FailedOwnerReleases}"));
            trace.Check("tiles-multi-source-exceeds-one-cap-without-overshoot",
                two.CachedBytes > cap && two.CachedBytes <= cap * 2 + cPin &&
                two.LargestCapOvershootBytes == 0 && a.Loads == 5 && b.Loads == 5 && c.Loads == 5,
                Invariant($"cached={two.CachedBytes}; one-source-cap={cap}; visible-caps={two.CapBytes}; hidden-pin={cPin}; source-loads={a.Loads},{b.Loads},{c.Loads}; per-source-overshoot={two.LargestCapOvershootBytes}"));
            await CheckAggregatePixelsAsync(map, trace, "tiles-multi-source-both-draw", false);

            var aLoads = a.Loads;
            var bLoads = b.Loads;
            var cLoads = c.Loads;
            map.SetLayerVisibility("aggregate-a-alias", true);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-shared-instance-counted-once",
                    aBytes + bBytes + cPin, pins, 11, cap * 2, a, b, c)) return;
            map.SetLayerVisibility("aggregate-a", false);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-visible-alias-keeps-cache",
                    aBytes + bBytes + cPin, pins, 11, cap * 2, a, b, c)) return;
            trace.Check("tiles-multi-source-alias-never-reloads",
                a.Loads == aLoads && b.Loads == bLoads && c.Loads == cLoads,
                Invariant($"source-loads before={aLoads},{bLoads},{cLoads}; after={a.Loads},{b.Loads},{c.Loads}"));

            map.SetLayerVisibility("aggregate-a-alias", false);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-last-alias-hidden-keeps-pin",
                    aPin + bBytes + cPin, pins, 7, cap, a, b, c)) return;
            map.SetLayerVisibility("aggregate-a", true);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-unhide-restores-only-missing-tiles",
                    aBytes + bBytes + cPin, pins, 11, cap * 2, a, b, c)) return;
            trace.Check("tiles-multi-source-unhide-preserves-other-sources",
                a.Loads == aLoads + 4 && b.Loads == bLoads && c.Loads == cLoads,
                Invariant($"source-loads before={aLoads},{bLoads},{cLoads}; after={a.Loads},{b.Loads},{c.Loads}; expected A reloads=4"));
            await CheckAggregatePixelsAsync(map, trace, "tiles-multi-source-both-draw-after-unhide", false);

            map.SetLayerVisibility("aggregate-c", true);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-third-source-restored",
                    aBytes + bBytes + cBytes, pins, 15, cap * 3, a, b, c)) return;
            await CheckAggregatePixelsAsync(map, trace, "tiles-multi-source-three-draw", true);

            map.SetPresentationActive(false);
            var inactive = await WaitAggregateAsync(() => map.TileDiagnostics is
                { Active: false, InFlight: 0, Queued: 0, TimerRunning: false } state &&
                state.CachedBytes == pins && state.PinnedBytes == pins && state.CachedTiles == 3);
            var stopped = map.TileDiagnostics;
            trace.Check("tiles-multi-source-deactivation-keeps-exact-pins", inactive,
                Invariant($"cached={stopped.CachedBytes}; pinned={stopped.PinnedBytes}; expected={pins}; tiles={stopped.CachedTiles}; active={stopped.Active}; in-flight={stopped.InFlight}; queued={stopped.Queued}; timer={stopped.TimerRunning}"));
            if (!inactive) return;
            await Task.Delay(InactiveWatch);
            var later = map.TileDiagnostics;
            trace.Check("tiles-multi-source-stays-idle-while-inactive",
                later.CachedBytes == pins && later.PinnedBytes == pins && later.CachedTiles == 3 &&
                later.InFlight == 0 && later.Queued == 0 && !later.TimerRunning && later.Loads == stopped.Loads,
                Invariant($"cached={later.CachedBytes}; loads-before={stopped.Loads}; loads-after={later.Loads}; timer={later.TimerRunning}"));
            map.SetPresentationActive(true);
            map.FrameArea(bounds);
            if (!await CheckAggregateStateAsync(map, trace, "tiles-multi-source-reactivation-restores-all",
                    aBytes + bBytes + cBytes, pins, 15, cap * 3, a, b, c)) return;
            await CheckAggregatePixelsAsync(map, trace, "tiles-multi-source-three-draw-after-reactivation", true);

            map.Clear();
            var cleared = await WaitAggregateAsync(() => map.TileDiagnostics is
                { InFlight: 0, Queued: 0, TimerRunning: false, CachedBytes: 0, PinnedBytes: 0, CachedTiles: 0 });
            trace.Check("tiles-multi-source-clear-releases-all-accounted-tiles", cleared,
                Invariant($"cached={map.TileDiagnostics.CachedBytes}; pinned={map.TileDiagnostics.PinnedBytes}; tiles={map.TileDiagnostics.CachedTiles}; in-flight={map.TileDiagnostics.InFlight}"));
        }
        finally
        {
            map.SetPresentationActive(true);
            map.TileStreaming = options;
            map.SetDocument(original);
        }
    }

    /// <summary>Checks hand-computed bytes and distinct-source caps after the native streamer becomes idle.</summary>
    /// <param name="map">The map control.</param>
    /// <param name="trace">The receipt.</param>
    /// <param name="name">The unique check name.</param>
    /// <param name="bytes">The expected accounted resident bytes, including hidden pins.</param>
    /// <param name="pins">The expected pinned bytes.</param>
    /// <param name="tiles">The expected distinct cached tiles.</param>
    /// <param name="caps">The expected sum of visible distinct-source caps.</param>
    /// <param name="a">The first source.</param>
    /// <param name="b">The second source.</param>
    /// <param name="c">The third source.</param>
    /// <returns>Whether a later frame satisfies the complete state check.</returns>
    private static async Task<bool> CheckAggregateStateAsync(MapPreviewControl map, WorldViewerProbeTrace trace,
        string name, long bytes, long pins, int tiles, long caps, AggregateSource a, AggregateSource b, AggregateSource c)
    {
        var previousFrame = map.TileDiagnostics.FrameId;
        var settled = await WaitAggregateAsync(() => map.TileDiagnostics is
            { Active: true, InFlight: 0, Queued: 0, TimerRunning: false, LastFrameMissingTiles: 0 } state &&
            state.FrameId > previousFrame &&
            state.CachedBytes == bytes && state.PinnedBytes == pins && state.CachedTiles == tiles &&
            state.CapBytes == caps);
        var current = map.TileDiagnostics;
        trace.Check(name, settled && current.Failures == 0 && current.LargestCapOvershootBytes == 0,
            Invariant($"settled={settled}; frame={previousFrame}->{current.FrameId}; cached={current.CachedBytes}/{bytes}; pinned={current.PinnedBytes}/{pins}; tiles={current.CachedTiles}/{tiles}; caps={current.CapBytes}/{caps}; missing={current.LastFrameMissingTiles}; in-flight={current.InFlight}; queued={current.Queued}; timer={current.TimerRunning}; failures={current.Failures}; per-source-overshoot={current.LargestCapOvershootBytes}; source-loads={a.Loads},{b.Loads},{c.Loads}"));
        return settled && current.Failures == 0 && current.LargestCapOvershootBytes == 0;
    }

    /// <summary>Reads source-specific solid colors from the actual map canvas, away from tile edges.</summary>
    /// <param name="map">The map control.</param>
    /// <param name="trace">The receipt.</param>
    /// <param name="name">The unique check name.</param>
    /// <param name="third">Whether the third source's blue strip is visible.</param>
    /// <returns>The capture check.</returns>
    private static async Task CheckAggregatePixelsAsync(MapPreviewControl map, WorldViewerProbeTrace trace,
        string name, bool third)
    {
        var canvas = WorldViewerProbeWindow.Find<FrameworkElement>(map, "Map.Viewport");
        var view = map.ViewState;
        if (canvas is null || view is null || canvas.ActualWidth <= 0 || canvas.ActualHeight <= 0)
        {
            trace.Check(name, false, "The native map canvas is unavailable.");
            return;
        }

        await Task.Delay(250);
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(canvas);
        var pixels = (await bitmap.GetPixelsAsync()).ToArray();
        var samples = new List<string>();
        var matched = bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0;
        for (var index = 0; index < (third ? 3 : 2); index++)
        {
            var point = index switch
            {
                0 => new MapPoint(2048, 2048),
                1 => new MapPoint(6144, 2048),
                _ => new MapPoint(4096, 7168)
            };
            var screen = view.ToScreen(point);
            var x = (int)Math.Floor(screen.X * bitmap.PixelWidth / canvas.ActualWidth);
            var y = (int)Math.Floor(screen.Y * bitmap.PixelHeight / canvas.ActualHeight);
            if (x < 0 || x >= bitmap.PixelWidth || y < 0 || y >= bitmap.PixelHeight)
            {
                matched = false;
                samples.Add(Invariant($"source={index}: outside capture at {x},{y}"));
                continue;
            }

            var offset = (y * bitmap.PixelWidth + x) * 4;
            // RenderTargetBitmap gives premultiplied BGRA; each selected source pixel is opaque.
            var red = pixels[offset + 2];
            var green = pixels[offset + 1];
            var blue = pixels[offset];
            var alpha = pixels[offset + 3];
            matched &= Math.Abs(red - (index == 0 ? 240 : 20)) <= 2 &&
                       Math.Abs(green - (index == 1 ? 240 : 20)) <= 2 &&
                       Math.Abs(blue - (index == 2 ? 240 : 20)) <= 2 && alpha == 255;
            samples.Add(Invariant($"source={index}: pixel={x},{y}; RGBA={red},{green},{blue},{alpha}"));
        }

        trace.Check(name, matched, Invariant($"capture={bitmap.PixelWidth}x{bitmap.PixelHeight}; {string.Join("; ", samples)}"));
    }

    /// <summary>Bounds one new aggregate check to ten seconds; timeout is failure, never a pass.</summary>
    /// <param name="condition">The complete state condition.</param>
    /// <returns>Whether the condition became true within the deadline.</returns>
    private static async Task<bool> WaitAggregateAsync(Func<bool> condition)
    {
        var started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10))
        {
            if (condition()) return true;
            await Task.Delay(20);
        }

        return condition();
    }

    /// <summary>Four fine tiles and one smaller pin; all source instances deliberately use the same tile keys.</summary>
    private sealed class AggregateSource : IMapRasterTileLeaseSource
    {
        private readonly MapTileLevel[] _levels;
        private readonly int _channel;
        private int _loads;

        /// <summary>Creates a source with four fine tiles and one smaller pin.</summary>
        /// <param name="finePixels">The fine tile edge in pixels.</param>
        /// <param name="channel">The source's opaque color and coverage identity, zero through two.</param>
        internal AggregateSource(int finePixels, int channel)
        {
            _channel = channel;
            _levels =
            [
                new MapTileLevel(default, 4096, 4096, finePixels, finePixels, 0, 0, 2, 2),
                new MapTileLevel(default, 8192, 8192, finePixels / 2, finePixels / 2, 0, 0, 1, 1)
            ];
        }

        /// <summary>Gets successfully built tiles, used to detect duplicate loads.</summary>
        internal int Loads => Volatile.Read(ref _loads);
        /// <summary>Gets the fixed generation; generation changes are outside this fixture.</summary>
        public long Generation => 1;
        /// <summary>Gets the four-tile fine level and the single-tile pin level.</summary>
        public IReadOnlyList<MapTileLevel> Levels => _levels;

        /// <summary>Selects the four-tile level intentionally; the pin remains independently required.</summary>
        /// <param name="pixelsPerMapUnit">The requested density, intentionally ignored for this bounded fixture.</param>
        /// <returns>The fine level's index.</returns>
        public int SelectLevel(double pixelsPerMapUnit) => 0;

        /// <summary>Builds a premultiplied tile whose opaque coverage identifies this source.</summary>
        /// <param name="key">The tile key, deliberately shared with other source instances.</param>
        /// <param name="cancellationToken">Cancels the delay and pixel generation.</param>
        /// <returns>The prepared source raster.</returns>
        public async ValueTask<MapRaster?> LoadTileAsync(MapTileKey key, CancellationToken cancellationToken = default)
        {
            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
            var level = _levels[key.Level];
            var pixels = new byte[level.PixelWidth * level.PixelHeight * 4];
            Paint(key, level, pixels, cancellationToken);
            return new MapRaster(new DecodedImage(level.PixelWidth, level.PixelHeight, pixels),
                level.GetTileBounds(key.Column, key.Row)) { Alpha = MapRasterAlpha.Premultiplied };
        }

        /// <summary>Rents from the same streamer aggregate as every other source and conversion.</summary>
        public async ValueTask<MapRasterTileLease?> LoadTileLeaseAsync(MapTileKey key, MemoryPool<byte> buffers,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
            var level = _levels[key.Level];
            IMemoryOwner<byte>? owner = buffers.Rent(level.PixelWidth * level.PixelHeight * 4);
            try
            {
                Paint(key, level, owner.Memory.Span, cancellationToken);
                var lease = new MapRasterTileLease(owner, level.PixelWidth, level.PixelHeight,
                    level.GetTileBounds(key.Column, key.Row), MapRasterAlpha.Premultiplied);
                owner = null;
                return lease;
            }
            finally { owner?.Dispose(); }
        }

        /// <summary>Overwrites the tile pixels with this source channel color inside its world-space coverage and transparent black outside, checking cancellation by row and counting completed loads.</summary>
        /// <param name="key">The tile placement key.</param>
        /// <param name="level">The tile dimensions and coordinate mapping.</param>
        /// <param name="pixels">The writable storage, including potentially dirty rented bytes.</param>
        /// <param name="cancellationToken">The token checked before each row and before counting completion.</param>
        private void Paint(MapTileKey key, MapTileLevel level, Span<byte> pixels, CancellationToken cancellationToken)
        {
            var bounds = level.GetTileBounds(key.Column, key.Row);
            for (var y = 0; y < level.PixelHeight; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (var x = 0; x < level.PixelWidth; x++)
                {
                    var offset = (y * level.PixelWidth + x) * 4;
                    var worldX = bounds.X + (x + .5) * bounds.Width / level.PixelWidth;
                    var worldY = bounds.Y + (y + .5) * bounds.Height / level.PixelHeight;
                    var visible = _channel switch { 0 => worldX < 4096, 1 => worldX >= 4096, _ => worldY >= 6144 };
                    // The borrowed path used fresh zeroed arrays; dirty rentals require explicit transparent pixels.
                    if (!visible) { pixels.Slice(offset, 4).Clear(); continue; }
                    pixels[offset] = _channel == 0 ? (byte)240 : (byte)20;
                    pixels[offset + 1] = _channel == 1 ? (byte)240 : (byte)20;
                    pixels[offset + 2] = _channel == 2 ? (byte)240 : (byte)20;
                    pixels[offset + 3] = 255;
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _loads);
        }

    }


    /// <summary>Compares both source contracts after the timed pan, including straight and premultiplied tiles.</summary>
    private static async Task CheckOwnedSourceParityAsync(WorldViewerProbeTrace trace)
    {
        using var pool = new MapTileBufferPool(48L << 20, 64);
        var source = new Source();
        source.SetState(MapTileSourceState.Ready, null);
        (IMapRasterTileLeaseSource Source, MapTileKey Key)[] selections =
        [
            (source, new MapTileKey(0, 0, 0)), (source, new MapTileKey(0, 1, 0)),
            (new AggregateSource(16, 0), new MapTileKey(0, 0, 0)),
            (new AggregateSource(16, 1), new MapTileKey(0, 1, 0)),
            (new AggregateSource(16, 2), new MapTileKey(0, 1, 1))
        ];
        var matches = 0;
        foreach (var selection in selections)
        {
            using var buffers = pool.OpenRequest();
            var borrowed = await selection.Source.LoadTileAsync(selection.Key);
            using var owned = await selection.Source.LoadTileLeaseAsync(selection.Key, buffers.Source);
            if (borrowed is not null && owned is not null && borrowed.Bounds == owned.Raster.Bounds &&
                borrowed.Alpha == owned.Raster.Alpha && borrowed.Image.Width == owned.Raster.Image.Width &&
                borrowed.Image.Height == owned.Raster.Image.Height &&
                borrowed.Image.Pixels.Span.SequenceEqual(owned.Raster.Image.Pixels.Span)) matches++;
        }
        trace.Check("tiles-owned-source-matches-borrowed", matches == 5 && pool.Diagnostics.LiveArrays == 0,
            Invariant($"matching selections={matches}/5; live-arrays={pool.Diagnostics.LiveArrays}"));
    }

    /// <summary>Proves the native upload has copied exact logical bytes before a managed rental is reused.</summary>
    /// <param name="trace">The existing probe receipt.</param>
    internal static void CheckUploadPoisonReuse(WorldViewerProbeTrace trace)
    {
        using var pool = new MapTileBufferPool(32, 2);
        using var buffers = pool.OpenRequest();
        byte[] expected = [17, 31, 53, 255, 71, 97, 131, 255];
        var owner = buffers.Source.Rent(expected.Length);
        expected.AsSpan().CopyTo(owner.Memory.Span);
        var source = new MapRasterTileLease(owner, 2, 1, new MapRectangle(0, 0, 2, 1), MapRasterAlpha.Opaque);
        using var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, default);
        using var device = new CanvasDevice();
        using var bitmap = CanvasBitmap.CreateFromBytes(device, upload.Pixels!, 2, 1,
            DirectXPixelFormat.R8G8B8A8UIntNormalized, 96, CanvasAlphaMode.Premultiplied);
        upload.Dispose();
        using var reused = buffers.Source.Rent(expected.Length);
        reused.Memory.Span.Fill(205);
        var actual = bitmap.GetPixelBytes();
        trace.Check("tiles-owned-upload-survives-managed-poison-reuse",
            pool.Diagnostics.Reuses == 1 && actual.AsSpan().SequenceEqual(expected),
            Invariant($"reuses={pool.Diagnostics.Reuses}; expected={Convert.ToHexString(expected)}; actual={Convert.ToHexString(actual)}"));
    }

    /// <summary>Runs actual streamer retirement with reentrant owner and cancellation callbacks, without changing the pan.</summary>
    private static async Task CheckOwnedRetirementAsync(WorldViewerProbeTrace trace)
    {
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        var options = MapTileStreamingOptions.Default with { WorkerCount = 2, MarginTiles = 0, UploadInterval = TimeSpan.FromHours(1) };
        var bounds = new MapRectangle(0, 0, 2, 1);
        var view = new MapViewportState(bounds.Center, 1, 2, 1);
        using var streamer = new MapTileStreamer(dispatcher, options, static () => { });
        var releaseCallbacks = 0;
        var blockedReentry = 0;
        var source = new RetirementSource(false, () =>
        {
            releaseCallbacks++;
            streamer.Reset();
            if (streamer.Prepare(new RetirementSource(false, static () => { }), view, bounds, 1) is null) blockedReentry++;
        });
        streamer.BeginFrame(CanvasDevice.GetSharedDevice());
        streamer.Prepare(source, view, bounds, 1);
        streamer.EndFrame();
        var queued = await WorldViewerProbeWindow.WaitUntilAsync(() => streamer.Diagnostics.Queued == 2);
        streamer.Reset();
        var settled = await WorldViewerProbeWindow.WaitUntilAsync(() => streamer.Diagnostics.InFlight == 0);
        var state = streamer.Diagnostics;
        trace.Check("tiles-owned-reset-reentrant-release-settles", queued && settled && releaseCallbacks == 2 &&
            blockedReentry == 2 && state.PoolLiveBytes == 0 && state.PendingCompletions == 0 && state.FailedOwnerReleases == 0,
            Invariant($"queued={queued}; releases={releaseCallbacks}; blocked-reentry={blockedReentry}; R={state.InFlight}; W={state.ActualWorkers}; live={state.PoolLiveBytes}; failed-release={state.FailedOwnerReleases}"));

        var retainCallbacks = 0;
        var retainSource = new RetirementSource(false, () => { retainCallbacks++; streamer.Reset(); });
        streamer.BeginFrame(CanvasDevice.GetSharedDevice());
        streamer.Prepare(retainSource, view, bounds, 1);
        streamer.EndFrame();
        queued = await WorldViewerProbeWindow.WaitUntilAsync(() => streamer.Diagnostics.Queued == 2);
        var narrow = new MapRectangle(0, 0, 1, 1);
        streamer.BeginFrame(CanvasDevice.GetSharedDevice());
        var retiredPlan = streamer.Prepare(retainSource, new MapViewportState(narrow.Center, 1, 1, 1), narrow, 1);
        settled = await WorldViewerProbeWindow.WaitUntilAsync(() => streamer.Diagnostics.InFlight == 0);
        state = streamer.Diagnostics;
        trace.Check("tiles-owned-retain-reentrant-reset-rejects-plan", queued && settled && retiredPlan is null &&
            retainCallbacks == 2 && state.PoolLiveBytes == 0 && state.Queued == 0 && state.FailedOwnerReleases == 0,
            Invariant($"queued={queued}; plan-null={retiredPlan is null}; releases={retainCallbacks}; R={state.InFlight}; live-capacity={state.PoolLiveBytes}; failed-release={state.FailedOwnerReleases}"));

        var cancelCallbacks = 0;
        var cancelSource = new RetirementSource(true, () => { cancelCallbacks++; streamer.Reset(); });
        streamer.BeginFrame(CanvasDevice.GetSharedDevice());
        streamer.Prepare(cancelSource, view, bounds, 1);
        streamer.EndFrame();
        var started = await WorldViewerProbeWindow.WaitUntilAsync(() => cancelSource.Started == 2);
        streamer.Deactivate();
        settled = await WorldViewerProbeWindow.WaitUntilAsync(() => streamer.Diagnostics.InFlight == 0);
        state = streamer.Diagnostics;
        trace.Check("tiles-owned-cancel-reentrant-reset-settles", started && settled && cancelCallbacks == 2 &&
            state.ActualWorkers == 0 && state.PendingCompletions == 0 && state.PoolLiveBytes == 0 &&
            state.CancellationFailures == 0 && state.FailedOwnerReleases == 0,
            Invariant($"started={started}; callbacks={cancelCallbacks}; R={state.InFlight}; W={state.ActualWorkers}; cancellation-failures={state.CancellationFailures}; failed-release={state.FailedOwnerReleases}"));
    }

    /// <summary>Creates a two-tile source that either waits for cancellation callbacks or returns owned pixels with a release callback.</summary>
    /// <param name="waitForCancellation">Whether leased loads block until their request is canceled.</param>
    /// <param name="callback">The callback invoked on cancellation or owned-buffer release.</param>
    private sealed class RetirementSource(bool waitForCancellation, Action callback) : IMapRasterTileLeaseSource
    {
        private static readonly MapTileLevel[] LevelList = [new(default, 1, 1, 1, 1, 0, 0, 2, 1)];
        private int _started;
        /// <summary>Reads the number of cancellation-waiting loads that have registered their callback and entered the wait.</summary>
        internal int Started => Volatile.Read(ref _started);
        /// <summary>Returns the fixed source generation used by the retirement probe.</summary>
        public long Generation => 1;
        /// <summary>Exposes the fixed one-level, two-tile layout without generating pixel data.</summary>
        public IReadOnlyList<MapTileLevel> Levels => LevelList;
        /// <summary>Always selects the only fixture level regardless of requested density.</summary>
        /// <param name="pixelsPerMapUnit">The unused requested density.</param>
        /// <returns>Level index zero.</returns>
        public int SelectLevel(double pixelsPerMapUnit) => 0;
        /// <summary>Returns the literal opaque one-pixel raster at the key placement without entering the leased-load callback or cancellation path.</summary>
        /// <param name="key">The column and row used for level-zero placement.</param>
        /// <param name="cancellationToken">The unused request token on this borrowed-raster path.</param>
        /// <returns>An immediately available opaque raster backed by a fresh byte array.</returns>
        public ValueTask<MapRaster?> LoadTileAsync(MapTileKey key, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<MapRaster?>(new MapRaster(new DecodedImage(1, 1, new byte[] { 1, 2, 3, 255 }),
                LevelList[0].GetTileBounds(key.Column, key.Row)) { Alpha = MapRasterAlpha.Opaque });
        /// <summary>Either registers the callback and waits for request cancellation or rents four bytes after a short cancelable delay and transfers them through a callback-owning tile lease.</summary>
        /// <param name="key">The column and row used for level-zero placement.</param>
        /// <param name="buffers">The request allocator used only by the pixel-producing branch.</param>
        /// <param name="cancellationToken">The token controlling the wait or preparation delay.</param>
        /// <returns>The owned opaque tile when preparation succeeds; cancellation ends the waiting branch exceptionally.</returns>
        public async ValueTask<MapRasterTileLease?> LoadTileLeaseAsync(MapTileKey key, MemoryPool<byte> buffers,
            CancellationToken cancellationToken = default)
        {
            if (waitForCancellation)
            {
                using var registration = cancellationToken.Register(callback);
                Interlocked.Increment(ref _started);
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
                return null;
            }
            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
            IMemoryOwner<byte>? owner = buffers.Rent(4);
            try
            {
                owner.Memory.Span[0] = 1;
                owner.Memory.Span[1] = 2;
                owner.Memory.Span[2] = 3;
                owner.Memory.Span[3] = 255;
                var wrapped = new CallbackOwner(owner, callback);
                owner = null;
                try { return new MapRasterTileLease(wrapped, 1, 1, LevelList[0].GetTileBounds(key.Column, key.Row), MapRasterAlpha.Opaque); }
                catch { wrapped.Dispose(); throw; }
            }
            finally { owner?.Dispose(); }
        }
    }

    /// <summary>Wraps an owned pixel buffer so its first disposal invokes the supplied callback before releasing the underlying owner.</summary>
    /// <param name="owner">The pixel owner transferred to this wrapper.</param>
    /// <param name="callback">The callback invoked during the first release attempt.</param>
    private sealed class CallbackOwner(IMemoryOwner<byte> owner, Action callback) : IMemoryOwner<byte>
    {
        private IMemoryOwner<byte>? _owner = owner;
        /// <summary>Returns the retained owner memory and rejects access after the wrapper detaches that owner.</summary>
        public Memory<byte> Memory => _owner?.Memory ?? throw new ObjectDisposedException(nameof(CallbackOwner));
        /// <summary>Atomically detaches the owner before invoking the callback and releases it in a finally block, making later disposal calls no-ops.</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _owner, null) is not { } released) return;
            try { callback(); }
            finally { released.Dispose(); }
        }
    }

    /// <summary>Reads a stand-in count at a distance, zero when none was recorded.</summary>
    /// <param name="counts">The counts by distance.</param>
    /// <param name="index">The distance less one.</param>
    /// <returns>The count.</returns>
    private static long At(IReadOnlyList<long> counts, int index)
    {
        return index < counts.Count ? counts[index] : 0;
    }

    /// <summary>Formats receipt detail invariantly.</summary>
    /// <param name="text">The interpolated detail.</param>
    /// <returns>The text.</returns>
    private static string Invariant(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The streamed synthetic source: six levels, a 5 ms build per tile, faults, straight tiles and a build status.</summary>
    internal sealed class Source : IMapRasterTileLeaseSource, IMapTileSourceStatus
    {
        /// <summary>The message of a faulted tile.</summary>
        internal const string FaultMessage = "Synthetic tile fault.";

        /// <summary>The tile pattern's checker square in pixels.</summary>
        private const int Checker = 64;

        /// <summary>The tile pattern's border in pixels.</summary>
        private const int Border = 4;

        /// <summary>One tile in every this many faults.</summary>
        private const int FaultEvery = 17;

        /// <summary>One tile in every this many is returned with straight alpha.</summary>
        private const int StraightEvery = 5;

        /// <summary>The hue of each level's tiles, as 8-bit RGB.</summary>
        private static readonly byte[][] Hues =
        [
            [220, 80, 80], [80, 200, 90], [80, 120, 230], [220, 200, 70], [200, 90, 210], [70, 200, 210]
        ];

        /// <summary>The six levels over the probe's 8,192-unit world.</summary>
        private static readonly MapTileLevel[] LevelList =
        [
            Level(512, 512), Level(1024, 512), Level(2048, 512), Level(4096, 512), Level(8192, 512), Level(8192, 256)
        ];

        /// <summary>How long one tile takes to build.</summary>
        private static readonly TimeSpan BuildTime = TimeSpan.FromMilliseconds(5);

        private readonly Lock _gate = new();
        private int _loads;
        private string? _message;
        private TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private MapTileSourceState _state = MapTileSourceState.Building;

        /// <summary>Gets the tiles built so far, faults included.</summary>
        internal int Loads => Volatile.Read(ref _loads);

        /// <summary>Gets the fixed generation.</summary>
        public long Generation => 1;

        /// <summary>Gets the six levels.</summary>
        public IReadOnlyList<MapTileLevel> Levels => LevelList;

        /// <summary>Gets the build status.</summary>
        public MapTileSourceState State
        {
            get
            {
                lock (_gate)
                {
                    return _state;
                }
            }
        }

        /// <summary>Gets the reason of a failed build.</summary>
        public string? Message
        {
            get
            {
                lock (_gate)
                {
                    return _message;
                }
            }
        }

        /// <summary>Raised on a worker thread after the status changes.</summary>
        public event EventHandler? StatusChanged;

        /// <summary>Selects the coarsest level whose density covers the request.</summary>
        /// <param name="pixelsPerMapUnit">The device density.</param>
        /// <returns>The level.</returns>
        public int SelectLevel(double pixelsPerMapUnit)
        {
            return MapTileLevel.SelectCoveringLevel(LevelList, pixelsPerMapUnit);
        }

        /// <summary>Builds one tile once the source is not building: 5 ms, then the pattern, or a fault.</summary>
        /// <param name="key">The tile.</param>
        /// <param name="cancellationToken">Cancels the wait and the build.</param>
        /// <returns>The tile.</returns>
        /// <exception cref="InvalidDataException">The tile is one of the faulting ones.</exception>
        public async ValueTask<MapRaster?> LoadTileAsync(MapTileKey key, CancellationToken cancellationToken = default)
        {
            var (level, index) = await BeginTileAsync(key, cancellationToken).ConfigureAwait(false);
            var pixels = new byte[level.PixelWidth * level.PixelHeight * 4];
            Paint(key, level, pixels, cancellationToken);
            return new MapRaster(new DecodedImage(level.PixelWidth, level.PixelHeight, pixels),
                level.GetTileBounds(key.Column, key.Row))
                { Alpha = index % StraightEvery == 0 ? MapRasterAlpha.Straight : MapRasterAlpha.Premultiplied };
        }

        /// <summary>Builds the same demanded pixels into the streamer's request-scoped allocator; never preallocates.</summary>
        public async ValueTask<MapRasterTileLease?> LoadTileLeaseAsync(MapTileKey key, MemoryPool<byte> buffers,
            CancellationToken cancellationToken = default)
        {
            var (level, index) = await BeginTileAsync(key, cancellationToken).ConfigureAwait(false);
            IMemoryOwner<byte>? owner = buffers.Rent(level.PixelWidth * level.PixelHeight * 4);
            try
            {
                Paint(key, level, owner.Memory.Span, cancellationToken);
                var lease = new MapRasterTileLease(owner, level.PixelWidth, level.PixelHeight,
                    level.GetTileBounds(key.Column, key.Row),
                    index % StraightEvery == 0 ? MapRasterAlpha.Straight : MapRasterAlpha.Premultiplied);
                owner = null;
                return lease;
            }
            finally { owner?.Dispose(); }
        }

        /// <summary>Waits for the captured readiness task and build delay, counts the load, then selects the level and row-major tile index or injects the configured coarse-tile failure.</summary>
        /// <param name="key">The level, row and column of the requested tile.</param>
        /// <param name="cancellationToken">The token controlling readiness and build-delay waits.</param>
        /// <returns>The selected level and row-major index used by either raster-loading path.</returns>
        private async ValueTask<(MapTileLevel Level, int Index)> BeginTileAsync(MapTileKey key,
            CancellationToken cancellationToken)
        {
            Task ready;
            lock (_gate) ready = _ready.Task;
            await ready.WaitAsync(cancellationToken).ConfigureAwait(false);
            await Task.Delay(BuildTime, cancellationToken).ConfigureAwait(false);
            Interlocked.Increment(ref _loads);
            var level = LevelList[key.Level];
            var index = key.Row * level.ColumnCount + key.Column;
            if (key.Level != FinestLevel && (key.Level * 1000 + index) % FaultEvery == FaultEvery - 1)
                throw new InvalidDataException(FaultMessage);
            return (level, index);
        }

        /// <summary>Changes the build status and raises the event on a worker thread.</summary>
        /// <param name="state">The new state; loads wait while it is building.</param>
        /// <param name="message">The reason, for a failed build.</param>
        internal void SetState(MapTileSourceState state, string? message)
        {
            lock (_gate)
            {
                _state = state;
                _message = message;
                if (state != MapTileSourceState.Building)
                {
                    _ready.TrySetResult();
                }
                else if (_ready.Task.IsCompleted)
                {
                    _ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }

            _ = Task.Run(() => StatusChanged?.Invoke(this, EventArgs.Empty));
        }

        /// <summary>Paints one tile: its level's hue in a checker, darker in odd tiles, with a dark border.</summary>
        /// <param name="key">The tile.</param>
        /// <param name="level">Its level.</param>
        /// <param name="pixels">Exact destination pixels, overwritten completely.</param>
        /// <param name="cancellationToken">Checked at every row and before completion.</param>
        private static void Paint(MapTileKey key, MapTileLevel level, Span<byte> pixels, CancellationToken cancellationToken)
        {
            var width = level.PixelWidth;
            var height = level.PixelHeight;
            var hue = Hues[key.Level];
            var shade = ((key.Column + key.Row) & 1) == 0 ? 1.0 : .7;
            for (var y = 0; y < height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (var x = 0; x < width; x++)
                {
                    var offset = (y * width + x) * 4;
                    var edge = x < Border || y < Border || x >= width - Border || y >= height - Border;
                    var light = ((x / Checker + y / Checker) & 1) == 0 ? 1.0 : .8;
                    var factor = edge ? .25 : shade * light;
                    pixels[offset] = (byte)(hue[0] * factor);
                    pixels[offset + 1] = (byte)(hue[1] * factor);
                    pixels[offset + 2] = (byte)(hue[2] * factor);
                    pixels[offset + 3] = 255;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>Creates a level of square tiles from map (0, 0) over the probe's world.</summary>
        /// <param name="tileUnits">The tile edge in units.</param>
        /// <param name="tilePixels">The tile edge in pixels.</param>
        /// <returns>The level.</returns>
        private static MapTileLevel Level(double tileUnits, int tilePixels)
        {
            var count = (int)(WorldViewerProbeSource.WorldSize / tileUnits);
            return new MapTileLevel(default, tileUnits, tileUnits, tilePixels, tilePixels, 0, 0, count, count);
        }
    }
}
