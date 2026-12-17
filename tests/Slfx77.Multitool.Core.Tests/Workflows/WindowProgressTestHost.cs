// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;

namespace Slfx77.Multitool.Core.Tests.Workflows;

/// <summary>Runs the production progress controller with a deterministic queue and guarded display callback.</summary>
internal sealed class WindowProgressTestHost
{
    private readonly Queue<Action> _queue = new();

    /// <summary>Creates a controller whose dispatch, presentation and failure boundaries remain independently observable.</summary>
    internal WindowProgressTestHost()
    {
        Controller = new WindowProgressController(TryEnqueue, Present, ObserveFailure);
    }

    /// <summary>Gets the production controller under test.</summary>
    internal WindowProgressController Controller { get; }

    /// <summary>Gets the values actually committed by a still-current presentation callback.</summary>
    internal List<WindowProgressSnapshot?> Published { get; } = new();

    /// <summary>Gets the original exceptions delivered to the failure observer.</summary>
    internal List<Exception> Failures { get; } = new();

    /// <summary>Gets the last committed value, or null before the first publication.</summary>
    internal WindowProgressSnapshot? Last => Published.Count == 0 ? null : Published[^1];

    /// <summary>Gets or sets whether dispatcher admission returns a benign rejection.</summary>
    internal bool RejectEnqueue { get; set; }

    /// <summary>Gets or sets the exact exception thrown by dispatcher admission.</summary>
    internal Exception? EnqueueFailure { get; set; }

    /// <summary>Gets or sets the exact exception thrown before a display write.</summary>
    internal Exception? PresentationFailure { get; set; }

    /// <summary>Gets or sets the exact exception thrown after recording an observed original error.</summary>
    internal Exception? ObserverFailure { get; set; }

    /// <summary>Gets or sets the reentrant callback invoked before the final display guard is evaluated.</summary>
    internal Action<WindowProgressSnapshot?, Func<bool>>? BeforePresent { get; set; }

    /// <summary>Gets the number of attempted null presentations, including a failed final clear.</summary>
    internal int ClearAttempts { get; private set; }

    /// <summary>Drains all accepted callbacks with a finite guard against accidental recursive scheduling.</summary>
    /// <exception cref="InvalidOperationException">The controller fails to settle within 1,000 queued callbacks.</exception>
    internal void Drain()
    {
        var count = 0;
        while (_queue.TryDequeue(out var callback))
        {
            if (++count > 1000)
            {
                throw new InvalidOperationException("The progress test did not reach a settled queue.");
            }

            callback();
        }
    }

    /// <summary>Models accepted, rejected and throwing dispatcher admission without running callbacks inline.</summary>
    /// <param name="callback">The production flush callback to retain until the explicit drain.</param>
    /// <returns>Whether the dispatcher accepted the callback.</returns>
    private bool TryEnqueue(Action callback)
    {
        if (EnqueueFailure is { } failure)
        {
            throw failure;
        }

        if (RejectEnqueue)
        {
            return false;
        }

        _queue.Enqueue(callback);
        return true;
    }

    /// <summary>Records clear attempts and commits display state only after any reentrant callback has returned.</summary>
    /// <param name="snapshot">The progress value or final clear requested by the controller.</param>
    /// <param name="isCurrent">The guard checked immediately before the observable display write.</param>
    private void Present(WindowProgressSnapshot? snapshot, Func<bool> isCurrent)
    {
        if (snapshot is null)
        {
            ClearAttempts++;
        }

        BeforePresent?.Invoke(snapshot, isCurrent);
        if (PresentationFailure is { } failure)
        {
            throw failure;
        }

        if (isCurrent())
        {
            Published.Add(snapshot);
        }
    }

    /// <summary>Retains each original callback failure before optionally throwing the observer's own error.</summary>
    /// <param name="failure">The exact exception delivered by the production controller.</param>
    private void ObserveFailure(Exception failure)
    {
        Failures.Add(failure);
        if (ObserverFailure is { } observer)
        {
            throw observer;
        }
    }
}
