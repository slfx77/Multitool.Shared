namespace Slfx77.Multitool.Core.Tests;

/// <summary>Records each attempted ownership release while allowing a test to block, fail or reenter disposal.</summary>
internal sealed class ThumbnailOwnershipTestResource : IAsyncDisposable
{
    private readonly Func<ValueTask> _release;
    private int _calls;

    /// <summary>Creates a resource with a caller-controlled retirement boundary.</summary>
    /// <param name="release">The action invoked for every disposal attempt, without suppressing duplicate calls.</param>
    public ThumbnailOwnershipTestResource(Func<ValueTask>? release = null)
    {
        _release = release ?? (() => ValueTask.CompletedTask);
    }

    /// <summary>Gets the number of attempted releases, including attempts that failed.</summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <summary>Records the attempt before running the test's asynchronous retirement behavior.</summary>
    /// <returns>The supplied retirement task, including any failure.</returns>
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _calls);
        return _release();
    }
}
