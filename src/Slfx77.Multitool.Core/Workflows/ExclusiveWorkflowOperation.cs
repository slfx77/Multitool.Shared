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
    private bool _busy;
    private bool _retiring;
    private Task? _shutdown;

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
            lock (_gate) return _busy;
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
        TaskCompletionSource completion;
        Task[] pending;
        lock (_gate)
        {
            if (_shutdown is not null) return new ValueTask(_shutdown);
            _retiring = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            pending = _pending.ToArray();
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
            if (_busy || _retiring) return Task.CompletedTask;
            _busy = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Add(completion.Task);
        }

        _ = CompleteAsync(action, completion);
        return completion.Task;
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
            lock (_gate) retiring = _retiring;
            if (retiring) RetainFailure(error);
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
                if (!retiring) _completed();
            }
            catch (Exception error)
            {
                RetainFailure(error);
            }

            lock (_gate)
            {
                completion.TrySetResult();
                _pending.Remove(completion.Task);
            }
        }
    }

    /// <summary>Keeps original action and presentation failures observable after their callback has retired.</summary>
    /// <param name="error">The original failure or original action/reporting pair.</param>
    private void RetainFailure(Exception error)
    {
        lock (_gate) _retirementFailures.Add(error);
    }

    /// <summary>Observes all full continuations before freezing the retirement failure collection.</summary>
    /// <param name="pending">The unfinished markers captured after admission stopped.</param>
    /// <param name="completion">The single published shutdown marker.</param>
    /// <returns>Completion after every admitted callback and its failure recording have settled.</returns>
    private async Task DrainAsync(Task[] pending, TaskCompletionSource completion)
    {
        await Task.WhenAll(pending).ConfigureAwait(false);
        Exception[] failures;
        lock (_gate) failures = _retirementFailures.ToArray();
        if (failures.Length == 0) completion.TrySetResult();
        else completion.TrySetException(new AggregateException("Exclusive workflow retirement failed.", failures));
    }
}
