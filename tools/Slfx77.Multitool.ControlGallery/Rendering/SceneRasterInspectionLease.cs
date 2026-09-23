namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Owns one synchronous managed release callback behind the native input's asynchronous lifetime contract.</summary>
internal sealed class SceneRasterInspectionLease : IAsyncDisposable
{
    private Action? _release;

    /// <summary>Retains a release callback before transferring this lease into its prepared input.</summary>
    /// <param name="release">The source's tracked retirement callback.</param>
    internal SceneRasterInspectionLease(Action release) => _release = release;

    /// <summary>Releases the owned callback at most once, without introducing background source work.</summary>
    /// <returns>Completed managed retirement.</returns>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _release, null)?.Invoke();
        return ValueTask.CompletedTask;
    }
}
