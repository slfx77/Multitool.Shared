// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     Carries out a double-click, double-tap or Enter key on a listed node: a level is opened when needed and entered,
///     playable media is handed back to play, anything else does nothing. Only the newest open counts: a newer
///     activation, Up one level or any other change of the location cancels an open still in progress.
/// </summary>
/// <typeparam name="TNode">The application's own browse node.</typeparam>
/// <remarks>
///     Create one activator per <see cref="BrowserLocation{TNode}" /> and use both on the same context, normally the
///     UI thread. The open step is application code: it moves slow work such as opening an archive or listing a file's
///     members to a worker and observes its token; the activator resumes on the calling context to enter.
/// </remarks>
public sealed class BrowserActivator<TNode> : IDisposable where TNode : class
{
    private readonly Func<TNode, bool> _isPlayable;
    private readonly Func<TNode, CancellationToken, Task<bool>>? _open;
    private bool _disposed;
    private bool _entering;
    private CancellationTokenSource? _pending;

    /// <summary>Follows a location; reads nothing until a node is activated.</summary>
    /// <param name="location">The location whose levels are entered; this activator observes its changes.</param>
    /// <param name="isPlayable">Whether a node is audio or video the preview plays on activation.</param>
    /// <param name="openAsync">
    ///     Optional open step run before a level is entered: it loads the node's children and returns true to enter,
    ///     or false to preview the node instead. Without it, levels are entered at once. It must not change the
    ///     location itself: any change it did not make through this activator cancels the open.
    /// </param>
    /// <exception cref="ArgumentNullException">The location or the playable predicate is null.</exception>
    public BrowserActivator(BrowserLocation<TNode> location, Func<TNode, bool> isPlayable,
        Func<TNode, CancellationToken, Task<bool>>? openAsync = null)
    {
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(isPlayable);
        Location = location;
        _isPlayable = isPlayable;
        _open = openAsync;
        location.Changed += OnLocationChanged;
    }

    /// <summary>The location this activator enters levels of.</summary>
    public BrowserLocation<TNode> Location { get; }

    /// <summary>The node whose open step is in progress, for an "Opening" status; null when none is.</summary>
    public TNode? Opening { get; private set; }

    /// <summary>Cancels any open in progress and stops following the location.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Location.Changed -= OnLocationChanged;
        CancelPending();
    }

    /// <summary>What activating a node does, without doing it: Enter for a level other than the current one, else Play for playable media, else None.</summary>
    /// <param name="node">A listed node.</param>
    /// <returns>The activation.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public BrowserActivation Classify(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!ReferenceEquals(node, Location.Current) && Location.CanEnter(node))
        {
            return BrowserActivation.Enter;
        }

        return _isPlayable(node) ? BrowserActivation.Play : BrowserActivation.None;
    }

    /// <summary>
    ///     Activates a node: a level is opened (when an open step was given) and entered; playable media returns
    ///     <see cref="BrowserActivationOutcome.Play" /> for the application to play, and cancels an open in progress.
    /// </summary>
    /// <param name="node">The node the person double-clicked, double-tapped or pressed Enter on.</param>
    /// <returns>What happened; an open step's failure propagates unless the open was superseded first.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    /// <exception cref="ObjectDisposedException">The activator was disposed.</exception>
    public Task<BrowserActivationOutcome> ActivateAsync(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ObjectDisposedException.ThrowIf(_disposed, this);
        switch (Classify(node))
        {
            case BrowserActivation.Play:
                CancelPending();
                return Task.FromResult(BrowserActivationOutcome.Play);
            case BrowserActivation.Enter:
                CancelPending();
                return _open is null
                    ? Task.FromResult(EnterNow(node))
                    : OpenAndEnterAsync(node, _open);
            default:
                return Task.FromResult(BrowserActivationOutcome.None);
        }
    }

    /// <summary>Cancels an open in progress, for example while the source closes; its activation reports Superseded.</summary>
    public void Cancel() => CancelPending();

    /// <summary>Runs the open step, then enters unless it declined or was superseded.</summary>
    /// <param name="node">The level to open and enter.</param>
    /// <param name="open">The application's open step.</param>
    /// <returns>Entered, Declined, Superseded or None.</returns>
    private async Task<BrowserActivationOutcome> OpenAndEnterAsync(TNode node,
        Func<TNode, CancellationToken, Task<bool>> open)
    {
        var request = new CancellationTokenSource();
        _pending = request;
        Opening = node;
        try
        {
            bool accepted;
            try
            {
                accepted = await open(node, request.Token);
            }
            catch (Exception) when (request.IsCancellationRequested)
            {
                // A failure of an open nobody waits for any more is not reported.
                return BrowserActivationOutcome.Superseded;
            }

            if (request.IsCancellationRequested)
            {
                return BrowserActivationOutcome.Superseded;
            }

            return accepted ? EnterNow(node) : BrowserActivationOutcome.Declined;
        }
        finally
        {
            if (ReferenceEquals(_pending, request))
            {
                _pending = null;
                Opening = null;
            }

            request.Dispose();
        }
    }

    /// <summary>Enters a level without treating the change as one that cancels opens.</summary>
    /// <param name="node">The level to show.</param>
    /// <returns>Entered, or None when the location refuses it.</returns>
    private BrowserActivationOutcome EnterNow(TNode node)
    {
        _entering = true;
        try
        {
            return Location.Enter(node) ? BrowserActivationOutcome.Entered : BrowserActivationOutcome.None;
        }
        finally
        {
            _entering = false;
        }
    }

    /// <summary>A change this activator did not make (Up, a breadcrumb, another entry) cancels an open in progress.</summary>
    /// <param name="sender">The location.</param>
    /// <param name="args">Unused.</param>
    private void OnLocationChanged(object? sender, EventArgs args)
    {
        if (!_entering)
        {
            CancelPending();
        }
    }

    /// <summary>Cancels the open in progress, if any; its own activation releases the token.</summary>
    private void CancelPending()
    {
        var pending = _pending;
        _pending = null;
        Opening = null;
        pending?.Cancel();
    }
}
