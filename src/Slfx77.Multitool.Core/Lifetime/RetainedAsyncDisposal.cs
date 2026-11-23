// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>
///     Retains independent asynchronous inputs through their caller-triggered cleanup and explicit failed-cleanup
///     retry.
/// </summary>
/// <remarks>
///     Inputs are registered before use or transferred after their caller observes failed cleanup. This collection
///     never releases an active input, schedules work, owns a clock, requests cancellation or automatically retries
///     cleanup.
///     Callers drain users before disposing returned handles or transferring already failed cleanup.
///     Ownership bookkeeping is thread-safe; disposal callbacks execute outside its lock on the invoking caller's context.
/// </remarks>
public sealed class RetainedAsyncDisposal
{
    private readonly Lock _gate = new();

    private readonly Dictionary<IAsyncDisposable, RetainedAsyncDisposalAttempt> _owners =
        new(ReferenceEqualityComparer.Instance);

    private Task? _retry;

    /// <summary>Gets whether active users, in-progress cleanup or failed cleanup still retain any input.</summary>
    /// <remarks>This observation does not drain operations or initiate resource release.</remarks>
    public bool HasPending
    {
        get
        {
            lock (_gate)
            {
                return _owners.Count != 0;
            }
        }
    }

    /// <summary>Takes one unique optional input and returns its caller-triggered cleanup handle.</summary>
    /// <param name="owner">The exclusive original resource, or null when the operation has no retained input.</param>
    /// <returns>A handle retaining failed cleanup, or null for an absent optional input.</returns>
    /// <exception cref="ArgumentException">The same exact input remains owned by an earlier handle.</exception>
    /// <remarks>
    ///     Validation precedes transfer. No cleanup or user callback runs during admission; different inputs remain
    ///     independent.
    /// </remarks>
    public IAsyncDisposable? Own(IAsyncDisposable? owner)
    {
        if (owner is null)
        {
            return null;
        }

        lock (_gate)
        {
            if (_owners.ContainsKey(owner))
            {
                throw new ArgumentException("The input is still owned by an earlier cleanup handle.", nameof(owner));
            }

            var attempt = new RetainedAsyncDisposalAttempt(owner);
            var lease = new RetainedAsyncDisposalLease(this, owner, attempt);
            _owners.Add(owner, attempt);
            return lease;
        }
    }

    /// <summary>Retains one exact input whose caller has already attempted and failed cleanup, without retrying it.</summary>
    /// <param name="owner">The exclusive original owner, already drained and retained after its failed cleanup.</param>
    /// <exception cref="ArgumentNullException">The owner is null; ownership has not transferred.</exception>
    /// <exception cref="ArgumentException">The same exact owner remains registered by either admission route.</exception>
    /// <remarks>
    ///     Validation precedes transfer. Registration invokes no resource callback and creates no cleanup task.
    ///     The existing explicit failed-only retry observes this owner in its next snapshot; registration during an active
    ///     retry waits for a later explicit pass. Transfer does not dispose, wrap or replace the original owner or failure.
    /// </remarks>
    public void RetainFailed(IAsyncDisposable owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        lock (_gate)
        {
            if (_owners.ContainsKey(owner))
            {
                throw new ArgumentException("The input is still owned by an earlier cleanup handle.", nameof(owner));
            }

            _owners.Add(owner, new RetainedAsyncDisposalAttempt(owner, true));
        }
    }

    /// <summary>
    ///     Runs one caller-context action after registering its optional input and attempts cleanup after the action
    ///     drains.
    /// </summary>
    /// <param name="action">The existing operation, invoked exactly once without scheduling or cancellation changes.</param>
    /// <param name="inputOwner">The optional exclusive input transferred only after callback and duplicate validation.</param>
    /// <returns>The original action or cleanup outcome, or an aggregate preserving independent failures from both.</returns>
    /// <exception cref="ArgumentNullException">The action is null; input ownership has not transferred.</exception>
    /// <exception cref="ArgumentException">The exact input remains owned by an earlier handle.</exception>
    /// <remarks>
    ///     There is no operation registry or execution gate. Concurrent actions remain independent. Failed cleanup
    ///     remains available to explicit retry without invoking the action again.
    /// </remarks>
    public Task RunOwnedAsync(Func<Task> action, IAsyncDisposable? inputOwner = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        var lease = Own(inputOwner);
        return RunOwnedCoreAsync(action, lease);
    }

