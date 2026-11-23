namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Retains one existing browser lease until an asynchronous dependent has retired.</summary>
/// <remarks>Optional tracing observes ownership only; it does not create another source or session.</remarks>
public sealed class ObservedBrowserLease : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly BrowserLease _lease;
    private readonly Action<string, object>? _trace;
    private Task? _release;
    private bool _releaseObserved;

    /// <summary>Accepts an already acquired lease after the optional acquisition observation succeeds.</summary>
    /// <param name="lease">The exact session lease acquired inside a dependent preparation factory.</param>
    /// <param name="trace">Optional generic observations; construction failure leaves release responsibility with the caller.</param>
    public ObservedBrowserLease(BrowserLease lease, Action<string, object>? trace = null)
    {
        ArgumentNullException.ThrowIfNull(lease);
        _lease = lease;
        _trace = trace;
        _trace?.Invoke("native-source-acquired", new { sourceGeneration = lease.Snapshot.Generation });
    }

    /// <summary>Publishes each release attempt before callbacks, sharing active cleanup and retrying failed attempts.</summary>
    /// <returns>The active or successful retirement task, or an explicit retry of a failed release.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_release is not null && !_release.IsFaulted && !_release.IsCanceled)
            {
                return new ValueTask(_release);
            }

            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = completion.Task;
        }

        _ = ReleaseAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Retries unfinished lease cleanup and attempts the release observation once after successful cleanup.</summary>
    /// <param name="completion">The already published task shared by every disposal call.</param>
    private async Task ReleaseAsync(TaskCompletionSource completion)
    {
        try
        {
            await _lease.DisposeAsync().ConfigureAwait(false);
            if (!_releaseObserved)
            {
                _releaseObserved = true;
                _trace?.Invoke("native-source-released", new { sourceGeneration = _lease.Snapshot.Generation });
            }

            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }
}
