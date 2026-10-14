// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Retains exact inputs across one complete action and drains it before explicitly retrying failed cleanup.</summary>
/// <remarks>
/// Invoke admission, retirement and presentation callbacks on the application's serialized context.
/// Actions retain that context across awaits and move their own blocking processing elsewhere.
/// A captured failure receiver may be called by workers before its action drains. Failure projection
/// must return an existing prerequisite without cleanup and must not throw for a nonnull failure.
/// Callbacks may begin retirement, but must not wait for this owner's action or retirement from
/// inside that action. Existing application owners retain cancellation and output policy.
/// </remarks>
public sealed class RetainedWorkflowOperation : IAsyncDisposable
{
    private readonly Func<MediaInputLease> _acquireSourceLease;
    private readonly Func<Exception, IAsyncDisposable?> _projectFailure;
    private readonly RetainedWorkflowOperationMessages _messages;
    private readonly Action _cancel;
    private readonly ExclusiveWorkflowOperation _operation;
    private readonly Action<Exception> _reportFailure;
    private readonly List<(IAsyncDisposable Owner, Exception Failure)> _failedInputs = [];
    private Action<Exception>? _captureInputFailure;
    private Task? _actionDrain;
    private bool _actionDrainSettled;
    private Task? _retirement;
    private Exception? _cancellationFailure;
    private bool _disposed;

    /// <summary>Borrows application callbacks and retains each admitted action's exact source lease.</summary>
    /// <param name="acquireSourceLease">Synchronously acquires a nonnull lease before the action can yield.</param>
    /// <param name="projectFailure">Returns an existing failed prerequisite, or null, without cleanup or throwing for a nonnull failure.</param>
    /// <param name="refresh">Refreshes busy and idle presentation while the workflow remains active.</param>
    /// <param name="reportFailure">Reports original action or cleanup failures while the workflow remains active.</param>
    /// <param name="cancel">Requests cancellation from the existing owner without disposing resources still used by the action.</param>
    /// <param name="messages">The application's retained admission and aggregate-failure wording.</param>
    /// <exception cref="ArgumentNullException">A required callback or the message bundle is null.</exception>
    public RetainedWorkflowOperation(Func<MediaInputLease> acquireSourceLease,
        Func<Exception, IAsyncDisposable?> projectFailure, Action refresh,
        Action<Exception> reportFailure, Action cancel, RetainedWorkflowOperationMessages messages)
    {
        ArgumentNullException.ThrowIfNull(acquireSourceLease);
        ArgumentNullException.ThrowIfNull(refresh);
        ArgumentNullException.ThrowIfNull(reportFailure);
        ArgumentNullException.ThrowIfNull(cancel);
        ArgumentNullException.ThrowIfNull(projectFailure);
        ArgumentNullException.ThrowIfNull(messages);
        _acquireSourceLease = acquireSourceLease;
        _projectFailure = projectFailure;
        _messages = messages;
        _reportFailure = reportFailure;
        _cancel = cancel;
        _operation = new ExclusiveWorkflowOperation(refresh, refresh, reportFailure);
    }

    /// <summary>Gets whether an admitted action still owns processing, source release or live failure reporting.</summary>
    public bool IsBusy => _operation.IsBusy;

