using System.ComponentModel;
using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Runs AWT's bounded thumbnail pipeline with application-owned decoders and exact references.</summary>
/// <remarks>
///     Lifecycle and request methods run on the owning UI thread. Decoders never wait for UI dispatch.
///     Cancellation callbacks execute synchronously and must not wait for this loader's retirement.
///     Cache statistics and pressure trimming may be called from any thread.
/// </remarks>
public sealed class ThumbnailLoader<TReference> : IDisposable, IAsyncDisposable where TReference : notnull
{
    private readonly int _cellPixels;
    private readonly double _deviceScale;
    private readonly DispatcherQueue _dispatcher;
    private readonly long _maximumCacheBytes;
    private readonly int _maximumCacheEntries;
    private readonly ThumbnailSessionRegistry<TReference> _sessions = new();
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
    /// <param name="maximumCacheEntries">Positive resident entry limit per source, including negative results.</param>
    /// <param name="maximumCacheBytes">
    ///     Positive estimated pixel/diagnostic byte limit per source, independent of the disk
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
            throw new ArgumentOutOfRangeException(nameof(deviceScale));
        if (decoderOwner is not null && ReferenceEquals(decoderOwner, inputOwner))
            throw new ArgumentException("Thumbnail decoder and input ownership must be distinct.", nameof(inputOwner));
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
            return new ValueTask(_disposal);
        _disposed = true;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        _ = CompleteDisposalAsync(completion);
        return new ValueTask(_disposal);
    }

    /// <summary>Releases the current worker and all cached decoded images once.</summary>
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
    /// <param name="decode">Returns a fitted, owned RGBA buffer; expected format failures return null.</param>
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

    /// <summary>Publishes a source whose bounded cached result includes image pixels and immutable diagnostic messages.</summary>
    /// <param name="decode">
    ///     Returns fitted pixels and messages, including messages from a persistent image-cache hit; null is
    ///     a negative result.
    /// </param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    /// <remarks>
    ///     Messages are cached and published under the same source and realization checks as pixels; producers never
    ///     dispatch UI updates.
    /// </remarks>
    public void BeginContentSession(Func<TReference, int, CancellationToken, ThumbnailContent?> decode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ObjectDisposedException.ThrowIf(_disposed, this);
        ThrowIfSynchronousRetirementReentry();
        var next = new ThumbnailSession<TReference>(decode, Work, cancellationToken,
            _maximumCacheEntries, _maximumCacheBytes);
        _sessions.Add(next);
        RetireAsync(Interlocked.Exchange(ref _session, next)).GetAwaiter().GetResult();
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
        return new ValueTask(RetireAsync(Interlocked.Exchange(ref _session, null)));
    }

    /// <summary>Retains every detached worker's completion so overlapping clear and shutdown calls drain all work.</summary>
    /// <param name="session">The just-detached session, or null when another clear already detached it.</param>
    /// <returns>The retained worker-drain task, including any previously detached sessions.</returns>
    private Task RetireAsync(ThumbnailSession<TReference>? session)
    {
        if (session is null) return _retirement;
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
            throw new InvalidOperationException(
                "A thumbnail retirement callback cannot synchronously wait for its own completion.");
    }

    /// <summary>Queues one realized tile without duplicating an existing visual or pending request.</summary>
    public void Request(ThumbnailItem<TReference> item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var session = Volatile.Read(ref _session);
        if (session is null) return;
        if (!ReferenceEquals(item.SessionIdentity, session.Identity))
        {
            item.Reset();
            item.SessionIdentity = session.Identity;
        }

        if (item.Thumbnail is not null || !item.TryBeginRequest(session.Identity)) return;
        if (!session.Worker.Enqueue(item)) item.EndRequest(session.Identity);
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
    /// <param name="item">The realized source occurrence requesting artwork.</param>
    /// <remarks>
    ///     Expected data and external-decoder failures retain a null cache result until eviction or source refresh.
    ///     Cancellation never publishes a failure marker. Unexpected faults remain observable through the worker.
    /// </remarks>
    private void Work(ThumbnailSession<TReference> session, ThumbnailItem<TReference> item)
    {
        if (!item.IsRealized || !ReferenceEquals(item.SessionIdentity, session.Identity))
        {
            item.EndRequest(session.Identity);
            return;
        }

        byte[]? bgra = null;
        ThumbnailContent? content = null;
        var width = 0;
        var height = 0;
        try
        {
            if (!session.Cache.TryGet(item.Reference, out content))
            {
                session.Token.ThrowIfCancellationRequested();
                content = session.Decode(item.Reference, _cellPixels, session.Token);
                session.Token.ThrowIfCancellationRequested();
                session.Cache.Set(item.Reference, content);
            }

            var fitted = content?.Image;
            if (fitted is not null)
            {
                width = fitted.Width;
                height = fitted.Height;
                bgra = BitmapHelper.ToPremultipliedBgra(fitted.Pixels.Span);
            }
        }
        catch (OperationCanceledException) when (session.Token.IsCancellationRequested)
        {
            item.EndRequest(session.Identity);
            return;
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or OverflowException
                                          or IOException
                                          or IndexOutOfRangeException or Win32Exception or TimeoutException)
        {
            content = null;
            if (!session.Token.IsCancellationRequested) session.Cache.Set(item.Reference, null);
        }

        if (session.Token.IsCancellationRequested)
        {
            item.EndRequest(session.Identity);
            return;
        }

        var diagnostics = content?.Diagnostics;
        var mediaMetadata = content?.MediaMetadata;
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
                    diagnostics, mediaMetadata);
            })) item.EndRequest(session.Identity);
    }
}
