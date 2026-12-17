// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     Shows exactly one of a preview pane's surfaces (picture, player, 3D view, text, placeholder) and prepares the
///     selected item on it. Only the newest request counts: a newer show or clear cancels an older preparation. When
///     the surface changes, the previous one is retired (playback stopped, native resources released) and hidden
///     before the new one is shown.
/// </summary>
/// <typeparam name="TSurface">The application's surface type; this class never touches it except through the delegates.</typeparam>
/// <remarks>
///     Use on one context, normally the UI thread: surfaces are shown, hidden and retired there, and preparation starts
///     there. Requests run one at a time through a <see cref="LatestOnlyJob" /> with one slot, so a preparation must
///     return promptly once its token is canceled. The token passed to a preparation stays live while its item is
///     shown and is canceled by the next show, clear or disposal: playback can register its teardown on it. Failures of
///     current preparations and retirements are reported through <see cref="Failed" />, never by the returned task.
/// </remarks>
public sealed class PreviewSurfaceSwitch<TSurface> : IAsyncDisposable where TSurface : class
{
    private readonly LatestOnlyJob _job = new(1);
    private readonly Action<TSurface, bool> _setVisible;
    private readonly Dictionary<string, Registration> _surfaces = new(StringComparer.Ordinal);
    private Registration? _current;
    private Task? _disposal;

    /// <summary>Creates an empty switch; nothing is shown until a surface is added and selected.</summary>
    /// <param name="setVisible">Shows (true) or hides (false) one surface, on the calling context.</param>
    /// <exception cref="ArgumentNullException">The delegate is null.</exception>
    public PreviewSurfaceSwitch(Action<TSurface, bool> setVisible)
    {
        ArgumentNullException.ThrowIfNull(setVisible);
        _setVisible = setVisible;
    }

    /// <summary>The identifier of the visible surface, or null when none is.</summary>
    public string? Current => _current?.Id;

    /// <summary>Raised on the calling context when a current preparation or a retirement fails; cancellation is not a failure.</summary>
    public event EventHandler<Exception>? Failed;

    /// <summary>Registers a surface and hides it.</summary>
    /// <param name="id">An invariant identifier, unique within this switch.</param>
    /// <param name="surface">The surface; one identifier per surface.</param>
    /// <param name="retire">Optional work run before the surface is hidden for another, such as stopping playback.</param>
    /// <exception cref="ArgumentNullException">The surface is null.</exception>
    /// <exception cref="ArgumentException">The identifier is blank or taken, or the surface is already registered.</exception>
    /// <exception cref="ObjectDisposedException">The switch was disposed.</exception>
    public void Add(string id, TSurface surface, Func<ValueTask>? retire = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(surface);
        ObjectDisposedException.ThrowIf(_disposal is not null, this);
        if (_surfaces.ContainsKey(id))
        {
            throw new ArgumentException("A preview surface with this identifier is already registered.", nameof(id));
        }

        if (_surfaces.Values.Any(registration => ReferenceEquals(registration.Surface, surface)))
        {
            throw new ArgumentException("This preview surface is already registered.", nameof(surface));
        }

        _setVisible(surface, false);
        _surfaces.Add(id, new Registration(id, surface, retire));
    }

    /// <summary>
    ///     Shows a surface for the selected item and prepares the item on it. When the surface differs from the visible
    ///     one, the visible one is retired and hidden first; the same surface stays shown and is not retired.
    /// </summary>
    /// <param name="id">A registered surface identifier.</param>
    /// <param name="prepare">Loads the item into the surface; it observes the token and moves slow work to a worker.</param>
    /// <param name="sourceLifetime">The source's lifetime; its cancellation also cancels this preparation.</param>
    /// <returns>Completion after the switch and preparation, or after this request was replaced.</returns>
    /// <exception cref="ArgumentNullException">The preparation is null.</exception>
    /// <exception cref="ArgumentException">The identifier is blank or not registered.</exception>
    /// <exception cref="ObjectDisposedException">The switch was disposed.</exception>
    public Task ShowAsync(string id, Func<CancellationToken, Task> prepare, CancellationToken sourceLifetime = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(prepare);
        ObjectDisposedException.ThrowIf(_disposal is not null, this);
        if (!_surfaces.TryGetValue(id, out var target))
        {
            throw new ArgumentException("No preview surface is registered with this identifier.", nameof(id));
        }

        return RunAsync(token => SwitchAndPrepareAsync(target, prepare, token), sourceLifetime);
    }

