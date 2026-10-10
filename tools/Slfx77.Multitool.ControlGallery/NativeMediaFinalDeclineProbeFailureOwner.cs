namespace Slfx77.Multitool.ControlGallery;

/// <summary>Injects one disposal error before retiring the existing real file-handle owner.</summary>
/// <param name="inner">The actual fixture owner whose handle must remain available for retry.</param>
/// <param name="failure">The exact injected exception; this is not an operating-system fault.</param>
internal sealed class NativeMediaFinalDeclineProbeFailureOwner(
    NativeMediaProbeInputOwner inner, Exception failure) : IAsyncDisposable
{
    private int _attempts;

    /// <summary>Counts observed cleanup attempts, including the one injected failure.</summary>
    internal int Attempts => Volatile.Read(ref _attempts);

    /// <summary>Leaves the actual handle open on the first call and delegates all retries.</summary>
    /// <returns>Real handle retirement after the injected failure has occurred once.</returns>
    public ValueTask DisposeAsync() => Interlocked.Increment(ref _attempts) == 1
        ? ValueTask.FromException(failure)
        : inner.DisposeAsync();
}
