// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Adapts one immutable regional layer to bounded Shared map tiles with explicit input and buffer ownership.</summary>
/// <remarks>The consuming viewer owns scheduling and cache budgets. This producer owns admitted request lifetimes;
/// it renders directly into each final 256-pixel tile and never prepares or crops a complete level raster.</remarks>
public sealed class RegionalMapRasterTileSource : IMapRasterTileLeaseSource, IAsyncDisposable
{
    private const int TileSize = 256;
    private const int TileBytes = TileSize * TileSize * 4;
    private readonly Lock _gate = new();
    private readonly Action<int, int, int, int, Memory<byte>, CancellationToken> _renderRegion;
    private readonly Func<IAsyncDisposable> _acquireSourceLease;
    private readonly CancellationToken _sourceCancellation;
    private readonly CancellationTokenSource _stop = new();
    private readonly RetainedAsyncDisposal _retainedInputs = new();
    private readonly HashSet<Task> _loads = [];
    private readonly MapTileLevel _level;
    private bool _stopping;
    private Task? _disposeTask;

    /// <summary>Captures original image dimensions, direct regional rendering and per-request source retention.</summary>
    /// <param name="width">Positive original pixel width, excluding right-edge tile padding.</param>
    /// <param name="height">Positive original pixel height, excluding bottom-edge tile padding.</param>
    /// <param name="generation">The immutable source/layer generation used by the tile cache.</param>
    /// <param name="renderRegion">Renders a packed RGBA8 region directly into the borrowed final tile buffer.</param>
    /// <param name="acquireSourceLease">Acquires one unique existing input lease before each producer is queued.</param>
    /// <param name="sourceCancellation">The original source generation's cancellation token, borrowed without disposal.</param>
    /// <exception cref="ArgumentNullException">The regional callback or retention factory is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An original or padded pixel dimension is invalid.</exception>
    /// <remarks>The callback receives left, top, width, height, destination and cancellation. It must permit concurrent
    /// requests with separate destinations, render directly without preparing a complete image, and initialize every
    /// requested pixel as straight-alpha RGBA8. Pixels beyond the original right/bottom edges must be transparent black.
    /// The factory must return a distinct asynchronously disposable lease for each request and permit its release after
    /// worker completion. The containing workflow retains this producer until DisposeAsync succeeds, then releases its
    /// root source lease. No alignment with another layer or a 3D world is inferred.</remarks>
    public RegionalMapRasterTileSource(int width, int height, long generation,
        Action<int, int, int, int, Memory<byte>, CancellationToken> renderRegion,
        Func<IAsyncDisposable> acquireSourceLease, CancellationToken sourceCancellation = default)
    {
        ArgumentNullException.ThrowIfNull(renderRegion);
        ArgumentNullException.ThrowIfNull(acquireSourceLease);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (((long)width + TileSize - 1) / TileSize * TileSize > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Original pixel width exceeds the padded tile domain.");
        }
        if (((long)height + TileSize - 1) / TileSize * TileSize > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Original pixel height exceeds the padded tile domain.");
        }
        _renderRegion = renderRegion;
        _acquireSourceLease = acquireSourceLease;
        _sourceCancellation = sourceCancellation;
        Generation = generation;
        Width = width;
        Height = height;
        _level = new MapTileLevel(new MapPoint(0, 0), TileSize, TileSize, TileSize, TileSize, 0, 0,
            (width + TileSize - 1) / TileSize, (height + TileSize - 1) / TileSize);
        Levels = Array.AsReadOnly(new[] { _level });
    }

    /// <summary>Gets the immutable source/layer generation; request cancellation does not rewrite cache identity.</summary>
    public long Generation { get; }

    /// <summary>Gets the single native-density 256-by-256 pixel tile grid.</summary>
    public IReadOnlyList<MapTileLevel> Levels { get; }

    /// <summary>Gets original image width, excluding transparent final-tile padding.</summary>
    public int Width { get; }

    /// <summary>Gets original image height, excluding transparent final-tile padding.</summary>
    public int Height { get; }

    /// <summary>Gets whether an active or failed input release still retains resources.</summary>
    public bool HasPendingCleanup => _retainedInputs.HasPending;

    /// <summary>Uses the existing density admission rule with this source's one native-resolution level.</summary>
    /// <param name="pixelsPerMapUnit">Requested output density; negative values and NaN are invalid.</param>
    /// <returns>The sole level index, zero.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The density is negative or NaN.</exception>
    public int SelectLevel(double pixelsPerMapUnit) => MapTileLevel.SelectCoveringLevel(Levels, pixelsPerMapUnit);

