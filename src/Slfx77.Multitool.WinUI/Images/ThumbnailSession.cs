using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Retains one source decoder until all its bounded work finishes.</summary>
internal sealed class ThumbnailSession<TReference> : IDisposable, IAsyncDisposable where TReference : notnull
{
    private const int QueueCapacity = 512;
    private readonly Action<ThumbnailItem<TReference>> _drop;
    private readonly Func<TReference, ThumbnailWorkClass>? _selectWorkClass;
    private readonly Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>>? _pictureMediaFallback;
    private readonly CancellationTokenRegistration _sourceCancellation;
    private readonly NewestFirstWorker<WorkItem>[] _workers;

    internal readonly record struct WorkItem(
        ThumbnailItem<TReference> Item, ThumbnailWorkClass WorkClass, bool UseMediaFallback = false);

    /// <summary>Creates one result cache and worker for a decoder captured from an exact source snapshot.</summary>
    /// <param name="decode">The source-owned thumbnail producer.</param>
    /// <param name="work">The existing realization and publication pipeline.</param>
    /// <param name="cancellationToken">Source replacement cancellation.</param>
    /// <param name="maximumCacheEntries">Positive per-source resident result limit, artwork included.</param>
    /// <param name="maximumCacheBytes">Positive estimated pixel, diagnostic and metadata byte limit.</param>
    /// <param name="dropped">
    ///     Told, on any thread, of each tile whose queued request the worker discarded unserved, after the request ended.
    /// </param>
    public ThumbnailSession(Func<TReference, int, CancellationToken, ThumbnailContent?> decode,
        Action<ThumbnailSession<TReference>, ThumbnailItem<TReference>> work, CancellationToken cancellationToken,
        int maximumCacheEntries = 1024, long maximumCacheBytes = 32L * 1024 * 1024,
        Action<ThumbnailItem<TReference>>? dropped = null)
        : this((reference, pixels, token) => ValueTask.FromResult(decode(reference, pixels, token)),
            (session, item) =>
            {
                work(session, item.Item);
                return ValueTask.CompletedTask;
            }, true, cancellationToken, maximumCacheEntries, maximumCacheBytes, dropped)
    {
    }

    internal ThumbnailSession(Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> decode,
        Func<ThumbnailSession<TReference>, WorkItem, ValueTask> work, bool dedicatedThread,
        CancellationToken cancellationToken, int maximumCacheEntries, long maximumCacheBytes,
        Action<ThumbnailItem<TReference>>? dropped, Func<TReference, ThumbnailWorkClass>? selectWorkClass = null,
        Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>>? pictureMediaFallback = null)
    {
        Cache = new BoundedLruCache<TReference, ThumbnailContent?>(maximumCacheEntries, maximumCacheBytes,
            static content => content?.EstimatedCacheBytes ?? 1);
        Decode = decode;
        _selectWorkClass = selectWorkClass;
        _pictureMediaFallback = pictureMediaFallback;
        _drop = item =>
        {
            item.EndRequest(Identity);
            dropped?.Invoke(item);
        };
        _workers = selectWorkClass is null
            ? [dedicatedThread
                ? new NewestFirstWorker<WorkItem>(
                    // A source-backed ValueTask may reject GetResult until it completes. Keep the
                    // dedicated worker and its decoder alive through that completion.
                    (item, _) => work(this, item).AsTask().GetAwaiter().GetResult(), QueueCapacity,
                    item => _drop(item.Item), static item => item.Item.ViewRank)
                : CreateWorker(QueueCapacity)]
            : [CreateWorker(QueueCapacity / 2), CreateWorker(QueueCapacity / 4), CreateWorker(QueueCapacity / 4)];
        _sourceCancellation = cancellationToken.Register(CancelWorkers);

        NewestFirstWorker<WorkItem> CreateWorker(int queueCapacity) =>
            NewestFirstWorker<WorkItem>.CreateAsync(
                (item, _) => work(this, item), queueCapacity, item => _drop(item.Item), static item => item.Item.ViewRank);
    }