    /// <summary>Retries only the failed-input snapshot while sharing an already-running explicit collection retry.</summary>
    /// <returns>Completion after every captured failed input has received one cleanup attempt.</returns>
    /// <remarks>
    ///     Inputs still in use and initial cleanup attempts still running are never released by this method.
    ///     Newly failed inputs wait for a later explicit call. Single original failures and cancellation are preserved;
    ///     independent sibling failures are aggregated after all captured inputs have been visited.
    /// </remarks>
    public Task RetryFailedAsync()
    {
        KeyValuePair<IAsyncDisposable, RetainedAsyncDisposalAttempt>[] failed;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_retry is { IsCompleted: false })
            {
                return _retry;
            }

            failed = [.. _owners.Where(input => input.Value.HasFailed)];
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _retry = completion.Task;
        }

        _ = CompleteRetryAsync(failed, completion);
        return completion.Task;
    }

    /// <summary>Delegates actual cleanup to the shared attempt and forgets only this successful ownership transfer.</summary>
    /// <param name="owner">The exact original identity registered before use.</param>
    /// <param name="attempt">Its shared cleanup implementation, retained across failures.</param>
    /// <returns>Completion of cleanup with its unchanged exception or cancellation.</returns>
    internal async Task ReleaseAsync(IAsyncDisposable owner, RetainedAsyncDisposalAttempt attempt)
    {
        await attempt.ReleaseAsync();
        lock (_gate)
        {
            if (_owners.TryGetValue(owner, out var current) && ReferenceEquals(current, attempt))
            {
                _owners.Remove(owner);
            }
        }
    }

    /// <summary>Preserves the action's original failure while independently observing the input's first cleanup outcome.</summary>
    /// <param name="action">The already validated existing operation.</param>
    /// <param name="lease">The already registered input handle, or null for a borrowed operation.</param>
    /// <returns>Completion after the action and its cleanup finish without replacing either independent failure.</returns>
    private static async Task RunOwnedCoreAsync(Func<Task> action, IAsyncDisposable? lease)
    {
        ExceptionDispatchInfo? actionFailure = null;
        ExceptionDispatchInfo? cleanupFailure = null;
        try
        {
            await action();
        }
        catch (Exception failure)
        {
            actionFailure = ExceptionDispatchInfo.Capture(failure);
        }

        try
        {
            if (lease is not null)
            {
                await lease.DisposeAsync();
            }
        }
        catch (Exception failure)
        {
            cleanupFailure = ExceptionDispatchInfo.Capture(failure);
        }

        if (actionFailure is not null && cleanupFailure is not null)
        {
            throw new AggregateException("The operation and its input cleanup failed.",
                actionFailure.SourceException, cleanupFailure.SourceException);
        }

        actionFailure?.Throw();
        cleanupFailure?.Throw();
    }

    /// <summary>Visits all captured failed resources independently before publishing their original or combined outcome.</summary>
    /// <param name="failed">Only failed inputs captured before user disposal code can reenter.</param>
    /// <param name="completion">The retry marker published before any callback starts.</param>
    /// <returns>Completion after retry outcomes have been recorded on the shared marker.</returns>
    private async Task CompleteRetryAsync(KeyValuePair<IAsyncDisposable, RetainedAsyncDisposalAttempt>[] failed,
        TaskCompletionSource completion)
    {
        try
        {
            List<Exception> failures = [];
            foreach (var input in failed)
            {
                try
                {
                    await ReleaseAsync(input.Key, input.Value);
                }
                catch (Exception failure)
                {
                    failures.Add(failure);
                }
            }

            if (failures.Count == 1)
            {
                ExceptionDispatchInfo.Capture(failures[0]).Throw();
            }

            if (failures.Count > 1)
            {
                throw new AggregateException("Retained asynchronous input cleanup remains incomplete.", failures);
            }

            completion.SetResult();
        }
        catch (Exception failure)
        {
            completion.SetException(failure);
        }
    }
}
