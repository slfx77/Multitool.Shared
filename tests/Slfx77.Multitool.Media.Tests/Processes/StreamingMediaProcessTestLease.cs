namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Records exact input release and optionally checks process ownership before publication.</summary>
internal sealed class StreamingMediaProcessTestLease : IAsyncDisposable
{
    private readonly Action? _beforeRelease;
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _disposals;

    /// <summary>Creates a counted test lifetime.</summary>
    /// <param name="beforeRelease">An optional assertion executed before release.</param>
    internal StreamingMediaProcessTestLease(Action? beforeRelease = null)
    {
        _beforeRelease = beforeRelease;
    }

    /// <summary>The number of completed disposal calls.</summary>
    internal int Disposals => Volatile.Read(ref _disposals);

    /// <summary>Completes only once input has actually been released.</summary>
    internal Task Released => _released.Task;

    /// <summary>Checks ordering and records a single invocation without masking duplicate owner releases.</summary>
    /// <returns>A completed release operation.</returns>
    public ValueTask DisposeAsync()
    {
        _beforeRelease?.Invoke();
        Interlocked.Increment(ref _disposals);
        _released.TrySetResult();
        return ValueTask.CompletedTask;
    }
}
