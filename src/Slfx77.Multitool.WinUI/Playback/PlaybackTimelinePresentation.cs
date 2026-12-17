using System.Globalization;
using System.Runtime.CompilerServices;
using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Formats an existing native slider's thumb and observes its gestures without owning a clock or seek route.</summary>
/// <remarks>
///     All access is on the owning UI thread. HorizontalThumb and its existing tooltip are the pinned WinUI 2.3.6
///     parts.
/// </remarks>
[GeneratedWinRTExposedType]
internal sealed partial class PlaybackTimelinePresentation : IValueConverter, IDisposable
{
    private static readonly bool TraceEnabled = Environment.GetEnvironmentVariable("MULTITOOL_TIMELINE_TRACE") == "1";
    private static int _traceCount;
    private readonly Func<bool> _canShow;
    private readonly Func<double, string> _formatPosition;
    private readonly List<ScrollViewer> _scrollOwners = [];
    private readonly Slider _slider;
    private string _automationId;
    private bool _disposed;
    private bool _dragging;
    private VirtualKey? _seekKey;
    private uint? _seekPointer;
    private Thumb? _thumb;
    private ToolTip? _toolTip;

    /// <summary>Attaches formatting and hover observation to an existing slider without changing its range or value.</summary>
    /// <param name="slider">The native slider owned by the containing control.</param>
    /// <param name="formatPosition">Formats a current native value using the owner's current duration.</param>
    /// <param name="canShow">Reports whether the current source permits timestamp presentation.</param>
    /// <param name="automationId">Stable timestamp tooltip identity.</param>
    internal PlaybackTimelinePresentation(Slider slider, Func<double, string> formatPosition,
        Func<bool> canShow, string automationId)
    {
        _slider = slider;
        _formatPosition = formatPosition;
        _canShow = canShow;
        _automationId = automationId;
        slider.ThumbToolTipValueConverter = this;
        slider.IsThumbToolTipEnabled = true;
        slider.Loaded += OnLoaded;
        slider.Unloaded += OnUnloaded;
        slider.LostFocus += OnSeekFocusLost;
        slider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnSeekPointerPressed), true);
        slider.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnSeekPointerCanceled), true);
        slider.AddHandler(UIElement.TappedEvent, new TappedEventHandler(OnSeekTapped), true);
        slider.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnSeekKeyDown), true);
        slider.AddHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnSeekKeyUp), true);
        ToolTipService.SetToolTip(slider, null);
        if (slider.IsLoaded)
        {
            AttachThumb();
        }
    }

    /// <summary>Whether the actual native thumb currently owns a drag gesture.</summary>
    internal bool IsDragging => _dragging || _thumb?.IsDragging == true;

    /// <summary>Whether native cancellation callbacks must be excluded from the owner's command route.</summary>
    internal bool IsCancelingDrag { get; private set; }

    /// <summary>The measured native thumb width, used to align optional waveform drawing with the actual seek track.</summary>
    internal double ThumbWidth => _thumb?.ActualWidth ?? 0;

    /// <summary>Updates the existing tooltip's stable identity without replacing its native owner.</summary>
    internal string AutomationId
    {
        get => _automationId;
        set
        {
            _automationId = value;
            if (_toolTip is not null)
            {
                AutomationProperties.SetAutomationId(_toolTip, value);
            }
        }
    }

    /// <summary>Detaches all native observers without disposing the slider or issuing a playback command.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DetachThumb();
        _slider.Loaded -= OnLoaded;
        _slider.Unloaded -= OnUnloaded;
        _slider.LostFocus -= OnSeekFocusLost;
        _slider.RemoveHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnSeekPointerPressed));
        _slider.RemoveHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnSeekPointerCanceled));
        _slider.RemoveHandler(UIElement.TappedEvent, new TappedEventHandler(OnSeekTapped));
        _slider.RemoveHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnSeekKeyDown));
        _slider.RemoveHandler(UIElement.KeyUpEvent, new KeyEventHandler(OnSeekKeyUp));
        _slider.ThumbToolTipValueConverter = null;
        _slider.IsThumbToolTipEnabled = false;
        DragStarted = null;
        DragCompleted = null;
        TrackLayoutChanged = null;
        SeekGestureCompleted = null;
    }

    /// <summary>Formats the current native slider value for its existing timestamp tooltip.</summary>
    /// <param name="value">The native slider value.</param>
    /// <param name="targetType">Unused requested display type.</param>
    /// <param name="parameter">Unused optional binding metadata.</param>
    /// <param name="language">Unused language metadata; timestamps use invariant digits and separators.</param>
    /// <returns>A timestamp or the existing unknown-time marker.</returns>
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value is double position ? _formatPosition(position) : "--:--";
    }

    /// <summary>Rejects reverse conversion because presentation does not supply seek values.</summary>
    /// <param name="value">Unused displayed value.</param>
    /// <param name="targetType">Unused requested source type.</param>
    /// <param name="parameter">Unused optional binding metadata.</param>
    /// <param name="language">Unused display language metadata.</param>
    /// <returns>No value is returned.</returns>
    /// <exception cref="NotSupportedException">Reverse conversion is not supported.</exception>
    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotSupportedException("A timestamp cannot supply a seek value.");
    }

    /// <summary>Reports native thumb attachment or size changes without replacing the SDK template.</summary>
    internal event EventHandler? TrackLayoutChanged;

    /// <summary>Raised after the actual native thumb starts dragging.</summary>
    internal event EventHandler? DragStarted;

    /// <summary>Raised after the actual native thumb completes or cancels its drag.</summary>
    internal event EventHandler? DragCompleted;

    /// <summary>Completes an explicit non-canceled seek gesture, never a passive range update.</summary>
    internal event EventHandler? SeekGestureCompleted;

    /// <summary>Closes hover or drag timestamp presentation without changing the native gesture.</summary>
    internal void DismissTransientUi()
    {
        TraceState("dismiss-before");
        if (_toolTip is not null)
        {
            _toolTip.IsOpen = false;
        }

        TraceState("dismiss-after");
    }

    /// <summary>Cancels the actual thumb gesture while identifying its synchronous callbacks as obsolete commands.</summary>
    internal void CancelDrag()
    {
        if (IsCancelingDrag)
        {
            return;
        }

        IsCancelingDrag = true;
        _seekPointer = null;
        _seekKey = null;
        try
        {
            DismissTransientUi();
            if (_thumb?.IsDragging == true)
            {
                _thumb.CancelDrag();
            }
        }
        finally
        {
            _dragging = false;
            DismissTransientUi();
            IsCancelingDrag = false;
        }
    }

    /// <summary>Refreshes converter output when the duration or display format changes without a native value change.</summary>
    internal void RefreshFormat()
    {
        if (_disposed || _toolTip?.Content is not TextBlock text)
        {
            return;
        }

        text.SetBinding(TextBlock.TextProperty, new Binding
        {
            Source = _slider,
            Path = new PropertyPath(nameof(Slider.Value)),
            Mode = BindingMode.OneWay,
            Converter = this
        });
    }

    /// <summary>Formats elapsed source ticks with optional truncated milliseconds and no clock or frame-rate inference.</summary>
    /// <param name="time">Source time; negative values display as zero.</param>
    /// <param name="showFractionalSeconds">Whether to append three invariant millisecond digits.</param>
    /// <returns>Minutes/seconds or hours/minutes/seconds, optionally followed by milliseconds.</returns>
    internal static string FormatTime(TimeSpan time, bool showFractionalSeconds = false)
    {
        var ticks = Math.Max(0, time.Ticks);
        var seconds = ticks / TimeSpan.TicksPerSecond;
        var text = seconds >= 3600
            ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
        return showFractionalSeconds
            ? text + string.Create(CultureInfo.InvariantCulture, $".{ticks / TimeSpan.TicksPerMillisecond % 1000:000}")
            : text;
    }

    /// <summary>Attaches the actual thumb after the native slider has mounted.</summary>
    /// <param name="sender">The retained slider.</param>
    /// <param name="args">The native loaded notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        TraceState("loaded-before", sender);
        if (!_disposed)
        {
            AttachThumb();
        }

        TraceState("loaded-after", sender);
    }

    /// <summary>Releases detached feedback without retiring a newer mount after a delayed notification.</summary>
    /// <param name="sender">The retained slider.</param>
    /// <param name="args">The native unloaded notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        TraceState("unloaded-before", sender);
        if (_disposed)
        {
            return;
        }

        if (_slider.IsLoaded)
        {
            ObserveScrollOwners();
            TraceState("unloaded-retained", sender);
            return;
        }

        CancelDrag();
        DetachThumb();
        TraceState("unloaded-detached", sender);
    }

    /// <summary>Closes feedback anchored to a previous scroll position without changing playback or seeking.</summary>
    /// <param name="sender">An actual ancestor scrolling container.</param>
    /// <param name="args">The native scroll or zoom notification.</param>
    private void OnScrollViewChanging(object? sender, ScrollViewerViewChangingEventArgs args)
    {
        TraceState("scroll-changing", sender);
        DismissTransientUi();
    }

    /// <summary>Moves scroll observations to the slider's current ancestors without retaining a previous row.</summary>
    private void ObserveScrollOwners()
    {
        ForgetScrollOwners();
        for (var ancestor = VisualTreeHelper.GetParent(_slider);
             ancestor is not null;
             ancestor = VisualTreeHelper.GetParent(ancestor))
        {
            if (ancestor is not ScrollViewer scroll)
            {
                continue;
            }

            scroll.ViewChanging += OnScrollViewChanging;
            _scrollOwners.Add(scroll);
        }
    }

    /// <summary>Releases only scroll handlers installed by this presentation attachment.</summary>
    private void ForgetScrollOwners()
    {
        foreach (var scroll in _scrollOwners)
        {
            scroll.ViewChanging -= OnScrollViewChanging;
        }

        _scrollOwners.Clear();
    }

    /// <summary>Opens the existing timestamp tooltip when a pointer rests on a usable native marker.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native pointer notification.</param>
    private void OnPointerEntered(object sender, PointerRoutedEventArgs args)
    {
        TraceState("pointer-enter", sender);
        if (_disposed || IsCancelingDrag || !ReferenceEquals(sender, _thumb) || _toolTip is null || !_canShow())
        {
            return;
        }

        RefreshFormat();
        _toolTip.IsOpen = true;
        TraceState("pointer-open", sender);
    }

    /// <summary>Closes stationary hover while leaving ordinary drag tooltip lifetime with the native slider.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native pointer notification.</param>
    private void OnPointerExited(object sender, PointerRoutedEventArgs args)
    {
        TraceState("pointer-exit", sender);
        if (!IsDragging)
        {
            DismissTransientUi();
        }
    }

    /// <summary>Reports actual native drag admission without supplying a seek command.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native gesture start.</param>
    private void OnDragStarted(object sender, DragStartedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _thumb))
        {
            return;
        }

        _dragging = true;
        DragStarted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Reports actual native drag completion, including cancellation, without committing a second seek.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native gesture completion.</param>
    private void OnDragCompleted(object sender, DragCompletedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _thumb))
        {
            return;
        }

        _dragging = false;
        _seekPointer = null;
        if (args.Canceled)
        {
            DismissTransientUi();
        }

        if (!args.Canceled && CanCompleteSeek())
        {
            SeekGestureCompleted?.Invoke(this, EventArgs.Empty);
        }

        DragCompleted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Admits only a left-button, touch or pen gesture on the current enabled timeline.</summary>
    private void OnSeekPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        if (!CanCompleteSeek() || (args.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse &&
                                   !args.GetCurrentPoint(_slider).Properties.IsLeftButtonPressed))
        {
            return;
        }

        _seekPointer = args.Pointer.PointerId;
    }

    /// <summary>Rejects a canceled pointer before it can become a same-position seek.</summary>
    private void OnSeekPointerCanceled(object sender, PointerRoutedEventArgs args)
    {
        if (_seekPointer == args.Pointer.PointerId)
        {
            _seekPointer = null;
        }
    }

    /// <summary>Observes a completed SDK track tap, including one that leaves the slider value unchanged.</summary>
    private void OnSeekTapped(object sender, TappedRoutedEventArgs args)
    {
        var pending = _seekPointer is not null;
        _seekPointer = null;
        if (pending && !IsDragging && CanCompleteSeek())
        {
            SeekGestureCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Pairs only native slider navigation keys with their later key-up, before SDK value changes.</summary>
    private void OnSeekKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (!CanCompleteSeek() || args.Key is not (VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or
                VirtualKey.Down or VirtualKey.Home or VirtualKey.End or VirtualKey.PageUp or VirtualKey.PageDown))
        {
            return;
        }

        if (_seekKey == args.Key)
        {
            return;
        }

        _seekKey = args.Key;
    }

    /// <summary>Observes an actual navigation gesture, including Home when already at zero.</summary>
    private void OnSeekKeyUp(object sender, KeyRoutedEventArgs args)
    {
        if (_seekKey != args.Key)
        {
            return;
        }

        _seekKey = null;
        if (CanCompleteSeek())
        {
            SeekGestureCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Prevents a key begun in an old focused surface from becoming a later seek.</summary>
    private void OnSeekFocusLost(object sender, RoutedEventArgs args)
    {
        _seekKey = null;
    }

    /// <summary>Excludes retirement, disabled controls and native drag cancellation from seek intent.</summary>
    private bool CanCompleteSeek()
    {
        return !_disposed && !IsCancelingDrag && _slider.IsEnabled && _canShow();
    }

    /// <summary>Borrows the pinned horizontal thumb and its converter-backed native tooltip.</summary>
    private void AttachThumb()
    {
        _slider.ApplyTemplate();
        DetachThumb();
        _thumb = FindThumb(_slider);
        if (_thumb is null)
        {
            return;
        }

        ObserveScrollOwners();
        _toolTip = ToolTipService.GetToolTip(_thumb) as ToolTip;
        _thumb.PointerEntered += OnPointerEntered;
        _thumb.PointerExited += OnPointerExited;
        _thumb.DragStarted += OnDragStarted;
        _thumb.DragCompleted += OnDragCompleted;
        _thumb.SizeChanged += OnThumbSizeChanged;
        if (_toolTip is not null)
        {
            _toolTip.Placement = PlacementMode.Bottom;
            AutomationProperties.SetAutomationId(_toolTip, _automationId);
            if (TraceEnabled)
            {
                _toolTip.Opened += OnToolTipOpened;
                _toolTip.Closed += OnToolTipClosed;
            }
        }

        RefreshFormat();
        TrackLayoutChanged?.Invoke(this, EventArgs.Empty);
        TraceState("attached");
    }

    /// <summary>Removes only owned observers and leaves the SDK's attached tooltip in place.</summary>
    private void DetachThumb()
    {
        TraceState("detach-before");
        DismissTransientUi();
        ForgetScrollOwners();
        if (_toolTip is not null && TraceEnabled)
        {
            _toolTip.Opened -= OnToolTipOpened;
            _toolTip.Closed -= OnToolTipClosed;
        }

        if (_thumb is not null)
        {
            _thumb.PointerEntered -= OnPointerEntered;
            _thumb.PointerExited -= OnPointerExited;
            _thumb.DragStarted -= OnDragStarted;
            _thumb.DragCompleted -= OnDragCompleted;
            _thumb.SizeChanged -= OnThumbSizeChanged;
        }

        _dragging = false;
        _thumb = null;
        _toolTip = null;
        TraceState("detach-after");
    }

    /// <summary>Observes the native popup opening only when bounded diagnostics are explicitly enabled.</summary>
    /// <param name="sender">The attached native tooltip.</param>
    /// <param name="args">The native popup notification.</param>
    private void OnToolTipOpened(object sender, RoutedEventArgs args)
    {
        TraceState("tooltip-opened", sender);
    }

    /// <summary>Observes the native popup closing without reopening it or modifying its SDK lifetime.</summary>
    /// <param name="sender">The attached native tooltip.</param>
    /// <param name="args">The native popup notification.</param>
    private void OnToolTipClosed(object sender, RoutedEventArgs args)
    {
        TraceState("tooltip-closed", sender);
    }

    /// <summary>Records at most 512 opt-in native attachment observations without changing lifecycle decisions.</summary>
    /// <param name="action">The event or current operation being observed.</param>
    /// <param name="sender">The native event sender, when applicable.</param>
    /// <remarks>All inspected objects belong to this UI thread. Diagnostic failures never change playback.</remarks>
    private void TraceState(string action, object? sender = null)
    {
        if (!TraceEnabled || Volatile.Read(ref _traceCount) >= 512)
        {
            return;
        }

        var sequence = Interlocked.Increment(ref _traceCount);
        if (sequence > 512)
        {
            return;
        }

        try
        {
            var actualThumb = FindThumb(_slider);
            var actualTip = actualThumb is null ? null : ToolTipService.GetToolTip(actualThumb) as ToolTip;
            Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"TIMELINE_TRACE n={sequence} ms={Environment.TickCount64} event={action} id={_automationId} " +
                $"slider={Identity(_slider):X8} loaded={_slider.IsLoaded} disposed={_disposed} " +
                $"thumb={Identity(_thumb):X8} actualThumb={Identity(actualThumb):X8} " +
                $"tip={Identity(_toolTip):X8} actualTip={Identity(actualTip):X8} sender={Identity(sender):X8} " +
                $"open={_toolTip?.IsOpen} actualOpen={actualTip?.IsOpen} canShow={!_disposed && _canShow()} " +
                $"dragging={IsDragging} canceling={IsCancelingDrag} scrollOwners={_scrollOwners.Count} " +
                $"parent={Identity(VisualTreeHelper.GetParent(_slider)):X8} value={_slider.Value:R}"));
        }
        catch (Exception error)
        {
            try
            {
                Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"TIMELINE_TRACE n={sequence} event={action} diagnosticFailure={error.GetType().Name}"));
            }
            catch (Exception)
            {
                // Retire a failed diagnostic sink without changing the native playback lifetime.
                Interlocked.Exchange(ref _traceCount, 512);
            }
        }
    }

    /// <summary>Names an observed object for this process without retaining it or inspecting source content.</summary>
    /// <param name="value">An existing native or managed object; null is represented by zero.</param>
    /// <returns>A runtime identity hash for correlation within this diagnostic process only.</returns>
    private static int Identity(object? value)
    {
        return value is null ? 0 : RuntimeHelpers.GetHashCode(value);
    }

    /// <summary>Reports the actual SDK thumb extent after native measure or a theme change.</summary>
    private void OnThumbSizeChanged(object sender, SizeChangedEventArgs args)
    {
        TrackLayoutChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Finds the existing SDK horizontal thumb without changing its template or native gestures.</summary>
    /// <param name="parent">The current native slider subtree.</param>
    /// <returns>The native horizontal thumb, or null before its template exists.</returns>
    private static Thumb? FindThumb(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is Thumb { Name: "HorizontalThumb" } thumb)
            {
                return thumb;
            }

            if (FindThumb(child) is { } descendant)
            {
                return descendant;
            }
        }

        return null;
    }
}
