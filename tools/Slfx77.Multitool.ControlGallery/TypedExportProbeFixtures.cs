using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Retains synthetic adapter data whose paths and errors have no meaning to the shared presenter.</summary>
/// <param name="Path">The exact synthetic output path, including literal formatting characters.</param>
/// <param name="Error">An expected per-item failure, or null for a written output.</param>
internal sealed record TypedExportProbeResult(string Path, string? Error);

/// <summary>Pauses one synthetic item or owner until the native probe explicitly releases it.</summary>
internal sealed class TypedExportProbeGate
{
    /// <summary>Signals that actual execution reached the controlled boundary.</summary>
    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Allows the held operation to continue without a timer standing in for completion.</summary>
    internal TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Releases the boundary idempotently during normal observation or window shutdown.</summary>
    internal void Release() => Released.TrySetResult();
}

/// <summary>Returns original opaque objects in order, with explicitly held asynchronous item boundaries.</summary>
/// <param name="results">The exact result objects returned for the synthetic integer plan.</param>
/// <param name="gates">Optional item boundaries selected by the probe.</param>
/// <param name="observeCancellation">Whether a held item cooperatively stops on cancellation.</param>
internal sealed class TypedExportProbeOperation(IReadOnlyList<TypedExportProbeResult> results,
    IReadOnlyDictionary<int, TypedExportProbeGate>? gates = null, bool observeCancellation = true)
    : IExecutableOperation<int, TypedExportProbeResult>
{
    private int _calls;

    /// <summary>Counts real handler invocations without relying on native display refreshes.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>Awaits a selected boundary without capturing the UI context, then returns the retained result.</summary>
    /// <param name="request">The original zero-based result occurrence.</param>
    /// <param name="cancellationToken">The actual shared job token.</param>
    /// <returns>The exact preexisting typed result reference.</returns>
    public async Task<TypedExportProbeResult> ExecuteAsync(int request, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _calls);
        if (gates is not null && gates.TryGetValue(request, out var gate))
        {
            gate.Entered.TrySetResult();
            if (observeCancellation) await gate.Released.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            else await gate.Released.Task.ConfigureAwait(false);
        }
        if (observeCancellation) cancellationToken.ThrowIfCancellationRequested();
        return results[request];
    }
}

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

/// <summary>Exercises the retained bool export facade with the same ordinary operation contract.</summary>
internal sealed class TypedExportProbeBoolOperation : IExecutableOperation<int, bool>
{
    /// <summary>Returns two written outputs around one known skipped input.</summary>
    /// <param name="request">The synthetic input occurrence.</param>
    /// <param name="cancellationToken">The actual shared job token.</param>
    /// <returns>False only for occurrence one.</returns>
    public async Task<bool> ExecuteAsync(int request, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        return request != 1;
    }
}
