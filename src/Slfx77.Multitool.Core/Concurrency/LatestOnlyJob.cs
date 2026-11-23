using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.Core.Concurrency;

/// <summary>Coordinates worker or context-bound preparation and publishes only the newest uncanceled result.</summary>
/// <remarks>
///     Preparation may ignore cancellation. Optional concurrency limits bound those active preparations;
///     replaced requests waiting for a slot never start. Publication runs on the calling context.
///     Results are borrowed values: preparation owns any resources that cannot be transferred or discarded
///     normally. Use <see cref="Playback.OwnedPreparation{T}" /> for independently disposable results.
/// </remarks>
public sealed class LatestOnlyJob : IDisposable, IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly HashSet<Task> _pending = [];
    private readonly Dictionary<CancellationTokenSource, LatestRetainedRequest> _retained = [];
    private readonly HashSet<Task> _retainedCancellations = [];

    private readonly Dictionary<IAsyncDisposable, RetainedAsyncDisposalAttempt> _retainedInputs =
        new(ReferenceEqualityComparer.Instance);

    private readonly SemaphoreSlim? _slots;
    private CancellationTokenSource? _current;
    private bool _disposed;
    private Task? _inputRetry;
    private Task? _shutdown;

    /// <summary>Creates a latest-result coordinator, optionally bounding simultaneous preparation.</summary>
    /// <param name="maximumConcurrency">Positive preparation limit, or null to preserve unrestricted overlap.</param>
    /// <exception cref="ArgumentOutOfRangeException">The supplied limit is not positive.</exception>
    /// <remarks>A limit of one is useful for large image decodes. Waiting does not block the calling context.</remarks>
    public LatestOnlyJob(int? maximumConcurrency = null)
    {
        if (maximumConcurrency is { } limit)
        {
#pragma warning disable S3236 // Preserve the public ParamName; caller-expression inference would name the local "limit".
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit, nameof(maximumConcurrency));
#pragma warning restore S3236
            _slots = new SemaphoreSlim(limit, limit);
        }
    }

    /// <summary>Gets whether queued preparation, active cleanup or a failed cleanup still owns any admitted input.</summary>
    /// <remarks>This observation does not cancel, drain or retry work and does not imply scheduler shutdown.</remarks>
    public bool HasRetainedInputs
    {
        get
        {
            lock (_gate)
            {
                return _retainedInputs.Count != 0;
            }
        }
    }

    /// <summary>Prevents further work and drains every admitted request, including superseded preparations.</summary>
    /// <returns>The same shutdown task on repeated calls; completion includes token and worker-slot cleanup.</returns>
    /// <remarks>
    ///     Current preparation/publication failures belong to their returned request tasks. Cancellation-callback
    ///     failures reach shutdown. Retained input cleanup failures also reach shutdown; failed owners remain available
    ///     to <see cref="RetryRetainedInputCleanupAsync" /> without changing this historical shutdown result.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(StartShutdown());
    }

    /// <summary>Starts cancellation and cleanup without blocking a context needed by unfinished preparation.</summary>
    /// <remarks>
    ///     Await <see cref="DisposeAsync" /> before releasing borrowed input owners; it also reports
    ///     cancellation-callback failures.
    /// </remarks>
    public void Dispose()
    {
        _ = StartShutdown();
    }

    /// <summary>Prepares a result on a worker and applies it on the captured context while the request remains current.</summary>
    /// <typeparam name="T">The prepared result type.</typeparam>
    /// <param name="work">Synchronous preparation that may observe cancellation.</param>
    /// <param name="apply">Publication callback for the current result.</param>
    /// <returns>Completion after preparation and conditional publication; cancellation and obsolete failures are suppressed.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    public Task RunAsync<T>(Func<CancellationToken, T> work, Action<T> apply)
    {
        return RunAsync(work, apply, CancellationToken.None);
    }

    /// <summary>Runs worker-thread preparation linked to an owning source lifetime.</summary>
    /// <typeparam name="T">The prepared result type.</typeparam>
    /// <param name="work">Synchronous preparation run on the thread pool after any worker-slot wait.</param>
    /// <param name="apply">Publication callback invoked on the captured context only for the current result.</param>
    /// <param name="cancellationToken">The source lifetime, in addition to replacement and shutdown cancellation.</param>
    /// <returns>Completion after cleanup; current preparation/publication failures propagate to this task.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    public async Task RunAsync<T>(Func<CancellationToken, T> work, Action<T> apply, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(apply);
        await RunCoreAsync(token => Task.Run(() => work(token), token), apply, cancellationToken);
    }

    /// <summary>Starts asynchronous preparation on the calling context and publishes only its current result.</summary>
    /// <typeparam name="T">The prepared result type.</typeparam>
    /// <param name="prepare">Preparation invoked inline when a slot is available, or on the captured context after waiting.</param>
    /// <param name="apply">Publication callback invoked on the captured context.</param>
    /// <param name="cancellationToken">Optional owning source lifetime.</param>
    /// <returns>Completion after cleanup; current preparation/publication failures propagate to this task.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    /// <remarks>
    ///     Preparation chooses its own context after awaiting. Requests after shutdown complete without invoking either
    ///     callback.
    /// </remarks>
    public Task RunOnContextAsync<T>(Func<CancellationToken, Task<T>> prepare, Action<T> apply,
        CancellationToken cancellationToken = default)
    {
        return RunCoreAsync(prepare, apply, cancellationToken);
    }

    /// <summary>Prepares on the calling context while retaining the selection token beyond preparation.</summary>
    /// <param name="action">Preparation invoked on the caller's context after predecessor cancellation and slot admission.</param>
    /// <param name="inputOwner">Optional preparation input transferred only after successful admission.</param>
    /// <param name="sourceLifetime">A source lifetime whose cancellation also invalidates the selection token.</param>
    /// <returns>Completion after preparation and its first input cleanup attempt; the selection token remains retained.</returns>
    /// <exception cref="ArgumentNullException">The action is null; input ownership has not transferred.</exception>
    /// <exception cref="ArgumentException">This exact input is still owned by an earlier admission or failed cleanup.</exception>
    /// <exception cref="ObjectDisposedException">Admission is closed; input ownership has not transferred.</exception>
    /// <remarks>
    ///     Replacement, clear and shutdown cancel the selection token and dispose it only after callbacks and accepted
    ///     preparation drain. A started action's input cleanup runs on its calling context and holds its acquired slot
    ///     until cleanup settles. Canceled never-started inputs release without acquiring a slot. Playback must acquire its
    ///     own input lease before preparation returns. Still-running retained cancellation callbacks remain an admission
    ///     barrier even after a separate <see cref="Cancel" /> has cleared the current selection.
    ///     Matching requested cancellation and obsolete action failures are suppressed; unrelated cancellation, predecessor
    ///     cancellation failure and every input-cleanup failure remain observable. Failed inputs are retained for explicit
    ///     retry, never retried by another selection. This overload throws on closed admission to keep ownership unambiguous.
    /// </remarks>
    public Task RunRetainedOnContextAsync(Func<CancellationToken, Task> action, IAsyncDisposable? inputOwner = null,
        CancellationToken sourceLifetime = default)
    {
        return AdmitRetainedOnContextAsync(action, inputOwner, false, sourceLifetime);
    }

    /// <summary>Owns a unique preparation input even when closed admission prevents the action from starting.</summary>
    /// <param name="action">Preparation invoked on the caller's context only after successful admission.</param>
    /// <param name="inputOwner">Optional input transferred after argument and duplicate-ownership validation.</param>
    /// <param name="sourceLifetime">The admitted selection's source lifetime; rejected inputs never attach it.</param>
    /// <returns>The original preparation outcome, or the closed-admission failure after its input cleanup attempt.</returns>
    /// <exception cref="ArgumentNullException">The action is null; input ownership has not transferred.</exception>
    /// <exception cref="ArgumentException">This exact input is already owned; its existing ownership is unchanged.</exception>
    /// <exception cref="ObjectDisposedException">Admission is closed; the transferred input has received one cleanup attempt.</exception>
    /// <exception cref="AggregateException">Closed admission and its independent input cleanup both fail.</exception>
    /// <remarks>
    ///     Uses the existing retained preparation and retry machinery. Rejected input cleanup starts on the caller's
    ///     context, never acquires a worker slot or changes the current selection, and remains owned after failure.
    ///     A fresh <see cref="CancelAndDrainAsync" /> includes already-started rejected cleanup; a previously published
    ///     shutdown task retains its historical result. Retry only through <see cref="RetryRetainedInputCleanupAsync" />.
    /// </remarks>
    public Task RunOwnedRetainedOnContextAsync(Func<CancellationToken, Task> action,
        IAsyncDisposable? inputOwner = null, CancellationToken sourceLifetime = default)
    {
        return AdmitRetainedOnContextAsync(action, inputOwner, true, sourceLifetime);
    }

    /// <summary>Publishes one retained request using the selected closed-admission ownership contract.</summary>
    /// <param name="action">The validated caller-context preparation.</param>
    /// <param name="inputOwner">The optional unique input shared by preparation and explicit cleanup retry.</param>
    /// <param name="ownsRejectedInput">Whether closed admission transfers this otherwise valid input into cleanup.</param>
    /// <param name="sourceLifetime">The source token attached only to admitted selections.</param>
    /// <returns>The existing retained action and input cleanup completion.</returns>
    private Task AdmitRetainedOnContextAsync(Func<CancellationToken, Task> action, IAsyncDisposable? inputOwner,
        bool ownsRejectedInput, CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(action);
        LatestRetainedRequest request;
        var predecessorCancellation = Task.CompletedTask;
        Exception? admissionFailure = null;
        bool rejected;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed && (!ownsRejectedInput || inputOwner is null), this);
            if (inputOwner is not null && _retainedInputs.ContainsKey(inputOwner))
            {
                throw new ArgumentException("The input is still owned by an earlier retained request.",
                    nameof(inputOwner));
            }

            rejected = _disposed;
            request = new LatestRetainedRequest(inputOwner);
            _retained.Add(request.Source, request);
            _pending.Add(request.Preparation);
            if (inputOwner is not null && request.Ownership is { } ownership)
            {
                _retainedInputs.Add(inputOwner, ownership);
            }

            if (rejected)
            {
                admissionFailure = new ObjectDisposedException(nameof(LatestOnlyJob));
            }
            else
            {
                var previous = _current;
                _current = request.Source;
                // Both the request and its input already belong to a reentrant clear or shutdown.
                try
                {
                    request.AttachSource(sourceLifetime);
                    predecessorCancellation = CaptureRetainedCancellationBarrier(CancelPrevious(previous));
                }
                catch (Exception exception)
                {
                    admissionFailure = exception;
                }
            }
        }

        var preparation = RunRetainedCoreAsync(action, request, inputOwner, predecessorCancellation, admissionFailure);
        if (rejected)
        {
            _ = ForgetSuccessfulRetirementAsync(request, request.RetireAsync());
        }

        return preparation;
    }

    /// <summary>Explicitly retries retained inputs whose earlier cleanup failed, without replaying preparation.</summary>
    /// <returns>Completion after the captured failed owners settle, preserving every remaining cleanup exception.</returns>
    /// <remarks>
    ///     Retry runs on the caller's context and remains available after shutdown. Concurrent or reentrant retry calls
    ///     share an active attempt. Successful owners are forgotten; subsequent selections never initiate retries.
    ///     Successful retry settles current ownership but does not rewrite a historical faulted run, drain or shutdown task.
    /// </remarks>
    public Task RetryRetainedInputCleanupAsync()
    {
        lock (_gate)
        {
            if (_inputRetry is { IsCompleted: false })
            {
                return _inputRetry;
            }

            KeyValuePair<IAsyncDisposable, RetainedAsyncDisposalAttempt>[] failed =
                [.. _retainedInputs.Where(input => input.Value.HasFailed)];
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _inputRetry = completion.Task;
            _ = RetryRetainedInputsAsync(failed, completion);
            return completion.Task;
        }
    }

    /// <summary>Invalidates the current request without preventing a subsequent request.</summary>
    /// <remarks>
    ///     Ordinary cancellation-callback failures may propagate after publication rights have been removed.
    ///     Retained callbacks dispatch asynchronously; subsequent preparation waits for their dispatch to settle, and
    ///     <see cref="CancelAndDrainAsync" /> observes their complete retirement.
    /// </remarks>
    public void Cancel()
    {
        lock (_gate)
        {
            var current = _current;
            _current = null;
            _ = CancelPrevious(current);
        }
    }

    /// <summary>Cancels publication and drains all requests admitted before this call's cancellation callbacks.</summary>
    /// <returns>Completion after the captured requests release their tokens and slots, including superseded preparation.</returns>
    /// <remarks>
    ///     Admission remains open and worker slots remain reusable. Requests admitted by cancellation callbacks or after
    ///     this call are neither canceled nor included in its drain. Cancellation-callback failures are reported only
    ///     after the captured work retires; preparation failures remain with their returned request tasks. Retained token
    ///     callback drainage, initial input-cleanup failures and an already-running explicit input retry are included;
    ///     failed input owners otherwise require an explicit retry.
    /// </remarks>
    public Task CancelAndDrainAsync()
    {
        lock (_gate)
        {
            var current = _current;
            _current = null;
            Task[] pending = [.. _pending];
            LatestRetainedRequest[] retained = [.. _retained.Values];
            var inputRetry = _inputRetry is { IsCompleted: false } ? _inputRetry : null;
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Exception? failure = null;
            try
            {
                _ = CancelPrevious(current);
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            _ = DrainAsync(pending, retained, inputRetry, failure, completion, false);
            return completion.Task;
        }
    }

    /// <summary>Tracks request ownership before cancellation can reenter shutdown, then prepares and conditionally publishes.</summary>
    /// <typeparam name="T">The borrowed result type.</typeparam>
    /// <param name="prepare">Preparation executed after cancellation of its predecessor and optional slot admission.</param>
    /// <param name="apply">The current result's publication callback.</param>
    /// <param name="cancellationToken">The source lifetime linked to this request.</param>
    /// <returns>Completion after token and slot cleanup; cancellation and obsolete failures are suppressed.</returns>
    private async Task RunCoreAsync<T>(Func<CancellationToken, Task<T>> prepare, Action<T> apply,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(apply);
        CancellationTokenSource? work = null;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ownsSlot = false;
        Task predecessorCancellation;
        try
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                work = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var previous = _current;
                _current = work;
                // A cancellation callback can reenter shutdown; it must already see this request.
                _pending.Add(completion.Task);
                predecessorCancellation = CaptureRetainedCancellationBarrier(CancelPrevious(previous));
            }

            await predecessorCancellation;
            var token = work.Token;
            token.ThrowIfCancellationRequested();
            if (_slots is not null)
            {
                await _slots.WaitAsync(token);
                ownsSlot = true;
                token.ThrowIfCancellationRequested();
            }

            var result = await prepare(token);
            lock (_gate)
            {
                if (!token.IsCancellationRequested && ReferenceEquals(_current, work))
                {
                    apply(result);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Cancellation is a normal selection transition, including uncooperative predecessors.
        }
        catch (Exception) when (work is not null && (work.IsCancellationRequested || !IsCurrent(work)))
        {
            // An obsolete failure belongs to its old request and must not replace the current UI.
        }
        finally
        {
            if (work is not null)
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_current, work))
                    {
                        _current = null;
                    }

                    work.Dispose();
                    if (ownsSlot)
                    {
                        _slots!.Release();
                    }

                    completion.SetResult();
                    _pending.Remove(completion.Task);
                }
            }
        }
    }

    /// <summary>Runs admitted retained preparation and releases its input before returning any concurrency slot.</summary>
    /// <param name="action">Caller-context preparation for the admitted selection.</param>
    /// <param name="request">The already-published request and optional input ownership.</param>
    /// <param name="inputOwner">The exact admitted input identity, removed only after successful cleanup.</param>
    /// <param name="predecessorCancellation">Cancellation callbacks of the replaced retained selection.</param>
    /// <param name="admissionFailure">Any synchronous predecessor-cancellation failure after ownership transferred.</param>
    /// <returns>Completion with current action, cancellation and cleanup causes preserved.</returns>
    private async Task RunRetainedCoreAsync(Func<CancellationToken, Task> action, LatestRetainedRequest request,
        IAsyncDisposable? inputOwner, Task predecessorCancellation, Exception? admissionFailure)
    {
        var actionFailure = admissionFailure;
        Exception? cleanupFailure = null;
        var token = request.Source.Token;
        var ownsSlot = false;
        try
        {
            if (actionFailure is null)
            {
                try
                {
                    await predecessorCancellation;
                }
                catch (Exception exception)
                {
                    actionFailure = exception;
                }
            }

            if (actionFailure is null)
            {
                try
                {
                    token.ThrowIfCancellationRequested();
                    if (_slots is not null)
                    {
                        await _slots.WaitAsync(token);
                        ownsSlot = true;
                        token.ThrowIfCancellationRequested();
                    }

                    await action(token);
                }
                catch (OperationCanceledException exception) when
                    (exception.CancellationToken == token && token.IsCancellationRequested)
                {
                    // Only cancellation belonging to this request is an expected selection transition.
                }
                catch (Exception exception)
                {
                    if (exception is OperationCanceledException ||
                        (!token.IsCancellationRequested && IsCurrent(request.Source)))
                    {
                        actionFailure = exception;
                    }
                }
            }
        }
        finally
        {
            if (inputOwner is not null && request.Ownership is { } ownership)
            {
                try
                {
                    await ownership.ReleaseAsync();
                    lock (_gate)
                    {
                        _retainedInputs.Remove(inputOwner);
                    }
                }
                catch (Exception exception)
                {
                    cleanupFailure = exception;
                }
            }

            lock (_gate)
            {
                if (ownsSlot)
                {
                    _slots!.Release();
                }

                request.CompletePreparation(cleanupFailure);
                _pending.Remove(request.Preparation);
            }
        }

        if (actionFailure is not null && cleanupFailure is not null)
        {
            throw new AggregateException(actionFailure, cleanupFailure);
        }

        if (actionFailure is not null)
        {
            ExceptionDispatchInfo.Capture(actionFailure).Throw();
        }

        if (cleanupFailure is not null)
        {
            ExceptionDispatchInfo.Capture(cleanupFailure).Throw();
        }
    }

    /// <summary>Cancels an ordinary predecessor inline, or starts tracked retirement for a retained selection.</summary>
    /// <param name="previous">The predecessor whose publication rights have already been removed.</param>
    /// <returns>Its callback-drain task; preparation overlap remains controlled by the shared slot limit.</returns>
    private Task CancelPrevious(CancellationTokenSource? previous)
    {
        if (previous is null)
        {
            return Task.CompletedTask;
        }

        if (!_retained.TryGetValue(previous, out var retained))
        {
            previous.Cancel();
            return Task.CompletedTask;
        }

        _ = ForgetSuccessfulRetirementAsync(retained, retained.RetireAsync());
        var cancellation = retained.CancelAsync();
        if (!cancellation.IsCompleted)
        {
            _retainedCancellations.Add(cancellation);
        }

        return cancellation;
    }

    /// <summary>Preserves pending retained callbacks as a preparation barrier even after an explicit cancel cleared current.</summary>
    /// <param name="predecessor">The replaced selection's callback result, including an already-completed failure.</param>
    /// <returns>Completion of all retained callback dispatches captured by this admission.</returns>
    private Task CaptureRetainedCancellationBarrier(Task predecessor)
    {
        _retainedCancellations.RemoveWhere(task => task.IsCompleted);
        if (_retainedCancellations.Count == 0)
        {
            return predecessor;
        }

        if (_retainedCancellations.Count == 1 && _retainedCancellations.Contains(predecessor))
        {
            return predecessor;
        }

        Task[] cancellations = predecessor.IsCompletedSuccessfully || _retainedCancellations.Contains(predecessor)
            ? [.. _retainedCancellations]
            : [.. _retainedCancellations, predecessor];
        return AwaitRetainedCancellationsAsync(cancellations);
    }

    /// <summary>Drains every captured callback dispatch while preserving all failures rather than only the first one.</summary>
    /// <param name="cancellations">The distinct dispatch tasks already in progress at admission.</param>
    /// <returns>Completion after all callbacks settle, with unchanged single-cause or aggregated failures.</returns>
    private static async Task AwaitRetainedCancellationsAsync(Task[] cancellations)
    {
        List<Exception> failures = [];
        foreach (var cancellation in cancellations)
        {
            try
            {
                await cancellation.ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        if (failures.Count > 1)
        {
            throw new AggregateException(failures);
        }
    }

    /// <summary>Forgets successful token retirements while leaving failed retirements for an explicit drain to observe.</summary>
    /// <param name="request">A selection that no longer owns the current token.</param>
    /// <param name="retirement">Its callback, preparation and token cleanup completion.</param>
    /// <returns>Completion after updating the scheduler's retained retirement set.</returns>
    private async Task ForgetSuccessfulRetirementAsync(LatestRetainedRequest request, Task retirement)
    {
        // Observe completion without changing a failed task: the explicit drain must report its original exception.
        await retirement.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (retirement.IsCompletedSuccessfully)
        {
            lock (_gate)
            {
                _retained.Remove(request.Source);
            }
        }
    }

    /// <summary>Retries only the failed-input snapshot and keeps failed owners reachable for another explicit attempt.</summary>
    /// <param name="failed">Failed inputs captured before user disposal code can reenter.</param>
    /// <param name="completion">The prepublished retry marker shared by concurrent callers.</param>
    /// <returns>Completion after every captured input has received one caller-context release attempt.</returns>
    private async Task RetryRetainedInputsAsync(KeyValuePair<IAsyncDisposable, RetainedAsyncDisposalAttempt>[] failed,
        TaskCompletionSource completion)
    {
        List<Exception> failures = [];
        foreach (var input in failed)
        {
            try
            {
                await input.Value.ReleaseAsync();
                lock (_gate)
                {
                    _retainedInputs.Remove(input.Key);
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        CompleteDrain(completion, failures);
    }

    /// <summary>Checks whether an invocation still owns publication rights under the admission lock.</summary>
    /// <param name="work">The token source owned by that invocation.</param>
    /// <returns>Whether replacement, cancellation or shutdown has left the invocation current.</returns>
    private bool IsCurrent(CancellationTokenSource work)
    {
        lock (_gate)
        {
            return ReferenceEquals(_current, work);
        }
    }

    /// <summary>Publishes one shutdown operation before invoking callbacks that could reenter disposal.</summary>
    /// <returns>The retained operation, which waits for every pending request even if cancellation fails.</returns>
    private Task StartShutdown()
    {
        lock (_gate)
        {
            if (_shutdown is not null)
            {
                return _shutdown;
            }

            _disposed = true;
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            Exception? failure = null;
            try
            {
                Cancel();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            var inputRetry = _inputRetry is { IsCompleted: false } ? _inputRetry : null;
            _ = DrainAsync([.. _pending], [.. _retained.Values], inputRetry, failure, completion, true);
            return _shutdown;
        }
    }

    /// <summary>Completes a captured drain only after every included request has released its slot and token.</summary>
    /// <param name="pending">Cleanup signals captured under the admission lock.</param>
    /// <param name="retained">Selection lifetimes captured before cancellation can admit newer requests.</param>
    /// <param name="inputRetry">An explicit input retry already in progress when the drain captured its work.</param>
    /// <param name="failure">A cancellation-callback failure reported after drainage.</param>
    /// <param name="completion">The published drain or shutdown completion.</param>
    /// <param name="disposeSlots">Whether shutdown has closed admission and owns final concurrency-gate cleanup.</param>
    /// <returns>Completion after optional gate cleanup and publication of any cancellation failure.</returns>
    private async Task DrainAsync(Task[] pending, LatestRetainedRequest[] retained, Task? inputRetry,
        Exception? failure,
        TaskCompletionSource completion, bool disposeSlots)
    {
        Task[] retirements = [.. retained.Select(request => request.RetireAsync())];
        await Task.WhenAll(pending).ConfigureAwait(false);
        List<Exception> failures = [];
        if (failure is not null)
        {
            failures.Add(failure);
        }

        for (var index = 0; index < retirements.Length; index++)
        {
            try
            {
                await retirements[index].ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            lock (_gate)
            {
                _retained.Remove(retained[index].Source);
            }
        }

        if (inputRetry is not null)
        {
            try
            {
                await inputRetry.ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        lock (_gate)
        {
            _retainedCancellations.RemoveWhere(task => task.IsCompleted);
        }

        if (disposeSlots)
        {
            _slots?.Dispose();
        }

        CompleteDrain(completion, failures);
    }

    /// <summary>Publishes successful drainage, one unchanged exception, or an aggregate preserving all failure causes.</summary>
    /// <param name="completion">The previously published operation marker.</param>
    /// <param name="failures">Failures observed while completing all included work.</param>
    private static void CompleteDrain(TaskCompletionSource completion, List<Exception> failures)
    {
        if (failures.Count == 0)
        {
            completion.SetResult();
        }
        else if (failures.Count == 1)
        {
            completion.SetException(failures[0]);
        }
        else
        {
            completion.SetException(new AggregateException(failures));
        }
    }
}
