// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Admits one complete workflow action at a time and drains its callbacks before retirement.</summary>
/// <remarks>
///     Invoke admission, retirement and presentation callbacks on the application's serialized context.
///     Actions retain that context across awaits and move their own blocking processing elsewhere.
///     This owner neither schedules replacement work nor cancels an action: existing picker, preparation
///     and job owners retain cancellation and resource policy. Callbacks may reenter admission or begin
///     retirement, but must not wait for this owner's active action or retirement from inside that action.
/// </remarks>
public sealed class ExclusiveWorkflowOperation : IAsyncDisposable
{
    private readonly Action _completed;
    private readonly object _gate = new();
    private readonly HashSet<Task> _pending = [];
    private readonly Action<Exception> _reportFailure;
    private readonly List<Exception> _retirementFailures = [];
    private readonly Action _starting;
    private Task? _activeTask;
    private bool _busy;
    private Task? _drain;
    private Task[] _drainInputs = [];
    private bool _retiring;
    private Task? _shutdown;
    private Task[] _shutdownInputs = [];

    /// <summary>Borrows the application's presentation callbacks without creating a job or cancellation owner.</summary>
    /// <param name="starting">Refreshes busy presentation after admission is published and before the action starts.</param>
    /// <param name="completed">
    ///     Refreshes idle presentation after processing and reporting settle; omitted after retirement
    ///     starts.
    /// </param>
    /// <param name="reportFailure">Receives an action or starting-callback failure while the workflow remains live.</param>
    /// <exception cref="ArgumentNullException">A required callback is null.</exception>
    public ExclusiveWorkflowOperation(Action starting, Action completed, Action<Exception> reportFailure)
    {
        ArgumentNullException.ThrowIfNull(starting);
        ArgumentNullException.ThrowIfNull(completed);
        ArgumentNullException.ThrowIfNull(reportFailure);
        _starting = starting;
        _completed = completed;
        _reportFailure = reportFailure;
    }

    /// <summary>Whether an admitted action still owns starting, processing or failure reporting.</summary>
    /// <remarks>
    ///     Becomes false before the completed callback so the existing controls can enable new work.
    ///     Retirement still drains that callback, including if it admits another action reentrantly.
    /// </remarks>
    public bool IsBusy
    {
        get
        {
            lock (_gate)
            {
                return _busy;
            }
        }
    }

    /// <summary>Returns an already admitted legacy or tracked task without permitting admission during outer cleanup.</summary>
    internal Task? ActiveTask
    {
        get
        {
            lock (_gate)
            {
                return _busy ? _activeTask : null;
            }
        }
    }

