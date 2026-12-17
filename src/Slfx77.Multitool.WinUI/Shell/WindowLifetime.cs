using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>Keeps a window mounted while its application-owned resources finish asynchronous shutdown.</summary>
/// <remarks>
///     Create and call this owner on the window's UI thread. The application supplies ordered cleanup
///     that attempts every resource even if one fails and does not await this same owner's shutdown.
///     Use <see cref="CloseAsync" /> for programmatic
///     closure; calling <see cref="Window.Close" /> directly can only trigger fallback cleanup after destruction.
/// </remarks>
public sealed class WindowLifetime : IAsyncDisposable
{
    private readonly Func<bool>? _canCloseAfterShutdown;
    private readonly Func<Task> _releaseOwners;
    private readonly Action<Exception> _reportFailure;
    private readonly Func<Task>? _retryCleanup;
    private readonly Control _root;
    private readonly Window _window;
    private Task? _closeTask;
    private bool _closed;
    private Task? _reportedShutdownFailure;
    private Task? _shutdownTask;

    /// <summary>Registers one shutdown owner without replacing the window content or application cleanup policy.</summary>
    /// <param name="window">The window whose system close requests should await cleanup.</param>
    /// <param name="root">The mounted application control to disable when shutdown begins.</param>
    /// <param name="releaseOwners">
    ///     Asynchronous cleanup invoked once, with the visual tree still mounted for coordinated
    ///     closure.
    /// </param>
    /// <param name="reportFailure">The application's diagnostic sink for event-driven cleanup and close failures.</param>
    /// <param name="canCloseAfterShutdown">
    ///     Optional UI-thread ownership check after cleanup, including failure.
    ///     Return false while resources still require the mounted native window. A throwing check also defers closure.
    /// </param>
    /// <param name="retryCleanup">
    ///     Optional cleanup-only retry after failed shutdown or a deferred close. The initial ordered cleanup
    ///     still runs exactly once; retries must retain unfinished owners and must not replay application work.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">Construction occurs outside the window's UI thread.</exception>
    public WindowLifetime(Window window, Control root, Func<Task> releaseOwners, Action<Exception> reportFailure,
        Func<bool>? canCloseAfterShutdown = null, Func<Task>? retryCleanup = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(releaseOwners);
        ArgumentNullException.ThrowIfNull(reportFailure);
        _window = window;
        _root = root;
        _releaseOwners = releaseOwners;
        _reportFailure = reportFailure;
        _canCloseAfterShutdown = canCloseAfterShutdown;
        _retryCleanup = retryCleanup;
        VerifyThread();
        window.AppWindow.Closing += OnClosing;
        window.Closed += OnClosed;
    }

    /// <summary>Gets whether shutdown has begun, including direct native closure.</summary>
    public bool IsClosing { get; private set; }

    /// <summary>Whether the last close attempt retained the mounted window because native ownership remains unresolved.</summary>
    public bool IsCloseDeferred { get; private set; }

    /// <summary>Disables interaction and awaits the retained owner cleanup without destroying the window.</summary>
    /// <returns>The shared initial cleanup or explicit cleanup-only retry, propagating its failures to this caller.</returns>
    /// <remarks>Close subscriptions remain until native closure so a subsequent system close still uses coordinated shutdown.</remarks>
    /// <exception cref="InvalidOperationException">The call occurs outside the window's UI thread.</exception>
    public ValueTask DisposeAsync()
    {
        VerifyThread();
        return new ValueTask(BeginShutdown(IsCloseDeferred));
    }

    /// <summary>Disables interaction, drains owners once, and then closes the native window.</summary>
    /// <returns>
    ///     The retained task completing after the close attempt; failures are sent to the diagnostic sink.
    ///     Inspect IsCloseDeferred when an ownership check was supplied.
    /// </returns>
    /// <remarks>
    ///     A request after completed deferral retries unfinished cleanup when a callback was supplied, then
    ///     rechecks ownership. It never reruns initial owner teardown or overrides a false ownership check.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The call occurs outside the window's UI thread.</exception>
    public Task CloseAsync()
    {
        VerifyThread();
        if (_closeTask is not null && (!IsCloseDeferred || !_closeTask.IsCompleted))
        {
            return _closeTask;
        }

        var retryDeferred = IsCloseDeferred;
        IsCloseDeferred = false;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _closeTask = completion.Task;
        _ = CompleteCloseAsync(BeginShutdown(retryDeferred), completion);
        return _closeTask;
    }

