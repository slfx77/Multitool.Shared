namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Returns a native media budget reservation exactly once.</summary>
internal sealed class NativeMediaBufferReservation : IDisposable
{
    private NativeMediaBufferBudget? _budget;
    private readonly long _bytes;

    /// <summary>Records capacity already acquired from the owning budget.</summary>
    internal NativeMediaBufferReservation(NativeMediaBufferBudget budget, long bytes)
    {
        _budget = budget;
        _bytes = bytes;
    }

    /// <summary>Releases the reserved sample count and bytes; repeated calls have no effect.</summary>
    public void Dispose() => Interlocked.Exchange(ref _budget, null)?.Release(_bytes);
}