    /// <summary>Cancels any preparation, then retires and hides the visible surface; nothing is shown afterwards.</summary>
    /// <returns>Completion after the surface is hidden, or after a newer show replaced this request.</returns>
    /// <exception cref="ObjectDisposedException">The switch was disposed.</exception>
    public Task ClearAsync()
    {
        ObjectDisposedException.ThrowIf(_disposal is not null, this);
        return RunAsync(_ => SwitchToAsync(null), CancellationToken.None);
    }

    /// <summary>Cancels and drains every request, then retires and hides the visible surface.</summary>
    /// <returns>The same task on every call.</returns>
    public ValueTask DisposeAsync() => new(_disposal ??= DisposeCoreAsync());

    /// <summary>Admits one latest-only request and reports a failure the request itself could not report.</summary>
    /// <param name="action">The switch and preparation, run on the calling context.</param>
    /// <param name="sourceLifetime">The source's lifetime.</param>
    /// <returns>Completion of the request; it does not fault.</returns>
    private async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken sourceLifetime)
    {
        try
        {
            await _job.RunRetainedOnContextAsync(action, null, sourceLifetime);
        }
        catch (OperationCanceledException)
        {
            // A replaced or canceled request is a normal selection change.
        }
        catch (Exception exception)
        {
            // For example a teardown registered on the previous item's token failed while this request replaced it.
            Failed?.Invoke(this, exception);
        }
    }

    /// <summary>Shows the target surface, then prepares the item unless a newer request already replaced this one.</summary>
    /// <param name="target">The surface to show.</param>
    /// <param name="prepare">The application's preparation.</param>
    /// <param name="token">This request's selection token.</param>
    /// <returns>Completion after preparation; failures are reported, not thrown.</returns>
    private async Task SwitchAndPrepareAsync(Registration target, Func<CancellationToken, Task> prepare,
        CancellationToken token)
    {
        await SwitchToAsync(target);
        if (token.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await prepare(token);
        }
        catch (Exception exception)
        {
            // Cancellation, and failures of a preparation that was replaced meanwhile, are not reported.
            if (exception is not OperationCanceledException && !token.IsCancellationRequested)
            {
                Failed?.Invoke(this, exception);
            }
        }
    }

    /// <summary>Retires and hides the visible surface when it is not the target, then shows the target.</summary>
    /// <param name="target">The surface to show, or null to show none.</param>
    /// <returns>Completion after the change; a retirement failure is reported and the surface is still hidden.</returns>
    private async Task SwitchToAsync(Registration? target)
    {
        var previous = _current;
        if (ReferenceEquals(previous, target))
        {
            return;
        }

        if (previous is not null)
        {
            _current = null;
            if (previous.Retire is { } retire)
            {
                try
                {
                    await retire();
                }
                catch (Exception exception)
                {
                    Failed?.Invoke(this, exception);
                }
            }

            _setVisible(previous.Surface, false);
        }

        if (target is not null)
        {
            _setVisible(target.Surface, true);
        }

        _current = target;
    }

    /// <summary>Closes admission and drains requests before the last surface is retired and hidden.</summary>
    /// <returns>Completion of the shutdown; a cancellation-callback failure propagates after the surface is hidden.</returns>
    private async Task DisposeCoreAsync()
    {
        try
        {
            await _job.DisposeAsync();
        }
        finally
        {
            await SwitchToAsync(null);
        }
    }

    /// <summary>One registered surface.</summary>
    /// <param name="Id">Its invariant identifier.</param>
    /// <param name="Surface">The application's surface.</param>
    /// <param name="Retire">Optional work before it is hidden for another surface.</param>
    private sealed record Registration(string Id, TSurface Surface, Func<ValueTask>? Retire);
}
