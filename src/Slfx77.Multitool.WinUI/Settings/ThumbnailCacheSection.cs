using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Launcher = Windows.System.Launcher;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>The settings page's thumbnail cache section: size in use, limit, Clear, folder and Open folder.</summary>
/// <remarks>
///     All members run on the owning UI thread; storage work runs on a worker. The slider and Clear stay disabled until
///     the first measurement shows the recorded limit. One storage action runs at a time: the slider is disabled while
///     a clear or a limit change runs, and a limit committed meanwhile replaces any earlier pending one, so only the
///     newest is applied. Clear stays enabled while a limit change runs (pressing it commits a slider edit through
///     focus loss), and a click then queues one clear, run before any queued limit. A limit commits when the pointer
///     releases the thumb, 750 ms after the last key or value change, or when focus leaves the slider. Starting an
///     action discards any measurement already running, so a stale limit never resets the slider. The section never
///     disposes the cache owner. Pictures on screen and per-source memory stores are not touched by any action here.
/// </remarks>
internal sealed class ThumbnailCacheSection
{
    private const double MegabytesPerStep = 16;
    private readonly ApplicationThumbnailCache _cache;
    private readonly Button _clear = new();
    private readonly DispatcherQueue _dispatcher;
    private readonly ThumbnailCacheLimitEditor _editor = new(ThumbnailCacheLimit.Default);
    private readonly Style? _ioTextBoxStyle;

    private readonly Slider _limit = new()
    {
        Minimum = 0,
        Maximum = ThumbnailCacheLimit.MaximumSteps * MegabytesPerStep,
        StepFrequency = MegabytesPerStep,
        SmallChange = MegabytesPerStep,
        LargeChange = 256,
        TickFrequency = 1024,
        TickPlacement = TickPlacement.Outside,
        SnapsTo = SliderSnapsTo.StepValues,
        IsThumbToolTipEnabled = true,
        Value = ThumbnailCacheLimit.Default.Steps * MegabytesPerStep,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };

    private readonly TextBlock _limitValue = new() { MinWidth = 72, VerticalAlignment = VerticalAlignment.Center };
    private readonly LocalizationController _localization;
    private readonly TextBox _location = new() { IsReadOnly = true, MinWidth = 0 };
    private readonly Button _open = new() { VerticalAlignment = VerticalAlignment.Bottom };
    private readonly PointerEventHandler _pointerPressed;
    private readonly PointerEventHandler _pointerReleased;
    private readonly ThumbnailCacheProgressRelay _progress;
    private readonly DispatcherQueueTimer _quiet;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly ThumbnailCacheLimitText _toolTip;
    private readonly TextBlock _usage = new() { TextWrapping = TextWrapping.Wrap };
    private ThumbnailCacheAction? _action;
    private string? _busyKey;
    private bool _clearQueued;
    private bool _clearRunning;
    private CancellationToken _lifetime;
    private ThumbnailCacheUsage? _measured;
    private int _measurement;
    private ThumbnailCacheLimit? _queued;
    private ThumbnailCacheProgress? _removing;
    internal bool UsePortableLocation { get; init; }
    private bool _retired;
    private ThumbnailCacheRows? _rows;
    private bool _settingValue;
    private Task _work = Task.CompletedTask;

    /// <summary>Builds the controls without any storage access.</summary>
    /// <param name="cache">The application's cache owner.</param>
    /// <param name="localization">The window's controller.</param>
    /// <param name="ioTextBoxStyle">The shared path field style, when the page's resources supply it.</param>
    /// <exception cref="InvalidOperationException">Called off a UI thread.</exception>
    public ThumbnailCacheSection(ApplicationThumbnailCache cache, LocalizationController localization,
        Style? ioTextBoxStyle)
    {
        _cache = cache;
        _localization = localization;
        _ioTextBoxStyle = ioTextBoxStyle;
        _dispatcher = DispatcherQueue.GetForCurrentThread()
                      ?? throw new InvalidOperationException("The thumbnail cache section needs a UI thread.");
        _quiet = _dispatcher.CreateTimer();
        _quiet.Interval = ThumbnailCacheLimitEditor.QuietTime;
        _quiet.IsRepeating = false;
        _progress = new ThumbnailCacheProgressRelay(_dispatcher, OnProgress);
        _toolTip = new ThumbnailCacheLimitText(localization);
        _pointerPressed = OnPointerPressed;
        _pointerReleased = OnPointerReleased;
    }

