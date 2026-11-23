using System.Diagnostics.CodeAnalysis;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Clears an application's stored thumbnail artwork from a retained native workflow control.</summary>
/// <remarks>
///     Initialize, invoke and dispose on the owning UI thread. Storage runs on a background worker;
///     construction and initialization perform no disk access. The caller retains ownership of the cache and
///     localization controller. Disposal cancels and drains accepted work before the window releases its services.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class ThumbnailCacheControl : UserControl, IAsyncDisposable
{
    private readonly Button _clear = new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    [SuppressMessage("Sonar", "S2930", Justification =
        "DisposeCoreAsync cancels this source, awaits the accepted clear task, then disposes it through AttemptCleanup; reentrant disposal shares that retirement task.")]
    private readonly CancellationTokenSource _lifetime = new();

    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private string? _automationId;
    private ApplicationThumbnailCache? _cache;
    private Task? _disposeTask;
    private bool _disposed;
    private LocalizationController? _localization;
    private Task _pending = Task.CompletedTask;

    /// <summary>Creates a theme-styled button and inline status without opening thumbnail storage.</summary>
    public ThumbnailCacheControl()
    {
        var content = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        content.Children.Add(_clear);
        content.Children.Add(_status);
        Content = content;
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        _clear.Click += OnClearClick;
        IsEnabled = false;
    }

    /// <summary>Disables input immediately, cancels accepted work and drains it once.</summary>
    /// <returns>The retained retirement task; repeated calls await the same completion.</returns>
    /// <exception cref="InvalidOperationException">Called off the owning UI thread.</exception>
    /// <exception cref="AggregateException">One or more cleanup operations failed; accepted work was still drained.</exception>
    public ValueTask DisposeAsync()
    {
        VerifyThread();
        if (_disposeTask is not null)
        {
            return new ValueTask(_disposeTask);
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposeTask = completion.Task;
        _ = CompleteDisposalAsync(completion);
        return new ValueTask(_disposeTask);
    }

    /// <summary>Reports storage failures for application diagnostics while the inline status remains localized.</summary>
    /// <remarks>Observers must not throw. An observer failure is traced and never escapes a native click handler.</remarks>
    public event EventHandler<Exception>? Failed;

    /// <summary>Connects the application cache and shared display strings without acquiring storage.</summary>
    /// <param name="cache">The existing application-owned cache shared with thumbnail producers.</param>
    /// <param name="localization">The existing window-owned controller, including for unopened flyout content.</param>
    /// <param name="automationId">The exact stable button identifier; the status appends <c>.Status</c>.</param>
    /// <exception cref="ArgumentNullException">The cache or localization controller is null.</exception>
    /// <exception cref="ArgumentException">The automation identifier is blank.</exception>
    /// <exception cref="InvalidOperationException">Called off the owning UI thread or with different initialized bindings.</exception>
    /// <exception cref="ObjectDisposedException">The control has retired.</exception>
    /// <remarks>Repeating initialization with the same object instances and ordinal identifier is harmless.</remarks>
    public void Initialize(ApplicationThumbnailCache cache, LocalizationController localization, string automationId)
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        if (_cache is not null)
        {
            if (ReferenceEquals(_cache, cache) && ReferenceEquals(_localization, localization)
                                               && string.Equals(_automationId, automationId, StringComparison.Ordinal))
            {
                return;
            }

            throw new InvalidOperationException("The thumbnail cache control already has different bindings.");
        }

        _cache = cache;
        _localization = localization;
        _automationId = automationId;
        AutomationProperties.SetAutomationId(_clear, automationId);
        AutomationProperties.SetAutomationId(_status, automationId + ".Status");
        Bind(_clear, ContentControl.ContentProperty, "ThumbnailCache.Clear");
        Bind(_clear, AutomationProperties.NameProperty, "ThumbnailCache.Clear");
        Bind(_clear, ToolTipService.ToolTipProperty, "ThumbnailCache.ClearToolTip");
        if (!_disposed)
        {
            IsEnabled = true;
        }
    }

    /// <summary>Clears stored artwork once while retaining source, selection and active thumbnail owners.</summary>
    /// <returns>The active clear task; repeated calls during that operation return the same task.</returns>
    /// <exception cref="InvalidOperationException">The control is uninitialized or called off its owning UI thread.</exception>
    /// <exception cref="ObjectDisposedException">The control has retired.</exception>
    /// <remarks>
    ///     Storage failures produce inline status and <see cref="Failed" /> diagnostics. Disposal cancels
    ///     pending storage admission and waits for any synchronous filesystem operation already in progress.
    /// </remarks>
    public Task ClearAsync()
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        var cache = _cache ?? throw new InvalidOperationException("The thumbnail cache control is not initialized.");
        if (!_pending.IsCompleted)
        {
            return _pending;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = completion.Task;
        _ = CompleteClearAsync(cache, completion, _lifetime.Token);
        return _pending;
    }

    /// <summary>Publishes the admitted task before native property notifications and observes the entire clear operation.</summary>
    /// <param name="cache">The existing application cache captured at admission.</param>
    /// <param name="cancellationToken">The lifetime token captured before any reentrant disposal.</param>
    /// <param name="completion">The single task returned to every caller of this accepted operation.</param>
    /// <returns>Completion after the caller task receives its result or presentation failure.</returns>
    private async Task CompleteClearAsync(ApplicationThumbnailCache cache, TaskCompletionSource completion,
        CancellationToken cancellationToken)
    {
        try
        {
            _clear.IsEnabled = false;
            SetStatus("ThumbnailCache.Clearing");
            await ClearCoreAsync(cache, cancellationToken);
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Runs storage clearing outside the UI thread and publishes only while the control remains active.</summary>
    /// <param name="cache">The initialized cache captured before worker admission.</param>
    /// <param name="cancellationToken">The control lifetime captured before disposal can release its source.</param>
    /// <returns>Completion of worker activity and any surviving status update.</returns>
    private async Task ClearCoreAsync(ApplicationThumbnailCache cache, CancellationToken cancellationToken)
    {
        Exception? failure = null;
        try
        {
            if (!await Task.Run(() => cache.Clear(cancellationToken), cancellationToken))
            {
                failure = new IOException(cache.LastError ?? "The thumbnail cache could not be cleared.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error)
        {
            failure = error;
        }

        if (_disposed)
        {
            return;
        }

        _clear.IsEnabled = true;
        SetStatus(failure is null ? "ThumbnailCache.Cleared" : "ThumbnailCache.ClearFailed");
        if (failure is not null)
        {
            ReportFailure(failure);
        }
    }

    /// <summary>Observes action and presentation failures so asynchronous native input never leaves an unhandled task.</summary>
    /// <param name="sender">The retained clear button.</param>
    /// <param name="args">The native click notification.</param>
    private async void OnClearClick(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await ClearAsync();
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
    }

    /// <summary>Reports one retained failure without allowing a diagnostic observer to break native event dispatch.</summary>
    /// <param name="error">The storage or presentation failure from this clear request.</param>
    private void ReportFailure(Exception error)
    {
        if (_disposed)
        {
            return;
        }

        Debug.WriteLine(error);
        try
        {
            Failed?.Invoke(this, error);
        }
        catch (Exception observerError)
        {
            Debug.WriteLine(observerError);
        }
    }

    /// <summary>Rebinds inline status so language changes translate the last result without repeating storage work.</summary>
    /// <param name="key">The invariant shared progress or result key.</param>
    private void SetStatus(string key)
    {
        if (_disposed)
        {
            return;
        }

        Bind(_status, TextBlock.TextProperty, key);
        Bind(_status, AutomationProperties.NameProperty, key);
        if (!_disposed)
        {
            _status.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Binds a display property directly to the shared catalog, including in a detached flyout.</summary>
    /// <param name="target">The retained native property owner.</param>
    /// <param name="property">The display-only dependency property.</param>
    /// <param name="key">The invariant shared resource key.</param>
    private void Bind(DependencyObject target, DependencyProperty property, string key)
    {
        if (_disposed)
        {
            return;
        }

        var localization = _localization!;
        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }

    /// <summary>Shares one retirement completion even when native property changes reenter disposal.</summary>
    /// <param name="completion">The retirement task published before disabling native input.</param>
    /// <returns>Completion after retirement succeeds or its failure reaches every awaiting caller.</returns>
    private async Task CompleteDisposalAsync(TaskCompletionSource completion)
    {
        try
        {
            await DisposeCoreAsync();
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Attempts each native cleanup independently, then cancels and drains the accepted storage worker.</summary>
    /// <returns>Completion after accepted clearing and cancellation resources have retired.</returns>
    /// <exception cref="AggregateException">At least one presentation, cancellation or worker cleanup failed.</exception>
    private async Task DisposeCoreAsync()
    {
        List<Exception> failures = [];
        _disposed = true;
        Failed = null;
        var localization = _localization;
        _cache = null;
        _localization = null;
        AttemptCleanup(() => IsEnabled = false, failures);
        AttemptCleanup(() => _clear.Click -= OnClearClick, failures);
        if (localization is not null)
        {
            AttemptCleanup(() => localization.SetRaw(_clear, ContentControl.ContentProperty, _clear.Content), failures);
            AttemptCleanup(() => localization.SetRaw(_clear, AutomationProperties.NameProperty,
                AutomationProperties.GetName(_clear)), failures);
            AttemptCleanup(() => localization.SetRaw(_clear, ToolTipService.ToolTipProperty,
                ToolTipService.GetToolTip(_clear)), failures);
            AttemptCleanup(() => localization.SetRaw(_status, TextBlock.TextProperty, _status.Text), failures);
            AttemptCleanup(() => localization.SetRaw(_status, AutomationProperties.NameProperty,
                AutomationProperties.GetName(_status)), failures);
        }

        AttemptCleanup(_lifetime.Cancel, failures);
        try
        {
            await _pending;
        }
        catch (Exception error)
        {
            failures.Add(error);
        }

        AttemptCleanup(_lifetime.Dispose, failures);
        if (failures.Count != 0)
        {
            throw new AggregateException("Thumbnail cache control cleanup failed after accepted work drained.",
                failures);
        }
    }

    /// <summary>Retains a cleanup failure while allowing later cleanup and worker drainage to continue.</summary>
    /// <param name="cleanup">One native, cancellation or resource-release operation.</param>
    /// <param name="failures">The ordered failures reported after all retirement work completes.</param>
    private static void AttemptCleanup(Action cleanup, List<Exception> failures)
    {
        try
        {
            cleanup();
        }
        catch (Exception error)
        {
            failures.Add(error);
        }
    }

    /// <summary>Rejects cross-thread access before reading or changing native controls and their operation state.</summary>
    /// <exception cref="InvalidOperationException">The caller does not own this control's dispatcher.</exception>
    private void VerifyThread()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Thumbnail cache controls require their owning UI thread.");
        }
    }
}
