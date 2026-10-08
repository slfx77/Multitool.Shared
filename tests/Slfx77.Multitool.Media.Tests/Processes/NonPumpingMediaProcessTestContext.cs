using System.Collections.Concurrent;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Records forbidden caller-context continuations without pumping them during the tested operation.</summary>
internal sealed class NonPumpingMediaProcessTestContext : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _pending = new();
    private int _posts;

    /// <summary>Gets the total number of continuations incorrectly posted to this caller context.</summary>
    internal int Posts => Volatile.Read(ref _posts);

    /// <summary>Retains a continuation for failed-test cleanup instead of executing it as an implicit message pump.</summary>
    /// <param name="d">The pending continuation.</param>
    /// <param name="state">Its original state.</param>
    public override void Post(SendOrPostCallback d, object? state)
    {
        Interlocked.Increment(ref _posts);
        _pending.Enqueue((d, state));
    }

    /// <summary>Unblocks captured continuations only during final cleanup so a regression does not leak its child process.</summary>
    internal void RunPostedCallbacks()
    {
        while (_pending.TryDequeue(out var work))
        {
            work.Callback(work.State);
        }
    }
}