    /// <summary>Produces one independently owned array for callers using the borrowed-raster API.</summary>
    /// <param name="key">An existing level-zero tile, including any right/bottom padding.</param>
    /// <param name="cancellationToken">The current viewport request token.</param>
    /// <returns>A complete straight-alpha tile whose array remains valid independently of source retirement.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The tile does not exist.</exception>
    /// <exception cref="ObjectDisposedException">Adapter shutdown has stopped new admissions.</exception>
    /// <exception cref="OperationCanceledException">The source, request or adapter is canceled before publication.</exception>
    /// <exception cref="Exception">Original decoding, input-acquisition or cleanup failure propagates.</exception>
    public ValueTask<MapRaster?> LoadTileAsync(MapTileKey key, CancellationToken cancellationToken = default)
    {
        ValidateKey(key);
        return AdmitAsync(() => LoadBorrowedAsync(key, cancellationToken));
    }

    /// <summary>Decodes directly into a caller-pool rental and transfers only that completed pixel owner.</summary>
    /// <param name="key">An existing level-zero tile.</param>
    /// <param name="buffers">A request-scoped borrowed allocator; it is never retained or disposed.</param>
    /// <param name="cancellationToken">The current viewport request token.</param>
    /// <returns>A consumer-owned lease with exactly one 256-by-256 RGBA raster.</returns>
    /// <exception cref="ArgumentNullException">The allocator is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The tile does not exist.</exception>
    /// <exception cref="ObjectDisposedException">Adapter shutdown has stopped new admissions.</exception>
    /// <exception cref="OperationCanceledException">The source, request or adapter is canceled before transfer.</exception>
    /// <exception cref="Exception">Original rental, decoding, source or cleanup failure propagates.</exception>
    /// <remarks>The caller owns a returned lease even if cancellation wins concurrently with return. The source
    /// lease has already retired; source cancellation or adapter disposal never reclaims published pixel memory.</remarks>
    public ValueTask<MapRasterTileLease?> LoadTileLeaseAsync(MapTileKey key, MemoryPool<byte> buffers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(buffers);
        ValidateKey(key);
        return AdmitAsync(() => LoadPooledAsync(key, buffers, cancellationToken));
    }

