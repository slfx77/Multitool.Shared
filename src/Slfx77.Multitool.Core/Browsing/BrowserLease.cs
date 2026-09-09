namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Keeps one source snapshot alive until a preview or operation finishes.</summary>
public sealed class BrowserLease : IAsyncDisposable
{
    private int _released;

    /// <summary>Creates a lease after the snapshot has acquired its reference.</summary>
    internal BrowserLease(BrowserSnapshot snapshot)
    {
        Snapshot = snapshot;
    }

    /// <summary>The snapshot retained by this lease.</summary>
    public BrowserSnapshot Snapshot { get; }

    /// <summary>Releases this lease exactly once.</summary>
    /// <returns>The asynchronous source cleanup when this is its last owner.</returns>
    public ValueTask DisposeAsync()
    {
        return Interlocked.Exchange(ref _released, 1) == 0
            ? Snapshot.ReleaseAsync()
            : ValueTask.CompletedTask;
    }
}