    /// <summary>Lays out the section under the page's heading for it.</summary>
    /// <param name="header">The section heading, bound by the view.</param>
    /// <returns>The section with its lifecycle callbacks.</returns>
    public SettingsSection CreateSection(TextBlock header)
    {
        var description = new TextBlock();
        Bind(description, TextBlock.TextProperty, "Settings.ThumbnailCache.Description");
        NameControls();
        var limitLabel = new TextBlock();
        Bind(limitLabel, TextBlock.TextProperty, "Settings.ThumbnailCache.Limit");
        AutomationProperties.SetLabeledBy(_limit, limitLabel);
        AutomationProperties.SetAutomationId(_limitValue, "Settings.ThumbnailCache.LimitValue");
        AutomationProperties.SetLiveSetting(_limitValue, AutomationLiveSetting.Polite);
        var limitRow = new Grid { ColumnSpacing = 12 };
        limitRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        limitRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        limitRow.Children.Add(_limit);
        Grid.SetColumn(_limitValue, 1);
        limitRow.Children.Add(_limitValue);
        var limitHelp = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Bind(limitHelp, TextBlock.TextProperty, "Settings.ThumbnailCache.LimitHelp");

        Bind(_clear, ContentControl.ContentProperty, "ThumbnailCache.Clear");
        Bind(_location, TextBox.HeaderProperty, "Settings.ThumbnailCache.Location");
        var locationRow = new Grid { ColumnSpacing = 8 };
        locationRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        locationRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        locationRow.Children.Add(_location);
        Grid.SetColumn(_open, 1);
        locationRow.Children.Add(_open);

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(_usage);
        content.Children.Add(_status);
        content.Children.Add(limitLabel);
        content.Children.Add(limitRow);
        content.Children.Add(limitHelp);
        content.Children.Add(_clear);
        content.Children.Add(locationRow);

        Connect();
        return new SettingsSection("Settings.ThumbnailCache", header, content)
        {
            Description = description,
            Initialize = InitializeAsync,
            Refresh = RefreshAsync,
            Retire = RetireAsync
        };
    }

    /// <summary>Lays out the section as rows of a settings group.</summary>
    /// <returns>The rows; the first carries the lifecycle callbacks.</returns>
    internal SettingsRow[] CreateRows()
    {
        NameControls();
        _rows = new ThumbnailCacheRows(_localization);
        _rows.Entered += (_, steps) => SetLimit(steps);
        var rows = _rows.Create(new ThumbnailCacheParts(_usage, _status, _limit, _clear, _location, _open),
            InitializeAsync, RefreshAsync, RetireAsync);
        Connect();
        return rows;
    }

    /// <summary>Applies the limit a new installation has.</summary>
    internal void RestoreLimit() => SetLimit(ThumbnailCacheLimit.Default.Steps);

    /// <summary>Moves the slider to a limit that was chosen elsewhere and applies it at once.</summary>
    private void SetLimit(int steps)
    {
        if (_retired || _measured is null)
        {
            return;
        }

        _quiet.Stop();
        SetSliderValue(steps);
        _editor.Change(steps);
        if (_editor.FocusLost() is { } limit)
        {
            Enqueue(limit);
        }

        ShowValue();
    }

