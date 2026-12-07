using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains one request's preparation, native dependents and failed cleanup owners.</summary>
/// <remarks>
///     The containing UI controller registers this owner before starting preparation or mounting
///     its viewport. Retirement drains preparation and releases the source only after native retirement.
///     Failed owners remain reachable from this request; a faulted retirement is not a successful release.
/// </remarks>
internal sealed class NativeSceneRequest : IAsyncDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private readonly NativeSceneInputRetirement _inputRetirement = new();
    private readonly OwnedPreparation<PreparedScene> _preparation;
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private readonly CancellationToken _token;
    private bool _cancellationDisposed;
    private NativeSceneInput? _failedPreparedInput;
    private bool _nativeRetired;
    private bool _nativeRetirementAttempted;
    private bool _preparationDrained;
    private Task? _retirement;
    private bool _started;

    /// <summary>Creates a separately cancellable owner without acquiring an input or native resource.</summary>
    /// <param name="identity">Positive controller-local request identity; names and paths are never compared.</param>
    /// <param name="sourceCancellation">The source lifetime observed during preparation and after adoption.</param>
    internal NativeSceneRequest(long identity, CancellationToken sourceCancellation)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(identity);
        Identity = identity;
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(sourceCancellation);
        _token = _cancellation.Token;
        // PreparedScene disposal delegates only to its typed input release. Transfer that failure
        // to the existing input holder so preparation and request retirement cannot both retry it.
        _preparation = new OwnedPreparation<PreparedScene>((_, failure) => RetainCleanupFailure(failure));
    }

    /// <summary>Gets the exact identity within the owning control's request domain.</summary>
    internal long Identity { get; }

    /// <summary>Gets the retained source/request token, safe to observe after its registration owner is disposed.</summary>
    internal CancellationToken Token => _token;

    /// <summary>Gets whether retirement has started and new work is rejected.</summary>
    internal bool IsRetiring { get; private set; }

    /// <summary>Gets whether complete source/native retirement finished successfully.</summary>
    internal bool IsRetired { get; private set; }

    /// <summary>Gets the adopted source, retained through any incomplete native cleanup.</summary>
    internal PreparedScene? Prepared { get; private set; }

    /// <summary>Gets the exclusively owned inner viewport once created.</summary>
    internal NativeViewport? Viewport { get; private set; }

    /// <summary>Gets the renderer owned through the viewport session, or directly before Configure succeeds.</summary>
    internal ScenePlaybackRenderer? Playback { get; private set; }

    /// <summary>Gets retained cleanup failure count independently of ordinary decoding failures.</summary>
    internal int CleanupFailureCount => _inputRetirement.FailureCount;

    /// <summary>Publishes one retirement task before cancellation callbacks or native cleanup can reenter.</summary>
    /// <returns>The shared active/successful operation, or a new attempt for a safely retained input failure.</returns>
    /// <remarks>
    ///     Call before the window destroys its native handle. A faulted task retains this request's
    ///     graph. Explicit repeated disposal retries only pending inputs after actual preparation drainage and
    ///     successful native retirement; unrelated/native failures never acquire retry permission.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_retirement is not null && (!_retirement.IsFaulted || !_nativeRetired ||
                                        !_preparationDrained || !_inputRetirement.HasPendingInputs))
        {
            return new ValueTask(_retirement);
        }

        IsRetiring = true;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _retirement = completion.Task;
        _ = RetireAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Prepares and adopts one exact input while registering factory cleanup failures before stale suppression.</summary>
    /// <param name="acquire">Acquires, normalizes and transfers one new owned input inside its invocation.</param>
    /// <param name="options">Explicit CPU/image budgets and normal conditioning policy.</param>
    /// <param name="measurePreviewBounds">Whether staged CPU preparation also admits and measures its rest sample.</param>
    /// <returns>True only after this still-current request takes ownership of a complete prepared source.</returns>
    /// <remarks>
    ///     The adoption callback performs only an ownership assignment. Native/UI activation is a
    ///     subsequent controller operation outside OwnedPreparation's lock.
    /// </remarks>
    internal async Task<bool> PrepareAsync(Func<CancellationToken, Task<NativeSceneInput>> acquire,
        NativeScenePreparationOptions options, bool measurePreviewBounds = false)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(IsRetiring, this);
        ArgumentNullException.ThrowIfNull(acquire);
        ArgumentNullException.ThrowIfNull(options);
        if (_started)
        {
            throw new InvalidOperationException("A native scene request prepares at most one input.");
        }

        _started = true;
        try
        {
            return await _preparation.RunAsync(async token =>
            {
                try
                {
                    return await PreparedScene.CreateAsync(acquire, options, measurePreviewBounds, token);
                }
                catch (NativeSceneCleanupException failure)
                {
                    // This registration must happen before OwnedPreparation may suppress a stale factory exception.
                    RetainCleanupFailure(failure);
                    throw;
                }
            }, prepared => Prepared = prepared, _token);
        }
        catch (NativeSceneCleanupException failure)
        {
            // Stale result disposal is performed by OwnedPreparation itself and propagates through RunAsync.
            RetainCleanupFailure(failure);
            throw;
        }
    }

    /// <summary>Reads owned rest bounds measured on the preparation worker without resampling or borrowing pose memory.</summary>
    /// <param name="cancellationToken">Additional presenter lifetime checked before returning the immutable result.</param>
    /// <returns>Finite bounds, or null for an admitted scene without frameable non-sky geometry.</returns>
    /// <exception cref="InvalidOperationException">Staged rest preparation has not completed.</exception>
    /// <exception cref="OperationCanceledException">The request or presenter lifetime has ended.</exception>
    /// <exception cref="ObjectDisposedException">Request retirement has started.</exception>
    internal Bounds3? MeasurePreviewBounds(CancellationToken cancellationToken)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(IsRetiring, this);
        _token.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
        return (Prepared ?? throw new InvalidOperationException("The native scene has not completed preparation."))
            .GetPreviewBounds();
    }

    /// <summary>Registers the complete unmounted native ownership graph without acquiring a device.</summary>
    /// <param name="appearance">Initial explicit camera and lighting settings.</param>
    /// <param name="limits">Independent native payload limits.</param>
    /// <param name="frameStatistics">The view's frame statistics, kept across the viewports of successive requests.</param>
    /// <returns>The unconfigured viewport to which the controller attaches its internal lifecycle observers.</returns>
    internal NativeViewport CreateViewport(NativeSceneAppearance appearance, NativeSceneLimits limits,
        NativeViewportFrameStatistics frameStatistics)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(IsRetiring, this);
        _token.ThrowIfCancellationRequested();
        if (Prepared is null || Viewport is not null)
        {
            throw new InvalidOperationException("An adopted source creates exactly one native viewport.");
        }

        Viewport = new NativeViewport(frameStatistics);
        Playback = new ScenePlaybackRenderer(Prepared, appearance, limits, _token);
        return Viewport;
    }

    /// <summary>Transfers the already registered renderer into its actual viewport session before visual mounting.</summary>
    /// <param name="graphics">Borrowed owning-window device provider, retained by the window until all requests retire.</param>
    internal void ConfigureViewport(Direct3D12Graphics graphics)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(IsRetiring, this);
        _token.ThrowIfCancellationRequested();
        if (Viewport is null || Playback is null || Viewport.Session is not null)
        {
            throw new InvalidOperationException("The native scene request has no unconfigured viewport.");
        }

        Viewport.Configure(graphics.ForPanel(Viewport.Panel, FormattableString.Invariant($"scene-request-{Identity}")),
            Playback);
    }

    /// <summary>Registers a cleanup error while preserving any typed failed input/source graph it contains.</summary>
    /// <param name="failure">Actual factory, native or source release error; repeated references are deduplicated.</param>
    internal void RetainCleanupFailure(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        _inputRetirement.Retain(failure);
    }

    /// <summary>Drains independent preparation and then releases the source only after every native dependent retires.</summary>
    /// <param name="completion">The already registered retirement operation.</param>
    private async Task RetireAsync(TaskCompletionSource completion)
    {
        try
        {
            if (!_nativeRetirementAttempted)
            {
                _nativeRetirementAttempted = true;
                try
                {
                    _cancellation.Cancel();
                }
                catch (Exception failure)
                {
                    RetainCleanupFailure(failure);
                }

                try
                {
                    if (Viewport is not null)
                    {
                        Viewport.Dispose();
                        var session = Viewport.Session;
                        if (session is not null && (!session.IsRetired || session.IsOperating ||
                                                    session.CleanupPending || session.RetirementPending ||
                                                    session.Surface is not null || session.Graphics is not null))
                        {
                            throw new InvalidOperationException(
                                "Native scene retirement remains incomplete; its source stays retained.");
                        }
                    }

                    // Configure transfers ownership when it creates a session. Before that point the request owns the renderer directly.
                    if (Viewport?.Session is null)
                    {
                        Playback?.Dispose();
                    }

                    _nativeRetired = true;
                }
                catch (Exception failure)
                {
                    // A later empty session cannot prove that a failed callback detachment succeeded.
                    RetainCleanupFailure(failure);
                }
            }

            if (!_preparationDrained)
            {
                try
                {
                    var drainage = _preparation.DisposeAsync();
                    try
                    {
                        await drainage;
                    }
                    finally
                    {
                        // OwnedPreparation observes every captured factory/result cleanup before its task settles,
                        // including when that task reports a typed failed input or a cancellation callback error.
                        _preparationDrained = true;
                    }
                }
                catch (Exception failure)
                {
                    RetainCleanupFailure(failure);
                }
            }

            VerifyAccess();
            if (_nativeRetired && _preparationDrained)
            {
                await _inputRetirement.ReleasePendingAsync(_preparationDrained, _nativeRetired);
                if (_failedPreparedInput is { } failed && !_inputRetirement.Contains(failed))
                {
                    Prepared = null;
                    _failedPreparedInput = null;
                }

                if (Prepared is { } prepared && _failedPreparedInput is null)
                {
                    try
                    {
                        await prepared.DisposeAsync();
                        Prepared = null;
                    }
                    catch (NativeSceneCleanupException failure)
                    {
                        _failedPreparedInput = failure.FailedInput;
                        RetainCleanupFailure(failure);
                    }
                    catch (Exception failure)
                    {
                        RetainCleanupFailure(failure);
                    }
                }
            }

            if (!_cancellationDisposed)
            {
                _cancellationDisposed = true;
                _cancellation.Dispose();
            }

            var failures = _inputRetirement.SnapshotFailures();
            if (failures.Length != 0)
            {
                completion.TrySetException(new AggregateException("Native scene request cleanup remains incomplete.",
                    failures));
                return;
            }

            if (!_nativeRetired || !_preparationDrained || Prepared is not null)
            {
                throw new InvalidOperationException("Native scene request retirement remains incomplete.");
            }

            IsRetired = true;
            completion.TrySetResult();
        }
        catch (Exception failure)
        {
            RetainCleanupFailure(failure);
            completion.TrySetException(failure);
        }
    }

    /// <summary>Rejects request/native ownership changes from a thread other than the creating UI thread.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _thread)
        {
            throw new InvalidOperationException("Native scene request ownership requires its creating UI thread.");
        }
    }
}
