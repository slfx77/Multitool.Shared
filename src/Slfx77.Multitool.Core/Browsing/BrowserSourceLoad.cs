// SPDX-License-Identifier: 0BSD
// Owned AWE adaptation; see Browsing/NOTICE.md in Core for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Shares one complete catalog load for an exact source snapshot, including its owned lease cleanup.</summary>
/// <remarks>
///     Callbacks retain the initiating synchronization context. Source replacement still belongs to BrowserSession;
///     this owner neither starts a second session nor cancels unrelated work. Use one instance per workflow.
///     Callers serialize admission with their source publication and verify that the exact snapshot is current
///     before admission and result publication. Disposal closes admission and drains every admitted load;
///     failed final-lease cleanup remains owned independently of the latest snapshot until a retry succeeds.
/// </remarks>
public sealed class BrowserSourceLoad : IAsyncDisposable
{
    private readonly HashSet<Task> _admittedLoads = [];
    private readonly object _gate = new();
    private readonly HashSet<BrowserLease> _pendingCleanup = [];
    private CleanupAttempt? _cleanup;
    private TaskCompletionSource? _completion;
    private Task? _disposal;
    private bool _disposed;
    private BrowserSnapshot? _snapshot;

    /// <summary>Whether admission is closed and all admitted loads and owned cleanup have finished successfully.</summary>
    /// <remarks>Historical catalog failures do not prevent retirement after their leases have been released.</remarks>
    public bool IsRetired
    {
        get
        {
            lock (_gate)
            {
                return _disposed && _admittedLoads.Count == 0 && _pendingCleanup.Count == 0 && _cleanup is null;
            }
        }
    }

    /// <summary>Permanently closes admission, drains every complete load, and retries retained lease cleanup.</summary>
    /// <returns>The shared disposal attempt; later calls retry failed or canceled cleanup without replaying loads.</returns>
    /// <remarks>
    ///     Load errors remain observable on their original EnsureAsync tasks. Disposal reports only errors from
    ///     its cleanup attempt. Callers cancel their source work before awaiting disposal when necessary.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource? start = null;
        Task[] admitted = [];
        Task attempt;
        lock (_gate)
        {
            _disposed = true;
            _snapshot = null;
            _completion = null;
            if (_disposal is null || _disposal.IsFaulted || _disposal.IsCanceled)
            {
                start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _disposal = start.Task;
                admitted = [.. _admittedLoads];
            }

            attempt = _disposal;
        }

        if (start is not null)
        {
            _ = CompleteDisposalAsync(admitted, start);
        }