    /// <summary>Stops admission, cancels and joins producers, then explicitly retries retained failed input cleanup.</summary>
    /// <returns>A shared active/successful shutdown task; a failed shutdown remains retryable on the same instance.</returns>
    /// <exception cref="Exception">Stop callbacks or retained source/pixel cleanup fail; the adapter remains reachable for retry.</exception>
    /// <remarks>Request-specific decoding failures remain with their original load tasks. Shutdown observes those
    /// tasks to drain them and reports its own stop/retirement failures. The containing workflow must await successful
    /// completion before releasing its root map source; clearing a viewer alone does not establish drainage.</remarks>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        Task[] loads;
        bool stop;
        lock (_gate)
        {
            if (_disposeTask is { IsFaulted: false, IsCanceled: false })
            {
                return new ValueTask(_disposeTask);
            }
            stop = !_stopping;
            _stopping = true;
            loads = [.. _loads];
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposeTask = completion.Task;
        }
        _ = CompleteDisposalAsync(loads, stop, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Registers the complete producer before callbacks or worker queuing can race with shutdown.</summary>
    /// <typeparam name="T">The existing borrowed-raster or owned-rental result.</typeparam>
    /// <param name="action">The single admitted request, invoked outside the adapter lock.</param>
    /// <returns>The tracked request's complete decode-and-cleanup outcome.</returns>
    /// <exception cref="ObjectDisposedException">Shutdown has stopped admission.</exception>
    private ValueTask<T> AdmitAsync<T>(Func<Task<T>> action)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_stopping, this);
            _loads.Add(completion.Task);
        }
        _ = CompleteLoadAsync(action, completion);
        return new ValueTask<T>(completion.Task);
    }

    /// <summary>Publishes the original request outcome only after every admitted producer and input release finishes.</summary>
    /// <typeparam name="T">The admitted tile result.</typeparam>
    /// <param name="action">The original decode-and-cleanup action.</param>
    /// <param name="completion">The task registered before the action starts.</param>
    /// <returns>Completion after outcome publication and tracking removal.</returns>
    private async Task CompleteLoadAsync<T>(Func<Task<T>> action, TaskCompletionSource<T> completion)
    {
        try { completion.TrySetResult(await action().ConfigureAwait(false)); }
        catch (Exception failure) { completion.TrySetException(failure); }
        finally
        {
            lock (_gate) _loads.Remove(completion.Task);
        }
    }

    /// <summary>Renders into the one independently owned array used by the borrowed-raster contract.</summary>
    /// <param name="key">The validated tile key.</param>
    /// <param name="cancellationToken">The original request token.</param>
    /// <returns>The completed raster after its original source lease has retired.</returns>
    private async Task<MapRaster?> LoadBorrowedAsync(MapTileKey key, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_sourceCancellation, cancellationToken, _stop.Token);
        var token = linked.Token;
        token.ThrowIfCancellationRequested();
        var pixels = new byte[TileBytes];
        await RenderAsync(key, pixels, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return new MapRaster(new DecodedImage(TileSize, TileSize, pixels), _level.GetTileBounds(key.Column, key.Row))
        {
            Alpha = MapRasterAlpha.Straight
        };
    }

    /// <summary>Renders into the final pool rental and retires any unpublished rental on every failure.</summary>
    /// <param name="key">The validated tile key.</param>
    /// <param name="buffers">The allocator borrowed only during this request.</param>
    /// <param name="cancellationToken">The original request token.</param>
    /// <returns>The completed consumer-owned rental after original source retirement.</returns>
    private async Task<MapRasterTileLease?> LoadPooledAsync(MapTileKey key, MemoryPool<byte> buffers,
        CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_sourceCancellation, cancellationToken, _stop.Token);
        var token = linked.Token;
        token.ThrowIfCancellationRequested();
        IMemoryOwner<byte>? rental = null;
        try
        {
            rental = buffers.Rent(TileBytes);
            var pixels = rental.Memory[..TileBytes];
            await RenderAsync(key, pixels, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var lease = new MapRasterTileLease(rental, TileSize, TileSize,
                _level.GetTileBounds(key.Column, key.Row), MapRasterAlpha.Straight);
            rental = null;
            return lease;
        }
        catch (Exception failure)
        {
            if (rental is not null)
            {
                var cleanup = _retainedInputs.Own(new MediaInputOwner(new MapRasterBufferRetirement(rental)))!;
                try { await cleanup.DisposeAsync().ConfigureAwait(false); }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Map tile preparation and pixel cleanup failed.", failure, cleanupFailure);
                }
            }
            throw;
        }
    }

    /// <summary>Acquires existing source retention before queuing direct regional decoding and releases it after the worker.</summary>
    /// <param name="key">The validated original pixel tile.</param>
    /// <param name="destination">The final exact packed tile buffer, borrowed by the worker until it drains.</param>
    /// <param name="token">The linked source, request and adapter-stop cancellation.</param>
    /// <returns>Completion after direct decoding and the retained source's release attempt.</returns>
    /// <remarks>Shared's owning cleanup preserves the original decode failure first when source release also fails,
    /// and retains failed cleanup for explicit adapter disposal without repeating the decoder.</remarks>
    private async Task RenderAsync(MapTileKey key, Memory<byte> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var sourceLease = _acquireSourceLease() ??
            throw new InvalidOperationException("The map source retention factory supplied no lease.");
        await _retainedInputs.RunOwnedAsync(async () =>
        {
            token.ThrowIfCancellationRequested();
            await Task.Run(() => _renderRegion(key.Column * TileSize, key.Row * TileSize,
                TileSize, TileSize, destination, token), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }, sourceLease).ConfigureAwait(false);
    }

    /// <summary>Rejects keys outside the single declared tile grid before acquiring inputs or allocating pixels.</summary>
    /// <param name="key">The caller's requested level, column and row.</param>
    /// <exception cref="ArgumentOutOfRangeException">The key does not name an existing level-zero tile.</exception>
    private void ValidateKey(MapTileKey key)
    {
        if (key.Level != 0 || !_level.Contains(key.Column, key.Row))
        {
            throw new ArgumentOutOfRangeException(nameof(key));
        }
    }

    /// <summary>Drains all earlier admitted tasks before retrying failed owners and completing the published shutdown marker.</summary>
    /// <param name="loads">Only tasks admitted before new requests were stopped.</param>
    /// <param name="stop">Whether this is the first shutdown attempt and owns stop cancellation/disposal.</param>
    /// <param name="completion">The shutdown task already visible to concurrent and reentrant callers.</param>
    /// <returns>Completion after cancellation, drainage and one explicit failed-cleanup snapshot.</returns>
    private async Task CompleteDisposalAsync(Task[] loads, bool stop, TaskCompletionSource completion)
    {
        try
        {
            List<Exception> failures = [];
            if (stop)
            {
                try { await _stop.CancelAsync().ConfigureAwait(false); }
                catch (Exception failure) { failures.Add(failure); }
            }
            // Each requester retains its original error; shutdown must nevertheless drain every producer.
            await Task.WhenAll(loads).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            try { await _retainedInputs.RetryFailedAsync().ConfigureAwait(false); }
            catch (Exception failure) { failures.Add(failure); }
            if (_retainedInputs.HasPending && failures.Count == 0)
            {
                failures.Add(new InvalidOperationException("Map tile input retirement remains incomplete."));
            }
            if (stop)
            {
                try { _stop.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count == 1)
            {
                ExceptionDispatchInfo.Capture(failures[0]).Throw();
            }
            if (failures.Count > 1)
            {
                throw new AggregateException("Map tile source shutdown failed.", failures);
            }
            completion.TrySetResult();
        }
        catch (Exception failure) { completion.TrySetException(failure); }
    }
}
