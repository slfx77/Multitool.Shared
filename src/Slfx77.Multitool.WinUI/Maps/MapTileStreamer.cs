// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Media.Images;
using Windows.Graphics.DirectX;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>
///     Streams the map's tiled layers: plans each frame's tiles, loads them on workers, uploads them within a per-tick
///     budget and keeps them in a byte-capped cache per layer.
/// </summary>
/// <remarks>
///     <para>
///         Each frame the renderer asks the streamer to plan every visible layer that has a
///         <see cref="MapLayer.TileSource" /> (<see cref="Prepare" />). The plan picks the source's level at the device
///         density, drops the margin or moves to a coarser level when the cache cap requires it, counting the tiles at the
///         worst alignment for the viewport's size so that panning toggles neither
///         (<see cref="MapTileCachePolicy.ChooseLevel" />), requests the pinned tile first and then the visible tiles and
///         the margin ring nearest the view center first (<see cref="MapTileStreamPlanner" />), and cancels requests for
///         tiles the frame no longer wants (<see cref="MapTileRequestTable{TKey,TArrival}" />). At most
///         <see cref="MapTileStreamingOptions.WorkerCount" /> loads run at once on thread-pool workers, counted across the
///         whole streamer: a canceled load (a hidden layer's, or one a reset retired) holds its worker until it ends. A
///         worker premultiplies a straight-alpha tile itself, into a new array uploaded as B8G8R8A8, and hands a
///         premultiplied or opaque tile's own bytes on unchanged (<see cref="MapRasterUploadPlan" />), so the UI thread
///         never converts a tile. A load that throws, other than by its own cancellation, leaves its tile empty or on its
///         stand-in, is counted, and is not retried until the source's generation changes; it never reaches the map
///         control's error state.
///     </para>
///     <para>
///         Loaded tiles queue on the UI thread, where a <see cref="DispatcherQueueTimer" /> uploads at most a tick's
///         budget (<see cref="MapTileUploadBudget" />) every <see cref="MapTileStreamingOptions.UploadInterval" />, then
///         asks for one redraw. The timer starts with the first queued tile and stops whenever the queue empties. An upload
///         that fails because the device was lost is not a failure: it calls <see cref="CanvasDevice.RaiseDeviceLost" />,
///         Win2D's pattern for resources created outside the control's events, so the control replaces its device and the
///         streamer is reset. Each visible tiled layer has its own cache (<see cref="MapTileCache{TKey,THandle}" />) under
///         its own cap, a byte cap per visible tiled layer rather than one for the map: no designed consumer draws two
///         tiled layers at once, and one cap shared by two 4K layers would let each evict the tiles the other needs every
///         frame, so N tiled layers drawn at once may hold up to N times
///         <see cref="MapTileStreamingOptions.MaximumCacheBytes" />. A cache holds GPU bitmaps of one source generation,
///         least recently used first out, with the pinned tile never evicted. A layer not drawn in a frame, because it is
///         hidden or superseded, has its loads canceled, its queue dropped and its cache trimmed to the pin.
///         <see cref="Deactivate" /> does the same for every layer and stops the timer, so nothing arrives afterwards and
///         only the pins stay on the GPU; <see cref="Activate" /> lets the next frame stream again. <see cref="Reset" />
///         retires everything, pins included, for a new document, a cleared map, an unmount, a new device or a draw error;
///         a DPI change does not reset the streamer, because its tiles stay valid on the same device. Use from the
///         dispatcher's thread.
///     </para>
/// </remarks>
internal sealed class MapTileStreamer : IDisposable
{
    private readonly List<MapTileKey> _canceled = [];
    private readonly List<long> _coarserStandIns = [];
    private readonly DispatcherQueue _dispatcher;
    private readonly List<long> _finerStandIns = [];
    private readonly Action _invalidate;
    private readonly Dictionary<IMapRasterTileSource, TiledLayer> _layers = new(ReferenceEqualityComparer.Instance);
    private readonly List<long> _queuedBytes = [];
    private readonly List<KeyValuePair<MapTileKey, TileArrival>> _uploads = [];
    private bool _active = true;
    private MapTileUploadBudget _budget;
    private long _cancels;
    private CanvasDevice? _device;
    private bool _disposed;
    private long _emptyTicks;
    private long _failures;
    private long _frame;
    private int _gen2AtReset;
    private int _inFlight;
    private long _largestOvershoot;
    private long _largestTickBytes;
    private int _largestTickUploads;
    private string? _lastFailure;
    private int _lastFrameMissing;
    private long _lastTickBytes;
    private int _lastTickUploads;
    private long _loads;
    private CanvasDevice? _lostDevice;
    private MapTileStreamingOptions _options;
    private long _pinnedStandIns;
    private long _ticks;
    private DispatcherQueueTimer? _timer;
    private long _uiConversions;
    private long _workerConversions;

