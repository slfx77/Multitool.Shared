namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Retains one existing browser lease until an asynchronous dependent has retired.</summary>
/// <remarks>Optional tracing observes ownership only; it does not create another source or session.</remarks>
public sealed class ObservedBrowserLease : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly BrowserLease _lease;
    private readonly Action<string, object>? _trace;
    private Task? _release;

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

    /// <summary>Publishes the sole release task before invoking lease retirement or optional trace callbacks.</summary>
    /// <returns>The same observed retirement, including failures, for repeated callers.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_release is not null) return new ValueTask(_release);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = completion.Task;
        }

        _ = ReleaseAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Releases the lease exactly once and records completion without holding the admission lock.</summary>
    /// <param name="completion">The already published task shared by every disposal call.</param>
    private async Task ReleaseAsync(TaskCompletionSource completion)
    {
        try
        {
            await _lease.DisposeAsync().ConfigureAwait(false);
            _trace?.Invoke("native-source-released", new { sourceGeneration = _lease.Snapshot.Generation });
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }
}
