using System.ComponentModel;
using System.Runtime.ExceptionServices;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Runs AWT's bounded thumbnail pipeline with application-owned decoders and exact references.</summary>
/// <remarks>
///     Lifecycle and request methods run on the owning UI thread. Decoders never wait for UI dispatch.
///     Cancellation callbacks execute synchronously and must not wait for this loader's retirement.
///     Cache statistics and pressure trimming may be called from any thread.
///     Each decode receives its own token, linked to the source session's: recycling or resetting its tile cancels it
///     while it runs. A canceled decode is neither cached nor published, even when the decoder ignored the token and
///     returned normally.
///     Every other result, artwork included, is kept in memory within the source's entry and byte limits, so a tile
///     realized again shows its picture without another decode. Nothing here is written to disk.
/// </remarks>
public sealed class ThumbnailLoader<TReference> : IDisposable, IAsyncDisposable where TReference : notnull
{
    private readonly int _cellPixels;
    private readonly double _deviceScale;
    private readonly DispatcherQueue _dispatcher;
    private readonly long _maximumCacheBytes;
    private readonly int _maximumCacheEntries;
    private readonly ThumbnailSessionRegistry<TReference> _sessions = new();
    private readonly ThumbnailWaitingTiles _waiting = new();
    private IAsyncDisposable? _decoderOwner;
    private Task? _disposal;
    private bool _disposed;
    private IAsyncDisposable? _inputOwner;
    private Task _retirement = Task.CompletedTask;
    private int _retirementInvocationDepth;
    private ThumbnailSession<TReference>? _session;

    /// <summary>Creates a loader for one gallery's device-pixel cell size and presentation dispatcher.</summary>
    /// <param name="dispatcher">The owning UI dispatcher used only to publish completed thumbnails.</param>
    /// <param name="cellPixels">Positive decoded thumbnail extent.</param>
    /// <param name="deviceScale">Positive finite scale used by the realized tiles.</param>
    public ThumbnailLoader(DispatcherQueue dispatcher, int cellPixels, double deviceScale)
        : this(dispatcher, cellPixels, deviceScale, 1024)
    {
    }

