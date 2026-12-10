using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Retains one source decoder until its bounded worker finishes.</summary>
internal sealed class ThumbnailSession<TReference> : IDisposable, IAsyncDisposable where TReference : notnull
{
    private readonly CancellationTokenRegistration _sourceCancellation;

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
                work(session, item);
                return ValueTask.CompletedTask;
            }, true, cancellationToken, maximumCacheEntries, maximumCacheBytes, dropped)
    {
    }

    internal ThumbnailSession(Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> decode,
        Func<ThumbnailSession<TReference>, ThumbnailItem<TReference>, ValueTask> work, bool dedicatedThread,
        CancellationToken cancellationToken, int maximumCacheEntries, long maximumCacheBytes,
        Action<ThumbnailItem<TReference>>? dropped)
    {
        Cache = new BoundedLruCache<TReference, ThumbnailContent?>(maximumCacheEntries, maximumCacheBytes,
            static content => content?.EstimatedCacheBytes ?? 1);
        Decode = decode;
        var drop = (ThumbnailItem<TReference> item) =>
        {
            item.EndRequest(Identity);
            dropped?.Invoke(item);
        };
        Worker = dedicatedThread
            ? new NewestFirstWorker<ThumbnailItem<TReference>>(
                (item, _) => work(this, item).GetAwaiter().GetResult(), 512, drop, static item => item.ViewRank)
            : NewestFirstWorker<ThumbnailItem<TReference>>.CreateAsync(
                (item, _) => work(this, item), 512, drop, static item => item.ViewRank);
        _sourceCancellation = cancellationToken.Register(Worker.Cancel);
    }

    /// <summary>
    ///     The adapter's decode-and-fit operation, including immutable diagnostics; null is an unsupported or malformed
    ///     result, and a declined content is the producer's deliberate refusal.
    /// </summary>
    /// <remarks>The token it receives is its decode's own, linked to <see cref="Token" />.</remarks>
    public Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> Decode { get; }

    /// <summary>An independent source-generation marker that remains safe for a reused tile to retain.</summary>
    public object Identity { get; } = new();

    /// <summary>
    ///     The queue shared across formats, served in view order: tiles in view from the top row, then the nearest
    ///     tiles kept ready outside the view; equal places, and tiles no gallery has placed, are served newest first.
    /// </summary>
    public NewestFirstWorker<ThumbnailItem<TReference>> Worker { get; }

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
        Worker.Cancel();
        await _sourceCancellation.DisposeAsync().ConfigureAwait(false);
        await Worker.DisposeAsync().ConfigureAwait(false);
        Cache.Clear();
    }

    /// <summary>Drains work before releasing the captured decoder and cache.</summary>
    public void Dispose()
    {
        _sourceCancellation.Dispose();
        Worker.Dispose();
        Cache.Clear();
    }
}
