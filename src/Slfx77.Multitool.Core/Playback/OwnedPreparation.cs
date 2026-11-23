using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.Core.Playback;

/// <summary>Prepares the latest disposable result and releases every result that cannot be adopted.</summary>
/// <typeparam name="T">An independently owned result whose disposal is asynchronous.</typeparam>
/// <remarks>
///     Factories run on the caller's context and should move blocking work off that context themselves.
///     Adoption is synchronous on the captured context. Ownership transfers only when adoption returns normally;
///     the callback must not retain a result when it throws. Shutdown drains factories that ignore cancellation.
/// </remarks>
public sealed class OwnedPreparation<T> : IAsyncDisposable where T : class, IAsyncDisposable
{
    private readonly RetainedAsyncDisposal _discarded = new();
    private readonly object _gate = new();
    private readonly HashSet<Task> _pending = [];
    private readonly Action<T, Exception>? _retainFailedCleanup;
    private CancellationTokenSource? _current;
    private bool _disposed;
    private Task? _shutdown;
    private Exception? _shutdownFailure;

    /// <summary>Retains discarded results locally until their asynchronous cleanup succeeds.</summary>
    public OwnedPreparation()
    {
    }

    /// <summary>Transfers failed discarded cleanup to an existing caller-owned retirement holder.</summary>
    /// <param name="retainFailedCleanup">
    ///     Synchronously retains the result's exact unfinished cleanup ownership and failure before returning.
    ///     Returning normally transfers cleanup ownership; a throwing callback must not retain the result.
    /// </param>
    /// <remarks>
    ///     The callback runs on the cleanup continuation's context and may observe shutdown without awaiting
    ///     its own pending request. If transfer throws, this preparation retains the result for explicit cleanup retry.
    /// </remarks>
    public OwnedPreparation(Action<T, Exception> retainFailedCleanup)
    {
        ArgumentNullException.ThrowIfNull(retainFailedCleanup);
        _retainFailedCleanup = retainFailedCleanup;
    }

    /// <summary>Rejects new requests, cancels pending preparation, and waits for stale-result cleanup.</summary>
    /// <returns>The same in-flight shutdown operation, or one explicit retry of retained failed cleanup.</returns>
    /// <remarks>
    ///     Each attempt retries only cleanup that had already failed when its snapshot was taken.
    ///     Results whose initial cleanup fails during this attempt remain retained for a later explicit call.
    ///     Once no failed owner remains, repeated calls preserve the last shutdown outcome.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        Task[] pending;
        Task cleanup;
        Exception? cancellationFailure;
        lock (_gate)
        {
            if (_shutdown is not null && (!_shutdown.IsCompleted || !_discarded.HasPending))
            {
                return new ValueTask(_shutdown);
            }

            _disposed = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            pending = [.. _pending];
            cancellationFailure = _shutdownFailure;
            // Publish before either cleanup or cancellation can synchronously reenter shutdown.
            // Capture old failures before cancellation can settle a pending result's first cleanup.
            cleanup = _discarded.RetryFailedAsync();
            try
            {
                Cancel();
            }
            catch (Exception ex)
            {
                _shutdownFailure = cancellationFailure = cancellationFailure is null
                    ? ex
                    : new AggregateException(cancellationFailure, ex);
            }
        }

        _ = DrainAsync(pending, cleanup, cancellationFailure, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Runs a preparation and adopts it only while its request and source token remain current.</summary>
    /// <param name="prepare">Creates an independently owned result; a failed factory retains its own partial resources.</param>
    /// <param name="adopt">Takes ownership after returning normally. It must not reenter this preparation object.</param>
    /// <param name="cancellationToken">The source or caller lifetime that invalidates this request.</param>
    /// <returns>True when adoption succeeds; false when the request is canceled or superseded.</returns>
    /// <exception cref="ObjectDisposedException">Shutdown has started.</exception>
    /// <exception cref="InvalidOperationException">A discarded result still requires explicit shutdown cleanup.</exception>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    /// <remarks>Current preparation/adoption failures and all result-cleanup failures reach the returned task.</remarks>
    public Task<bool> RunAsync(Func<CancellationToken, Task<T>> prepare, Action<T> adopt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(adopt);
        CancellationTokenSource work;
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_discarded.HasPending)
            {
                throw new InvalidOperationException("Failed preparation cleanup must complete before another request.");
            }

            work = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var previous = _current;
            _current = work;
            // Cancellation callbacks may synchronously request shutdown. Publish the owned operation
            // before invoking them so shutdown also drains this request's terminal cleanup.
            _pending.Add(completion.Task);
            try
            {
                previous?.Cancel();
            }
            catch (Exception ex)
            {
                if (_disposed)
                {
                    _shutdownFailure = _shutdownFailure is null ? ex : new AggregateException(_shutdownFailure, ex);
                }

                if (ReferenceEquals(_current, work))
                {
                    _current = null;
                }

                work.Dispose();
                completion.TrySetException(ex);
                _pending.Remove(completion.Task);
                return completion.Task;
            }
        }

