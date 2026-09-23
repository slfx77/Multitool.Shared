namespace Slfx77.Multitool.ControlGallery;

/// <summary>Holds a real read-only input handle so native preparation must retire its supplied owner before exclusive reopening.</summary>
internal sealed class NativeMediaProbeInputOwner : IAsyncDisposable
{
    private readonly FileStream _input;
    private readonly object _gate = new();
    private Task? _retirement;
    private int _disposals;

    /// <summary>Retains a known fixture without copying, changing or deleting its bytes.</summary>
    /// <param name="path">The existing fixture whose owner lifetime is measured.</param>
    internal NativeMediaProbeInputOwner(string path) => _input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    /// <summary>The number of completed underlying handle disposals; repeated requests share one retirement.</summary>
    internal int Disposals => Volatile.Read(ref _disposals);

    /// <summary>Releases the held input once and returns the same completion to repeated callers.</summary>
    /// <returns>Completion after the actual file handle has closed.</returns>
    public ValueTask DisposeAsync()
    {
        lock (_gate) return new ValueTask(_retirement ??= RetireAsync());
    }

    /// <summary>Closes the actual retained handle before recording successful retirement.</summary>
    /// <returns>Completion of the held input's asynchronous disposal.</returns>
    private async Task RetireAsync()
    {
        await _input.DisposeAsync().ConfigureAwait(false);
        Interlocked.Increment(ref _disposals);
    }
}
