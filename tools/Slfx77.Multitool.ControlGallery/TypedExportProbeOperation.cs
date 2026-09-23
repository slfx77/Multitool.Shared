using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.ControlGallery;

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