    /// <summary>Cancels immediate native destruction and starts the one coordinated close operation.</summary>
    /// <param name="sender">The native window receiving a system close request.</param>
    /// <param name="args">The cancelable close notification.</param>
    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        args.Cancel = true;
        _ = CloseAsync();
    }

    /// <summary>Detaches native subscriptions and observes existing cleanup or starts direct-close fallback cleanup.</summary>
    /// <param name="sender">The destroyed window.</param>
    /// <param name="args">The final native close notification.</param>
    private async void OnClosed(object sender, WindowEventArgs args)
    {
        _closed = true;
        _window.Closed -= OnClosed;
        _window.AppWindow.Closing -= OnClosing;
        await ObserveShutdownAsync(_shutdownTask ?? BeginShutdown());
    }

    /// <summary>Publishes shutdown state before invoking any application or native callback that can reenter.</summary>
    /// <param name="retryDeferred">Whether the previous close retained unresolved owners despite a completed shutdown.</param>
    /// <returns>The shared active attempt, or a cleanup-only retry after the first teardown has settled.</returns>
    private Task BeginShutdown(bool retryDeferred = false)
    {
        var retry = _shutdownTask is not null;
        if (_shutdownTask is not null && (!_shutdownTask.IsCompleted || _retryCleanup is null ||
                                          (!_shutdownTask.IsFaulted && !_shutdownTask.IsCanceled && !retryDeferred)))
        {
            return _shutdownTask;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _shutdownTask = completion.Task;
        IsClosing = true;
        _ = ReleaseOwnersAsync(completion, retry);
        return _shutdownTask;
    }

    /// <summary>Attempts interaction suppression and application cleanup, retaining failures for explicit disposal callers.</summary>
    /// <param name="completion">The already-published completion marker for this one shutdown operation.</param>
    /// <param name="retry">Whether only unfinished cleanup should be attempted after initial ordered teardown.</param>
    private async Task ReleaseOwnersAsync(TaskCompletionSource completion, bool retry)
    {
        List<Exception> failures = [];
        if (!_closed)
        {
            try
            {
                _root.IsEnabled = false;
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        try
        {
            if (retry)
            {
                await _retryCleanup!();
            }
            else
            {
                await _releaseOwners();
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        if (failures.Count == 0)
        {
            completion.SetResult();
        }
        else
        {
            completion.SetException(failures.Count == 1 ? failures[0] : new AggregateException(failures));
        }
    }

    /// <summary>Returns from the canceled close event before releasing the native window after owner cleanup.</summary>
    /// <param name="shutdown">The retained cleanup operation.</param>
    /// <param name="completion">The already-published completion marker shared by repeated close requests.</param>
    private async Task CompleteCloseAsync(Task shutdown, TaskCompletionSource completion)
    {
        await Task.Yield();
        await ObserveShutdownAsync(shutdown);
        if (!_closed)
        {
            if (!CanCloseAfterShutdown())
            {
                IsCloseDeferred = true;
                completion.SetResult();
                return;
            }

            // Programmatic destruction normally bypasses Closing; detach explicitly to avoid a cancel loop.
            _window.AppWindow.Closing -= OnClosing;
            try
            {
                _window.Close();
            }
            catch (Exception exception)
            {
                ReportFailure(exception);
            }
        }

        completion.SetResult();
    }

    /// <summary>Requires an explicit safe ownership result before native destruction when an application supplies a check.</summary>
    /// <returns>True for legacy callers or a successful ownership check; false on retained resources or check failure.</returns>
    private bool CanCloseAfterShutdown()
    {
        if (_canCloseAfterShutdown is null)
        {
            return true;
        }

        try
        {
            if (_canCloseAfterShutdown())
            {
                return true;
            }

            ReportFailure(new InvalidOperationException(
                "Window closure remains deferred while native resources require the mounted window."));
        }
        catch (Exception exception)
        {
            ReportFailure(exception);
        }

        return false;
    }

    /// <summary>Observes an event-driven cleanup failure once before the separate native close-ownership check.</summary>
    /// <param name="shutdown">The one application cleanup task.</param>
    private async Task ObserveShutdownAsync(Task shutdown)
    {
        try
        {
            await shutdown;
        }
        catch (Exception exception)
        {
            if (ReferenceEquals(_reportedShutdownFailure, shutdown))
            {
                return;
            }

            _reportedShutdownFailure = shutdown;
            ReportFailure(exception);
        }
    }

    /// <summary>Reports a shutdown failure without allowing a failing diagnostic sink to interrupt native closure.</summary>
    /// <param name="exception">The observed application or native-close failure.</param>
    private void ReportFailure(Exception exception)
    {
        try
        {
            _reportFailure(exception);
        }
        catch (Exception reportingFailure)
        {
            Trace.TraceError("Window shutdown failed: {0}; reporting failed: {1}", exception, reportingFailure);
        }
    }

    /// <summary>Rejects cross-thread use before accessing native controls or changing shutdown state.</summary>
    /// <exception cref="InvalidOperationException">The caller is not on the owning UI thread.</exception>
    private void VerifyThread()
    {
        if (!_window.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Window lifetime must be accessed on its owning UI thread.");
        }
    }
}