        return new ValueTask(attempt);
    }

    /// <summary>Retries known failed lease cleanup without admitting or replaying any catalog load.</summary>
    /// <returns>The shared cleanup attempt, reporting only its current cleanup failures.</returns>
    /// <remarks>
    ///     Overlapping calls join one attempt and include currently retained leases not yet visited by that attempt.
    ///     Loads still running can retain further failures later; DisposeAsync closes admission and drains them first.
    /// </remarks>
    public Task RetryCleanupAsync()
    {
        CleanupAttempt attempt;
        BrowserLease[] pending;
        lock (_gate)
        {
            if (_cleanup is null && _pendingCleanup.Count == 0)
            {
                return Task.CompletedTask;
            }

            attempt = _cleanup ??= new CleanupAttempt();
            pending = _pendingCleanup.Except(attempt.Leases).ToArray();
            attempt.Leases.UnionWith(pending);
            attempt.Remaining += pending.Length;
        }

        // Enroll the complete batch before source callbacks can synchronously finish or reenter this owner.
        foreach (var lease in pending)
        {
            _ = CompleteCleanupAsync(lease, attempt);
        }

        return attempt.Completion.Task;
    }

    /// <summary>Joins pending or successful work for this exact snapshot, or starts one retry after failure.</summary>
    /// <param name="snapshot">The existing browser snapshot whose lease encloses the load.</param>
    /// <param name="load">Publishes the catalog on the initiating context; invoked once for a shared attempt.</param>
    /// <returns>The same completion task for all joiners, completed only after the source lease is released.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ObjectDisposedException">This owner has permanently closed admission.</exception>
    /// <remarks>
    ///     The returned task preserves load and cleanup failures. Matching source cancellation cancels it;
    ///     unrelated cancellation exceptions remain faults. Completion includes release of the retained source lease.
    /// </remarks>
    public Task EnsureAsync(BrowserSnapshot snapshot, Func<CancellationToken, Task> load)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(load);
        TaskCompletionSource completion;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(_snapshot, snapshot) && _completion is not null)
            {
                return _completion.Task;
            }

            // Existing joiners still wait for cleanup; a different canceled source cannot replace that attempt.
            if (snapshot.CancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(snapshot.CancellationToken);
            }

            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _snapshot = snapshot;
            _completion = completion;
            _admittedLoads.Add(completion.Task);
        }

        // Publish before acquiring or calling application code: loading can synchronously reenter the binding.
        _ = CompleteAsync(snapshot, load, completion);
        return completion.Task;
    }

    /// <summary>Retains the actual source through publication and cleanup, preserving independent failures.</summary>
    /// <param name="snapshot">The exact snapshot installed before callbacks start.</param>
    /// <param name="load">The catalog operation whose whole task belongs to this attempt.</param>
    /// <param name="completion">The promise already visible to reentrant and concurrent joiners.</param>
    /// <returns>Completion of terminal-state transfer; operation failures belong to the published promise.</returns>
    private async Task CompleteAsync(BrowserSnapshot snapshot, Func<CancellationToken, Task> load,
        TaskCompletionSource completion)
    {
        var token = snapshot.CancellationToken;
        BrowserLease? lease = null;
        Exception? failure = null;
        try
        {
            token.ThrowIfCancellationRequested();
            lease = snapshot.AcquireLease();
            await load(token);
            token.ThrowIfCancellationRequested();
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        if (lease is not null)
        {
            try
            {
                await lease.DisposeAsync();
            }
            catch (Exception exception)
            {
                lock (_gate)
                {
                    _pendingCleanup.Add(lease);
                }

                failure = failure is null
                    ? exception
                    : new AggregateException(
                        "Catalog loading and source cleanup both failed.", failure, exception);
            }
        }

        lock (_gate)
        {
            if (failure is not null && ReferenceEquals(_completion, completion))
            {
                _snapshot = null;
                _completion = null;
            }

            if (failure is null)
            {
                completion.TrySetResult();
            }
            else if (failure is OperationCanceledException canceled && token.IsCancellationRequested &&
                     canceled.CancellationToken == token)
            {
                completion.TrySetCanceled(token);
            }
            else
            {
                completion.TrySetException(failure);
            }

            _admittedLoads.Remove(completion.Task);
        }
    }

    /// <summary>Drains complete admitted loads before retrying all retained final-lease cleanup.</summary>
    /// <param name="admitted">Every unfinished load published before admission closed.</param>
    /// <param name="completion">The disposal attempt already visible to overlapping and reentrant callers.</param>
    /// <returns>Completion after the current cleanup result has been transferred to the shared promise.</returns>
    private async Task CompleteDisposalAsync(Task[] admitted, TaskCompletionSource completion)
    {
        try
        {
            // Each load keeps its original errors; retained cleanup is retried after every outer task settles.
            await Task.WhenAll(admitted).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await RetryCleanupAsync().ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (OperationCanceledException error)
        {
            completion.TrySetCanceled(error.CancellationToken);
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Retries one retained lease once per shared cleanup attempt and preserves independent failures.</summary>
    /// <param name="lease">The final lease whose ownership survives unsuccessful source cleanup.</param>
    /// <param name="attempt">The active attempt in which this lease has already been enrolled.</param>
    /// <returns>Completion after this lease's result is recorded and the last worker completes the shared promise.</returns>
    private async Task CompleteCleanupAsync(BrowserLease lease, CleanupAttempt attempt)
    {
        Exception? failure = null;
        try
        {
            await lease.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = error;
        }

        lock (_gate)
        {
            if (failure is null)
            {
                _pendingCleanup.Remove(lease);
            }
            else
            {
                attempt.Failures.Add(failure);
            }

            if (--attempt.Remaining != 0)
            {
                return;
            }

            if (attempt.Failures.Count == 0)
            {
                attempt.Completion.TrySetResult();
            }
            else if (attempt.Failures.Count == 1)
            {
                if (attempt.Failures[0] is OperationCanceledException canceled)
                {
                    attempt.Completion.TrySetCanceled(canceled.CancellationToken);
                }
                else
                {
                    attempt.Completion.TrySetException(attempt.Failures[0]);
                }
            }
            else
            {
                attempt.Completion.TrySetException(new AggregateException(
                    "Catalog source cleanup failed.", attempt.Failures));
            }

            _cleanup = null;
        }
    }

    /// <summary>Tracks leases enrolled by overlapping cleanup callers, guarded by the owner's gate.</summary>
    private sealed class CleanupAttempt
    {
        /// <summary>The promise published before any cleanup callback can run.</summary>
        internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Leases already visited or awaiting their single visit during this attempt.</summary>
        internal HashSet<BrowserLease> Leases { get; } = [];

        /// <summary>Independent failures from this attempt only.</summary>
        internal List<Exception> Failures { get; } = [];

        /// <summary>The number of enrolled lease cleanups that have not settled.</summary>
        internal int Remaining { get; set; }
    }
}