    /// <summary>
    ///     The adapter's decode-and-fit operation, including immutable diagnostics; null is an unsupported or malformed
    ///     result, and a declined content is the producer's deliberate refusal.
    /// </summary>
    /// <remarks>The token it receives is its decode's own, linked to <see cref="Token" />.</remarks>
    private Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> Decode { get; }

    internal ValueTask<ThumbnailContent?> DecodeAsync(WorkItem work, int pixels, CancellationToken token) =>
        work.UseMediaFallback
            ? _pictureMediaFallback!(work.Item.Reference, pixels, token)
            : Decode(work.Item.Reference, pixels, token);

    /// <summary>An independent source-generation marker that remains safe for a reused tile to retain.</summary>
    public object Identity { get; } = new();

    /// <summary>
    ///     The queue shared across formats, served in view order: tiles in view from the top row, then the nearest
    ///     tiles kept ready outside the view; equal places, and tiles no gallery has placed, are served newest first.
    /// </summary>
    private NewestFirstWorker<WorkItem> Worker => _workers[0];

    /// <summary>Counts pending and active requests across the source's workers.</summary>
    internal int WaitingCount => _workers.Sum(static worker => worker.PendingCount + worker.InFlight);

    /// <summary>Admits a tile to the worker selected for its exact source reference.</summary>
    internal bool Enqueue(ThumbnailItem<TReference> item)
    {
        if (_selectWorkClass is null)
        {
            return Worker.Enqueue(new WorkItem(item, ThumbnailWorkClass.Picture));
        }

        try
        {
            var workClass = _selectWorkClass(item.Reference);
            var lane = (int)workClass;
            if ((uint)lane >= (uint)_workers.Length)
            {
                throw new InvalidOperationException("The thumbnail producer selected an unknown work class.");
            }

            return _workers[lane].Enqueue(new WorkItem(item, workClass));
        }
        catch
        {
            _drop(item);
            throw;
        }
    }

    /// <summary>Transfers a picture miss to Media while keeping the original request pending.</summary>
    /// <returns>Whether the source's configured fallback took responsibility for this picture miss.</returns>
    internal bool TrySchedulePictureMediaFallback(WorkItem work)
    {
        if (_pictureMediaFallback is null || work.WorkClass != ThumbnailWorkClass.Picture)
        {
            return false;
        }

        var fallback = new WorkItem(work.Item, ThumbnailWorkClass.Media, UseMediaFallback: true);
        if (!_workers[(int)ThumbnailWorkClass.Media].Enqueue(fallback))
        {
            _drop(work.Item);
        }

        return true;
    }

    /// <summary>
    ///     The session's entry- and byte-bounded cache of fitted artwork, negative and declined results, held in memory
    ///     only.
    /// </summary>
    public BoundedLruCache<TReference, ThumbnailContent?> Cache { get; }

    /// <summary>The token retired with this source snapshot; every decode's own token is linked to it.</summary>
    public CancellationToken Token => Worker.CancellationToken;

    /// <summary>Requests cancellation and asynchronously drains work before releasing the captured decoder and cache.</summary>
    /// <returns>Completion after the active callback and source-cancellation callback have returned.</returns>
    /// <remarks>Cancellation callbacks execute synchronously. They must not wait for worker disposal or UI dispatch.</remarks>
    public async ValueTask DisposeAsync()
    {
        CancelWorkers();
        await _sourceCancellation.DisposeAsync().ConfigureAwait(false);
        if (_workers.Length == 1)
        {
            await Worker.DisposeAsync().ConfigureAwait(false);
        }
        else
        {
            await Task.WhenAll(_workers.Select(static worker => worker.DisposeAsync().AsTask())).ConfigureAwait(false);
        }

        Cache.Clear();
    }

    /// <summary>Drains work before releasing the captured decoder and cache.</summary>
    public void Dispose()
    {
        if (_workers.Length != 1)
        {
            DisposeAsync().AsTask().GetAwaiter().GetResult();
            return;
        }

        _sourceCancellation.Dispose();
        Worker.Dispose();
        Cache.Clear();
    }

    private void CancelWorkers()
    {
        foreach (var worker in _workers)
        {
            worker.Cancel();
        }
    }
}
