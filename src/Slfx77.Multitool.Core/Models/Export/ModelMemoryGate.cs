namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Applies fixed per-item memory admission and cooperative execution monitoring without owning source or writer
///     implementations.
/// </summary>
/// <remarks>
///     Runs are independent; callers serialize a batch and stop after memory pressure. Process counters are sampled
///     evidence,
///     not hard limits. The action must honor cancellation and must not return before its decoder/writer work retires.
///     Item cancellation callbacks must not wait for the run's returned task, because retirement awaits those callbacks.
/// </remarks>
public sealed class ModelMemoryGate
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MaximumAdmissionWait = TimeSpan.FromSeconds(60);
    private readonly Func<ModelMemorySample> _capture;
    private readonly TimeProvider _timeProvider;

    /// <summary>Borrows a system-memory observer and a monotonic clock; policy thresholds cannot be lowered by callers.</summary>
    /// <param name="capture">An operating-system observation that throws when required capacity counters cannot be measured.</param>
    /// <param name="timeProvider">The timer/elapsed-time provider, or the system provider.</param>
    /// <exception cref="ArgumentNullException">The observer is null.</exception>
    public ModelMemoryGate(Func<ModelMemorySample> capture, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(capture);
        _capture = capture;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    ///     Waits up to one minute for the estimate, then runs and drains one cancellable action under the fixed reserve
    ///     monitor.
    /// </summary>
    /// <param name="estimate">The explained per-item requirement, including the mandatory 4 GiB minimum.</param>
    /// <param name="execute">The operation receiving an owned item token; a returned value survives late stop requests.</param>
    /// <param name="cancellationToken">The caller's cancellation lifetime.</param>
    /// <returns>Terminal accounting after the action, monitor and dispatched cancellation callbacks finish.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <remarks>Observation and synchronous action setup run on the worker pool, never inline on the invoking UI thread.</remarks>
    public Task<ModelMemoryRunResult<T>> RunAsync<T>(ModelMemoryEstimate estimate,
        Func<CancellationToken, Task<T>> execute, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(estimate);
        ArgumentNullException.ThrowIfNull(execute);
        return Task.Run(() => RunWorkerAsync(estimate, execute, cancellationToken), CancellationToken.None);
    }

    /// <summary>Serializes admission observations and then waits for the action and its monitor to retire.</summary>
    private async Task<ModelMemoryRunResult<T>> RunWorkerAsync<T>(ModelMemoryEstimate estimate,
        Func<CancellationToken, Task<T>> execute, CancellationToken cancellationToken)
    {
        var state = new ModelMemoryRunState();
        var started = _timeProvider.GetTimestamp();
        var admitted = false;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sample = await Task.Run(() => Capture(state), cancellationToken).ConfigureAwait(false);
                if (sample.Capacity.MeetsRequirement(estimate.RequiredAvailableBytes))
                {
                    state.AdmissionCapacity = sample.Capacity;
                    admitted = true;
                    break;
                }

                var elapsed = _timeProvider.GetElapsedTime(started);
                if (elapsed >= MaximumAdmissionWait)
                {
                    state.MemoryPressure = true;
                    break;
                }

                await Task.Delay(TimeSpan.FromTicks(Math.Min(PollInterval.Ticks,
                    (MaximumAdmissionWait - elapsed).Ticks)), _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            state.Failure = exception;
        }

        var admissionWait = _timeProvider.GetElapsedTime(started);
        if (!admitted)
        {
            return new ModelMemoryRunResult<T>(default, state.Failure, false, cancellationToken.IsCancellationRequested,
                state.MemoryPressure, state.Snapshot(estimate, admissionWait));
        }

        using var itemCancellation = new CancellationTokenSource();
        using var monitorStop = new CancellationTokenSource();
        using var monitorWait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, monitorStop.Token);
        var monitorReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? callerCancellation = null;
        // CancelAsync changes the requested flag before it returns, while callbacks execute asynchronously.
        // The monitor may also request cancellation; whichever call wins retains and drains its callback task.
        var callerRegistration =
            cancellationToken.UnsafeRegister(_ => callerCancellation = itemCancellation.CancelAsync(), null);
        var monitor = MonitorAsync(state, itemCancellation, monitorReady, monitorStop.Token, monitorWait.Token,
            cancellationToken);
        T? result = default;
        Exception? actionFailure = null;
        try
        {
            await monitorReady.Task.ConfigureAwait(false);
            if (!itemCancellation.IsCancellationRequested)
            {
                result = await execute(itemCancellation.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException exception) when
            (itemCancellation.IsCancellationRequested && exception.CancellationToken == itemCancellation.Token)
        {
        }
        catch (Exception exception) when (!IsFatal(exception))
        {
            actionFailure = exception;
        }
        finally
        {
            try
            {
                await monitorStop.CancelAsync().ConfigureAwait(false);
                await monitor.ConfigureAwait(false);
            }
            finally
            {
                // Unregister and await any forwarding callback before reading its task or disposing the item CTS.
                await callerRegistration.DisposeAsync().ConfigureAwait(false);
                try
                {
                    if (callerCancellation is not null)
                    {
                        await callerCancellation.ConfigureAwait(false);
                    }
                }
                catch (Exception exception)
                {
                    state.Failure = Combine(state.Failure, exception);
                }
            }
        }

        return new ModelMemoryRunResult<T>(result, Combine(state.Failure, actionFailure), true,
            cancellationToken.IsCancellationRequested,
            state.MemoryPressure, state.Snapshot(estimate, admissionWait));
    }

    /// <summary>
    ///     Samples immediately and every five seconds, requesting and draining cancellation on pressure, observer failure
    ///     or caller cancellation.
    /// </summary>
    private async Task MonitorAsync(ModelMemoryRunState state, CancellationTokenSource itemCancellation,
        TaskCompletionSource ready, CancellationToken stopToken, CancellationToken waitToken,
        CancellationToken callerToken)
    {
        try
        {
            while (!stopToken.IsCancellationRequested)
            {
                if (callerToken.IsCancellationRequested)
                {
                    await CancelItemAsync(itemCancellation, state).ConfigureAwait(false);
                    return;
                }

                // Custom timer providers may fire on their caller's thread; capture explicitly stays on the pool.
                var sample = await Task.Run(() => Capture(state), stopToken).ConfigureAwait(false);
                if (!sample.Capacity.MeetsRequirement(ModelMemoryEstimate.ExecutionReserveBytes))
                {
                    state.MemoryPressure = true;
                    await CancelItemAsync(itemCancellation, state).ConfigureAwait(false);
                    return;
                }

                ready.TrySetResult();
                try
                {
                    await Task.Delay(PollInterval, _timeProvider, waitToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (waitToken.IsCancellationRequested)
                {
                }
            }
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            state.Failure = exception;
            await CancelItemAsync(itemCancellation, state).ConfigureAwait(false);
            if (IsFatal(exception))
            {
                throw;
            }
        }
        finally
        {
            ready.TrySetResult();
        }
    }

    /// <summary>Observes a mandatory explicit system capacity and updates bounded sampling evidence.</summary>
    private ModelMemorySample Capture(ModelMemoryRunState state)
    {
        var sample = _capture() ??
                     throw new InvalidOperationException("The memory observer returned no system-memory sample.");
        state.Observe(sample);
        return sample;
    }

    /// <summary>Awaits all asynchronously dispatched item callbacks and retains their failures.</summary>
    private static async Task CancelItemAsync(CancellationTokenSource cancellation, ModelMemoryRunState state)
    {
        try
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            state.Failure = Combine(state.Failure, exception);
        }
    }

    /// <summary>Preserves independent monitor/callback and action failures without replacing the earlier cause.</summary>
    private static Exception? Combine(Exception? first, Exception? second)
    {
        return first is null ? second : second is null ? first : new AggregateException(first, second);
    }

    /// <summary>Leaves exhausted-memory and process-corrupting faults outside ordinary item-result accounting.</summary>
    private static bool IsFatal(Exception error)
    {
        return error is OutOfMemoryException or StackOverflowException or AccessViolationException;
    }
}