    /// <summary>Names the controls that both layouts show.</summary>
    private void NameControls()
    {
        AutomationProperties.SetAutomationId(_usage, "Settings.ThumbnailCache.Usage");
        AutomationProperties.SetAutomationId(_status, "Settings.ThumbnailCache.Status");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        Bind(_limit, AutomationProperties.NameProperty, "Settings.ThumbnailCache.Limit");
        Bind(_limit, AutomationProperties.HelpTextProperty, "Settings.ThumbnailCache.LimitHelp");
        AutomationProperties.SetAutomationId(_limit, "Settings.ThumbnailCache.Limit");
        _limit.ThumbToolTipValueConverter = _toolTip;
        Bind(_clear, AutomationProperties.NameProperty, "ThumbnailCache.Clear");
        Bind(_clear, ToolTipService.ToolTipProperty, "ThumbnailCache.ClearToolTip");
        AutomationProperties.SetAutomationId(_clear, "Settings.ThumbnailCache.Clear");
        if (_ioTextBoxStyle is not null)
        {
            _location.Style = _ioTextBoxStyle;
        }

        Bind(_location, AutomationProperties.NameProperty, "Settings.ThumbnailCache.LocationName");
        AutomationProperties.SetAutomationId(_location, "Settings.ThumbnailCache.Location");
        Bind(_open, ContentControl.ContentProperty, "Settings.ThumbnailCache.OpenFolder");
        Bind(_open, AutomationProperties.NameProperty, "Settings.ThumbnailCache.OpenFolderName");
        Bind(_open, ToolTipService.ToolTipProperty, "Settings.ThumbnailCache.OpenFolderName");
        AutomationProperties.SetAutomationId(_open, "Settings.ThumbnailCache.OpenLocation");
    }

    /// <summary>Starts listening to the controls and shows the state before the first measurement.</summary>
    private void Connect()
    {
        _limit.ValueChanged += OnValueChanged;
        _limit.LostFocus += OnLostFocus;
        _limit.AddHandler(UIElement.PointerPressedEvent, _pointerPressed, true);
        _limit.AddHandler(UIElement.PointerReleasedEvent, _pointerReleased, true);
        _limit.AddHandler(UIElement.PointerCaptureLostEvent, _pointerReleased, true);
        _quiet.Tick += OnQuietTimeElapsed;
        _clear.Click += OnClearClick;
        _open.Click += OnOpenClick;
        ShowUsage();
        ShowValue();
        ShowLocation();
        UpdateEnabled();
    }

    /// <summary>Shows the folder and measures the cache once.</summary>
    private Task InitializeAsync(CancellationToken cancellationToken)
    {
        _lifetime = cancellationToken;
        ShowLocation();
        return MeasureAsync();
    }

    /// <summary>Measures again when the page is shown, unless a storage action is running.</summary>
    private Task RefreshAsync(CancellationToken cancellationToken)
    {
        _lifetime = cancellationToken;
        return _busyKey is null ? MeasureAsync() : Task.CompletedTask;
    }

    /// <summary>Stops timers and input, then drains the accepted storage action; the view's token cancels it.</summary>
    private async ValueTask RetireAsync()
    {
        _retired = true;
        _quiet.Stop();
        _quiet.Tick -= OnQuietTimeElapsed;
        _limit.ValueChanged -= OnValueChanged;
        _limit.LostFocus -= OnLostFocus;
        _limit.RemoveHandler(UIElement.PointerPressedEvent, _pointerPressed);
        _limit.RemoveHandler(UIElement.PointerReleasedEvent, _pointerReleased);
        _limit.RemoveHandler(UIElement.PointerCaptureLostEvent, _pointerReleased);
        _clear.Click -= OnClearClick;
        _open.Click -= OnOpenClick;
        try
        {
            await _work;
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
        }

        _limit.ThumbToolTipValueConverter = null;
    }

