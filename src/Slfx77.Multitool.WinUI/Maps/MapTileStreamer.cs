// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Maps;
using Windows.Graphics.DirectX;
using TileRequest = Slfx77.Multitool.WinUI.Maps.MapTileUploadMailbox<Slfx77.Multitool.Core.Maps.MapTileKey, Slfx77.Multitool.WinUI.Maps.MapTileUploadLease>.Request;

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
///         worker premultiplies a straight-alpha tile into a pooled array uploaded as B8G8R8A8, and hands exact
///         premultiplied or opaque bytes on unchanged (<see cref="MapTileUploadLease" />), so the UI thread
///         never converts a tile. A load that throws, other than by its own cancellation, leaves its tile empty or on its
///         stand-in, is counted, and is not retried until the source's generation changes; it never reaches the map
///         control's error state.
///     </para>
///     <para>
///         Loaded tiles queue on the UI thread, where a <see cref="DispatcherQueueTimer" /> uploads at most a tick's
///         budget (<see cref="MapTileUploadBudget" />) every <see cref="MapTileStreamingOptions.UploadInterval" />, then
///         asks for one redraw. The timer starts with the first queued tile and stops whenever the queue empties. An
///         upload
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
    private readonly MapTileBufferPool _buffers;
    private readonly List<long> _coarserStandIns = [];
    private readonly DispatcherQueue _dispatcher;
    private readonly List<long> _finerStandIns = [];
    private readonly Action _invalidate;
    private readonly Dictionary<IMapRasterTileSource, TiledLayer> _layers = new(ReferenceEqualityComparer.Instance);
    private readonly MapTileUploadMailbox<MapTileKey, MapTileUploadLease> _mailbox = new();
    private readonly List<long> _queuedBytes = [];
    private readonly List<KeyValuePair<MapTileKey, MapTileUploadLease>> _uploads = [];
    private bool _active = true;
    private MapTileUploadBudget _budget;
    private long _cancels;
    private CanvasDevice? _device;
    private long _dispatchFailures;
    private bool _disposed;
    private long _emptyTicks;
    private long _failures;
    private long _frame;
    private int _gen2AtReset;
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
    private long _resetVersion;
    private bool _resetting;
    private long _ticks;
    private DispatcherQueueTimer? _timer;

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
        _buffers = new MapTileBufferPool(options.MaximumRetainedTileBufferBytes, options.MaximumRetainedTileBuffers);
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
            _buffers.Reset(_active, value.MaximumRetainedTileBufferBytes, value.MaximumRetainedTileBuffers);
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

            var pool = _buffers.Diagnostics;
            return new MapTileStreamDiagnostics
            {
                Active = _active, FrameId = _frame, Loads = _loads, Cancels = _cancels, Failures = _failures,
                LastFailure = _lastFailure,
                InFlight = _mailbox.Reservations, ActualWorkers = _mailbox.Workers,
                PendingCompletions = _mailbox.Pending, PoolIdleBytes = pool.IdleBytes,
                PoolIdleArrays = pool.IdleArrays, PoolLiveBytes = pool.LiveBytes, PoolLiveArrays = pool.LiveArrays,
                PoolAllocatedBytes = pool.AllocatedBytes, PoolAllocatedArrays = pool.AllocatedArrays,
                PoolReuses = pool.Reuses, PoolSourceRents = pool.SourceRents, PoolScratchRents = pool.ScratchRents,
                BorrowedSourceLogicalBytes = pool.BorrowedLogicalBytes,
                ExternalOwnedSourceLogicalBytes = pool.ExternalOwnedLogicalBytes,
                FailedOwnerReleases = pool.ReleaseFailures + _mailbox.ReleaseFailures,
                CancellationFailures = _mailbox.CancellationFailures,
                DispatchFailures = Interlocked.Read(ref _dispatchFailures), Queued = queued, Ticks = _ticks,
                EmptyTicks = _emptyTicks,
                LastTickUploads = _lastTickUploads, LastTickBytes = _lastTickBytes,
                LargestTickUploads = _largestTickUploads, LargestTickBytes = _largestTickBytes,
                UiThreadConversions = pool.UiConversions,
                WorkerConversions = pool.WorkerConversions, CachedTiles = cachedTiles,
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
        _buffers.Dispose();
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
        if (_disposed || _resetting || !_active)
        {
            return null;
        }

        if (!_layers.TryGetValue(source, out var layer))
        {
            layer = new TiledLayer(this, source);
            _layers.Add(source, layer);
        }

        layer.Plan(view, extent, devicePixelsPerDip);
        return layer.Retired || _disposed || !_active || _resetting ? null : layer;
    }

    /// <summary>Ends a frame: layers it did not draw stop streaming, the timer follows the queue, and loads start.</summary>
    internal void EndFrame()
    {
        if (_disposed)
        {
            return;
        }

        foreach (var layer in _layers.Values.ToArray())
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
        _buffers.Reset(false, _options.MaximumRetainedTileBufferBytes, _options.MaximumRetainedTileBuffers);
        foreach (var layer in _layers.Values.ToArray())
        {
            layer.Hide();
        }

        UpdateTimer();
    }

    /// <summary>Lets the next frame stream again.</summary>
    internal void Activate()
    {
        if (_disposed || _resetting || _active)
        {
            return;
        }

        _active = true;
        _buffers.Reset(true, _options.MaximumRetainedTileBufferBytes, _options.MaximumRetainedTileBuffers);
    }

    /// <summary>
    ///     Retires every layer, pins included, stops the timer and restarts the counters. The loads still running keep
    ///     their workers until they end, so they stay counted in flight and no new load starts beside them.
    /// </summary>
    internal void Reset()
    {
        if (_resetting || _disposed)
        {
            return;
        }

        _resetting = true;
        _resetVersion++;
        var retiring = _layers.Values.ToArray();
        _layers.Clear();
        _buffers.Reset(_active, _options.MaximumRetainedTileBufferBytes, _options.MaximumRetainedTileBuffers, true);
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
        _gen2AtReset = GC.CollectionCount(2);
        try
        {
            foreach (var layer in retiring)
            {
                layer.Retire();
            }

            _mailbox.RetireAll();
        }
        finally
        {
            _resetting = false;
        }
    }

    /// <summary>Loads and prepares on a worker; the dispatcher receives only the request identity.</summary>
    /// <param name="request">The exact layer/key/ticket and its two admission permits.</param>
    /// <param name="buffers">The source and scratch capabilities captured in the dispatch epoch.</param>
    private async Task LoadAsync(TileRequest request, MapTileBufferPool.RequestBuffers buffers)
    {
        var layer = (TiledLayer)request.Context;
        var token = request.Token;
        MapRasterTileLease? sourceOwner = null;
        MapTileUploadLease? arrival = null;
        Exception? error = null;
        var canceled = false;
        try
        {
            try
            {
                token.ThrowIfCancellationRequested();
                MapRaster? raster;
                if (layer.Source is IMapRasterTileLeaseSource owned)
                {
                    try
                    {
                        sourceOwner = await owned.LoadTileLeaseAsync(request.Key, buffers.Source, token)
                            .ConfigureAwait(false);
                    }
                    finally
                    {
                        buffers.Source.Dispose();
                    } // Closed before publishing either result or failure.

                    token.ThrowIfCancellationRequested();
                    raster = sourceOwner?.Raster;
                }
                else
                {
                    raster = await layer.Source.LoadTileAsync(request.Key, token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                }

                if (raster is null)
                {
                    arrival = MapTileUploadLease.Empty(_buffers);
                }
                else
                {
                    var transferred = sourceOwner;
                    sourceOwner = null; // Prepare consumes it on success and failure.
                    arrival = MapTileUploadLease.Prepare(raster, transferred, _buffers, buffers.Scratch, token);
                    if (arrival.Converted)
                    {
                        buffers.RecordConversion(_dispatcher.HasThreadAccess);
                    }
                }
            }
            catch (Exception exception)
            {
                error = exception;
                canceled = token.IsCancellationRequested;
            }

            if (_mailbox.Register(request, arrival, error, canceled))
            {
                arrival = null;
                if (!_dispatcher.TryEnqueue(() => Deliver(request)))
                {
                    Interlocked.Increment(ref _dispatchFailures);
                    _mailbox.Retire(request);
                }
            }
        }
        catch (Exception)
        {
            Interlocked.Increment(ref _dispatchFailures);
            _mailbox.Retire(request);
        }
        finally
        {
            _buffers.Release(sourceOwner);
            _mailbox.Release(arrival);
            buffers.Dispose();
            _mailbox.WorkerFinished(request);
            // A callback may have handed off before this finally. Its reservation stayed held until now.
            try
            {
                if (!_dispatcher.TryEnqueue(DispatchLoads))
                {
                    Interlocked.Increment(ref _dispatchFailures);
                }
            }
            catch (Exception)
            {
                Interlocked.Increment(ref _dispatchFailures);
            }
        }
    }

    /// <summary>Claims an exact completion, transferring to the table or releasing before terminal acknowledgement.</summary>
    /// <param name="request">A non-owning identity; stale closures retain no pixels.</param>
    private void Deliver(TileRequest request)
    {
        var layer = (TiledLayer)request.Context;
        layer.EndLoad(request);
        if (!_mailbox.TryClaim(request, out var completion))
        {
            DispatchLoads();
            return;
        }

        var arrival = completion!.Arrival;
        try
        {
            if (!_disposed && !layer.Retired)
            {
                if (completion.Error is { } exception)
                {
                    if (layer.Table.End(request.Key, request.Ticket, exception, completion.Canceled) ==
                        MapTileRequestTable<MapTileKey, MapTileUploadLease>.LoadOutcome.Failed)
                    {
                        RecordFailure(exception);
                    }
                }
                else if (arrival is not null && layer.Table.Arrive(request.Key, request.Ticket, arrival))
                {
                    arrival = null;
                    UpdateTimer();
                }
            }
        }
        finally
        {
            _mailbox.Release(arrival);
            _mailbox.Complete(request);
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
        if (_disposed || _resetting || !_active)
        {
            return;
        }

        foreach (var layer in _layers.Values.ToArray())
        {
            while (_mailbox.Reservations < _options.WorkerCount && _mailbox.Workers < _options.WorkerCount &&
                   layer.Table.TryStart(out var key, out var ticket))
            {
                if (!_mailbox.TryStart(layer, key, ticket, _options.WorkerCount, out var request))
                {
                    // Only this UI thread starts requests; worker threads only release permits.
                    throw new InvalidOperationException("Tile dispatch admission changed unexpectedly.");
                }

                layer.AddLoad(request!);
                _loads++;
                MapTileBufferPool.RequestBuffers? buffers = null;
                try
                {
                    buffers = _buffers.OpenRequest();
                    var captured = buffers;
                    _ = Task.Run(() => LoadAsync(request!, captured), CancellationToken.None);
                }
                catch
                {
                    buffers?.Dispose();
                    _mailbox.Retire(request!);
                    _mailbox.WorkerFinished(request!);
                    layer.EndLoad(request!);
                    throw;
                }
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
        var resetVersion = _resetVersion;
        _queuedBytes.Clear();
        foreach (var layer in _layers.Values.ToArray())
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
        foreach (var layer in _layers.Values.ToArray())
        {
            if (_resetVersion != resetVersion || layer.Retired)
            {
                break;
            }

            if (remaining == 0)
            {
                break;
            }

            _uploads.Clear();
            remaining -= layer.Table.Dequeue(remaining, _uploads);
            try
            {
                foreach (var (key, arrival) in _uploads)
                {
                    if (Upload(layer, key, arrival))
                    {
                        uploads++;
                        bytes += arrival.Bytes;
                    }
                }
            }
            finally
            {
                // Release all dequeued arrivals even if an earlier upload aborts the tick.
                foreach (var item in _uploads)
                {
                    _mailbox.Release(item.Value);
                }

                _uploads.Clear();
            }
        }

        _uploads.Clear();
        if (_resetVersion != resetVersion)
        {
            return;
        }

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
    private bool Upload(TiledLayer layer, MapTileKey key, MapTileUploadLease arrival)
    {
        var pinned = layer.PinKey is { } pin && pin == key;
        if (arrival.Pixels is not { } pixels)
        {
            layer.Cache.AddOwned(key, null, 0, pinned);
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
                arrival.RedFirst
                    ? DirectXPixelFormat.R8G8B8A8UIntNormalized
                    : DirectXPixelFormat.B8G8R8A8UIntNormalized,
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

        layer.Cache.AddOwned(key, bitmap, arrival.Bytes, pinned);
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

    /// <summary>
    ///     One tiled layer's streaming state: its plan for the current frame, its requests, its loads and its cache, under a
    ///     cap of its own.
    /// </summary>
    internal sealed class TiledLayer
    {
        private readonly Func<MapTileKey, bool> _isCached;
        private readonly MapTileStreamer _owner;
        private readonly Dictionary<MapTileKey, TileRequest> _tickets = [];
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
            Table = new MapTileRequestTable<MapTileKey, MapTileUploadLease>(owner._mailbox.Release);
            Cache = new MapTileCache<MapTileKey, CanvasBitmap>(owner._options.MinimumCacheBytes,
                owner._options.MaximumCachedTiles, static bitmap => bitmap.Dispose());
            _isCached = Cache.Contains;
        }

        /// <summary>Gets the tile source.</summary>
        internal IMapRasterTileSource Source { get; }

        /// <summary>Gets the GPU tile cache of the current generation.</summary>
        internal MapTileCache<MapTileKey, CanvasBitmap> Cache { get; }

        /// <summary>Gets the request table of the current generation.</summary>
        internal MapTileRequestTable<MapTileKey, MapTileUploadLease> Table { get; }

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
            if (Retired)
            {
                return;
            }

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
            if (Retired)
            {
                return;
            }

            Retired = true;
            CancelRequests();
            var retiring = _tickets.Values.ToArray();
            _tickets.Clear();
            foreach (var request in retiring)
            {
                _owner._mailbox.Retire(request);
            }

            Cache.Clear();
        }

        /// <summary>Records an admitted request; its cancellation belongs to the mailbox.</summary>
        internal void AddLoad(TileRequest request)
        {
            _tickets.Add(request.Key, request);
        }

        /// <summary>Forgets only this exact request, never a replacement for its key.</summary>
        internal void EndLoad(TileRequest request)
        {
            if (_tickets.TryGetValue(request.Key, out var current) && ReferenceEquals(current, request))
            {
                _tickets.Remove(request.Key);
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
            var canceled = new List<MapTileKey>();
            Table.SetGeneration(generation, canceled);
            CancelLoads(canceled);
            if (Retired)
            {
                return;
            }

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

            var canceled = new List<MapTileKey>();
            Table.Retain(_wanted, canceled);
            CancelLoads(canceled);
        }

        /// <summary>Cancels every request: pending and queued ones leave, running loads are canceled, failures stay.</summary>
        private void CancelRequests()
        {
            var canceled = new List<MapTileKey>();
            Table.CancelAll(canceled);
            CancelLoads(canceled);
        }

        /// <summary>Cancels the running loads of some tiles; each load disposes its cancellation when it ends.</summary>
        /// <param name="keys">The tiles.</param>
        private void CancelLoads(List<MapTileKey> keys)
        {
            var resetVersion = _owner._resetVersion;
            var retiring = new List<TileRequest>(keys.Count);
            foreach (var key in keys)
            {
                if (_tickets.Remove(key, out var request))
                {
                    retiring.Add(request);
                }
            }

            // Detach every old ticket before callbacks can introduce a replacement for one of these keys.
            foreach (var request in retiring)
            {
                _owner._mailbox.Retire(request);
                if (!_owner._resetting && _owner._resetVersion == resetVersion)
                {
                    _owner._cancels++;
                }
            }
        }
    }
}
