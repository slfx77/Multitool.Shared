using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Carries the newest removal progress from a storage worker to the UI thread, at most one dispatch at a time.</summary>
/// <remarks>
///     The engine reports after every removed file; a large removal would otherwise queue one dispatch per file.
///     Older values are dropped; the UI shows only the newest.
/// </remarks>
internal sealed class ThumbnailCacheProgressRelay : IProgress<ThumbnailCacheProgress>
{
    private readonly DispatcherQueue _dispatcher;
    private readonly object _gate = new();
    private readonly Action<ThumbnailCacheProgress> _show;
    private ThumbnailCacheProgress _latest;
    private int _queued;

    /// <summary>Relays to a UI callback.</summary>
    /// <param name="dispatcher">The owning UI dispatcher.</param>
    /// <param name="show">Runs on the UI thread with the newest value.</param>
    public ThumbnailCacheProgressRelay(DispatcherQueue dispatcher, Action<ThumbnailCacheProgress> show)
    {
        _dispatcher = dispatcher;
        _show = show;
    }

    /// <summary>Records the newest value and dispatches once if no dispatch is pending.</summary>
    /// <param name="value">The worker's progress.</param>
    public void Report(ThumbnailCacheProgress value)
    {
        lock (_gate)
        {
            _latest = value;
        }

        if (Interlocked.Exchange(ref _queued, 1) != 0)
        {
            return;
        }

        if (!_dispatcher.TryEnqueue(Show))
        {
            Volatile.Write(ref _queued, 0);
        }
    }

    /// <summary>Shows the newest value on the UI thread.</summary>
    private void Show()
    {
        Volatile.Write(ref _queued, 0);
        ThumbnailCacheProgress value;
        lock (_gate)
        {
            value = _latest;
        }

        _show(value);
    }
}
