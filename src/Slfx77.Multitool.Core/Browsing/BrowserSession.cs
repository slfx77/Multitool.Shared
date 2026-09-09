using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Owns the source shared by one window's browsing panes.</summary>
public sealed class BrowserSession : IAsyncDisposable
{
    private readonly object _gate = new();
    private BrowserSnapshot? _current;
    private long _generation;
    private bool _disposed;

    /// <summary>The currently published snapshot, or null before opening a source.</summary>
    public BrowserSnapshot? Current
    {
        get { lock (_gate) { return _current; } }
    }

    /// <summary>Publishes an already opened source and retires the previous source.</summary>
    /// <param name="source">A newly owned source; ownership transfers on publication.</param>
    /// <param name="cancellationToken">Cancels before publication.</param>
    /// <returns>Completion of cancellation and any immediately available cleanup.</returns>
    public async ValueTask ReplaceAsync(IAssetSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        BrowserSnapshot? previous;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            if (ReferenceEquals(_current?.Source, source))
            {
                throw new ArgumentException("A published source cannot be transferred twice.", nameof(source));
            }

            previous = _current;
            _current = new BrowserSnapshot(checked(++_generation), source);
        }

        if (previous is not null)
        {
            await previous.RetireAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Atomically retains the current source.</summary>
    /// <returns>A current-source lease, or null when no source is open.</returns>
    public BrowserLease? AcquireCurrent()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _current?.AcquireLease();
        }
    }

    /// <summary>Tests whether a result still belongs to the published source.</summary>
    /// <param name="snapshot">The snapshot used to compute the result.</param>
    /// <returns>Whether the snapshot is still current.</returns>
    public bool IsCurrent(BrowserSnapshot snapshot)
    {
        lock (_gate)
        {
            return !_disposed && ReferenceEquals(_current, snapshot);
        }
    }

    /// <summary>Retires the window's source while allowing outstanding leases to finish.</summary>
    /// <returns>Completion of cancellation and immediately available cleanup.</returns>
    public async ValueTask DisposeAsync()
    {
        BrowserSnapshot? previous;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            previous = _current;
            _current = null;
        }

        if (previous is not null)
        {
            await previous.RetireAsync().ConfigureAwait(false);
        }
    }
}
