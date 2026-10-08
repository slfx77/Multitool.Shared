using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Provides an opt-in native window fixture for shutdown ordering, reentrancy and failure observation.</summary>
internal sealed class WindowLifetimeProbe : Window, IAsyncDisposable
{
    private readonly string _mode;
    private readonly string _receipt;
    private readonly ContentControl _root;
    private readonly WindowLifetime _lifetime;
    private int _releaseCount;
    private int _failureCount;
    private int _retryCount;
    private bool _allowNativeClose;
    private bool _observedClosed;

    /// <summary>Creates an isolated real window whose owner cleanup can be inspected without application resources.</summary>
    /// <param name="mode">A cleanup, retained-ownership or explicit cleanup-retry fixture mode.</param>
    /// <param name="receipt">A new local JSON-lines evidence file explicitly supplied by the native harness.</param>
    /// <exception cref="ArgumentException">The mode is unsupported or a receipt already exists.</exception>
    public WindowLifetimeProbe(string mode, string receipt)
    {
        if (mode is not ("sync" or "slow" or "reentrant" or "fault" or "reporter-fault" or "programmatic" or "direct"
            or "retained" or "retained-fault" or "admission-fault"
            or "cleanup-retry" or "deferred-retry" or "operation-fault-retired"))
            throw new ArgumentException("Unknown window lifetime probe mode.", nameof(mode));
        if (File.Exists(receipt)) throw new ArgumentException("The window lifetime receipt already exists.", nameof(receipt));
        _mode = mode;
        _receipt = Path.GetFullPath(receipt);
        Title = "Window lifetime probe";
        var close = new Button { Content = "Close probe", HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetAutomationId(close, "WindowLifetime.Close");
        close.Click += OnClose;
        _root = new ContentControl { Content = close };
        Content = _root;
        AppWindow.Resize(new SizeInt32(640, 400));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure,
            IsRetentionProbe || IsCleanupRetryProbe || _mode == "operation-fault-retired" ? CanCloseAfterShutdown : null,
            IsCleanupRetryProbe || _mode == "operation-fault-retired" ? RetryCleanupAsync : null);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Records readiness after the native content has obtained its XAML root.</summary>
    /// <param name="sender">The mounted probe content.</param>
    /// <param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        Record("ready");
    }

    /// <summary>Exercises coordinated programmatic closure or the explicitly limited direct-close fallback.</summary>
    /// <param name="sender">The fixture's native close button.</param>
    /// <param name="args">The native activation.</param>
    private async void OnClose(object sender, RoutedEventArgs args)
    {
        if (_mode == "direct") Close();
        else if (IsCleanupRetryProbe)
        {
            await _lifetime.CloseAsync();
            Record("cleanup-retained", _lifetime.IsCloseDeferred && !_observedClosed && _releaseCount == 1 && _retryCount == 0);
            var retry = _lifetime.CloseAsync();
            Record("retry-joined", ReferenceEquals(retry, _lifetime.CloseAsync()));
            await retry;
            Record("cleanup-retry-failed", _lifetime.IsCloseDeferred && !_observedClosed && _releaseCount == 1 && _retryCount == 1);
            await _lifetime.CloseAsync();
        }
        else if (IsRetentionProbe)
        {
            await _lifetime.CloseAsync();
            Record("retained", _lifetime.IsCloseDeferred && !_observedClosed && _root.XamlRoot is not null &&
                !_root.IsEnabled && _releaseCount == 1);
            await _lifetime.CloseAsync();
            Record("retained-again", _lifetime.IsCloseDeferred && !_observedClosed && _root.XamlRoot is not null &&
                !_root.IsEnabled && _releaseCount == 1);
            _allowNativeClose = true;
            await _lifetime.CloseAsync();
        }
        else await _lifetime.CloseAsync();
    }

    /// <summary>Identifies modes that exercise explicit native ownership independently of general cleanup success.</summary>
    private bool IsRetentionProbe => _mode is "retained" or "retained-fault" or "admission-fault";

    /// <summary>Identifies cleanup retries following either a failed shutdown or an otherwise successful deferred shutdown.</summary>
    private bool IsCleanupRetryProbe => _mode is "cleanup-retry" or "deferred-retry";

    /// <summary>Simulates retained native prerequisites, including a check that fails before later confirmed retirement.</summary>
    /// <returns>The explicitly controlled ownership decision for this fixture.</returns>
    private bool CanCloseAfterShutdown()
    {
        if (_mode == "admission-fault" && !_allowNativeClose)
            throw new InvalidOperationException("Expected close admission fixture failure.");
        return _allowNativeClose;
    }

