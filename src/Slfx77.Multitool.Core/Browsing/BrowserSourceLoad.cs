// SPDX-License-Identifier: 0BSD
// Owned AWE adaptation; see Browsing/NOTICE.md in Core for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Shares one complete catalog load for an exact source snapshot, including its owned lease cleanup.</summary>
/// <remarks>
///     Callbacks retain the initiating synchronization context. Source replacement still belongs to BrowserSession;
///     this owner neither starts a second session nor cancels unrelated work. Use one instance per workflow.
///     Callers serialize admission with their source publication and verify that the exact snapshot is current
///     before admission and result publication. This retains the latest admitted snapshot, not a history of loads.
/// </remarks>
public sealed class BrowserSourceLoad
{
    private readonly object _gate = new();
    private TaskCompletionSource? _completion;
    private BrowserSnapshot? _snapshot;

    /// <summary>Joins pending or successful work for this exact snapshot, or starts one retry after failure.</summary>
    /// <param name="snapshot">The existing browser snapshot whose lease encloses the load.</param>
    /// <param name="load">Publishes the catalog on the initiating context; invoked once for a shared attempt.</param>
    /// <returns>The same completion task for all joiners, completed only after the source lease is released.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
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
                failure = failure is null
                    ? exception
                    : new AggregateException(
                        "Catalog loading and source cleanup both failed.", failure, exception);
            }
        }

        if (failure is null)
        {
            completion.TrySetResult();
            return;
        }

        lock (_gate)
        {
            if (ReferenceEquals(_completion, completion))
            {
                _snapshot = null;
                _completion = null;
            }
        }

        if (failure is OperationCanceledException canceled && token.IsCancellationRequested &&
            canceled.CancellationToken == token)
        {
            completion.TrySetCanceled(token);
        }
        else
        {
            completion.TrySetException(failure);
        }
    }
}
