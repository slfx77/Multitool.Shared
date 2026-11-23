// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Retains exact inputs across one complete action and drains it before explicitly retrying failed cleanup.</summary>
/// <remarks>
///     Invoke admission, retirement and presentation callbacks on the application's serialized context.
///     Actions retain that context across awaits and move their own blocking processing elsewhere.
///     A captured failure receiver may be called by workers before its action drains. Immediate failure projection
///     must return an existing prerequisite without cleanup and must not throw for a nonnull failure. Explicit
///     batch projection runs after the action drains and retains failed projection for ordered retry.
///     Callbacks may begin retirement, but must not wait for this owner's action or retirement from
///     inside that action. Existing application owners retain cancellation and output policy.
/// </remarks>
public sealed class RetainedWorkflowOperation : IAsyncDisposable
{
    private const string InputRetryFailureIdentityKey =
        "Slfx77.Multitool.Core.Workflows.RetainedWorkflowOperation.InputRetryFailureIdentity";

    private readonly Func<MediaInputLease>? _acquireSourceLease;
    private readonly bool _batchProjection;
    private readonly Action _cancel;
    private readonly List<(IAsyncDisposable Owner, Exception Failure)> _failedInputs = [];
    private readonly object _inputRetryFailureIdentity = new();
    private readonly RetainedWorkflowOperationMessages _messages;
    private readonly ExclusiveWorkflowOperation _operation;
    private readonly Func<Exception, IAsyncDisposable?> _projectFailure;
    private readonly Action _refresh;
    private readonly Action<Exception> _reportFailure;
    private Task? _actionDrain;
    private bool _actionDrainSettled;
    private Exception? _cancellationFailure;
    private Action<Exception>? _captureInputFailure;
    private bool _cleanupSettled;
    private bool _disposed;
    private Task<(Exception Original, Exception Current)[]>? _inputRetry;
    private (IAsyncDisposable Owner, Exception Failure)[] _inputRetryInputs = [];
    private Task? _retirement;
    private bool _retiringActionObserved;
    private Task? _retiringTrackedAction;
    private Task? _reusableDrain;
    private Task? _trackedAction;

    /// <summary>Borrows application callbacks and retains each admitted action's exact source lease.</summary>
    /// <param name="acquireSourceLease">Synchronously acquires a nonnull lease before the action can yield.</param>
    /// <param name="projectFailure">
    ///     Returns an existing failed prerequisite, or null, without cleanup or throwing for a
    ///     nonnull failure.
    /// </param>
    /// <param name="refresh">Refreshes busy and idle presentation while the workflow remains active.</param>
    /// <param name="reportFailure">Reports original action or cleanup failures while the workflow remains active.</param>
    /// <param name="cancel">
    ///     Requests cancellation from the existing owner without disposing resources still used by the
    ///     action.
    /// </param>
    /// <param name="messages">The application's retained admission and aggregate-failure wording.</param>
    /// <exception cref="ArgumentNullException">A required callback or the message bundle is null.</exception>
    public RetainedWorkflowOperation(Func<MediaInputLease> acquireSourceLease,
        Func<Exception, IAsyncDisposable?> projectFailure, Action refresh,
        Action<Exception> reportFailure, Action cancel, RetainedWorkflowOperationMessages messages)
        : this(acquireSourceLease, projectFailure, refresh, reportFailure, cancel, messages, false)
    {
    }

    /// <summary>Retains one default source factory with the selected immediate or complete-graph projection policy.</summary>
    /// <param name="acquireSourceLease">Captures the exact source before the admitted action can yield.</param>
    /// <param name="projectFailure">Projects an original failure or captured batch without cleanup.</param>
    /// <param name="refresh">Refreshes presentation while the workflow remains active.</param>
    /// <param name="reportFailure">Reports original failures for legacy admission.</param>
    /// <param name="cancel">Requests cancellation without releasing active inputs.</param>
    /// <param name="messages">The application's retained failure wording.</param>
    /// <param name="batchProjection">Whether captured originals are projected together after their action drains.</param>
    /// <exception cref="ArgumentNullException">A required source factory, callback or message bundle is null.</exception>
    private RetainedWorkflowOperation(Func<MediaInputLease> acquireSourceLease,
        Func<Exception, IAsyncDisposable?> projectFailure, Action refresh,
        Action<Exception> reportFailure, Action cancel, RetainedWorkflowOperationMessages messages,
        bool batchProjection)
        : this(projectFailure, refresh, reportFailure, cancel, messages, batchProjection)
    {
        ArgumentNullException.ThrowIfNull(acquireSourceLease);
        _acquireSourceLease = acquireSourceLease;
    }