    /// <summary>Records ordered cleanup and optionally exercises reentrant requests and an observed cleanup failure.</summary>
    /// <returns>Completion after the synthetic resource has finished releasing.</returns>
    /// <exception cref="InvalidOperationException">The fault fixture deliberately reports an owner-cleanup failure.</exception>
    private async Task ReleaseOwnersAsync()
    {
        _releaseCount++;
        Record("begin");
        if (_mode == "reentrant")
        {
            var disposal = _lifetime.DisposeAsync().AsTask();
            var sameDisposal = ReferenceEquals(disposal, _lifetime.DisposeAsync().AsTask());
            var close = _lifetime.CloseAsync();
            var sameClose = ReferenceEquals(close, _lifetime.CloseAsync());
            Record("reentrant", sameDisposal && sameClose && !disposal.IsCompleted);
        }
        if (_mode is not ("sync" or "direct")) await Task.Delay(750);
        Record("released");
        if (_mode == "operation-fault-retired") _allowNativeClose = true;
        if (_mode is "fault" or "reporter-fault" or "retained-fault" or "cleanup-retry" or "operation-fault-retired")
            throw new InvalidOperationException("Expected window lifetime fixture failure.");
    }

    /// <summary>Retries retained cleanup independently of one-time teardown and preserves reentrant attempt joining.</summary>
    /// <returns>A failed first retry followed by successful ownership release on the next explicit request.</returns>
    /// <exception cref="InvalidOperationException">The first retry deliberately preserves unresolved ownership.</exception>
    private async Task RetryCleanupAsync()
    {
        _retryCount++;
        var firstReentry = _lifetime.DisposeAsync();
        var reentered = firstReentry.AsTask();
        var secondReentry = _lifetime.DisposeAsync();
        var joined = secondReentry.AsTask();
        Record("cleanup-retry-begin", _releaseCount == 1 && !reentered.IsCompleted &&
            ReferenceEquals(reentered, joined));
        await Task.Delay(100);
        if (_retryCount == 1) throw new InvalidOperationException("Expected cleanup retry fixture failure.");
        _allowNativeClose = true;
        Record("cleanup-retry-released", _retryCount == 2 && _releaseCount == 1);
    }

    /// <summary>Records diagnostic callbacks and optionally exercises a failing application diagnostic sink.</summary>
    /// <param name="exception">The expected fixture failure or an unexpected native shutdown failure.</param>
    /// <exception cref="InvalidOperationException">The reporter-fault mode deliberately fails its diagnostic callback.</exception>
    private void ReportFailure(Exception exception)
    {
        _failureCount++;
        Record("failure", exception is InvalidOperationException &&
            (exception.Message == "Expected window lifetime fixture failure." ||
             IsCleanupRetryProbe && exception.Message == "Expected cleanup retry fixture failure." ||
             (IsRetentionProbe || IsCleanupRetryProbe) && (exception.Message == "Expected close admission fixture failure." ||
                exception.Message == "Window closure remains deferred while native resources require the mounted window.")));
        if (_mode == "reporter-fault") throw new InvalidOperationException("Expected diagnostic sink fixture failure.");
    }

    /// <summary>Records final native closure and detaches the probe's independent observation event.</summary>
    /// <param name="sender">The closed probe window.</param>
    /// <param name="args">The native close event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        _observedClosed = true;
        if (IsRetentionProbe)
            Record("admitted-after-retirement", !_lifetime.IsCloseDeferred && _allowNativeClose && _releaseCount == 1);
        if (IsCleanupRetryProbe)
            Record("admitted-after-retry", !_lifetime.IsCloseDeferred && _allowNativeClose && _releaseCount == 1 && _retryCount == 2);
        if (_mode == "operation-fault-retired")
            Record("operation-failure-does-not-block-close", _releaseCount == 1 && _retryCount == 0 && _allowNativeClose);
        Record("closed");
    }

    /// <summary>Appends invariant diagnostic state to the explicitly requested local evidence file.</summary>
    /// <param name="stage">The invariant event identifier.</param>
    /// <param name="expected">Whether an optional reentrancy or expected-failure assertion passed.</param>
    private void Record(string stage, bool? expected = null)
    {
        var entry = new
        {
            stage, mode = _mode, processId = Environment.ProcessId, utc = DateTimeOffset.UtcNow,
            releaseCount = _releaseCount, failureCount = _failureCount, retryCount = _retryCount,
            mounted = _root.XamlRoot is not null, enabled = _root.IsEnabled,
            closing = _lifetime.IsClosing, closeDeferred = _lifetime.IsCloseDeferred,
            uiThread = DispatcherQueue.HasThreadAccess, expected
        };
        File.AppendAllText(_receipt, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    /// <summary>Awaits the same retained owner cleanup if the development application explicitly disposes this window.</summary>
    /// <returns>Completion of the one cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