    /// <summary>Stops admission immediately and drains every admitted action without canceling borrowed work.</summary>
    /// <returns>The same retirement task on repeated calls, faulted with retained original failures if any occurred.</returns>
    /// <remarks>
    ///     The application starts its existing cancellation owners separately, then awaits this drain before
    ///     retiring borrowed controls or sources. An uncancelable picker remains part of the drain until it returns.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return DisposeAsync(null, out _);
    }

    /// <summary>Captures whether permanent drainage already observes an exact retained action.</summary>
    /// <param name="observedAction">The retained owner's latest action, if any.</param>
    /// <param name="observesAction">Whether this shutdown includes that exact task's terminal state.</param>
    /// <returns>The existing permanent retirement attempt.</returns>
    internal ValueTask DisposeAsync(Task? observedAction, out bool observesAction)
    {
        TaskCompletionSource completion;
        Task[] pending;
        lock (_gate)
        {
            if (_shutdown is not null)
            {
                observesAction = observedAction is not null && Array.IndexOf(_shutdownInputs, observedAction) >= 0;
                return new ValueTask(_shutdown);
            }

            _retiring = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            pending = _drain is { IsCompleted: false } ? [_drain] : _pending.ToArray();
            _shutdownInputs = _drain is { IsCompleted: false } ? _drainInputs : pending;
            observesAction = observedAction is not null && Array.IndexOf(_shutdownInputs, observedAction) >= 0;
        }

        _ = DrainAsync(pending, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Publishes completion tracking before invoking one captured action or any presentation callback.</summary>
    /// <param name="action">The complete asynchronous picker or workflow continuation, including result adoption.</param>
    /// <returns>
    ///     A completed task when busy or retiring; otherwise a task that settles after the action and callbacks.
    ///     Action failures are reported while live; unreported and callback failures are retained for retirement.
    /// </returns>
    /// <exception cref="ArgumentNullException">The action is null.</exception>
    public Task RunAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_busy || _retiring || _drain is { IsCompleted: false })
            {
                return Task.CompletedTask;
            }

            _busy = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _activeTask = completion.Task;
            _pending.Add(completion.Task);
        }

        _ = CompleteAsync(action, completion);
        return completion.Task;
    }

    /// <summary>Publishes one observable action before callbacks and returns that same task to busy callers.</summary>
    /// <param name="action">The complete action, including its result publication and borrowed resource cleanup.</param>
    /// <param name="admitted">Receives the exact returned task before starting callbacks or the action can reenter.</param>
    /// <returns>The current active task, a newly admitted task, or immediate completion while draining or retired.</returns>
    /// <exception cref="ArgumentNullException">The action is null.</exception>
    /// <remarks>
    ///     Unlike <see cref="RunAsync" />, this route propagates original action and callback failures to its task
    ///     instead of calling the live failure reporter. A sole cancellation preserves its original token.
    /// </remarks>
    public Task RunTrackedAsync(Func<Task> action, Action<Task>? admitted = null)
    {
        return AdmitTrackedAsync(action, admitted, false);
    }

    /// <summary>Admits an observed action whose completed result remains available to later drainage.</summary>
    /// <param name="action">The complete action, including its own processing, reporting and input cleanup.</param>
    /// <param name="admitted">Receives the returned task before callbacks or the action can reenter.</param>
    /// <returns>The active task, a newly admitted retained task, or completion while draining or retired.</returns>
    /// <exception cref="ArgumentNullException">The action is null.</exception>
    /// <remarks>
    ///     Only newly admitted actions retain their completion. Joining an already busy action does not change
    ///     that action's retention policy. Reusable drains observe retained completions again; permanent
    ///     disposal caches their terminal result. Use a short-lived owner when the caller needs a completed
    ///     failure to remain observable at a later source reset. Storage is proportional to the number of
    ///     retained actions for this owner's lifetime, including cached retirement diagnostics. Normal
    ///     failures preserve their original objects; sole cancellation preserves its token, but awaits can
    ///     surface TaskCanceledException rather than the original OperationCanceledException object.
    /// </remarks>
    public Task RunTrackedUntilRetiredAsync(Func<Task> action, Action<Task>? admitted = null)
    {
        return AdmitTrackedAsync(action, admitted, true);
    }

    /// <summary>Publishes the same tracked admission with an explicit completed-result lifetime.</summary>
    /// <param name="action">The complete caller-owned continuation.</param>
    /// <param name="admitted">Optional exact-task publication before starting or processing.</param>
    /// <param name="retainCompletion">Keeps newly admitted completion in the existing drain set after it settles.</param>
    /// <returns>The exact active or newly admitted task, or immediate completion after admission closes.</returns>
    /// <exception cref="ArgumentNullException">The action is null.</exception>
    private Task AdmitTrackedAsync(Func<Task> action, Action<Task>? admitted, bool retainCompletion)
    {
        ArgumentNullException.ThrowIfNull(action);
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_busy)
            {
                return _activeTask!;
            }

            if (_retiring || _drain is { IsCompleted: false })
            {
                return Task.CompletedTask;
            }

            _busy = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _activeTask = completion.Task;
            _pending.Add(completion.Task);
        }

        _ = CompleteTrackedAsync(action, admitted, completion, retainCompletion);
        return completion.Task;
    }

    /// <summary>Temporarily fences admission, requests borrowed cancellation and drains captured continuations.</summary>
    /// <param name="cancel">Optional existing cancellation callback, invoked once after the drain is published.</param>
    /// <returns>The current drain attempt; subsequent attempts can admit and drain later actions.</returns>
    /// <remarks>
    ///     Active tracked callers retain their original task. Once the active action settles, new admission remains
    ///     closed until this attempt completes. Ordinary tracked actions are removed after settlement;
    ///     actions admitted through RunTrackedUntilRetiredAsync remain observable on later drain attempts.
    /// </remarks>
    public Task DrainAsync(Action? cancel = null)
    {
        return DrainAsync(cancel, null, out _);
    }

    /// <summary>Captures whether reusable drainage already observes one exact retained action.</summary>
    /// <param name="cancel">The borrowed cancellation callback.</param>
    /// <param name="observedAction">The retained owner's latest action, including a previously settled task.</param>
    /// <param name="observesAction">Whether this attempt captured that exact task's terminal state.</param>
    /// <returns>The shared current reusable or permanent drain.</returns>
    internal Task DrainAsync(Action? cancel, Task? observedAction, out bool observesAction)
    {
        TaskCompletionSource completion;
        Task[] pending;
        lock (_gate)
        {
            if (_shutdown is not null)
            {
                observesAction = observedAction is not null && Array.IndexOf(_shutdownInputs, observedAction) >= 0;
                return _shutdown;
            }

            if (_drain is { IsCompleted: false })
            {
                observesAction = observedAction is not null && Array.IndexOf(_drainInputs, observedAction) >= 0;
                return _drain;
            }

            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _drain = completion.Task;
            pending = _pending.ToArray();
            _drainInputs = pending;
            observesAction = observedAction is not null && Array.IndexOf(pending, observedAction) >= 0;
        }

        _ = CompleteDrainAsync(cancel, pending, completion);
        return completion.Task;
    }

    /// <summary>Preserves tracked terminal failures after admission, action and idle callbacks have settled.</summary>
    /// <param name="action">The already admitted action.</param>
    /// <param name="admitted">The exact-task publication callback, invoked before starting or processing.</param>
    /// <param name="completion">The task already visible to reentrant admission and retirement.</param>
    /// <param name="retainCompletion">Keeps the terminal task available for the owner's later drains.</param>
    /// <returns>Completion after the original result and all applicable callback failures are transferred.</returns>
    private async Task CompleteTrackedAsync(Func<Task> action, Action<Task>? admitted, TaskCompletionSource completion,
        bool retainCompletion)
    {
        List<Exception> failures = [];
        try
        {
            admitted?.Invoke(completion.Task);
            _starting();
            await action();
        }
        catch (Exception error)
        {
            failures.Add(error);
        }
        finally
        {
            bool retiring;
            lock (_gate)
            {
                _busy = false;
                retiring = _retiring;
            }

            try
            {
                if (!retiring)
                {
                    _completed();
                }
            }
            catch (Exception error)
            {
                failures.Add(error);
            }

            lock (_gate)
            {
                SetTrackedCompletion(completion, failures);
                if (!retainCompletion)
                {
                    _pending.Remove(completion.Task);
                }

                if (ReferenceEquals(_activeTask, completion.Task))
                {
                    _activeTask = null;
                }
            }
        }
    }

    /// <summary>Observes borrowed cancellation and every captured action without reopening admission early.</summary>
    /// <param name="cancel">The existing cancellation owner, if any.</param>
    /// <param name="pending">The complete continuations captured before cancellation callbacks can reenter.</param>
    /// <param name="completion">The already published reusable drain.</param>
    /// <returns>Completion after all captured tasks settle, preserving independent original failures.</returns>
    private async Task CompleteDrainAsync(Action? cancel, Task[] pending, TaskCompletionSource completion)
    {
        List<Exception> failures = [];
        try
        {
            cancel?.Invoke();
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        await ObservePendingAsync(pending, failures).ConfigureAwait(false);
        lock (_gate)
        {
            SetTrackedCompletion(completion, failures);
        }
    }

    /// <summary>Transfers distinct original failures or the sole cancellation token to an observed completion.</summary>
    /// <param name="completion">The action or reusable drain marker whose callbacks have finished.</param>
    /// <param name="failures">Failures in processing and callback order.</param>
    private static void SetTrackedCompletion(TaskCompletionSource completion, List<Exception> failures)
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
            completion.TrySetException(new AggregateException("Workflow action and callbacks failed.", distinct));
        }
    }

    /// <summary>Waits for every captured action before collecting its original terminal failures.</summary>
    /// <param name="pending">Tasks captured after admission has been fenced.</param>
    /// <param name="failures">The existing cancellation or retirement failures, extended in task order.</param>
    /// <returns>Completion after all tasks settle, including cancellation and faulted tasks.</returns>
    private static async Task ObservePendingAsync(Task[] pending, List<Exception> failures)
    {
        try
        {
            await Task.WhenAll(pending).ConfigureAwait(false);
        }
        catch (Exception)
        {
            foreach (var task in pending)
            {
                if (task.Exception is { } aggregate)
                {
                    failures.AddRange(aggregate.InnerExceptions);
                }
                else if (task.IsCanceled)
                {
                    failures.Add(new TaskCanceledException(task));
                }
            }
        }
    }

    /// <summary>Preserves live error reporting and the existing busy-to-idle callback order for one admitted action.</summary>
    /// <param name="action">The already tracked action.</param>
    /// <param name="completion">The marker published before starting callbacks can reenter.</param>
    /// <returns>Completion after all callbacks, with their failures retained by the retirement owner.</returns>
    private async Task CompleteAsync(Func<Task> action, TaskCompletionSource completion)
    {
        try
        {
            _starting();
            await action();
        }
        catch (Exception error)
        {
            bool retiring;
            lock (_gate)
            {
                retiring = _retiring;
            }

            if (retiring)
            {
                RetainFailure(error);
            }
            else
            {
                try
                {
                    _reportFailure(error);
                }
                catch (Exception reportingError)
                {
                    RetainFailure(new AggregateException(error, reportingError));
                }
            }
        }
        finally
        {
            bool retiring;
            lock (_gate)
            {
                _busy = false;
                retiring = _retiring;
            }

            try
            {
                if (!retiring)
                {
                    _completed();
                }
            }
            catch (Exception error)
            {
                RetainFailure(error);
            }

            lock (_gate)
            {
                completion.TrySetResult();
                _pending.Remove(completion.Task);
                if (ReferenceEquals(_activeTask, completion.Task))
                {
                    _activeTask = null;
                }
            }
        }
    }

    /// <summary>Keeps original action and presentation failures observable after their callback has retired.</summary>
    /// <param name="error">The original failure or original action/reporting pair.</param>
    private void RetainFailure(Exception error)
    {
        lock (_gate)
        {
            _retirementFailures.Add(error);
        }
    }

    /// <summary>Observes all full continuations before freezing the retirement failure collection.</summary>
    /// <param name="pending">The unfinished markers captured after admission stopped.</param>
    /// <param name="completion">The single published shutdown marker.</param>
    /// <returns>Completion after every admitted callback and its failure recording have settled.</returns>
    private async Task DrainAsync(Task[] pending, TaskCompletionSource completion)
    {
        List<Exception> failures = [];
        await ObservePendingAsync(pending, failures).ConfigureAwait(false);
        lock (_gate)
        {
            failures.AddRange(_retirementFailures);
        }

        if (failures.Count == 0)
        {
            completion.TrySetResult();
        }
        else
        {
            completion.TrySetException(new AggregateException("Exclusive workflow retirement failed.", failures));
        }
    }
}
