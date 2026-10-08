namespace Slfx77.Multitool.Core.Concurrency;

/// <summary>Coordinates worker or context-bound preparation and publishes only the newest uncanceled result.</summary>
/// <remarks>
///     Preparation may ignore cancellation. Optional concurrency limits bound those active preparations;
///     replaced requests waiting for a slot never start. Publication runs on the calling context.
///     Results are borrowed values: preparation owns any resources that cannot be transferred or discarded
///     normally. Use <see cref="Playback.OwnedPreparation{T}" /> for independently disposable results.
/// </remarks>
public sealed class LatestOnlyJob : IDisposable, IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly HashSet<Task> _pending = [];
    private readonly SemaphoreSlim? _slots;
    private CancellationTokenSource? _current;
    private bool _disposed;
    private Task? _shutdown;

    /// <summary>Creates a latest-result coordinator, optionally bounding simultaneous preparation.</summary>
    /// <param name="maximumConcurrency">Positive preparation limit, or null to preserve unrestricted overlap.</param>
    /// <exception cref="ArgumentOutOfRangeException">The supplied limit is not positive.</exception>
    /// <remarks>A limit of one is useful for large image decodes. Waiting does not block the calling context.</remarks>
    public LatestOnlyJob(int? maximumConcurrency = null)
    {
        if (maximumConcurrency is { } limit)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit, nameof(maximumConcurrency));
            _slots = new SemaphoreSlim(limit, limit);
        }
    }

    /// <summary>Prevents further work and drains every admitted request, including superseded preparations.</summary>
    /// <returns>The same shutdown task on repeated calls; completion includes token and worker-slot cleanup.</returns>
    /// <remarks>
    ///     Current preparation/publication failures belong to their returned request tasks. Cancellation-callback
    ///     failures reach shutdown.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(StartShutdown());
    }

    /// <summary>Starts cancellation and cleanup without blocking a context needed by unfinished preparation.</summary>
    /// <remarks>
    ///     Await <see cref="DisposeAsync" /> before releasing borrowed input owners; it also reports
    ///     cancellation-callback failures.
    /// </remarks>
    public void Dispose()
    {
        _ = StartShutdown();
    }

    /// <summary>Prepares a result on a worker and applies it on the captured context while the request remains current.</summary>
    /// <typeparam name="T">The prepared result type.</typeparam>
    /// <param name="work">Synchronous preparation that may observe cancellation.</param>
    /// <param name="apply">Publication callback for the current result.</param>
    /// <returns>Completion after preparation and conditional publication; cancellation and obsolete failures are suppressed.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    public Task RunAsync<T>(Func<CancellationToken, T> work, Action<T> apply)
    {
        return RunAsync(work, apply, CancellationToken.None);
    }

    /// <summary>Runs worker-thread preparation linked to an owning source lifetime.</summary>
    /// <typeparam name="T">The prepared result type.</typeparam>
    /// <param name="work">Synchronous preparation run on the thread pool after any worker-slot wait.</param>
    /// <param name="apply">Publication callback invoked on the captured context only for the current result.</param>
    /// <param name="cancellationToken">The source lifetime, in addition to replacement and shutdown cancellation.</param>
    /// <returns>Completion after cleanup; current preparation/publication failures propagate to this task.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    public async Task RunAsync<T>(Func<CancellationToken, T> work, Action<T> apply, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(apply);
        await RunCoreAsync(token => Task.Run(() => work(token), token), apply, cancellationToken);
    }

    /// <summary>Starts asynchronous preparation on the calling context and publishes only its current result.</summary>
    /// <typeparam name="T">The prepared result type.</typeparam>
    /// <param name="prepare">Preparation invoked inline when a slot is available, or on the captured context after waiting.</param>
    /// <param name="apply">Publication callback invoked on the captured context.</param>
    /// <param name="cancellationToken">Optional owning source lifetime.</param>
    /// <returns>Completion after cleanup; current preparation/publication failures propagate to this task.</returns>
    /// <exception cref="ArgumentNullException">A callback is null.</exception>
    /// <remarks>
    ///     Preparation chooses its own context after awaiting. Requests after shutdown complete without invoking either
    ///     callback.
    /// </remarks>
    public Task RunOnContextAsync<T>(Func<CancellationToken, Task<T>> prepare, Action<T> apply,
        CancellationToken cancellationToken = default)
    {
        return RunCoreAsync(prepare, apply, cancellationToken);
    }

    /// <summary>Invalidates the current request without preventing a subsequent request.</summary>
    /// <remarks>Cancellation-callback failures may propagate after publication rights have been removed.</remarks>
    public void Cancel()
    {
        lock (_gate)
        {
            var current = _current;
            _current = null;
            current?.Cancel();
        }
    }

    /// <summary>Cancels publication and drains all requests admitted before this call's cancellation callbacks.</summary>
    /// <returns>Completion after the captured requests release their tokens and slots, including superseded preparation.</returns>
    /// <remarks>
    ///     Admission remains open and worker slots remain reusable. Requests admitted by cancellation callbacks or after
    ///     this call are neither canceled nor included in its drain. Cancellation-callback failures are reported only
    ///     after the captured work retires; preparation failures remain with their returned request tasks.
    /// </remarks>
    public Task CancelAndDrainAsync()
    {
        lock (_gate)
        {
            var current = _current;
            _current = null;
            Task[] pending = [.. _pending];
            Exception? failure = null;
            try
            {
                current?.Cancel();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = DrainAsync(pending, failure, completion, false);
            return completion.Task;
        }
    }

    /// <summary>Tracks request ownership before cancellation can reenter shutdown, then prepares and conditionally publishes.</summary>
    /// <typeparam name="T">The borrowed result type.</typeparam>
    /// <param name="prepare">Preparation executed after cancellation of its predecessor and optional slot admission.</param>
    /// <param name="apply">The current result's publication callback.</param>
    /// <param name="cancellationToken">The source lifetime linked to this request.</param>
    /// <returns>Completion after token and slot cleanup; cancellation and obsolete failures are suppressed.</returns>
    private async Task RunCoreAsync<T>(Func<CancellationToken, Task<T>> prepare, Action<T> apply,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(apply);
        CancellationTokenSource? work = null;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ownsSlot = false;
        try
        {
            lock (_gate)
            {
                if (_disposed) return;
                work = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var previous = _current;
                _current = work;
                // A cancellation callback can reenter shutdown; it must already see this request.
                _pending.Add(completion.Task);
                previous?.Cancel();
            }

            var token = work.Token;
            token.ThrowIfCancellationRequested();
            if (_slots is not null)
            {
                await _slots.WaitAsync(token);
                ownsSlot = true;
                token.ThrowIfCancellationRequested();
            }

            var result = await prepare(token);
            lock (_gate)
            {
                if (!token.IsCancellationRequested && ReferenceEquals(_current, work)) apply(result);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancellation is a normal selection transition, including uncooperative predecessors.
        }
        catch (Exception) when (work is not null && (work.IsCancellationRequested || !IsCurrent(work)))
        {
            // An obsolete failure belongs to its old request and must not replace the current UI.
        }
        finally
        {
            if (work is not null)
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_current, work)) _current = null;
                    work.Dispose();
                    if (ownsSlot) _slots!.Release();
                    completion.SetResult();
                    _pending.Remove(completion.Task);
                }
            }
        }
    }

    /// <summary>Checks whether an invocation still owns publication rights under the admission lock.</summary>
    /// <param name="work">The token source owned by that invocation.</param>
    /// <returns>Whether replacement, cancellation or shutdown has left the invocation current.</returns>
    private bool IsCurrent(CancellationTokenSource work)
    {
        lock (_gate) return ReferenceEquals(_current, work);
    }

    /// <summary>Publishes one shutdown operation before invoking callbacks that could reenter disposal.</summary>
    /// <returns>The retained operation, which waits for every pending request even if cancellation fails.</returns>
    private Task StartShutdown()
    {
        lock (_gate)
        {
            if (_shutdown is not null) return _shutdown;
            _disposed = true;
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            Exception? failure = null;
            try
            {
                Cancel();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            _ = DrainAsync([.. _pending], failure, completion, true);
            return _shutdown;
        }
    }

    /// <summary>Completes a captured drain only after every included request has released its slot and token.</summary>
    /// <param name="pending">Cleanup signals captured under the admission lock.</param>
    /// <param name="failure">A cancellation-callback failure reported after drainage.</param>
    /// <param name="completion">The published drain or shutdown completion.</param>
    /// <param name="disposeSlots">Whether shutdown has closed admission and owns final concurrency-gate cleanup.</param>
    /// <returns>Completion after optional gate cleanup and publication of any cancellation failure.</returns>
    private async Task DrainAsync(Task[] pending, Exception? failure, TaskCompletionSource completion, bool disposeSlots)
    {
        await Task.WhenAll(pending).ConfigureAwait(false);
        if (disposeSlots) _slots?.Dispose();
        if (failure is null) completion.SetResult();
        else completion.SetException(failure);
    }
}
