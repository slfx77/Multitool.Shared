// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
        trace.Check("tiles-gen2-collections-during-pan", rate <= Gen2PerSecondBound,
            Invariant(
                $"gen2={collections} in {seconds:0.0} s ({rate:0.00} a second; above {Gen2PerSecondBound:0} a second, pooled tile buffers move up from S3.7b); frames={frames}; loads={after.Loads - before.Loads}; cancels={after.Cancels - before.Cancels}; uploads in the last tick={after.LastTickUploads}"));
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
        trace.Check("tiles-timer-runs-only-while-queued", emptyTicks == 0,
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
        return WorldViewerProbeWindow.WaitUntilAsync(() => map.TileDiagnostics is { InFlight: 0, Queued: 0 } idle &&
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
    internal sealed class Source : IMapRasterTileSource, IMapTileSourceStatus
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
            Task ready;
            lock (_gate)
            {
                ready = _ready.Task;
            }

            await ready.WaitAsync(cancellationToken).ConfigureAwait(false);
            await Task.Delay(BuildTime, cancellationToken).ConfigureAwait(false);
            Interlocked.Increment(ref _loads);
            var level = LevelList[key.Level];
            var index = key.Row * level.ColumnCount + key.Column;
            if (key.Level != FinestLevel && (key.Level * 1000 + index) % FaultEvery == FaultEvery - 1)
            {
                throw new InvalidDataException(FaultMessage);
            }

            return new MapRaster(new DecodedImage(level.PixelWidth, level.PixelHeight, Pattern(key, level)),
                level.GetTileBounds(key.Column, key.Row))
            {
                Alpha = index % StraightEvery == 0 ? MapRasterAlpha.Straight : MapRasterAlpha.Premultiplied
            };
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
        /// <returns>The opaque RGBA pixels, a fresh array.</returns>
        private static byte[] Pattern(MapTileKey key, MapTileLevel level)
        {
            var width = level.PixelWidth;
            var height = level.PixelHeight;
            var hue = Hues[key.Level];
            var shade = ((key.Column + key.Row) & 1) == 0 ? 1.0 : .7;
            var pixels = new byte[width * height * 4];
            for (var y = 0; y < height; y++)
            {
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

            return pixels;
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