    /// <summary>Creates a retained owner whose tracked actions supply their exact source factory at admission.</summary>
    /// <param name="projectFailure">Projects an original failure into its existing cleanup prerequisite without disposal.</param>
    /// <param name="refresh">Refreshes starting and completed presentation while the workflow remains active.</param>
    /// <param name="reportFailure">Retains the legacy failure-reporting policy for the default-source admission route.</param>
    /// <param name="cancel">Requests cancellation from the existing processing owner without releasing active inputs.</param>
    /// <param name="messages">The application's retained failure wording.</param>
    /// <exception cref="ArgumentNullException">A required callback or message bundle is null.</exception>
    /// <remarks>
    ///     Use <see cref="RunAsync(Func{MediaInputLease}, Func{Task})" /> or <see cref="RunTrackedAsync" />;
    ///     the default-source RunAsync route requires the other constructor.
    /// </remarks>
    public RetainedWorkflowOperation(Func<Exception, IAsyncDisposable?> projectFailure, Action refresh,
        Action<Exception> reportFailure, Action cancel, RetainedWorkflowOperationMessages messages)
        : this(projectFailure, refresh, reportFailure, cancel, messages, false)
    {
    }

    /// <summary>Creates an owner while preserving immediate projection for existing constructor callers.</summary>
    /// <param name="projectFailure">Projects a completed original failure or captured batch without cleanup.</param>
    /// <param name="refresh">Refreshes presentation while the workflow remains active.</param>
    /// <param name="reportFailure">Reports failures for the legacy admission route.</param>
    /// <param name="cancel">Requests cancellation without releasing active resources.</param>
    /// <param name="messages">The application's retained failure wording.</param>
    /// <param name="batchProjection">Whether original failures are projected together after their action drains.</param>
    /// <exception cref="ArgumentNullException">A required callback or message bundle is null.</exception>
    private RetainedWorkflowOperation(Func<Exception, IAsyncDisposable?> projectFailure, Action refresh,
        Action<Exception> reportFailure, Action cancel, RetainedWorkflowOperationMessages messages,
        bool batchProjection)
    {
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(reportFailure);
        ArgumentNullException.ThrowIfNull(cancel);
        ArgumentNullException.ThrowIfNull(projectFailure);
        ArgumentNullException.ThrowIfNull(messages);
        _projectFailure = projectFailure;
        _batchProjection = batchProjection;
        _messages = messages;
        _reportFailure = reportFailure;
        _cancel = cancel;
        _refresh = refresh;
        _operation = new ExclusiveWorkflowOperation(static () => { }, refresh, reportFailure);
    }

    /// <summary>Gets whether an admitted action still owns processing, source release or live failure reporting.</summary>
    public bool IsBusy => _operation.IsBusy || _inputRetry is { IsCompleted: false }
                                            || (!_cleanupSettled && _reusableDrain is { IsCompleted: false });

