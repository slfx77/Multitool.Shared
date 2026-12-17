namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Records native or asynchronous source release attempts with injectable completion and failure.</summary>
/// <param name="release">Optional native release action executed on each retry.</param>
/// <param name="releaseAsync">Optional source release action returning its controlled completion.</param>
internal sealed class NativeSceneCaptureResourceProbe(Action? release = null, Func<ValueTask>? releaseAsync = null)
    : IDisposable, IAsyncDisposable
{
    /// <summary>Gets the number of attempted native releases, including failures.</summary>
    internal int ReleaseCount { get; private set; }

    /// <summary>Gets the number of attempted asynchronous source releases, including failures.</summary>
    internal int AsyncReleaseCount { get; private set; }

    /// <summary>Records source release and returns its injected completion without blocking.</summary>
    /// <returns>The controlled source completion, or an already completed release.</returns>
    public ValueTask DisposeAsync()
    {
        AsyncReleaseCount++;
        return releaseAsync?.Invoke() ?? ValueTask.CompletedTask;
    }

    /// <summary>Records and executes one native release attempt, propagating injected failures.</summary>
    public void Dispose()
    {
        ReleaseCount++;
        release?.Invoke();
    }
}
