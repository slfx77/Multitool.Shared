namespace Slfx77.Multitool.Core.Tests;

/// <summary>Represents one manually scheduled timer owned by a memory-gate test clock.</summary>
internal sealed class ModelMemoryTimer : ITimer
{
    private readonly ModelMemoryTimeProvider _owner;

    /// <summary>Retains the timer callback without scheduling it until Change is called.</summary>
    internal ModelMemoryTimer(ModelMemoryTimeProvider owner, TimerCallback callback, object? state)
    {
        _owner = owner;
        Callback = callback;
        State = state;
    }

    /// <summary>The callback invoked when the test explicitly advances its timer.</summary>
    internal TimerCallback Callback { get; }

    /// <summary>The callback state retained by Task.Delay.</summary>
    internal object? State { get; }

    /// <summary>The next monotonic due timestamp, guarded by the owner.</summary>
    internal long DueTicks { get; set; } = long.MaxValue;

    /// <summary>The optional repeat interval, guarded by the owner.</summary>
    internal long PeriodTicks { get; set; }

    /// <summary>Whether the owner already removed this timer.</summary>
    internal bool Disposed { get; set; }

    /// <summary>Changes the manual due time when this timer is still live.</summary>
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        return _owner.Change(this, dueTime, period);
    }

    /// <summary>Removes this timer from future clock advances.</summary>
    public void Dispose()
    {
        _owner.Remove(this);
    }

    /// <summary>Removes this timer synchronously; the manual clock never queues callback workers.</summary>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