    /// <summary>Stops admission, cancels processing once and drains callbacks before retrying failed input cleanup.</summary>
    /// <returns>The current retirement attempt; a failed attempt can be retried without restarting cancellation.</returns>
    /// <remarks>
    ///     Each attempt is published before cancellation callbacks can reenter. Successful prerequisite
    ///     releases are not repeated. The action-drain failure is reported once; a cancellation-dispatch
    ///     failure remains retained across retries. Failed prerequisites keep their original source lease last.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        if (_retirement is null || _retirement.IsFaulted)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _retirement = completion.Task;
            _ = CompleteRetirementAsync(completion);
        }

        return new ValueTask(_retirement);
    }

    /// <summary>Collects original failure identities and projects their complete graph once after each admitted action drains.</summary>
    /// <param name="projectFailure">Projects the sole captured failure or an aggregate of original failures without cleanup.</param>
    /// <param name="refresh">Refreshes starting and completed presentation while the workflow remains active.</param>
    /// <param name="reportFailure">The existing live reporter; tracked actions propagate their failures directly.</param>
    /// <param name="cancel">Requests cancellation from the existing processing owner without releasing active inputs.</param>
    /// <param name="messages">The application's retained failure wording.</param>
    /// <returns>An owner requiring an action-local source factory for legacy or tracked admission.</returns>
    /// <exception cref="ArgumentNullException">A required callback or message bundle is null.</exception>
    /// <remarks>
    ///     Use this route when an original marked failure can later be wrapped in another marked aggregate.
    ///     The projector must deduplicate original resource identities across that complete graph. Projection failure
    ///     retains its frozen graph and source lease for an explicit ordered retry; successful projection is not repeated.
    ///     Existing constructors keep their immediate, per-error projection contract.
    /// </remarks>
    public static RetainedWorkflowOperation CreateBatchProjected(Func<Exception, IAsyncDisposable?> projectFailure,
        Action refresh, Action<Exception> reportFailure, Action cancel, RetainedWorkflowOperationMessages messages)
    {
        return new RetainedWorkflowOperation(projectFailure, refresh, reportFailure, cancel, messages, true);
    }

    /// <summary>Projects each complete failure graph while retaining the existing default-source and live-reporting route.</summary>
    /// <param name="acquireSourceLease">Synchronously captures the exact source before the admitted action can yield.</param>
    /// <param name="projectFailure">Projects the sole original failure or captured aggregate without cleanup.</param>
    /// <param name="refresh">Refreshes starting and completed presentation while the workflow remains active.</param>
    /// <param name="reportFailure">
    ///     Receives original action failures from <see cref="RunAsync(Func{Task})" /> while the
    ///     workflow remains live.
    /// </param>
    /// <param name="cancel">Requests cancellation without releasing active inputs.</param>
    /// <param name="messages">The application's retained failure wording.</param>
    /// <returns>An owner supporting the existing default-source admission and optional action-local tracked admission.</returns>
    /// <exception cref="ArgumentNullException">A required source factory, callback or message bundle is null.</exception>
    /// <remarks>Uses the same complete-graph projection and deferred source-last retry as the factoryless overload.</remarks>
    public static RetainedWorkflowOperation CreateBatchProjected(Func<MediaInputLease> acquireSourceLease,
        Func<Exception, IAsyncDisposable?> projectFailure, Action refresh, Action<Exception> reportFailure,
        Action cancel, RetainedWorkflowOperationMessages messages)
    {
        return new RetainedWorkflowOperation(acquireSourceLease, projectFailure, refresh, reportFailure, cancel,
            messages, true);
    }

    /// <summary>Tracks the entire action and captures its input lease before its first asynchronous boundary.</summary>
    /// <param name="action">The complete preparation, processing and result-publication continuation.</param>
    /// <returns>Completion after the action and its callbacks settle, or immediate completion when busy or retiring.</returns>
    /// <exception cref="ArgumentNullException">The action is null.</exception>
    /// <remarks>
    ///     Failed prerequisite cleanup remains retained until explicit retirement; successful outputs are not rolled
    ///     back.
    /// </remarks>
    public Task RunAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var acquireSourceLease = _acquireSourceLease
                                 ?? throw new InvalidOperationException(
                                     "This workflow requires an action-local source lease factory.");
        return RunAsync(acquireSourceLease, action);
    }

    /// <summary>Uses one exact action-local source factory with legacy busy rejection and live failure reporting.</summary>
    /// <param name="acquireSourceLease">Captures the admitted source synchronously before its action can yield.</param>
    /// <param name="action">The complete preparation, processing and result-publication continuation.</param>
    /// <returns>Completion after the action and callbacks settle, or immediate completion while admission is closed.</returns>
    /// <exception cref="ArgumentNullException">The source factory or action is null.</exception>
    /// <remarks>Preserves legacy refresh order and reporting without retaining a tracked terminal fault for later drains.</remarks>
    public Task RunAsync(Func<MediaInputLease> acquireSourceLease, Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(acquireSourceLease);
        ArgumentNullException.ThrowIfNull(action);
        if (_disposed || _reusableDrain is { IsCompleted: false } || _inputRetry is { IsCompleted: false })
        {
            return Task.CompletedTask;
        }

        return _operation.RunAsync(() => RunRetainedAsync(action, acquireSourceLease, false));
    }

    /// <summary>Publishes an observed action before callbacks and synchronously retains its captured source factory.</summary>
    /// <param name="acquireSourceLease">The exact admitted input factory, never rebound to a replacement source.</param>
    /// <param name="action">The complete preparation, processing and result-publication continuation.</param>
    /// <param name="admitted">Receives the returned task before starting, source acquisition or processing can reenter.</param>
    /// <returns>The original active task, a newly admitted observed task, or immediate rejection during cleanup or retirement.</returns>
    /// <exception cref="ArgumentNullException">The source factory or action is null.</exception>
    /// <remarks>
    ///     Original action and source-release failures propagate through the returned task without live failure reporting.
    ///     A sole cancellation preserves its token. Marked prerequisites remain source-last and explicitly retryable.
    /// </remarks>
    public Task RunTrackedAsync(Func<MediaInputLease> acquireSourceLease, Func<Task> action,
        Action<Task>? admitted = null)
    {
        ArgumentNullException.ThrowIfNull(acquireSourceLease);
        ArgumentNullException.ThrowIfNull(action);
        if (_disposed || _reusableDrain is { IsCompleted: false } || _inputRetry is { IsCompleted: false })
        {
            return _operation.ActiveTask ?? Task.CompletedTask;
        }

        return _operation.RunTrackedAsync(() => RunRetainedAsync(action, acquireSourceLease, true), task =>
        {
            _trackedAction = task;
            admitted?.Invoke(task);
        });
    }

    /// <summary>Temporarily closes admission, cancels and drains the action, then retries retained prerequisites.</summary>
    /// <returns>The shared current attempt; later calls can retry cleanup or drain another admitted action.</returns>
    /// <remarks>
    ///     The temporary fence includes source-last cleanup. The last tracked task is observed once even if it settled
    ///     before this attempt; later drains do not replay it. Permanent retirement can join this same cleanup attempt.
    /// </remarks>
    public Task CancelAndDrainAsync()
    {
        if (_disposed)
        {
            return DisposeAsync().AsTask();
        }

        if (_reusableDrain is { IsCompleted: false })
        {
            return _reusableDrain;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _reusableDrain = completion.Task;
        _cleanupSettled = false;
        _ = CompleteReusableDrainAsync(_trackedAction, completion);
        return completion.Task;
    }

    /// <summary>Drains captured work and retries known cleanup while the temporary admission marker remains active.</summary>
    /// <param name="trackedAction">The exact last tracked task, including one already settled before the drain.</param>
    /// <param name="completion">The attempt published before cancellation and retirement callbacks can reenter.</param>
    /// <returns>Completion after every retained input receives one ordered retry.</returns>
    private async Task CompleteReusableDrainAsync(Task? trackedAction, TaskCompletionSource completion)
    {
        List<Exception> failures = [];
        var draining = _operation.DrainAsync(() =>
        {
            try
            {
                _cancel();
            }
            catch (Exception error)
            {
                failures.Add(error);
            }
        }, trackedAction, out var observesTrackedAction);
        try
        {
            await draining;
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        await ObserveTrackedActionAsync(trackedAction, failures, observesTrackedAction);
        await RetryFailedInputsAsync(failures);
        _cleanupSettled = true;
        try
        {
            if (!_disposed)
            {
                _refresh();
            }
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        CompleteObservedDrain(completion, failures);
    }

    /// <summary>Transfers the reusable attempt's original failure, cancellation token or independent failures.</summary>
    /// <param name="completion">The already published reusable drain.</param>
    /// <param name="failures">Failures in drain and ordered input-retirement order.</param>
    private void CompleteObservedDrain(TaskCompletionSource completion, List<Exception> failures)
    {
        var distinct = failures.Distinct<Exception>(ReferenceEqualityComparer.Instance).ToArray();
        if (distinct.Length == 0)
        {
            completion.TrySetResult();
        }
        else if (distinct.Length == 1 && distinct[0] is OperationCanceledException canceled)
        {
            completion.TrySetCanceled(canceled.CancellationToken);
        }
        else if (distinct.Length == 1)
        {
            completion.TrySetException(distinct[0]);
        }
        else
        {
            completion.TrySetException(new AggregateException(_messages.Retirement, distinct));
        }
    }

    /// <summary>Captures the current action's input-failure receiver before processing moves to a worker.</summary>
    /// <returns>A stable receiver for this admitted action, never rebound to a later action or source.</returns>
    /// <remarks>
    ///     Invoke the receiver only before its action drains. Immediate projection retains prerequisites once by reference
    ///     in first-observed order; batch projection captures original error identities before projecting their complete
    ///     graph.
    ///     The receiver rejects null failures and invocation after its action drains.
    /// </remarks>
    /// <exception cref="InvalidOperationException">There is no admitted action.</exception>
    public Action<Exception> CaptureInputFailure()
    {
        return _captureInputFailure
               ?? throw new InvalidOperationException(_messages.NoAction);
    }

    /// <summary>Retries prior retained inputs without canceling or waiting for an independently admitted action.</summary>
    /// <returns>Completion after one shared retry pass; failures contain only this attempt's cleanup exceptions.</returns>
    /// <exception cref="AggregateException">One or more prior input owners still cannot retire.</exception>
    /// <remarks>
    ///     May run while idle, inside an action, during source reset or after retirement. It snapshots only
    ///     already retained owners; original source leases remain attached to them. Pending cleanup fences new admission.
    ///     Await inside an action when subsequent work depends on cleanup. Resource callbacks may start another retry
    ///     but must not await the pass currently invoking them.
    /// </remarks>
    public Task RetryRetainedInputsAsync()
    {
        return ObserveInputRetryAsync(BeginInputRetry());
    }

    /// <summary>Reports only current cleanup failures from an explicit input-only retry.</summary>
    /// <param name="retry">The shared prepublished pass over prior retained owners.</param>
    /// <returns>Completion after the current attempt settles, without replaying original processing failures.</returns>
    private async Task ObserveInputRetryAsync(Task<(Exception Original, Exception Current)[]> retry)
    {
        var failures = await retry;
        if (failures.Length > 0)
        {
            var failure =
                new AggregateException(_messages.Retirement, failures.Select(static failure => failure.Current));
            failure.Data[InputRetryFailureIdentityKey] = _inputRetryFailureIdentity;
            throw failure;
        }
    }

    /// <summary>Publishes a retirement marker before cancellation callbacks can reenter disposal.</summary>
    /// <param name="completion">The already published retirement attempt.</param>
    /// <returns>Completion after the current drain and cleanup attempt has settled.</returns>
    private async Task CompleteRetirementAsync(TaskCompletionSource completion)
    {
        try
        {
            await RetireAsync();
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Preserves both original failures when processing and its independent input release fail together.</summary>
    /// <param name="action">The already admitted preparation and processing continuation.</param>
    /// <param name="acquireSourceLease">The default or action-local factory captured before admission.</param>
    /// <param name="tracked">Whether source-release failures propagate to observed action completion.</param>
    /// <returns>Completion after processing and input release, retaining failed cleanup handles for retirement.</returns>
    private async Task RunRetainedAsync(Func<Task> action, Func<MediaInputLease> acquireSourceLease, bool tracked)
    {
        if (!tracked)
        {
            _refresh();
        }

        if (_disposed)
        {
            return;
        }

        var lease = acquireSourceLease();
        var failedInputs = new List<IAsyncDisposable>();
        var inputFailures = new List<Exception>();
        var observedInputs = new HashSet<IAsyncDisposable>(ReferenceEqualityComparer.Instance);
        HashSet<Exception>? observedFailures =
            _batchProjection ? new HashSet<Exception>(ReferenceEqualityComparer.Instance) : null;
        var captureGate = new object();
        var acceptingFailures = true;
        Action<Exception> captureFailure = error =>
        {
            lock (captureGate)
            {
                if (!acceptingFailures)
                {
                    throw new InvalidOperationException(_messages.Drained);
                }

                if (error is AggregateException && ReferenceEquals(error.Data[InputRetryFailureIdentityKey],
                        _inputRetryFailureIdentity))
                {
                    return;
                }

                if (observedFailures is not null)
                {
                    ArgumentNullException.ThrowIfNull(error);
                    if (observedFailures.Add(error))
                    {
                        inputFailures.Add(error);
                    }
                }
                else
                {
                    CaptureFailure(error, observedInputs, failedInputs, inputFailures);
                }
            }
        };
        _captureInputFailure = captureFailure;
        Exception? actionFailure = null;
        try
        {
            if (tracked)
            {
                _refresh();
            }

            await action();
        }
        catch (Exception error)
        {
            captureFailure(error);
            actionFailure = error;
        }
        finally
        {
            lock (captureGate)
            {
                acceptingFailures = false;
            }

            _captureInputFailure = null;
        }

        if (_batchProjection && inputFailures.Count > 0)
        {
            var failure = inputFailures.Count == 1
                ? inputFailures[0]
                : new AggregateException(_messages.InputPreparation, inputFailures);
            var projection = new DeferredInputFailureProjection(_projectFailure, failure);
            try
            {
                if (projection.Prepare())
                {
                    failedInputs.Add(projection);
                }
            }
            catch (Exception projectionFailure)
            {
                // Keep the failed projection ahead of the source even when resource discovery itself fails.
                failedInputs.Add(projection);
                actionFailure = ReferenceEquals(failure, projectionFailure)
                    ? failure
                    : new AggregateException(_messages.InputPreparation, failure, projectionFailure);
            }
        }

        if (failedInputs.Count > 0)
        {
            // These prerequisites already failed retirement. Do not retry them inside the completed action:
            // keep its exact source lease last until explicit workflow retirement visits the composite.
            var owner = new MediaInputOwner([.. failedInputs, lease]);
            var failure = inputFailures.Count == 1
                ? inputFailures[0]
                : new AggregateException(_messages.InputPreparation, inputFailures);
            _failedInputs.Add((owner, failure));
        }
        else
        {
            await ReleaseLeaseAsync(lease, actionFailure, tracked);
        }

        if (actionFailure is not null)
        {
            ExceptionDispatchInfo.Capture(actionFailure).Throw();
        }
    }

    /// <summary>Projects one original failure without cleanup and retains each cached prerequisite once by reference.</summary>
    /// <param name="error">The original processing, cancellation or cleanup failure before normalization.</param>
    /// <param name="observedInputs">Projected owners already captured by this admitted action.</param>
    /// <param name="failedInputs">The action-local prerequisite order, visited only after its readers drain.</param>
    /// <param name="inputFailures">Original failures retained for diagnostics if explicit retirement fails again.</param>
    /// <exception cref="ArgumentNullException">The supplied failure is null.</exception>
    private void CaptureFailure(Exception error, HashSet<IAsyncDisposable> observedInputs,
        List<IAsyncDisposable> failedInputs, List<Exception> inputFailures)
    {
        ArgumentNullException.ThrowIfNull(error);
        var input = _projectFailure(error);
        if (input is not null && observedInputs.Add(input))
        {
            failedInputs.Add(input);
            inputFailures.Add(error);
        }
    }

    /// <summary>Releases a normal source lease and retains failed release without changing live action reporting.</summary>
    /// <param name="lease">The exact source lease acquired by the admitted action.</param>
    /// <param name="actionFailure">The original processing failure, if any.</param>
    /// <param name="tracked">Whether cleanup alone faults the observed task instead of using legacy reporting.</param>
    /// <returns>Completion after release or existing cleanup-only reporting.</returns>
    private async Task ReleaseLeaseAsync(MediaInputLease lease, Exception? actionFailure, bool tracked)
    {
        try
        {
            await lease.DisposeAsync();
        }
        catch (Exception cleanupFailure)
        {
            _failedInputs.Add((lease, cleanupFailure));
            if (actionFailure is not null)
            {
                throw new AggregateException(_messages.ActionAndCleanup, actionFailure, cleanupFailure);
            }

            if (tracked)
            {
                throw;
            }

            // Cleanup alone remains retryable; it must not permanently fault the shared action drain.
            if (!_disposed)
            {
                try
                {
                    _reportFailure(cleanupFailure);
                }
                catch (Exception reportingFailure)
                {
                    throw new AggregateException(_messages.CleanupReporting, cleanupFailure, reportingFailure);
                }
            }
        }
    }

    /// <summary>Visits retained cleanup handles on every failed retirement attempt without releasing active inputs early.</summary>
    /// <returns>Completion after all actions drain and every retained lease is visited.</returns>
    /// <remarks>
    ///     The original completed action-drain failure is reported on the first attempt. Later attempts retry
    ///     retained inputs without replaying that historical error or restarting canceled work.
    /// </remarks>
    private async Task RetireAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            _retiringTrackedAction = _trackedAction;
            _actionDrain = _operation.DisposeAsync(_retiringTrackedAction, out _retiringActionObserved).AsTask();
            if (_reusableDrain is { IsCompleted: false } reusableDrain)
            {
                await JoinReusableDrainAsync(reusableDrain);
                return;
            }

            try
            {
                _cancel();
            }
            catch (Exception error)
            {
                _cancellationFailure = error;
            }
        }

        List<Exception> failures = [];
        if (_cancellationFailure is not null)
        {
            failures.Add(_cancellationFailure);
        }

        if (!_actionDrainSettled)
        {
            try
            {
                await _actionDrain!;
            }
            catch (Exception error)
            {
                failures.Add(error);
            }
            finally
            {
                await ObserveTrackedActionAsync(_retiringTrackedAction, failures, _retiringActionObserved);
                _actionDrainSettled = true;
            }
        }

        await RetryFailedInputsAsync(failures);
        if (failures.Count > 0)
        {
            throw new AggregateException(_messages.Retirement, failures);
        }
    }

    /// <summary>Visits retained prerequisites once after work stops, preserving original failures and source-last order.</summary>
    /// <param name="failures">The existing drain failures followed by failed retirement attempts.</param>
    /// <returns>Completion after every retained owner has had one retry and successful owners are removed.</returns>
    private async Task RetryFailedInputsAsync(List<Exception> failures)
    {
        var retained = _failedInputs.ToArray();
        var visited = _inputRetry is { IsCompleted: false } ? _inputRetryInputs : retained;
        var retry = BeginInputRetry(retained);
        var currentFailures = await retry;
        // An earlier input-only pass can precede a newly retained terminal input. Join that pass once,
        // then visit only newly captured owners instead of skipping them or retrying old failures twice.
        if (!ReferenceEquals(visited, retained))
        {
            var visitedOwners = new HashSet<IAsyncDisposable>(visited.Select(static input => input.Owner),
                ReferenceEqualityComparer.Instance);
            var remaining = retained.Where(input => !visitedOwners.Contains(input.Owner)).ToArray();
            if (remaining.Length > 0)
            {
                currentFailures = [.. currentFailures, .. await BeginInputRetry(remaining)];
            }
        }

        foreach (var failure in currentFailures)
        {
            failures.Add(new AggregateException(_messages.InputRetirementRetry, failure.Original, failure.Current));
        }
    }

    /// <summary>Publishes one input-only retry before resource callbacks can reenter any drain path.</summary>
    /// <param name="retainedInputs">Optional newly captured owners not visited by a joined earlier pass.</param>
    /// <returns>The active attempt, or a new pass over the currently retained original owners.</returns>
    private Task<(Exception Original, Exception Current)[]> BeginInputRetry(
        (IAsyncDisposable Owner, Exception Failure)[]? retainedInputs = null)
    {
        if (_inputRetry is { IsCompleted: false })
        {
            return _inputRetry;
        }

        var completion = new TaskCompletionSource<(Exception Original, Exception Current)[]>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _inputRetry = completion.Task;
        _inputRetryInputs = retainedInputs ?? _failedInputs.ToArray();
        _ = CompleteInputRetryAsync(_inputRetryInputs, completion);
        return completion.Task;
    }

    /// <summary>Visits each captured prior owner once and records original and current cleanup failures separately.</summary>
    /// <param name="retainedInputs">The exact prior owners captured before callback reentry.</param>
    /// <param name="completion">The retry marker already visible to public, reusable and permanent drains.</param>
    /// <returns>Completion after all captured owners settle; successful owners are removed and failures remain retained.</returns>
    private async Task CompleteInputRetryAsync((IAsyncDisposable Owner, Exception Failure)[] retainedInputs,
        TaskCompletionSource<(Exception Original, Exception Current)[]> completion)
    {
        List<(Exception Original, Exception Current)> failures = [];
        foreach (var retained in retainedInputs)
        {
            try
            {
                await retained.Owner.DisposeAsync();
                _failedInputs.Remove(retained);
            }
            catch (Exception error)
            {
                failures.Add((retained.Failure, error));
            }
        }

        _inputRetryInputs = [];
        completion.TrySetResult([.. failures]);
    }

    /// <summary>Joins an in-flight reusable cleanup attempt without concurrently retrying its prerequisites.</summary>
    /// <param name="reusableDrain">The reusable drain captured after permanent admission has closed.</param>
    /// <returns>Completion after both drains settle; a later retirement can retry still-owned failed inputs.</returns>
    private async Task JoinReusableDrainAsync(Task reusableDrain)
    {
        List<Exception> failures = [];
        try
        {
            await reusableDrain;
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        try
        {
            await _actionDrain!;
        }
        catch (Exception error)
        {
            AddDrainFailure(failures, error, true);
        }
        finally
        {
            _actionDrainSettled = true;
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(_messages.Retirement, failures);
        }
    }

    /// <summary>Enumerates known aggregate causes without traversing arbitrary exception or metadata graphs.</summary>
    /// <param name="error">A direct failure or an aggregate from the joined action drains.</param>
    /// <returns>The original leaf failures used only to avoid reporting a shared drain cause twice.</returns>
    private static IEnumerable<Exception> OriginalCauses(Exception error)
    {
        return error is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions
            : [error];
    }

    /// <summary>Observes a captured terminal task once without clearing a replacement action or repeating a shared cause.</summary>
    /// <param name="trackedAction">The exact latest task captured before cancellation callbacks can reenter.</param>
    /// <param name="failures">Failures already observed through the inner drain.</param>
    /// <param name="alreadyObserved">Whether the inner drain atomically captured this exact action's terminal state.</param>
    /// <returns>Completion after the captured task settles and relinquishes its one-shot drain observation.</returns>
    private async Task ObserveTrackedActionAsync(Task? trackedAction, List<Exception> failures, bool alreadyObserved)
    {
        if (trackedAction is null)
        {
            return;
        }

        try
        {
            await trackedAction;
        }
        catch (Exception error)
        {
            if (!alreadyObserved)
            {
                AddDrainFailure(failures, error, false);
            }
        }
        finally
        {
            if (ReferenceEquals(_trackedAction, trackedAction))
            {
                _trackedAction = null;
            }
        }
    }

    /// <summary>Adds an independent drain cause without repeating the same action failure or cancellation token.</summary>
    /// <param name="failures">Previously observed failures from the same captured action and cleanup attempt.</param>
    /// <param name="error">The original failure from another observation of that captured continuation.</param>
    /// <param name="sameCapturedDrain">Whether both observations include the same captured cancellation and action drain.</param>
    private static void AddDrainFailure(List<Exception> failures, Exception error, bool sameCapturedDrain)
    {
        var known = failures.SelectMany(OriginalCauses).ToArray();
        if (!OriginalCauses(error).All(cause => known.Any(existing => ReferenceEquals(existing, cause)
                                                                      || (sameCapturedDrain &&
                                                                          existing is OperationCanceledException
                                                                              first &&
                                                                          cause is OperationCanceledException second
                                                                          && first.CancellationToken ==
                                                                          second.CancellationToken))))
        {
            failures.Add(error);
        }
    }
}
