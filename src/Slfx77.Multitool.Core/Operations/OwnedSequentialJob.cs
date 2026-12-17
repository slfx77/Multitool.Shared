namespace Slfx77.Multitool.Core.Operations;

/// <summary>Owns replacement, cancellation, ordered execution, result accounting, and retirement for one workflow.</summary>
/// <typeparam name="TInput">The application's captured input and output-plan type.</typeparam>
/// <typeparam name="TResult">The application's opaque per-item result type.</typeparam>
/// <remarks>
///     Each instance is an independent serialization boundary. Sources and navigation remain application-owned.
///     Public admission and cancellation methods are thread-safe. Handlers choose their execution context and
///     must move blocking work off the caller's thread themselves. Callbacks must not synchronously wait for
///     this controller's jobs or shutdown. Handlers and input cleanup must also not await replacement jobs
///     or shutdown from this same controller, because those operations wait for the current job to retire.
///     No callback runs under the controller gate.
/// </remarks>
public sealed class OwnedSequentialJob<TInput, TResult> : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly IExecutableOperation<TInput, TResult> _handler;
    private readonly HashSet<OwnedSequentialJobState<TInput, TResult>> _pending = [];
    private OwnedSequentialJobState<TInput, TResult>? _current;
    private bool _disposed;
    private long _lastJobId;
    private Task? _shutdown;
    private Task _tail = Task.CompletedTask;

    /// <summary>Borrows the single per-item implementation used by this workflow's sequential jobs.</summary>
    /// <param name="handler">The existing portable operation; this controller never disposes it.</param>
    /// <exception cref="ArgumentNullException">The handler is null.</exception>
    public OwnedSequentialJob(IExecutableOperation<TInput, TResult> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    /// <summary>Gets whether any admitted job still owns execution, callback drain, or its input-release attempt.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count != 0;
            }
        }
    }

    /// <summary>Gets the newest admitted identity, retained after retirement; null only before the first admission.</summary>
    /// <remarks>
    ///     A reentrant admission can replace this value before an outer RunAsync returns. Each task's result identifies
    ///     its own job.
    /// </remarks>
    public long? CurrentJobId
    {
        get
        {
            lock (_gate)
            {
                return _lastJobId == 0 ? null : _lastJobId;
            }
        }
    }

    /// <summary>Rejects new jobs, cancels all admitted work, and drains every pending job's execution and retirement.</summary>
    /// <returns>The same shutdown task for repeated requests.</returns>
    /// <remarks>
    ///     Execution faults remain in per-job results. Cancellation-dispatch and input-cleanup failures also fail this
    ///     shutdown task; failed owners are not retried.
    /// </remarks>
    /// <exception cref="AggregateException">At least one pending job failed cancellation dispatch or input cleanup.</exception>
    public ValueTask DisposeAsync()
    {
        OwnedSequentialJobState<TInput, TResult>[] jobs;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_shutdown is not null)
            {
                return new ValueTask(_shutdown);
            }

            _disposed = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            jobs = [.. _pending];
        }

        foreach (var job in jobs)
        {
            RequestCancellation(job);
        }

        _ = DrainAsync(jobs, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Reports initial execution and confirmed returns on the executing thread, without capturing a dispatcher.</summary>
    /// <remarks>
    ///     Listener exceptions are retained as presentation failures and do not stop processing. Updates from
    ///     canceled, superseded, or retiring jobs are suppressed. Queued UI consumers must revalidate the identity
    ///     and their own cancellation/terminal lifetime when the queued callback actually executes.
    /// </remarks>
    public event EventHandler<OperationJobProgress<TResult>>? ProgressChanged;

    /// <summary>
    ///     Admits a captured plan, cancels its predecessor, and returns its terminal accounting after complete
    ///     retirement.
    /// </summary>
    /// <param name="request">The existing immutable plan; request observers retain their stop-on-throw semantics.</param>
    /// <param name="inputOwner">
    ///     An optional exclusive owner transferred only after successful admission; a failed release
    ///     returns it in the result.
    /// </param>
    /// <param name="cancellationToken">
    ///     An independent external lifetime whose callback requests asynchronous internal
    ///     cancellation.
    /// </param>
    /// <returns>The admitted job's immutable terminal result, including cancellation or execution faults.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    /// <exception cref="ObjectDisposedException">Shutdown already started; the caller retains input ownership.</exception>
    /// <exception cref="ArgumentException">Another admitted job already owns the same nonnull input owner.</exception>
    /// <exception cref="OverflowException">The controller exhausted its monotonic identity space before admission.</exception>
    /// <remarks>
    ///     Input references remain borrowed when no owner is supplied. Admission/setup callbacks may reenter; the
    ///     completion marker is published first.
    /// </remarks>
    public Task<OperationJobResult<TInput, TResult>> RunAsync(
        SequentialOperationRequest<TInput, TResult> request, IAsyncDisposable? inputOwner = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        OwnedSequentialJobState<TInput, TResult> job;
        OwnedSequentialJobState<TInput, TResult>? previous;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (inputOwner is not null)
            {
                foreach (var pending in _pending)
                {
                    if (ReferenceEquals(pending.InputOwner, inputOwner))
                    {
                        throw new ArgumentException("The input owner already belongs to an admitted job.",
                            nameof(inputOwner));
                    }
                }
            }

            var id = checked(_lastJobId + 1);
            job = new OwnedSequentialJobState<TInput, TResult>(this, id, request, inputOwner, _tail);
            previous = _current;
            _pending.Add(job);
            _current = job;
            _lastJobId = id;
            _tail = job.Completion.Task;
        }

        Exception? setupFailure = null;
        try
        {
            job.ExternalRegistration = cancellationToken.UnsafeRegister(CancelFromExternalToken, job);
        }
        catch (Exception exception)
        {
            setupFailure = exception;
        }

        if (previous is not null)
        {
            RequestCancellation(previous);
        }

        _ = CompleteAsync(job, setupFailure);
        return job.Completion.Task;
    }

    /// <summary>Requests cancellation of the newest active job without releasing its inputs or waiting for callback execution.</summary>
    /// <remarks>Callback failures are observed asynchronously and retained in that job's terminal result.</remarks>
    public void Cancel()
    {
        OwnedSequentialJobState<TInput, TResult>? job;
        lock (_gate)
        {
            job = _current;
        }

        if (job is not null)
        {
            RequestCancellation(job);
        }
    }

    /// <summary>Forwards an external token notification into the admitted job's asynchronous cancellation boundary.</summary>
    /// <param name="state">The job published before its external registration was attached.</param>
    private static void CancelFromExternalToken(object? state)
    {
        var job = (OwnedSequentialJobState<TInput, TResult>)state!;
        job.Owner.RequestCancellation(job);
    }

    /// <summary>Publishes one cancellation dispatch before invoking the token source outside the gate.</summary>
    /// <param name="job">The exact job to cancel; completed or already-canceled requests are ignored.</param>
    private void RequestCancellation(OwnedSequentialJobState<TInput, TResult> job)
    {
        TaskCompletionSource<Exception?> completion;
        lock (_gate)
        {
            if (job.CancellationClosed || job.CancellationRequested)
            {
                return;
            }

            job.CancellationRequested = true;
            completion = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
            job.CancellationCompletion = completion.Task;
        }

        try
        {
            _ = FinishCancellationAsync(job.Cancellation.CancelAsync(), completion);
        }
        catch (Exception exception)
        {
            completion.TrySetResult(exception);
        }
    }

    /// <summary>Contains callback failures while ensuring token and input retirement can await their actual completion.</summary>
    /// <param name="dispatch">The token source's asynchronous callback dispatch.</param>
    /// <param name="completion">The marker published before that dispatch began.</param>
    /// <returns>Completion after every cancellation callback finishes or its original failure is retained.</returns>
    private static async Task FinishCancellationAsync(Task dispatch, TaskCompletionSource<Exception?> completion)
    {
        Exception? failure = null;
        try
        {
            await dispatch.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        completion.TrySetResult(failure);
    }

    /// <summary>Drains the predecessor, executes this job, and freezes results only after callbacks and inputs retire.</summary>
    /// <param name="job">The admitted job whose completion is already externally observable.</param>
    /// <param name="setupFailure">An external-registration setup failure, if registration could not complete.</param>
    /// <returns>The internally observed orchestration task; callers await the already-published terminal marker.</returns>
    private async Task CompleteAsync(OwnedSequentialJobState<TInput, TResult> job, Exception? setupFailure)
    {
        await job.Predecessor.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        job.Predecessor = Task.CompletedTask;
        var executionFailure = setupFailure;
        var canceled = false;
        if (executionFailure is null)
        {
            try
            {
                await ExecuteAsync(job).ConfigureAwait(false);
            }
            catch (OperationCanceledException exception) when (exception.CancellationToken == job.Token &&
                                                               IsCancellationRequested(job))
            {
                canceled = true;
            }
            catch (Exception exception)
            {
                executionFailure = exception;
            }
        }

        Task<Exception?> cancellationCompletion;
        bool cancellationRequested;
        lock (_gate)
        {
            job.CancellationClosed = true;
            cancellationCompletion = job.CancellationCompletion;
            cancellationRequested = job.CancellationRequested;
        }

        Exception? cancellationFailure = null;
        try
        {
            await job.ExternalRegistration.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            cancellationFailure = exception;
        }

        job.ExternalRegistration = default;
        cancellationFailure = Combine(cancellationFailure, await cancellationCompletion.ConfigureAwait(false));
        try
        {
            job.Cancellation.Dispose();
        }
        catch (Exception exception)
        {
            cancellationFailure = Combine(cancellationFailure, exception);
        }

        Exception? cleanupFailure = null;
        IAsyncDisposable? failedOwner = null;
        if (job.InputOwner is { } inputOwner)
        {
            try
            {
                await inputOwner.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                cleanupFailure = exception;
                failedOwner = inputOwner;
            }
        }

        var outcome = executionFailure is not null || cancellationFailure is not null || cleanupFailure is not null
            ? OperationJobOutcome.Faulted
            : canceled || cancellationRequested
                ? OperationJobOutcome.Canceled
                : OperationJobOutcome.Completed;
        var result = new OperationJobResult<TInput, TResult>(job.Id, outcome, job.Results,
            cancellationRequested, executionFailure, cancellationFailure, cleanupFailure,
            job.PresentationFailures, failedOwner);
        lock (_gate)
        {
            _pending.Remove(job);
            if (ReferenceEquals(_current, job))
            {
                _current = null;
                _tail = Task.CompletedTask;
            }

            job.Completion.TrySetResult(result);
        }
    }

    /// <summary>Uses the existing sequential runner with cancellation guards and accounting around the borrowed handler.</summary>
    /// <param name="job">The exact admitted plan and private result collection.</param>
    /// <returns>Completion of the existing runner, preserving its request-observer exception behavior.</returns>
    private async Task ExecuteAsync(OwnedSequentialJobState<TInput, TResult> job)
    {
        ThrowIfCancellationRequested(job);
        ReportProgress(job, new OperationJobProgress<TResult>(job.Id, job.Request.Items.Count, 0, false, default));
        ThrowIfCancellationRequested(job);
        var accounting = new AccountingOperation<TInput, TResult>(_handler,
            () => ThrowIfCancellationRequested(job), (input, result) => RecordResult(job, input, result));
        var request = new SequentialOperationRequest<TInput, TResult>(job.Request.Items,
            (index, input) =>
            {
                ThrowIfCancellationRequested(job);
                job.Request.Starting?.Invoke(index, input);
            },
            item =>
            {
                ThrowIfCancellationRequested(job);
                job.Request.Completed?.Invoke(item);
            });
        await new SequentialOperation<TInput, TResult>(accounting).ExecuteAsync(request, job.Token)
            .ConfigureAwait(false);
    }

    /// <summary>Records a normal handler return before publishing progress or allowing the runner to check cancellation.</summary>
    /// <param name="job">The job whose worker is the only writer to its accounting collection.</param>
    /// <param name="input">The original planned occurrence.</param>
    /// <param name="result">The unchanged normal result, including an adapter's expected-failure value.</param>
    private void RecordResult(OwnedSequentialJobState<TInput, TResult> job, TInput input, TResult result)
    {
        job.Results.Add(new SequentialOperationItemResult<TInput, TResult>(job.Results.Count, input, result));
        ReportProgress(job, new OperationJobProgress<TResult>(job.Id, job.Request.Items.Count,
            job.Results.Count, true, result));
    }

    /// <summary>Invokes each still-applicable progress listener outside the gate, retaining listener failures separately.</summary>
    /// <param name="job">The originating job, checked again between reentrant listeners.</param>
    /// <param name="progress">The immutable update without an accumulated-results copy.</param>
    private void ReportProgress(OwnedSequentialJobState<TInput, TResult> job, OperationJobProgress<TResult> progress)
    {
        var listeners = ProgressChanged;
        if (listeners is null)
        {
            return;
        }

        foreach (EventHandler<OperationJobProgress<TResult>> listener in listeners.GetInvocationList())
        {
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(_current, job) || job.CancellationRequested ||
                    job.CancellationClosed)
                {
                    return;
                }
            }

            try
            {
                listener(this, progress);
            }
            catch (Exception exception)
            {
                job.PresentationFailures.Add(exception);
            }
        }
    }

    /// <summary>Observes the admitted cancellation flag even before asynchronous token dispatch sets up its callbacks.</summary>
    /// <param name="job">The exact job whose flag is protected by the controller gate.</param>
    /// <returns>Whether this job admitted a cancellation request.</returns>
    private bool IsCancellationRequested(OwnedSequentialJobState<TInput, TResult> job)
    {
        lock (_gate)
        {
            return job.CancellationRequested;
        }
    }

    /// <summary>Stops a not-yet-started item when the job's cancellation request is admitted.</summary>
    /// <param name="job">The exact job, whose cached token identifies cooperative cancellation.</param>
    /// <exception cref="OperationCanceledException">This job was canceled before the next callback or item could start.</exception>
    private void ThrowIfCancellationRequested(OwnedSequentialJobState<TInput, TResult> job)
    {
        if (IsCancellationRequested(job))
        {
            throw new OperationCanceledException(job.Token);
        }
    }

    /// <summary>Preserves one original failure directly and combines independent failures without replacing either.</summary>
    /// <param name="first">An earlier failure, or null.</param>
    /// <param name="second">A later failure, or null.</param>
    /// <returns>The existing failure or an aggregate retaining both failures.</returns>
    private static Exception? Combine(Exception? first, Exception? second)
    {
        return first is null ? second : second is null ? first : new AggregateException(first, second);
    }

    /// <summary>Waits for all shutdown-owned jobs and reports cancellation/cleanup failures without retrying returned owners.</summary>
    /// <param name="jobs">The fixed admitted-job set captured after shutdown rejected further admission.</param>
    /// <param name="completion">The shutdown marker published before cancellation callbacks could reenter.</param>
    /// <returns>Completion after every captured terminal result is available.</returns>
    private static async Task DrainAsync(OwnedSequentialJobState<TInput, TResult>[] jobs,
        TaskCompletionSource completion)
    {
        List<Exception> failures = [];
        foreach (var job in jobs)
        {
            var result = await job.Completion.Task.ConfigureAwait(false);
            if (result.CancellationFailure is { } cancellationFailure)
            {
                failures.Add(cancellationFailure);
            }

            if (result.CleanupFailure is { } cleanupFailure)
            {
                failures.Add(cleanupFailure);
            }
        }

        if (failures.Count == 0)
        {
            completion.TrySetResult();
        }
        else
        {
            completion.TrySetException(new AggregateException("Sequential job retirement failed.", failures));
        }
    }
}