    /// <summary>Tracks the entire action and captures its input lease before its first asynchronous boundary.</summary>
    /// <param name="action">The complete preparation, processing and result-publication continuation.</param>
    /// <returns>Completion after the action and its callbacks settle, or immediate completion when busy or retiring.</returns>
    /// <exception cref="ArgumentNullException">The action is null.</exception>
    /// <remarks>Failed prerequisite cleanup remains retained until explicit retirement; successful outputs are not rolled back.</remarks>
    public Task RunAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return _operation.RunAsync(() => RunRetainedAsync(action));
    }

    /// <summary>Captures the current action's input-failure receiver before processing moves to a worker.</summary>
    /// <returns>A stable receiver for this admitted action, never rebound to a later action or source.</returns>
    /// <remarks>
    /// Invoke the receiver only before its action drains. Prerequisites are retained once by reference
    /// in first-observed order. The receiver rejects null failures and invocation after its action drains.
    /// </remarks>
    /// <exception cref="InvalidOperationException">There is no admitted action.</exception>
    public Action<Exception> CaptureInputFailure() => _captureInputFailure
        ?? throw new InvalidOperationException(_messages.NoAction);

    /// <summary>Stops admission, cancels processing once and drains callbacks before retrying failed input cleanup.</summary>
    /// <returns>The current retirement attempt; a failed attempt can be retried without restarting cancellation.</returns>
    /// <remarks>
    /// Each attempt is published before cancellation callbacks can reenter. Successful prerequisite
    /// releases are not repeated. The action-drain failure is reported once; a cancellation-dispatch
    /// failure remains retained across retries. Failed prerequisites keep their original source lease last.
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
    /// <returns>Completion after processing and input release, retaining failed cleanup handles for retirement.</returns>
    private async Task RunRetainedAsync(Func<Task> action)
    {
        if (_disposed)
        {
            return;
        }
        var lease = _acquireSourceLease();
        var failedInputs = new List<IAsyncDisposable>();
        var inputFailures = new List<Exception>();
        var observedInputs = new HashSet<IAsyncDisposable>(ReferenceEqualityComparer.Instance);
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
                CaptureFailure(error, observedInputs, failedInputs, inputFailures);
            }
        };
        _captureInputFailure = captureFailure;
        Exception? actionFailure = null;
        try { await action(); }
        catch (Exception error)
        {
            captureFailure(error);
            actionFailure = error;
        }
        finally
        {
            lock (captureGate) { acceptingFailures = false; }
            _captureInputFailure = null;
        }
        if (failedInputs.Count > 0)
        {
            // These prerequisites already failed retirement. Do not retry them inside the completed action:
            // keep its exact source lease last until explicit workflow retirement visits the composite.
            var owner = new MediaInputOwner([.. failedInputs, lease]);
            Exception failure = inputFailures.Count == 1 ? inputFailures[0]
                : new AggregateException(_messages.InputPreparation, inputFailures);
            _failedInputs.Add((owner, failure));
        }
        else
        {
            await ReleaseLeaseAsync(lease, actionFailure);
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
    /// <returns>Completion after release or existing cleanup-only reporting.</returns>
    private async Task ReleaseLeaseAsync(MediaInputLease lease, Exception? actionFailure)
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
            // Cleanup alone remains retryable; it must not permanently fault the shared action drain.
            if (!_disposed)
            {
                try { _reportFailure(cleanupFailure); }
                catch (Exception reportingFailure)
                {
                    throw new AggregateException(_messages.CleanupReporting, cleanupFailure, reportingFailure);
                }
            }
        }
    }

    /// <summary>Visits retained cleanup handles on every failed retirement attempt without releasing active inputs early.</summary>
    /// <returns>Completion after all actions drain and every retained lease is visited.</returns>
    /// <remarks>The original completed action-drain failure is reported on the first attempt. Later attempts retry
    /// retained inputs without replaying that historical error or restarting canceled work.</remarks>
    private async Task RetireAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            _actionDrain = _operation.DisposeAsync().AsTask();
            try { _cancel(); }
            catch (Exception error) { _cancellationFailure = error; }
        }
        List<Exception> failures = [];
        if (_cancellationFailure is not null)
        {
            failures.Add(_cancellationFailure);
        }
        if (!_actionDrainSettled)
        {
            try { await _actionDrain!; }
            catch (Exception error) { failures.Add(error); }
            finally { _actionDrainSettled = true; }
        }
        foreach (var retained in _failedInputs.ToArray())
        {
            try
            {
                await retained.Owner.DisposeAsync();
                _failedInputs.Remove(retained);
            }
            catch (Exception error)
            {
                failures.Add(new AggregateException(_messages.InputRetirementRetry, retained.Failure, error));
            }
        }
        if (failures.Count > 0)
        {
            throw new AggregateException(_messages.Retirement, failures);
        }
    }
}