    /// <summary>Creates an idle streamer; its upload timer is created on first use.</summary>
    /// <param name="dispatcher">The UI thread's dispatcher, which runs completions and the upload timer.</param>
    /// <param name="options">The streaming limits.</param>
    /// <param name="invalidate">Asks the map for one redraw after an upload tick.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    internal MapTileStreamer(DispatcherQueue dispatcher, MapTileStreamingOptions options, Action invalidate)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(invalidate);
        options.Validate();
        _dispatcher = dispatcher;
        _options = options;
        _budget = new MapTileUploadBudget(options.UploadMaximumTiles, options.UploadMaximumBytes);
        _invalidate = invalidate;
        _gen2AtReset = GC.CollectionCount(2);
    }

    /// <summary>Gets or sets the streaming limits; setting them resets the streamer.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An option is out of range.</exception>
    internal MapTileStreamingOptions Options
    {
        get => _options;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            Reset();
            _options = value;
            _budget = new MapTileUploadBudget(value.UploadMaximumTiles, value.UploadMaximumBytes);
            if (_timer is { } timer)
            {
                timer.Interval = value.UploadInterval;
            }
        }
    }

    /// <summary>Gets a snapshot of the counters and the current state.</summary>
    internal MapTileStreamDiagnostics Diagnostics
    {
        get
        {
            var queued = 0;
            var cachedTiles = 0;
            long cachedBytes = 0;
            long pinnedBytes = 0;
            long capBytes = 0;
            foreach (var layer in _layers.Values)
            {
                queued += layer.Table.QueuedCount;
                cachedTiles += layer.Cache.Count;
                cachedBytes += layer.Cache.Bytes;
                pinnedBytes += layer.Cache.PinnedBytes;
                if (layer.DrawnFrame == _frame)
                {
                    capBytes += layer.Cache.CapacityBytes;
                }
            }

            return new MapTileStreamDiagnostics
            {
                Active = _active, Loads = _loads, Cancels = _cancels, Failures = _failures, LastFailure = _lastFailure,
                InFlight = _inFlight, Queued = queued, Ticks = _ticks, EmptyTicks = _emptyTicks,
                LastTickUploads = _lastTickUploads, LastTickBytes = _lastTickBytes,
                LargestTickUploads = _largestTickUploads, LargestTickBytes = _largestTickBytes,
                UiThreadConversions = Interlocked.Read(ref _uiConversions),
                WorkerConversions = Interlocked.Read(ref _workerConversions), CachedTiles = cachedTiles,
                CachedBytes = cachedBytes, PinnedBytes = pinnedBytes, CapBytes = capBytes,
                LargestCapOvershootBytes = _largestOvershoot, LastFrameMissingTiles = _lastFrameMissing,
                FinerStandInDraws = _finerStandIns.ToArray(), CoarserStandInDraws = _coarserStandIns.ToArray(),
                PinnedStandInDraws = _pinnedStandIns, TimerRunning = _timer?.IsRunning == true,
                Gen2Collections = GC.CollectionCount(2) - _gen2AtReset
            };
        }
    }

    /// <summary>Retires every layer and stops the timer for good.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Reset();
        _disposed = true;
        if (_timer is { } timer)
        {
            timer.Tick -= OnTick;
            timer.Stop();
            _timer = null;
        }
    }

    /// <summary>Starts a frame on a device; a device other than the last one retires everything first.</summary>
    /// <param name="device">The canvas's current device.</param>
    internal void BeginFrame(CanvasDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (_device is not null && !ReferenceEquals(device, _device))
        {
            Reset();
        }

        _device = device;
        _frame++;
        _lastFrameMissing = 0;
    }

    /// <summary>Plans one visible tiled layer for this frame and returns what the renderer draws from.</summary>
    /// <param name="source">The layer's tile source.</param>
    /// <param name="view">The current map transform.</param>
    /// <param name="extent">The visible map area.</param>
    /// <param name="devicePixelsPerDip">The drawing session's device pixels per DIP.</param>
    /// <returns>The planned layer, or null while the streamer is inactive or disposed.</returns>
    /// <exception cref="InvalidOperationException">The source lists no levels or chose a level outside them.</exception>
    internal TiledLayer? Prepare(IMapRasterTileSource source, MapViewportState view, MapRectangle extent,
        double devicePixelsPerDip)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(view);
        if (_disposed || !_active)
        {
            return null;
        }

        if (!_layers.TryGetValue(source, out var layer))
        {
            layer = new TiledLayer(this, source);
            _layers.Add(source, layer);
        }

        layer.Plan(view, extent, devicePixelsPerDip);
        return layer;
    }

    /// <summary>Ends a frame: layers it did not draw stop streaming, the timer follows the queue, and loads start.</summary>
    internal void EndFrame()
    {
        if (_disposed)
        {
            return;
        }

        foreach (var layer in _layers.Values)
        {
            if (layer.DrawnFrame != _frame)
            {
                layer.Hide();
            }
        }

        UpdateTimer();
        DispatchLoads();
    }

    /// <summary>
    ///     Stops streaming while the map is not presented: cancels every pending and running load, drops queued tiles,
    ///     stops the timer and releases every tile but the pins.
    /// </summary>
    internal void Deactivate()
    {
        if (!_active)
        {
            return;
        }

        _active = false;
        foreach (var layer in _layers.Values)
        {
            layer.Hide();
        }

        UpdateTimer();
    }

    /// <summary>Lets the next frame stream again.</summary>
    internal void Activate()
    {
        _active = true;
    }

    /// <summary>
    ///     Retires every layer, pins included, stops the timer and restarts the counters. The loads still running keep
    ///     their workers until they end, so they stay counted in flight and no new load starts beside them.
    /// </summary>
    internal void Reset()
    {
        foreach (var layer in _layers.Values)
        {
            layer.Retire();
        }

        _layers.Clear();
        _device = null;
        _lostDevice = null;
        if (_timer is { IsRunning: true } timer)
        {
            timer.Stop();
        }

        _loads = 0;
        _cancels = 0;
        _failures = 0;
        _lastFailure = null;
        _ticks = 0;
        _emptyTicks = 0;
        _lastTickUploads = 0;
        _lastTickBytes = 0;
        _largestTickUploads = 0;
        _largestTickBytes = 0;
        _largestOvershoot = 0;
        _lastFrameMissing = 0;
        _pinnedStandIns = 0;
        _finerStandIns.Clear();
        _coarserStandIns.Clear();
        Interlocked.Exchange(ref _uiConversions, 0);
        Interlocked.Exchange(ref _workerConversions, 0);
        _gen2AtReset = GC.CollectionCount(2);
    }

    /// <summary>Loads one tile on a worker and prepares its upload, then hands the result to the UI thread.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="key">The tile.</param>
    /// <param name="ticket">The load's ticket.</param>
    /// <param name="token">The load's own cancellation.</param>
    /// <returns>The load.</returns>
    private async Task LoadAsync(TiledLayer layer, MapTileKey key, long ticket, CancellationToken token)
    {
        TileArrival arrival;
        try
        {
            var raster = await layer.Source.LoadTileAsync(key, token).ConfigureAwait(false);
            if (raster is null)
            {
                arrival = TileArrival.Empty;
            }
            else if (_dispatcher.HasThreadAccess)
            {
                // The source's task completed on the UI thread and ran this continuation there; convert elsewhere.
                arrival = await Task.Run(() => PrepareUpload(raster, token), token).ConfigureAwait(false);
            }
            else
            {
                arrival = PrepareUpload(raster, token);
            }
        }
        catch (Exception exception)
        {
            var canceled = token.IsCancellationRequested;
            _ = _dispatcher.TryEnqueue(() => LoadEnded(layer, key, ticket, exception, canceled));
            return;
        }

        _ = _dispatcher.TryEnqueue(() => Arrived(layer, key, ticket, arrival));
    }

    /// <summary>Prepares a loaded tile's upload on the worker: a straight tile is premultiplied here, never on the UI thread.</summary>
    /// <param name="raster">The loaded tile.</param>
    /// <param name="token">The load's cancellation.</param>
    /// <returns>The bytes to upload and their format.</returns>
    private TileArrival PrepareUpload(MapRaster raster, CancellationToken token)
    {
        var image = raster.Image;
        var plan = MapRasterUploadPlan.Create(image.Width, image.Height, raster.Alpha, image.Pixels);
        if (plan.Bytes is { } bytes)
        {
            return new TileArrival(bytes, image.Width, image.Height, plan.RedFirst);
        }

        var converted = PixelBuffers.PremultiplyRgba(image.Pixels.Span, token);
        if (_dispatcher.HasThreadAccess)
        {
            Interlocked.Increment(ref _uiConversions);
        }
        else
        {
            Interlocked.Increment(ref _workerConversions);
        }

        return new TileArrival(converted, image.Width, image.Height, false);
    }

    /// <summary>Frees the load's worker, then queues the loaded tile for upload while its load is current.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="key">The tile.</param>
    /// <param name="ticket">The load's ticket.</param>
    /// <param name="arrival">The prepared tile.</param>
    private void Arrived(TiledLayer layer, MapTileKey key, long ticket, TileArrival arrival)
    {
        // Every dispatched load ends here or in LoadEnded exactly once, disposed, retired or not.
        _inFlight--;
        layer.EndLoad(ticket);
        if (_disposed)
        {
            return;
        }

        if (!layer.Retired && layer.Table.Arrive(key, ticket, arrival))
        {
            UpdateTimer();
        }

        DispatchLoads();
    }

    /// <summary>Frees the load's worker, then records that the load threw: a failure unless it was its own cancellation.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="key">The tile.</param>
    /// <param name="ticket">The load's ticket.</param>
    /// <param name="exception">What it threw.</param>
    /// <param name="canceled">Whether its own request had been canceled when it threw.</param>
    private void LoadEnded(TiledLayer layer, MapTileKey key, long ticket, Exception exception, bool canceled)
    {
        _inFlight--;
        layer.EndLoad(ticket);
        if (_disposed)
        {
            return;
        }

        if (!layer.Retired && layer.Table.End(key, ticket, exception, canceled) ==
            MapTileRequestTable<MapTileKey, TileArrival>.LoadOutcome.Failed)
        {
            RecordFailure(exception);
        }

        DispatchLoads();
    }

    /// <summary>Counts a failed tile and keeps its message for the diagnostics.</summary>
    /// <param name="exception">The failure.</param>
    private void RecordFailure(Exception exception)
    {
        _failures++;
        _lastFailure = string.IsNullOrWhiteSpace(exception.Message) ? exception.GetType().Name : exception.Message;
    }

    /// <summary>
    ///     Starts pending loads, most wanted first, while fewer than the worker count run, counting every load still
    ///     running, those of hidden and retired layers included.
    /// </summary>
    private void DispatchLoads()
    {
        if (_disposed || !_active)
        {
            return;
        }

        foreach (var layer in _layers.Values)
        {
            while (_inFlight < _options.WorkerCount && layer.Table.TryStart(out var next, out var issued))
            {
                var key = next;
                var ticket = issued;
                var cancellation = new CancellationTokenSource();
                var token = cancellation.Token;
                layer.AddLoad(key, ticket, cancellation);
                _loads++;
                _inFlight++;
                _ = Task.Run(() => LoadAsync(layer, key, ticket, token), CancellationToken.None);
            }
        }
    }

    /// <summary>Uploads at most one tick's budget of queued tiles, then redraws once and lets the timer follow the queue.</summary>
    /// <param name="sender">The timer; a tick delivered after it stopped is ignored.</param>
    /// <param name="args">Unused.</param>
    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        if (_disposed || !sender.IsRunning)
        {
            return;
        }

        _ticks++;
        _queuedBytes.Clear();
        foreach (var layer in _layers.Values)
        {
            foreach (var queued in layer.Table.Queued)
            {
                _queuedBytes.Add(queued.Value.Bytes);
            }
        }

        if (_queuedBytes.Count == 0)
        {
            _emptyTicks++;
            UpdateTimer();
            return;
        }

        var remaining = _budget.Plan(_queuedBytes).Uploads;
        var uploads = 0;
        long bytes = 0;
        foreach (var layer in _layers.Values)
        {
            if (remaining == 0)
            {
                break;
            }

            _uploads.Clear();
            remaining -= layer.Table.Dequeue(remaining, _uploads);
            foreach (var (key, arrival) in _uploads)
            {
                if (Upload(layer, key, arrival))
                {
                    uploads++;
                    bytes += arrival.Bytes;
                }
            }
        }

        _uploads.Clear();
        _lastTickUploads = uploads;
        _lastTickBytes = bytes;
        _largestTickUploads = Math.Max(_largestTickUploads, uploads);
        _largestTickBytes = Math.Max(_largestTickBytes, bytes);
        if (uploads > 0)
        {
            _invalidate();
        }

        UpdateTimer();
    }

    /// <summary>
    ///     Uploads one prepared tile into its layer's cache; a tile the device refuses is a failure, unless the device was
    ///     lost, which is raised to the control instead.
    /// </summary>
    /// <param name="layer">The layer.</param>
    /// <param name="key">The tile.</param>
    /// <param name="arrival">The prepared tile.</param>
    /// <returns>True when the tile entered the cache.</returns>
    private bool Upload(TiledLayer layer, MapTileKey key, TileArrival arrival)
    {
        var pinned = layer.PinKey is { } pin && pin == key;
        if (arrival.Pixels is not { } pixels)
        {
            layer.Cache.Add(key, null, 0, pinned);
            return true;
        }

        if (_device is not { } device || ReferenceEquals(device, _lostDevice))
        {
            return false;
        }

        CanvasBitmap bitmap;
        try
        {
            var maximum = device.MaximumBitmapSizeInPixels;
            if (arrival.Width > maximum || arrival.Height > maximum)
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"The tile is {arrival.Width} by {arrival.Height} pixels; this device supports bitmap dimensions up to {maximum}."));
            }

            bitmap = CanvasBitmap.CreateFromBytes(device, pixels, arrival.Width, arrival.Height,
                arrival.RedFirst ? DirectXPixelFormat.R8G8B8A8UIntNormalized : DirectXPixelFormat.B8G8R8A8UIntNormalized,
                96, CanvasAlphaMode.Premultiplied);
        }
        catch (Exception exception) when (device.IsDeviceLost(exception.HResult))
        {
            // Win2D's pattern for a resource created outside the control's events: the control replaces its device and
            // raises CreateResources, which resets the streamer. The tile is no failure (it is requested again while
            // wanted), and nothing more of this tick is uploaded to the lost device.
            _lostDevice = device;
            device.RaiseDeviceLost();
            return false;
        }
        catch (Exception exception)
        {
            if (layer.Table.MarkFailed(key))
            {
                RecordFailure(exception);
            }

            return false;
        }

        layer.Cache.Add(key, bitmap, arrival.Bytes, pinned);
        _largestOvershoot = Math.Max(_largestOvershoot, layer.Cache.Bytes - layer.Cache.CapacityBytes);
        return true;
    }

    /// <summary>Starts the timer while tiles are queued and stops it when none are.</summary>
    private void UpdateTimer()
    {
        if (_disposed)
        {
            return;
        }

        var queued = 0;
        foreach (var layer in _layers.Values)
        {
            queued += layer.Table.QueuedCount;
        }

        if (queued > 0)
        {
            var timer = _timer ??= CreateTimer();
            if (!timer.IsRunning)
            {
                timer.Start();
            }
        }
        else if (_timer is { IsRunning: true } running)
        {
            running.Stop();
        }
    }

    /// <summary>Creates the repeating upload timer on the dispatcher.</summary>
    /// <returns>The stopped timer.</returns>
    private DispatcherQueueTimer CreateTimer()
    {
        var timer = _dispatcher.CreateTimer();
        timer.Interval = _options.UploadInterval;
        timer.IsRepeating = true;
        timer.Tick += OnTick;
        return timer;
    }

    /// <summary>Counts a visible tile the frame found missing, and the level its stand-in came from.</summary>
    /// <param name="layer">The layer.</param>
    /// <param name="standIn">The stand-in level, or null when nothing covered the tile.</param>
    private void RecordMissing(TiledLayer layer, int? standIn)
    {
        _lastFrameMissing++;
        if (standIn is not { } level)
        {
            return;
        }

        if (level == layer.PinnedLevel)
        {
            _pinnedStandIns++;
            return;
        }

        var distance = layer.Distance(level);
        var counts = distance < 0 ? _finerStandIns : _coarserStandIns;
        var index = Math.Abs(distance) - 1;
        while (counts.Count <= index)
        {
            counts.Add(0);
        }

        counts[index]++;
    }

    /// <summary>A loaded tile prepared for upload on its worker.</summary>
    /// <param name="Pixels">The premultiplied bytes to upload, or null for a tile without content.</param>
    /// <param name="Width">The width in pixels.</param>
    /// <param name="Height">The height in pixels.</param>
    /// <param name="RedFirst">Whether the bytes are R8G8B8A8; otherwise B8G8R8A8.</param>
    internal sealed record TileArrival(byte[]? Pixels, int Width, int Height, bool RedFirst)
    {
        /// <summary>Gets the arrival of a tile without content.</summary>
        internal static TileArrival Empty { get; } = new(null, 0, 0, false);

        /// <summary>Gets the bytes uploaded, zero without content.</summary>
        internal long Bytes => Pixels?.LongLength ?? 0;
    }

    /// <summary>
    ///     One tiled layer's streaming state: its plan for the current frame, its requests, its loads and its cache, under a
    ///     cap of its own.
    /// </summary>
    internal sealed class TiledLayer
    {
        private readonly Func<MapTileKey, bool> _isCached;
        private readonly Dictionary<long, Load> _loads = [];
        private readonly MapTileStreamer _owner;
        private readonly Dictionary<MapTileKey, long> _tickets = [];
        private readonly List<MapTileKey> _tiles = [];
        private readonly List<MapTileKey> _wanted = [];
        private long _generation;
        private int? _lastLevel;
        private long _pinBytes;
        private bool _preferFiner;
        private int[] _ranks = [];
        private bool _synchronized;

        /// <summary>Creates an empty layer state for a source.</summary>
        /// <param name="owner">The streamer.</param>
        /// <param name="source">The tile source.</param>
        internal TiledLayer(MapTileStreamer owner, IMapRasterTileSource source)
        {
            _owner = owner;
            Source = source;
            Cache = new MapTileCache<MapTileKey, CanvasBitmap>(owner._options.MinimumCacheBytes,
                owner._options.MaximumCachedTiles, static bitmap => bitmap.Dispose());
            _isCached = Cache.Contains;
        }

        /// <summary>Gets the tile source.</summary>
        internal IMapRasterTileSource Source { get; }

        /// <summary>Gets the GPU tile cache of the current generation.</summary>
        internal MapTileCache<MapTileKey, CanvasBitmap> Cache { get; }

        /// <summary>Gets the request table of the current generation.</summary>
        internal MapTileRequestTable<MapTileKey, TileArrival> Table { get; } = new();

        /// <summary>Gets the source's levels, as read at the current generation.</summary>
        internal IReadOnlyList<MapTileLevel> Levels { get; private set; } = [];

        /// <summary>Gets the index of the level drawn this frame.</summary>
        internal int Level { get; private set; }

        /// <summary>Gets the level drawn this frame.</summary>
        internal MapTileLevel SelectedLevel => Levels[Level];

        /// <summary>Gets the pinned level, or null when the source has none.</summary>
        internal int? PinnedLevel { get; private set; }

        /// <summary>Gets the pinned level's one tile, or null.</summary>
        internal MapTileKey? PinKey { get; private set; }

        /// <summary>Gets this frame's planned tiles of <see cref="Level" />: the visible ones first, then the margin ring.</summary>
        internal IReadOnlyList<MapTileKey> Tiles => _tiles;

        /// <summary>Gets how many of <see cref="Tiles" /> are visible.</summary>
        internal int VisibleCount { get; private set; }

        /// <summary>Gets the frame that last planned this layer.</summary>
        internal long DrawnFrame { get; private set; } = -1;

        /// <summary>Gets whether this layer has stopped streaming until it is drawn again.</summary>
        internal bool Hidden { get; private set; }

        /// <summary>Gets whether this layer was retired; its late results are dropped.</summary>
        internal bool Retired { get; private set; }

        /// <summary>Finds a cached tile and makes it the most recent.</summary>
        /// <param name="key">The tile.</param>
        /// <param name="bitmap">Its bitmap, or null for a tile without content, when cached.</param>
        /// <returns>True when the tile is cached.</returns>
        internal bool TryGetTile(MapTileKey key, out CanvasBitmap? bitmap)
        {
            return Cache.TryGet(key, out bitmap);
        }

        /// <summary>Finds the level whose cached tiles stand in for a missing tile of this frame's level.</summary>
        /// <param name="area">The visible part of the missing tile.</param>
        /// <returns>The level, or null when nothing cached covers the area.</returns>
        internal int? FindStandIn(MapRectangle area)
        {
            return MapTileStreamPlanner.FindStandIn(Levels, Level, area, _preferFiner, _isCached);
        }

        /// <summary>Counts a missing visible tile for the diagnostics.</summary>
        /// <param name="standIn">The level its stand-in came from, or null.</param>
        internal void RecordMissing(int? standIn)
        {
            _owner.RecordMissing(this, standIn);
        }

        /// <summary>Gets a level's distance in density rank from this frame's level; negative when finer.</summary>
        /// <param name="level">An index into <see cref="Levels" />.</param>
        /// <returns>The distance.</returns>
        internal int Distance(int level)
        {
            return _ranks[level] - _ranks[Level];
        }

        /// <summary>Plans this frame: the level, the cap, the wanted tiles, their requests and the cancellations.</summary>
        /// <param name="view">The current map transform.</param>
        /// <param name="extent">The visible map area.</param>
        /// <param name="devicePixelsPerDip">The drawing session's device pixels per DIP.</param>
        internal void Plan(MapViewportState view, MapRectangle extent, double devicePixelsPerDip)
        {
            var options = _owner._options;
            Synchronize();
            DrawnFrame = _owner._frame;
            Hidden = false;
            Cache.CapacityBytes = MapTileCachePolicy.GetCapBytes(DevicePixels(view.ViewportWidth, devicePixelsPerDip),
                DevicePixels(view.ViewportHeight, devicePixelsPerDip), Levels, options.MinimumCacheBytes,
                options.MaximumCacheBytes);
            var selected = MapTileStreamPlanner.SelectLevel(Source, view.Scale, devicePixelsPerDip);
            if (selected >= Levels.Count)
            {
                throw new InvalidOperationException(
                    "The tile source changed its levels without changing its generation.");
            }

            // The margin and the level follow the extent's size at the worst alignment, never its own tile count, so a
            // pan across tile edges cannot toggle them; the tiles listed are the extent's own.
            var choice = MapTileCachePolicy.ChooseLevel(Levels, selected, extent, options.MarginTiles,
                Math.Max(0, Cache.CapacityBytes - _pinBytes), options.MaximumPlannedTiles);
            Follow(choice.Level);
            _tiles.Clear();
            VisibleCount = choice.Planned
                ? MapTileStreamPlanner.AddTiles(choice.Level, Levels[choice.Level], extent, choice.Margin, _tiles)
                : 0;
            Want();
        }

        /// <summary>Stops streaming until drawn again: cancels loads, drops the queue and trims the cache to the pin.</summary>
        internal void Hide()
        {
            if (Hidden)
            {
                return;
            }

            Hidden = true;
            CancelRequests();
            Cache.TrimToPins();
        }

        /// <summary>Retires the layer: cancels every load and releases every tile, pins included.</summary>
        internal void Retire()
        {
            Retired = true;
            CancelRequests();
            foreach (var load in _loads.Values)
            {
                load.Cancellation.Cancel();
            }

            Cache.Clear();
        }

        /// <summary>Records a started load.</summary>
        /// <param name="key">The tile.</param>
        /// <param name="ticket">The load's ticket.</param>
        /// <param name="cancellation">The load's cancellation, disposed when the load ends.</param>
        internal void AddLoad(MapTileKey key, long ticket, CancellationTokenSource cancellation)
        {
            _loads.Add(ticket, new Load(key, cancellation));
            _tickets[key] = ticket;
        }

        /// <summary>Forgets an ended load and disposes its cancellation.</summary>
        /// <param name="ticket">The load's ticket.</param>
        internal void EndLoad(long ticket)
        {
            if (!_loads.Remove(ticket, out var load))
            {
                return;
            }

            load.Cancellation.Dispose();
            if (_tickets.TryGetValue(load.Key, out var live) && live == ticket)
            {
                _tickets.Remove(load.Key);
            }
        }

        /// <summary>Converts a viewport extent in DIPs to whole device pixels, at least one.</summary>
        /// <param name="dips">The extent in DIPs.</param>
        /// <param name="devicePixelsPerDip">The device pixels per DIP.</param>
        /// <returns>The device pixels.</returns>
        private static int DevicePixels(double dips, double devicePixelsPerDip)
        {
            return (int)Math.Clamp(Math.Ceiling(dips * devicePixelsPerDip), 1, int.MaxValue);
        }

        /// <summary>Reads the source's generation and, when it changed, starts over with its levels.</summary>
        /// <exception cref="InvalidOperationException">The source lists no levels.</exception>
        private void Synchronize()
        {
            var generation = Source.Generation;
            if (_synchronized && generation == _generation)
            {
                return;
            }

            var levels = Source.Levels;
            if (levels is null || levels.Count == 0)
            {
                throw new InvalidOperationException("The tile source lists no levels.");
            }

            var copy = levels.ToArray();
            _owner._canceled.Clear();
            Table.SetGeneration(generation, _owner._canceled);
            CancelLoads(_owner._canceled);
            Cache.SetGeneration(generation);
            Levels = copy;
            PinnedLevel = MapTileStreamPlanner.FindPinnedLevel(copy);
            PinKey = PinnedLevel is { } pinned
                ? new MapTileKey(pinned, copy[pinned].FirstColumn, copy[pinned].FirstRow)
                : null;
            _pinBytes = PinnedLevel is { } level ? (long)copy[level].PixelWidth * copy[level].PixelHeight * 4 : 0;
            _ranks = new int[copy.Length];
            for (var index = 0; index < copy.Length; index++)
            {
                _ranks[index] = MapTileStreamPlanner.GetLevelDistance(copy, 0, index);
            }

            _lastLevel = null;
            _preferFiner = false;
            _generation = generation;
            _synchronized = true;
        }

        /// <summary>Records the direction of a level change: finer stand-ins first after a zoom-out, coarser after a zoom-in.</summary>
        /// <param name="level">This frame's level.</param>
        private void Follow(int level)
        {
            if (_lastLevel is { } last && last != level)
            {
                var before = Levels[last].PixelsPerMapUnit;
                var after = Levels[level].PixelsPerMapUnit;
                if (after < before)
                {
                    _preferFiner = true;
                }
                else if (after > before)
                {
                    _preferFiner = false;
                }
            }

            _lastLevel = level;
            Level = level;
        }

        /// <summary>
        ///     Keeps the wanted tiles recent, requests the missing ones (the pin first, then the visible tiles, then the
        ///     ring) and cancels every request the frame no longer wants.
        /// </summary>
        private void Want()
        {
            _wanted.Clear();
            if (PinKey is { } pin)
            {
                _wanted.Add(pin);
            }

            for (var index = 0; index < _tiles.Count; index++)
            {
                var key = _tiles[index];
                if (PinKey != key)
                {
                    _wanted.Add(key);
                }
            }

            // Least wanted first, so the most wanted end up the most recent and leave the cache last.
            for (var index = _wanted.Count - 1; index >= 0; index--)
            {
                Cache.Touch(_wanted[index]);
            }

            for (var index = 0; index < _wanted.Count; index++)
            {
                var key = _wanted[index];
                if (!Cache.Contains(key))
                {
                    Table.Request(key);
                }
            }

            _owner._canceled.Clear();
            Table.Retain(_wanted, _owner._canceled);
            CancelLoads(_owner._canceled);
        }

        /// <summary>Cancels every request: pending and queued ones leave, running loads are canceled, failures stay.</summary>
        private void CancelRequests()
        {
            _owner._canceled.Clear();
            Table.CancelAll(_owner._canceled);
            CancelLoads(_owner._canceled);
        }

        /// <summary>Cancels the running loads of some tiles; each load disposes its cancellation when it ends.</summary>
        /// <param name="keys">The tiles.</param>
        private void CancelLoads(List<MapTileKey> keys)
        {
            foreach (var key in keys)
            {
                if (_tickets.Remove(key, out var ticket) && _loads.TryGetValue(ticket, out var load))
                {
                    load.Cancellation.Cancel();
                    _owner._cancels++;
                }
            }
        }

        /// <summary>One running load.</summary>
        /// <param name="Key">The tile.</param>
        /// <param name="Cancellation">Its cancellation.</param>
        private readonly record struct Load(MapTileKey Key, CancellationTokenSource Cancellation);
    }
}
