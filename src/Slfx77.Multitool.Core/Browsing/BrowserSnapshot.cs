using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>One immutable source generation with reference-counted resource ownership.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "The session and leases release ownership through RetireAsync/ReleaseAsync; public disposal would invalidate active readers.")]
public sealed class BrowserSnapshot
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _cancellation = new();
    private int _owners = 1;
    private bool _retired;

    /// <summary>Creates the session's initial ownership reference.</summary>
    internal BrowserSnapshot(long generation, IAssetSource source)
    {
        Generation = generation;
        Source = source;
        CancellationToken = _cancellation.Token;
    }

    /// <summary>The monotonically increasing session generation.</summary>
    public long Generation { get; }

    /// <summary>The source owned by this snapshot.</summary>
    public IAssetSource Source { get; }

    /// <summary>Cancels browsing work when the source is replaced or the window closes.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Retains this source for work that may outlive the current pane.</summary>
    /// <returns>A lease whose disposal releases ownership.</returns>
    /// <exception cref="InvalidOperationException">The snapshot has already been replaced.</exception>
    public BrowserLease AcquireLease()
    {
        lock (_gate)
        {
            if (_retired)
            {
                throw new InvalidOperationException("Cannot acquire a retired source snapshot.");
            }

            _owners++;
            return new BrowserLease(this);
        }
    }

    /// <summary>Cancels obsolete browsing work and releases the session's ownership.</summary>
    internal async ValueTask RetireAsync()
    {
        lock (_gate)
        {
            if (_retired)
            {
                return;
            }

            _retired = true;
        }

        try
        {
            await _cancellation.CancelAsync().ConfigureAwait(false);
        }
        finally
        {
            await ReleaseAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Disposes the source only after the session and every lease release it.</summary>
    internal async ValueTask ReleaseAsync()
    {
        lock (_gate)
        {
            if (--_owners != 0)
            {
                return;
            }
        }

        try
        {
            await Source.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _cancellation.Dispose();
        }
    }
}
