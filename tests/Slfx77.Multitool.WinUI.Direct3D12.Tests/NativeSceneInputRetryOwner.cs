namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Records prerequisite release attempts with an optional controlled failure, cancellation or drain.</summary>
internal sealed class NativeSceneInputRetryOwner : IAsyncDisposable
{
    private readonly IList<string> _history;
    private readonly string _name;
    private readonly Func<int, ValueTask>? _release;
    private int _calls;

    /// <summary>Creates one prerequisite without acquiring a source or invoking its release callback.</summary>
    /// <param name="name">The identity recorded for each actual release attempt.</param>
    /// <param name="history">The ordered calls observed by the test.</param>
    /// <param name="release">Optional completion behavior receiving the one-based attempt count.</param>
    internal NativeSceneInputRetryOwner(string name, IList<string> history, Func<int, ValueTask>? release = null)
    {
        _name = name;
        _history = history;
        _release = release;
    }

    /// <summary>Gets the number of actual release attempts, including incomplete or failed attempts.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>Records one actual release before invoking the optional controlled completion behavior.</summary>
    /// <returns>The configured release attempt, or immediate successful completion.</returns>
    public ValueTask DisposeAsync()
    {
        var call = Interlocked.Increment(ref _calls);
        _history.Add(_name);
        return _release?.Invoke(call) ?? ValueTask.CompletedTask;
    }
}
