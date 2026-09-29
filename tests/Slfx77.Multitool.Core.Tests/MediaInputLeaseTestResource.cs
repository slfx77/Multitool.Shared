namespace Slfx77.Multitool.Core.Tests;

/// <summary>Records actual ordered prerequisite-release calls and permits a focused failure or pending-drain injection.</summary>
internal sealed class MediaInputLeaseTestResource : IAsyncDisposable
{
    private readonly IList<string> _history;
    private readonly string _name;
    private readonly Func<int, ValueTask>? _release;
    private int _calls;

    /// <summary>Creates one synthetic prerequisite without copying source data or invoking disposal.</summary>
    /// <param name="name">The independently expected release identity.</param>
    /// <param name="history">The observed call order.</param>
    /// <param name="release">Optional behavior receiving the one-based call count.</param>
    internal MediaInputLeaseTestResource(string name, IList<string> history, Func<int, ValueTask>? release = null)
    {
        _name = name;
        _history = history;
        _release = release;
    }

    /// <summary>The number of actual prerequisite release attempts, including failures.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>Records a release attempt before running the controlled completion or failure behavior.</summary>
    /// <returns>The configured attempt, or successful immediate completion.</returns>
    public ValueTask DisposeAsync()
    {
        var call = Interlocked.Increment(ref _calls);
        _history.Add(_name);
        return _release?.Invoke(call) ?? ValueTask.CompletedTask;
    }
}
