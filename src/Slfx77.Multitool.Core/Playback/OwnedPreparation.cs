using System.Runtime.ExceptionServices;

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
    private readonly object _gate = new();
    private readonly HashSet<Task> _pending = [];
    private CancellationTokenSource? _current;
    private bool _disposed;
    private Task? _shutdown;

    /// <summary>Rejects new requests, cancels pending preparation, and waits for stale-result cleanup.</summary>
    /// <returns>The same shutdown operation for repeated calls.</returns>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_shutdown is not null) return new ValueTask(_shutdown);
            _disposed = true;
            Exception? cancellationFailure = null;
            try
            {
                Cancel();
            }
            catch (Exception ex)
            {
                cancellationFailure = ex;
            }

            _shutdown = DrainAsync([.. _pending], cancellationFailure);
            return new ValueTask(_shutdown);
        }
    }

    /// <summary>Runs a preparation and adopts it only while its request and source token remain current.</summary>
    /// <param name="prepare">Creates an independently owned result; a failed factory retains its own partial resources.</param>
    /// <param name="adopt">Takes ownership after returning normally. It must not reenter this preparation object.</param>
    /// <param name="cancellationToken">The source or caller lifetime that invalidates this request.</param>
    /// <returns>True when adoption succeeds; false when the request is canceled or superseded.</returns>
    /// <exception cref="ObjectDisposedException">Shutdown has started.</exception>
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
                if (ReferenceEquals(_current, work)) _current = null;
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
            if (result is null) throw new InvalidOperationException("Preparation returned a null owned result.");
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
                if (!_disposed && !work.IsCancellationRequested && ReferenceEquals(_current, work)) failure = ex;
            }
        }
        finally
        {
            if (result is not null)
            {
                try
                {
                    await result.DisposeAsync();
                }
                catch (Exception ex)
                {
                    failure = failure is null ? ex : new AggregateException(failure, ex);
                }
            }

            lock (_gate)
            {
                if (ReferenceEquals(_current, work)) _current = null;
                work.Dispose();
                if (failure is null) completion.TrySetResult(accepted);
                else completion.TrySetException(failure);
                _pending.Remove(completion.Task);
            }
        }
    }

    /// <summary>Waits for all resource cleanup even when cancellation callbacks or a pending task fail.</summary>
    private static async Task DrainAsync(Task[] pending, Exception? cancellationFailure)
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

        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