        _ = CompleteAsync(work, prepare, adopt, completion);
        return completion.Task;
    }

    /// <summary>Invalidates the current request without releasing a result already transferred to its caller.</summary>
    /// <remarks>Cancellation callback failures may propagate, but the request is invalidated before callbacks run.</remarks>
    public void Cancel()
    {
        lock (_gate)
        {
            var work = _current;
            _current = null;
            work?.Cancel();
        }
    }

    /// <summary>Observes preparation and cleanup before completing the externally tracked task.</summary>
    private async Task CompleteAsync(CancellationTokenSource work, Func<CancellationToken, Task<T>> prepare,
        Action<T> adopt, TaskCompletionSource<bool> completion)
    {
        T? result = null;
        Exception? failure = null;
        var accepted = false;
        try
        {
            work.Token.ThrowIfCancellationRequested();
            result = await prepare(work.Token);
            if (result is null)
            {
                throw new InvalidOperationException("Preparation returned a null owned result.");
            }

            lock (_gate)
            {
                if (!_disposed && !work.IsCancellationRequested && ReferenceEquals(_current, work))
                {
                    adopt(result);
                    result = null;
                    accepted = true;
                }
            }
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (!_disposed && !work.IsCancellationRequested && ReferenceEquals(_current, work))
                {
                    failure = ex;
                }
            }
        }
        finally
        {
            var nonCleanupFailure = failure;
            if (result is not null)
            {
                try
                {
                    await result.DisposeAsync();
                }
                catch (Exception ex)
                {
                    var transferred = false;
                    var cleanupFailure = ex;
                    if (_retainFailedCleanup is not null)
                    {
                        try
                        {
                            _retainFailedCleanup(result, ex);
                            transferred = true;
                        }
                        catch (Exception transferFailure)
                        {
                            cleanupFailure = new AggregateException(ex, transferFailure);
                            nonCleanupFailure = nonCleanupFailure is null
                                ? transferFailure
                                : new AggregateException(nonCleanupFailure, transferFailure);
                        }
                    }

                    if (!transferred)
                    {
                        lock (_gate)
                        {
                            _discarded.RetainFailed(result);
                        }
                    }

                    failure = failure is null ? cleanupFailure : new AggregateException(failure, cleanupFailure);
                }
            }

            lock (_gate)
            {
                if (_disposed && nonCleanupFailure is not null)
                {
                    _shutdownFailure = _shutdownFailure is null
                        ? nonCleanupFailure
                        : new AggregateException(_shutdownFailure, nonCleanupFailure);
                }

                if (ReferenceEquals(_current, work))
                {
                    _current = null;
                }

                work.Dispose();
                if (failure is null)
                {
                    completion.TrySetResult(accepted);
                }
                else
                {
                    completion.TrySetException(failure);
                }

                _pending.Remove(completion.Task);
            }
        }
    }

    /// <summary>Waits for all resource cleanup even when cancellation callbacks or a pending task fail.</summary>
    private static async Task DrainAsync(Task[] pending, Task cleanup, Exception? cancellationFailure,
        TaskCompletionSource completion)
    {
        var failure = cancellationFailure;
        try
        {
            await Task.WhenAll(pending);
        }
        catch (Exception ex)
        {
            failure = failure is null ? ex : new AggregateException(failure, ex);
        }

        try
        {
            await cleanup;
        }
        catch (Exception ex)
        {
            failure = failure is null ? ex : new AggregateException(failure, ex);
        }

        if (failure is null)
        {
            completion.TrySetResult();
        }
        else if (failure is OperationCanceledException canceled)
        {
            completion.TrySetCanceled(canceled.CancellationToken);
        }
        else
        {
            completion.TrySetException(failure);
        }
    }
}