    /// <summary>Creates a loader with explicit per-source memory limits and the existing bounded request queue.</summary>
    /// <param name="dispatcher">The owning UI dispatcher used only for completed thumbnail publication.</param>
    /// <param name="cellPixels">Positive decoded thumbnail extent.</param>
    /// <param name="deviceScale">Positive finite scale used by the realized tiles.</param>
    /// <param name="maximumCacheEntries">
    ///     Positive resident result limit per source: artwork, negative and declined results each count as one.
    /// </param>
    /// <param name="maximumCacheBytes">
    ///     Positive estimated pixel, diagnostic and metadata byte limit per source, independent of the disk
    ///     cache.
    /// </param>
    /// <param name="decoderOwner">
    ///     Optional exclusive decoder or native capture owner, transferred only when construction
    ///     succeeds.
    /// </param>
    /// <param name="inputOwner">Optional exclusive source lease, transferred only when construction succeeds.</param>
    /// <exception cref="ArgumentNullException">The dispatcher is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit or extent is nonpositive, or the scale is nonfinite.</exception>
    /// <exception cref="ArgumentException">The decoder and input owners are the same instance.</exception>
    /// <remarks>
    ///     Owned resources belong to this loader, across all of its sessions. Clearing or replacing a session
    ///     drains workers but retains these resources; final disposal drains every worker, then the decoder, then
    ///     the input. A failed dependent retirement retains its prerequisites rather than releasing live source data.
    /// </remarks>
    public ThumbnailLoader(DispatcherQueue dispatcher, int cellPixels, double deviceScale,
        int maximumCacheEntries = 1024, long maximumCacheBytes = 32L * 1024 * 1024,
        IAsyncDisposable? decoderOwner = null, IAsyncDisposable? inputOwner = null)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCacheEntries);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCacheBytes);
        if (!double.IsFinite(deviceScale) || deviceScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deviceScale));
        }

        if (decoderOwner is not null && ReferenceEquals(decoderOwner, inputOwner))
        {
            throw new ArgumentException("Thumbnail decoder and input ownership must be distinct.", nameof(inputOwner));
        }

        _dispatcher = dispatcher;
        _cellPixels = cellPixels;
        _deviceScale = deviceScale;
        _maximumCacheEntries = maximumCacheEntries;
        _maximumCacheBytes = maximumCacheBytes;
        _decoderOwner = decoderOwner;
        _inputOwner = inputOwner;
    }

    /// <summary>Gets real resident totals and lifetime lookup/eviction counters, including detached sources awaiting drain.</summary>
    /// <remarks>
    ///     Safe on any thread, including after disposal. Each underlying counter is individually atomic;
    ///     this is not a transactional snapshot across counters or concurrent decoding. Successfully retired
    ///     sources contribute only scalar cumulative counters. Failed retirements remain observed and owned.
    /// </remarks>
    public CacheStatistics CacheStatistics => _sessions.Statistics;

    /// <summary>The number of the current source's thumbnail requests that are queued or being decoded.</summary>
    /// <remarks>
    ///     Safe on any thread. Zero means every request was answered or dropped, though the last answers may still be on
    ///     their way to the UI thread. A queued request of a tile recycled meanwhile counts until the worker skips it.
    /// </remarks>
    public int WaitingCount => Volatile.Read(ref _session)?.WaitingCount ?? 0;

    /// <summary>Stops accepting sessions and asynchronously drains every detached decoder before source release.</summary>
    /// <returns>The current or successful retirement; a later call retries unfinished owner release after failure.</returns>
    /// <remarks>
    ///     Publishes completion before invoking cancellation or disposal callbacks. Failure retains the
    ///     failed owner and every unreleased prerequisite through the exception's retirement-owner entry. Once
    ///     workers have drained successfully, a later call retries only unfinished decoder/input releases.
    ///     A failed worker drain stays fail-closed. Callbacks must not synchronously wait on this task.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        if (_disposal is not null && (!_disposal.IsFaulted || !_retirement.IsCompletedSuccessfully))
        {
            return new ValueTask(_disposal);
        }

        _disposed = true;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = CompleteDisposalAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Releases the current worker and all cached results, artwork included, once.</summary>
    public void Dispose()
    {
        ThrowIfSynchronousRetirementReentry();
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    /// <summary>Trims observed source caches toward one combined resident-byte target without changing realized tiles.</summary>
    /// <param name="targetBytes">Nonnegative total budget for the observed caches; newer sources receive budget first.</param>
    /// <returns>The sum of actual estimated bytes removed by the underlying synchronized caches during this call.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The target is negative.</exception>
    /// <remarks>
    ///     Safe on any thread, without UI dispatch, cancellation or decoding. A concurrent producer may
    ///     repopulate a cache and a newly published session may fall outside this call's snapshot. Zero trims
    ///     every observed cache completely at the time its lock is held. A fully retired loader returns zero.
    /// </remarks>
    public long TrimCacheToBytes(long targetBytes)
    {
        return _sessions.TrimToBytes(targetBytes);
    }

    /// <summary>Publishes a new source before canceling and draining the old source's decoder.</summary>
    /// <param name="decode">
    ///     Returns a fitted, owned RGBA buffer; expected format failures return null. Its token is the decode's own,
    ///     linked to <paramref name="cancellationToken" />.
    /// </param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    public void BeginSession(Func<TReference, int, CancellationToken, DecodedImage?> decode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decode);
        BeginContentSession((reference, pixels, token) =>
        {
            var image = decode(reference, pixels, token);
            return image is null ? null : new ThumbnailContent(image);
        }, cancellationToken);
    }

    /// <summary>Publishes a source whose results, artwork included, are kept in a bounded memory cache.</summary>
    /// <param name="decode">
    ///     Returns fitted pixels and messages, including messages from a persistent image-cache hit; null is
    ///     a negative result and <see cref="ThumbnailContent.Declined" /> a deliberate refusal with its reason. Its token
    ///     is the decode's own, linked to <paramref name="cancellationToken" />.
    /// </param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    /// <remarks>
    ///     Pixels and messages are published under the same source and realization checks; producers never dispatch
    ///     UI updates. Every result is cached, artwork included, within the loader's entry and byte limits. A realized
    ///     tile owns its native bitmap; after recycling, a new request is served from the cached pixels without calling
    ///     the producer. The producer runs again only for a reference the limits evicted, or whose single result is
    ///     larger than the whole byte limit and so was never kept. The cache belongs to this source: replacing or
    ///     clearing the source releases it. A declined result is cached and published as a failure is, but its tile
    ///     shows its declined glyph and reason instead of the failure marker.
    /// </remarks>
    public void BeginContentSession(Func<TReference, int, CancellationToken, ThumbnailContent?> decode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ObjectDisposedException.ThrowIf(_disposed, this);
        ThrowIfSynchronousRetirementReentry();
        ReplaceContentSession((reference, pixels, token) => ValueTask.FromResult(decode(reference, pixels, token)),
            dedicatedThread: true, cancellationToken).GetAwaiter().GetResult();
    }

    /// <summary>Installs an asynchronous source producer and drains the previous source.</summary>
    /// <param name="decode">Produces a fitted thumbnail and optional metadata for an exact reference.</param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    /// <returns>Completion after any previous session drains. Opening the first session completes synchronously.</returns>
    /// <remarks>
    ///     Call on the owning UI thread. The producer runs off that thread and its returned work covers every access
    ///     to the captured source. The producer must finish without waiting for UI dispatch or loader retirement.
    /// </remarks>
    public ValueTask BeginContentSessionAsync(
        Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> decode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new ValueTask(ReplaceContentSession(decode, dedicatedThread: false, cancellationToken));
    }

    /// <summary>Starts a thumbnail source with independently bounded picture, scene and media workers.</summary>
    /// <param name="decode">Produces fitted thumbnails. Calls for different work classes may overlap.</param>
    /// <param name="selectWorkClass">
    ///     Chooses the request's work class from its exact reference. This fast, thread-safe callback must return
    ///     the same class for the same reference throughout the source snapshot, including retries.
    /// </param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    /// <returns>Completion after all workers of the previous source have drained.</returns>
    /// <remarks>Call from the owning UI thread. Producers must finish without waiting for UI dispatch or loader retirement.</remarks>
    public ValueTask BeginContentSessionAsync(
        Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> decode,
        Func<TReference, ThumbnailWorkClass> selectWorkClass, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ArgumentNullException.ThrowIfNull(selectWorkClass);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new ValueTask(ReplaceContentSession(decode, dedicatedThread: false, cancellationToken, selectWorkClass));
    }

    /// <summary>Allows a Picture worker's null result to continue on the bounded Media worker.</summary>
    /// <param name="decode">Produces fitted thumbnails. Calls for different work classes may overlap.</param>
    /// <param name="selectWorkClass">Selects a stable work class using the source's captured metadata.</param>
    /// <param name="pictureMediaFallback">
    ///     Produces the final result for a picture that returned null, using the same exact source occurrence.
    ///     Explicit declines and exceptions retain their ordinary behavior.
    /// </param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    /// <returns>Completion after all workers of the previous source have drained.</returns>
    public ValueTask BeginContentSessionAsync(
        Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> decode,
        Func<TReference, ThumbnailWorkClass> selectWorkClass,
        Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> pictureMediaFallback,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ArgumentNullException.ThrowIfNull(selectWorkClass);
        ArgumentNullException.ThrowIfNull(pictureMediaFallback);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new ValueTask(ReplaceContentSession(decode, dedicatedThread: false, cancellationToken, selectWorkClass,
            pictureMediaFallback));
    }

    private Task ReplaceContentSession(Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>> decode,
        bool dedicatedThread, CancellationToken cancellationToken, Func<TReference, ThumbnailWorkClass>? selectWorkClass = null,
        Func<TReference, int, CancellationToken, ValueTask<ThumbnailContent?>>? pictureMediaFallback = null)
    {
        var next = new ThumbnailSession<TReference>(decode, WorkAsync, dedicatedThread, cancellationToken,
            _maximumCacheEntries, _maximumCacheBytes, _waiting.Dropped, selectWorkClass, pictureMediaFallback);
        _sessions.Add(next);
        var previous = Interlocked.Exchange(ref _session, next);
        _waiting.EndAll();
        return RetireAsync(previous);
    }

    /// <summary>Stops decoding before the source owner releases its resources.</summary>
    public void ClearSession()
    {
        ThrowIfSynchronousRetirementReentry();
        ClearSessionAsync().AsTask().GetAwaiter().GetResult();
    }

    /// <summary>Detaches and requests cancellation before asynchronously waiting for the decoder to finish.</summary>
    /// <returns>Completion of this and all previously detached workers, before their sources may be released.</returns>
    /// <remarks>Cancellation callbacks still execute synchronously; their latency is external to asynchronous worker draining.</remarks>
    public ValueTask ClearSessionAsync()
    {
        var previous = Interlocked.Exchange(ref _session, null);
        _waiting.EndAll();
        return new ValueTask(RetireAsync(previous));
    }

    /// <summary>Retains every detached worker's completion so overlapping clear and shutdown calls drain all work.</summary>
    /// <param name="session">The just-detached session, or null when another clear already detached it.</param>
    /// <returns>The retained worker-drain task, including any previously detached sessions.</returns>
    private Task RetireAsync(ThumbnailSession<TReference>? session)
    {
        if (session is null)
        {
            return _retirement;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _retirement = Task.WhenAll(_retirement, completion.Task);
        _retirementInvocationDepth++;
        try
        {
            // Publish the pending ownership boundary before a cancellation callback can reenter this loader.
            _ = CompleteRetirementAsync(session, completion);
        }
        finally
        {
            _retirementInvocationDepth--;
        }

        return _retirement;
    }

    /// <summary>Completes the already published ownership boundary after session cleanup finishes or fails.</summary>
    /// <param name="session">The detached worker and its cache.</param>
    /// <param name="completion">The completion observed by reentrant and overlapping lifecycle calls.</param>
    /// <returns>Completion after its result has been forwarded without depending on UI dispatch.</returns>
    private async Task CompleteRetirementAsync(ThumbnailSession<TReference> session, TaskCompletionSource completion)
    {
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
            _sessions.CompleteRetirement(session);
            completion.TrySetResult();
        }
        catch (OperationCanceledException exception)
        {
            completion.TrySetCanceled(exception.CancellationToken);
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }

    /// <summary>Rejects synchronous waits initiated by cancellation or disposal callbacks during this loader's own retirement.</summary>
    /// <exception cref="InvalidOperationException">A callback would synchronously wait for its own completion.</exception>
    private void ThrowIfSynchronousRetirementReentry()
    {
        if (_retirementInvocationDepth != 0)
        {
            throw new InvalidOperationException(
                "A thumbnail retirement callback cannot synchronously wait for its own completion.");
        }
    }

    /// <summary>Queues one realized tile without duplicating an existing visual or pending request.</summary>
    /// <remarks>
    ///     A tile of an earlier source is reset first, which also cancels that source's decode for it. Waiting tiles
    ///     are served in the order their gallery shows them: tiles in view from the top row down, then the nearest
    ///     tiles kept ready outside the view. A tile that leaves the view while it waits loses its place to tiles in
    ///     view. A realized tile with a queued request shows its waiting marker until its answer is published.
    /// </remarks>
    public void Request(ThumbnailItem<TReference> item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var session = Volatile.Read(ref _session);
        if (session is null)
        {
            return;
        }

        if (!ReferenceEquals(item.SessionIdentity, session.Identity))
        {
            item.Reset();
            item.SessionIdentity = session.Identity;
        }

        if (item.Thumbnail is not null)
        {
            return;
        }

        if (item.TryBeginRequest(session.Identity) && !session.Enqueue(item))
        {
            item.EndRequest(session.Identity);
            return;
        }

        // Queued now, or an earlier request for this source is still queued or decoding.
        _waiting.Begin(item);
    }

    /// <summary>Releases each dependency only after all of its users are known to have retired.</summary>
    /// <param name="completion">The final retirement marker already visible to reentrant callers.</param>
    /// <returns>Completion after ordered release succeeds or the original failure has been retained.</returns>
    private async Task CompleteDisposalAsync(TaskCompletionSource completion)
    {
        try
        {
            await ClearSessionAsync().ConfigureAwait(false);
            if (_decoderOwner is { } decoder)
            {
                await BeginOwnerRetirement(decoder).ConfigureAwait(false);
                _decoderOwner = null;
            }

            if (_inputOwner is { } input)
            {
                await BeginOwnerRetirement(input).ConfigureAwait(false);
                _inputOwner = null;
            }

            completion.TrySetResult();
        }
        catch (Exception error)
        {
            error.Data["Slfx77.Multitool.Thumbnail.RetirementOwner"] = this;
            completion.TrySetException(error);
        }
    }

    /// <summary>Rejects synchronous self-waiting from an owned resource's disposal callback.</summary>
    /// <param name="owner">The dependent resource whose asynchronous retirement is starting.</param>
    /// <returns>The owner's retirement without holding the callback guard across asynchronous work.</returns>
    private ValueTask BeginOwnerRetirement(IAsyncDisposable owner)
    {
        _retirementInvocationDepth++;
        try
        {
            return owner.DisposeAsync();
        }
        finally
        {
            _retirementInvocationDepth--;
        }
    }

    /// <summary>Skips recycled tiles, then decodes and publishes through two source-generation checks.</summary>
    /// <param name="session">The worker, decoder and bounded cache retained for this exact source generation.</param>
    /// <param name="work">The realized source occurrence and its current work class.</param>
    /// <remarks>
    ///     Expected data and external-decoder failures retain a null cache result until eviction or source refresh, and a
    ///     declined result is retained the same way. Image results keep their fitted RGBA buffers in the session cache
    ///     under the same limits, so a cache hit publishes artwork without decoding. Cancellation never publishes a
    ///     failure marker. A decode its tile canceled is neither cached nor published and a failure it raised is
    ///     obsolete; a tile realized again meanwhile is queued again. Unexpected faults remain observable through the
    ///     worker.
    /// </remarks>
    private async ValueTask WorkAsync(ThumbnailSession<TReference> session, ThumbnailSession<TReference>.WorkItem work)
    {
        var item = work.Item;
        if (!item.IsRealized || !ReferenceEquals(item.SessionIdentity, session.Identity))
        {
            // A tile realized again while this check ran found its request pending and did not queue another.
            Release(session, item);
            return;
        }

        byte[]? bgra = null;
        ThumbnailContent? content = null;
        ThumbnailDecode? decode = null;
        try
        {
            if (!session.Cache.TryGet(item.Reference, out content))
            {
                session.Token.ThrowIfCancellationRequested();
                decode = new ThumbnailDecode(session.Token);
                content = await DecodeAsync(session, work, decode).ConfigureAwait(false);
                session.Token.ThrowIfCancellationRequested();
                // A decoder that ignored or outran its tile's cancellation still produced nothing that tile wants.
                decode.ThrowIfCanceled();
                if (content is null && session.TrySchedulePictureMediaFallback(work))
                {
                    return;
                }

                session.Cache.Set(item.Reference, content);
            }

            if (content?.Image is { } fitted)
            {
                bgra = BitmapHelper.ToPremultipliedBgra(fitted.Pixels.Span);
            }
        }
        catch (OperationCanceledException) when (session.Token.IsCancellationRequested)
        {
            item.EndRequest(session.Identity);
            return;
        }
        catch (Exception) when (decode is { IsCanceled: true })
        {
            Abandon(session, item, decode);
            return;
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or OverflowException
                                          or IOException
                                          or IndexOutOfRangeException or Win32Exception or TimeoutException)
        {
            content = null;
            if (!session.Token.IsCancellationRequested)
            {
                session.Cache.Set(item.Reference, null);
            }
        }

        if (session.Token.IsCancellationRequested)
        {
            item.EndRequest(session.Identity);
            return;
        }

        Publish(session, item, content, bgra);
    }

    /// <summary>Runs the decoder with its decode's own token, unless the tile was recycled before the decode began.</summary>
    /// <param name="session">The source generation whose decoder runs.</param>
    /// <param name="work">The realized tile and the selected decoder stage.</param>
    /// <param name="decode">The decode's cancellation, released when the decoder returns.</param>
    /// <returns>The decoder's result.</returns>
    /// <exception cref="OperationCanceledException">The tile was recycled before the decode began.</exception>
    private async ValueTask<ThumbnailContent?> DecodeAsync(ThumbnailSession<TReference> session, ThumbnailSession<TReference>.WorkItem work,
        ThumbnailDecode decode)
    {
        var item = work.Item;
        item.BeginDecode(decode);
        try
        {
            // Read once the decode is published: a tile recycled meanwhile has either canceled it or is seen here.
            if (!item.IsRealized)
            {
                decode.Cancel();
            }

            decode.Token.ThrowIfCancellationRequested();
            return await session.DecodeAsync(work, _cellPixels, decode.Token).ConfigureAwait(false);
        }
        finally
        {
            item.EndDecode(decode);
            decode.Dispose();
        }
    }

    /// <summary>Retires a request whose decode the tile canceled, queuing the tile again when it was realized again.</summary>
    /// <param name="session">The source generation that served the request.</param>
    /// <param name="item">The tile that canceled the decode.</param>
    /// <param name="decode">The canceled decode.</param>
    /// <exception cref="AggregateException">
    ///     One of the decoder's cancellation callbacks failed on the presentation thread; like any decoder fault, the
    ///     worker records it and releases the request, and the tile is requested again when it is next realized.
    /// </exception>
    private void Abandon(ThumbnailSession<TReference> session, ThumbnailItem<TReference> item, ThumbnailDecode decode)
    {
        if (decode.TakeCallbackFailure() is { } failure)
        {
            ExceptionDispatchInfo.Throw(failure);
        }

        Release(session, item);
    }

    /// <summary>Retires a request the worker did not serve, queuing the tile again when it was realized again meanwhile.</summary>
    /// <param name="session">The source generation that held the request.</param>
    /// <param name="item">The tile whose request ends unserved.</param>
    private void Release(ThumbnailSession<TReference> session, ThumbnailItem<TReference> item)
    {
        item.EndRequest(session.Identity);
        // Released before realization is read: a tile realized again meanwhile either requests itself or is seen here.
        if (!item.IsRealized || !ReferenceEquals(item.SessionIdentity, session.Identity) ||
            !ReferenceEquals(Volatile.Read(ref _session), session))
        {
            return;
        }

        if (item.TryBeginRequest(session.Identity) && !session.Enqueue(item))
        {
            item.EndRequest(session.Identity);
        }
    }

    /// <summary>Queues publication on the UI thread, where the source generation and realization are checked again.</summary>
    /// <param name="session">The source generation that produced the content.</param>
    /// <param name="item">The tile requesting artwork.</param>
    /// <param name="content">The cached or new content, or null for a failure.</param>
    /// <param name="bgra">The converted pixels of the content's image, or null when it has none.</param>
    private void Publish(ThumbnailSession<TReference> session, ThumbnailItem<TReference> item,
        ThumbnailContent? content,
        byte[]? bgra)
    {
        var width = content?.Image?.Width ?? 0;
        var height = content?.Image?.Height ?? 0;
        var diagnostics = content?.Diagnostics;
        var mediaMetadata = content?.MediaMetadata;
        var declineReason = content?.DeclineReason;
        if (!_dispatcher.TryEnqueue(() =>
            {
                if (session.Token.IsCancellationRequested || !ReferenceEquals(Volatile.Read(ref _session), session)
                                                          || !ReferenceEquals(item.SessionIdentity, session.Identity) ||
                                                          !item.IsRealized)
                {
                    item.EndRequest(session.Identity);
                    return;
                }

                item.EndRequest(session.Identity);
                item.SetThumbnail(bgra is null ? null : BitmapHelper.CreateFromBgra(width, height, bgra), _deviceScale,
                    diagnostics, mediaMetadata, declineReason);
                _waiting.Answered(item);
            }))
        {
            item.EndRequest(session.Identity);
        }
    }
}
