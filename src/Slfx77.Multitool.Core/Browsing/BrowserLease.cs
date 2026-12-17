namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Keeps one source snapshot alive until a preview or operation finishes.</summary>
public sealed class BrowserLease : IAsyncDisposable
{
    /// <summary>Creates a lease after the snapshot has acquired its reference.</summary>
    internal BrowserLease(BrowserSnapshot snapshot)
    {
        Snapshot = snapshot;
    }

    /// <summary>The snapshot retained by this lease.</summary>
    public BrowserSnapshot Snapshot { get; }

    /// <summary>Whether this reference was released; accessed only under the snapshot's ownership lock.</summary>
    internal bool ReferenceReleased { get; set; }

    /// <summary>Whether this final reference owns source cleanup and retries, guarded by the snapshot.</summary>
    internal bool RetiresSource { get; set; }

    /// <summary>Releases this reference once, joining or retrying cleanup only when this lease is the final owner.</summary>
    /// <returns>Immediate completion for a nonfinal lease, otherwise its shared source-cleanup attempt.</returns>
    /// <remarks>Retain the final lease after a failed or canceled cleanup and dispose it again to retry.</remarks>
    public ValueTask DisposeAsync()
    {
        return Snapshot.ReleaseAsync(this);
    }
}
