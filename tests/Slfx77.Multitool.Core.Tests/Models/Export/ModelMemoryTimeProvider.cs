namespace Slfx77.Multitool.Core.Tests;

/// <summary>Advances admission and monitor timers only when a test explicitly moves its monotonic clock.</summary>
internal sealed class ModelMemoryTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly HashSet<ModelMemoryTimer> _timers = [];
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _ticks;

    /// <summary>Uses ticks so elapsed-time calculations remain exact.</summary>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Returns the manually advanced monotonic timestamp.</summary>
    public override long GetTimestamp()
    {
        lock (_gate)
        {
            return _ticks;
        }
    }

    /// <summary>Returns a stable wall clock consistent with the manual monotonic clock.</summary>
    public override DateTimeOffset GetUtcNow()
    {
        return DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());
    }

    /// <summary>Registers an owned timer without running callbacks inline during registration.</summary>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ModelMemoryTimer(this, callback, state);
        Change(timer, dueTime, period);
        return timer;
    }

    /// <summary>Waits until a delay is actually registered before a test advances time.</summary>
    internal async Task WaitForTimerAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task changed;
            lock (_gate)
            {
                if (_timers.Any(timer => timer.DueTicks != long.MaxValue))
                {
                    return;
                }

                changed = _changed.Task;
            }

            await changed.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Moves the clock forward and invokes each currently due timer once outside the timer lock.</summary>
    internal void Advance(TimeSpan elapsed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        ModelMemoryTimer[] due;
        lock (_gate)
        {
            _ticks = checked(_ticks + elapsed.Ticks);
            due = [.. _timers.Where(timer => timer.DueTicks <= _ticks)];
            foreach (var timer in due)
            {
                timer.DueTicks = timer.PeriodTicks > 0 ? checked(_ticks + timer.PeriodTicks) : long.MaxValue;
            }
        }

        foreach (var timer in due)
        {
            timer.Callback(timer.State);
        }
    }

    /// <summary>Updates one live timer and wakes registration waiters.</summary>
    internal bool Change(ModelMemoryTimer timer, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime < Timeout.InfiniteTimeSpan || period < Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(dueTime));
        }

        TaskCompletionSource changed;
        lock (_gate)
        {
            if (timer.Disposed)
            {
                return false;
            }

            timer.DueTicks = dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue : checked(_ticks + dueTime.Ticks);
            timer.PeriodTicks = period.Ticks;
            _timers.Add(timer);
            changed = _changed;
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        changed.TrySetResult();
        return true;
    }

    /// <summary>Removes only the disposing timer.</summary>
    internal void Remove(ModelMemoryTimer timer)
    {
        lock (_gate)
        {
            timer.Disposed = true;
            _timers.Remove(timer);
        }
    }
}
