namespace Slfx77.Multitool.ControlGallery;

/// <summary>Counts each actual ownership release and optionally holds its asynchronous drain.</summary>
/// <param name="gate">An optional boundary between release admission and completed retirement.</param>
internal sealed class TypedExportProbeOwner(TypedExportProbeGate? gate = null) : IAsyncDisposable
{
    private int _disposeCalls;
    private int _completedReleases;

    /// <summary>Counts every disposal call, so retries cannot hide behind fixture idempotence.</summary>
    internal int DisposeCalls => Volatile.Read(ref _disposeCalls);

    /// <summary>Counts actual completed releases independently of release admission.</summary>
    internal int CompletedReleases => Volatile.Read(ref _completedReleases);

    /// <summary>Records real release admission and awaits the explicit drain boundary.</summary>
    /// <returns>Completion only after the probe has released the owned input.</returns>
    public async ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _disposeCalls);
        if (gate is not null)
        {
            gate.Entered.TrySetResult();
            await gate.Released.Task.ConfigureAwait(false);
        }
        Interlocked.Increment(ref _completedReleases);
    }
}