    /// <summary>Tracks a value change; keyboard and track clicks restart the quiet timer, drags wait for release.</summary>
    private void OnValueChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_settingValue || _retired)
        {
            return;
        }

        ShowValue();
        if (!_editor.Change(StepsOf(args.NewValue)))
        {
            return;
        }

        _quiet.Stop();
        _quiet.Start();
    }

    /// <summary>Starts a pointer gesture on the slider.</summary>
    private void OnPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        if (_retired)
        {
            return;
        }

        _editor.BeginDrag();
        _quiet.Stop();
    }

    /// <summary>Applies the value when the pointer releases the slider.</summary>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs args)
    {
        if (_retired || !_editor.IsDragging)
        {
            return;
        }

        _quiet.Stop();
        if (_editor.EndDrag() is { } limit)
        {
            Enqueue(limit);
        }

        ShowValue();
    }

    /// <summary>Applies a keyboard change after the quiet time.</summary>
    private void OnQuietTimeElapsed(DispatcherQueueTimer sender, object args)
    {
        _quiet.Stop();
        if (_retired)
        {
            return;
        }

        if (_editor.QuietTimeElapsed() is { } limit)
        {
            Enqueue(limit);
        }
    }

    /// <summary>Applies a pending change when focus leaves the slider.</summary>
    private void OnLostFocus(object sender, RoutedEventArgs args)
    {
        if (_retired)
        {
            return;
        }

        _quiet.Stop();
        if (_editor.FocusLost() is { } limit)
        {
            Enqueue(limit);
        }
    }

    /// <summary>Clears saved thumbnails and companions now, or after the running limit change; the limit is kept.</summary>
    private void OnClearClick(object sender, RoutedEventArgs args)
    {
        if (_retired || _measured is null || _clearRunning || _clearQueued)
        {
            return;
        }

        if (_busyKey is not null)
        {
            _clearQueued = true;
            UpdateEnabled();
            return;
        }

        _work = ClearAsync();
    }

    /// <summary>Opens the cache folder, reporting a failure on the status line.</summary>
    private async void OnOpenClick(object sender, RoutedEventArgs args)
    {
        if (_retired)
        {
            return;
        }

        try
        {
            await OpenFolderAsync();
        }
        catch (Exception error)
        {
            if (_retired)
            {
                return;
            }

            _action = new ThumbnailCacheAction(ThumbnailCacheActionKind.OpenFailed, error.Message);
            ShowStatus();
        }
    }

    /// <summary>Applies a committed limit now, or replaces the pending one while another action runs.</summary>
    private void Enqueue(ThumbnailCacheLimit limit)
    {
        if (_retired)
        {
            return;
        }

        if (_busyKey is not null)
        {
            _queued = limit;
            return;
        }

        _work = ApplyAsync(limit);
    }

    /// <summary>Records the limit on a worker, then measures and runs the newest queued limit, if any.</summary>
    private async Task ApplyAsync(ThumbnailCacheLimit limit)
    {
        BeginAction("Settings.ThumbnailCache.Applying");
        ThumbnailCacheAction action;
        try
        {
            var result = await Task.Run(() => _cache.ApplyLimit(limit, _progress, _lifetime), _lifetime);
            action = result switch
            {
                { Succeeded: false } => new ThumbnailCacheAction(ThumbnailCacheActionKind.ApplyFailed, result.Error),
                { CompanionError: { } companion } => new ThumbnailCacheAction(ThumbnailCacheActionKind.ApplyFailed,
                    companion),
                _ => new ThumbnailCacheAction(ThumbnailCacheActionKind.LimitApplied)
            };
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error)
        {
            action = new ThumbnailCacheAction(ThumbnailCacheActionKind.ApplyFailed, error.Message);
        }

        await EndActionAsync(action);
    }

    /// <summary>Clears on a worker, then measures and runs the newest queued limit, if any.</summary>
    private async Task ClearAsync()
    {
        _clearRunning = true;
        BeginAction("ThumbnailCache.Clearing");
        ThumbnailCacheAction action;
        try
        {
            var result = await Task.Run(() => _cache.Clear(_progress, _lifetime), _lifetime);
            action = result switch
            {
                { Succeeded: false } => new ThumbnailCacheAction(ThumbnailCacheActionKind.ClearFailed, result.Error),
                { CompanionError: { } companion } => new ThumbnailCacheAction(ThumbnailCacheActionKind.ClearFailed,
                    companion),
                _ => new ThumbnailCacheAction(ThumbnailCacheActionKind.Cleared)
            };
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error)
        {
            action = new ThumbnailCacheAction(ThumbnailCacheActionKind.ClearFailed, error.Message);
        }

        await EndActionAsync(action);
    }

    /// <summary>Disables storage input, discards any measurement already running and shows what is running.</summary>
    private void BeginAction(string key)
    {
        _measurement++;
        _busyKey = key;
        _removing = null;
        _action = null;
        UpdateEnabled();
        ShowStatus();
    }

    /// <summary>Measures while busy, then starts a queued clear or newest limit before re-enabling idle input.</summary>
    private async Task EndActionAsync(ThumbnailCacheAction action)
    {
        if (_retired)
        {
            return;
        }

        _removing = null;
        _action = action;
        await MeasureAsync();
        if (_retired || _lifetime.IsCancellationRequested)
        {
            return;
        }

        _clearRunning = false;
        if (_clearQueued)
        {
            _clearQueued = false;
            _work = ClearAsync();
            return;
        }

        if (_queued is { } next)
        {
            _queued = null;
            _work = ApplyAsync(next);
            return;
        }

        _busyKey = null;
        UpdateEnabled();
        ShowStatus();
    }

    /// <summary>Measures on a worker and shows the newest result; an older overlapping measurement is discarded.</summary>
    private async Task MeasureAsync()
    {
        if (_retired)
        {
            return;
        }

        var measurement = ++_measurement;
        if (_measured is null)
        {
            ShowUsage();
        }

        ThumbnailCacheUsage usage;
        try
        {
            usage = await Task.Run(() => _cache.MeasureUsage(_lifetime), _lifetime);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }

        if (_retired || measurement != _measurement)
        {
            return;
        }

        _measured = usage;
        if (_editor.Reset(ThumbnailCacheLimit.FromSteps(ThumbnailCachePresentation.StepsFor(usage))))
        {
            SetSliderValue(_editor.Value);
        }

        UpdateEnabled();
        ShowUsage();
        ShowValue();
        ShowLocation();
        ShowStatus();
    }

    /// <summary>Opens the folder in the file manager, creating it first.</summary>
    /// <exception cref="IOException">The folder cannot be created or opened.</exception>
    private async Task OpenFolderAsync()
    {
        var path = _cache.TryGetStoragePath() ?? throw new IOException(
            SettingsTextBinding.Current(_localization).GetString("Settings.ThumbnailCache.LocationUnavailable"));
        await Task.Run(() => Directory.CreateDirectory(path), _lifetime);
        // LaunchFolderPathAsync exists from Windows 10 1903 (10.0.18362); the project's minimum is 10.0.17763.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
        {
            try
            {
                if (await Launcher.LaunchFolderPathAsync(path))
                {
                    return;
                }
            }
            catch (Exception error) when (error is COMException or UnauthorizedAccessException or ArgumentException
                                              or NotSupportedException or InvalidOperationException)
            {
                Debug.WriteLine(error);
            }
        }

        // Unpackaged fallback: File Explorer with the folder as its one argument; no shell parsing.
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        using var process = Process.Start(new ProcessStartInfo(explorer)
        { UseShellExecute = false, ArgumentList = { path } });
    }

    /// <summary>Shows the newest removal progress while an action runs.</summary>
    private void OnProgress(ThumbnailCacheProgress progress)
    {
        if (_retired || _busyKey is null)
        {
            return;
        }

        _removing = progress;
        ShowStatus();
    }

    /// <summary>
    ///     Enables the slider once measured and while no storage action runs; Clear once measured and while no clear
    ///     runs or waits.
    /// </summary>
    private void UpdateEnabled()
    {
        var measured = _measured is not null;
        _limit.IsEnabled = measured && _busyKey is null;
        _rows?.Enable(_limit.IsEnabled);
        _clear.IsEnabled = measured && !_clearRunning && !_clearQueued;
    }

    /// <summary>Moves the slider without treating it as a user change.</summary>
    private void SetSliderValue(int steps)
    {
        _settingValue = true;
        try
        {
            _limit.Value = steps * MegabytesPerStep;
        }
        finally
        {
            _settingValue = false;
        }
    }

    /// <summary>Shows "In use" or "Measuring…".</summary>
    private void ShowUsage()
    {
        var usage = _measured;
        if (_rows is not null)
        {
            _rows.ShowUsage(_usage, usage);
            return;
        }

        _localization.Bind(_usage, TextBlock.TextProperty,
            SettingsTextBinding.Renderer(_localization,
                catalog => ThumbnailCachePresentation.FormatUsage(usage, catalog)));
    }

    /// <summary>Shows the slider's value text and announces it after a committed change.</summary>
    private void ShowValue()
    {
        var steps = StepsOf(_limit.Value);
        _rows?.ShowValue(steps, _editor.Applied.Steps);
        _localization.Bind(_limitValue, TextBlock.TextProperty,
            SettingsTextBinding.Renderer(_localization,
                catalog => ThumbnailCachePresentation.FormatSteps(steps, catalog)));
        if (!_editor.IsDragging)
        {
            Announce(_limitValue);
        }
    }

    /// <summary>Shows the folder path (data, never translated), or why there is none.</summary>
    private void ShowLocation()
    {
        var path = _measured?.StoragePath ?? _cache.TryGetStoragePath();
        if (path is null)
        {
            Bind(_location, TextBox.TextProperty, "Settings.ThumbnailCache.LocationUnavailable");
            _open.IsEnabled = false;
            return;
        }

        if (UsePortableLocation)
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (local.Length > 0 && path.StartsWith(local + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                path = "%LOCALAPPDATA%" + path[local.Length..];
            }
        }
        _localization.SetRaw(_location, TextBox.TextProperty, path);
        _open.IsEnabled = true;
    }

    /// <summary>Shows the one status message, highest first, as a polite live region.</summary>
    private void ShowStatus()
    {
        var busy = _busyKey;
        var removing = _removing;
        var usage = _measured;
        var action = _action;
        Func<IStringCatalog, string?> message;
        if (busy is null)
        {
            message = catalog => ThumbnailCachePresentation.FormatStatus(usage, action, catalog);
        }
        else if (removing is { } progress)
        {
            message = catalog => ThumbnailCachePresentation.FormatProgress(progress, catalog);
        }
        else
        {
            message = catalog => catalog.GetString(busy);
        }

        var visible = message(SettingsTextBinding.Current(_localization)) is not null;
        _localization.Bind(_status, TextBlock.TextProperty,
            SettingsTextBinding.Renderer(_localization, catalog => message(catalog) ?? string.Empty));
        _status.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible)
        {
            Announce(_status);
        }
    }

    /// <summary>Raises a live region change so screen readers announce the new text.</summary>
    private static void Announce(FrameworkElement element)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(element) ??
                   FrameworkElementAutomationPeer.CreatePeerForElement(element);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>Binds a common key to a display property.</summary>
    private void Bind(DependencyObject target, DependencyProperty property, string key)
    {
        SettingsTextBinding.Bind(_localization, target, property, key);
    }

    /// <summary>The step count of a slider value in megabytes.</summary>
    private static int StepsOf(double megabytes)
    {
        return Math.Clamp((int)Math.Round(megabytes / MegabytesPerStep), 0, ThumbnailCacheLimit.MaximumSteps);
    }
}
