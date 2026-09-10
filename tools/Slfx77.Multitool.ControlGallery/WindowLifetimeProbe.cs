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

    /// <summary>Creates an isolated real window whose owner cleanup can be inspected without application resources.</summary>
    /// <param name="mode">One of sync, slow, reentrant, fault, reporter-fault, programmatic or direct.</param>
    /// <param name="receipt">A new local JSON-lines evidence file explicitly supplied by the native harness.</param>
    /// <exception cref="ArgumentException">The mode is unsupported or a receipt already exists.</exception>
    public WindowLifetimeProbe(string mode, string receipt)
    {
        if (mode is not ("sync" or "slow" or "reentrant" or "fault" or "reporter-fault" or "programmatic" or "direct"))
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
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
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
    private void OnClose(object sender, RoutedEventArgs args)
    {
        if (_mode == "direct") Close();
        else _ = _lifetime.CloseAsync();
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
        if (_mode is "fault" or "reporter-fault") throw new InvalidOperationException("Expected window lifetime fixture failure.");
    }

    /// <summary>Records diagnostic callbacks and optionally exercises a failing application diagnostic sink.</summary>
    /// <param name="exception">The expected fixture failure or an unexpected native shutdown failure.</param>
    /// <exception cref="InvalidOperationException">The reporter-fault mode deliberately fails its diagnostic callback.</exception>
    private void ReportFailure(Exception exception)
    {
        _failureCount++;
        Record("failure", exception is InvalidOperationException && exception.Message == "Expected window lifetime fixture failure.");
        if (_mode == "reporter-fault") throw new InvalidOperationException("Expected diagnostic sink fixture failure.");
    }

    /// <summary>Records final native closure and detaches the probe's independent observation event.</summary>
    /// <param name="sender">The closed probe window.</param>
    /// <param name="args">The native close event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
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
            releaseCount = _releaseCount, failureCount = _failureCount,
            mounted = _root.XamlRoot is not null, enabled = _root.IsEnabled,
            closing = _lifetime.IsClosing, uiThread = DispatcherQueue.HasThreadAccess, expected
        };
        File.AppendAllText(_receipt, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    /// <summary>Awaits the same retained owner cleanup if the development application explicitly disposes this window.</summary>
    /// <returns>Completion of the one cleanup operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
