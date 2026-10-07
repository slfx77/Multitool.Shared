using System.Globalization;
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
    private readonly Func<bool> _canShow;
    private readonly Func<double, string> _formatPosition;
    private readonly Slider _slider;
    private readonly List<ScrollViewer> _scrollOwners = [];
    private string _automationId;
    private bool _disposed;
    private bool _dragging;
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
        ToolTipService.SetToolTip(slider, null);
        if (slider.IsLoaded) AttachThumb();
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
            if (_toolTip is not null) AutomationProperties.SetAutomationId(_toolTip, value);
        }
    }

    /// <summary>Detaches all native observers without disposing the slider or issuing a playback command.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DetachThumb();
        _slider.Loaded -= OnLoaded;
        _slider.Unloaded -= OnUnloaded;
        _slider.ThumbToolTipValueConverter = null;
        _slider.IsThumbToolTipEnabled = false;
        DragStarted = null;
        DragCompleted = null;
        TrackLayoutChanged = null;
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

    /// <summary>Closes hover or drag timestamp presentation without changing the native gesture.</summary>
    internal void DismissTransientUi()
    {
        if (_toolTip is not null) _toolTip.IsOpen = false;
    }

    /// <summary>Cancels the actual thumb gesture while identifying its synchronous callbacks as obsolete commands.</summary>
    internal void CancelDrag()
    {
        if (IsCancelingDrag) return;
        IsCancelingDrag = true;
        try
        {
            DismissTransientUi();
            if (_thumb?.IsDragging == true) _thumb.CancelDrag();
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
        if (_disposed || _toolTip?.Content is not TextBlock text) return;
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
        if (!_disposed) AttachThumb();
    }

    /// <summary>Releases detached feedback without retiring a newer mount after a delayed notification.</summary>
    /// <param name="sender">The retained slider.</param>
    /// <param name="args">The native unloaded notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (_disposed) return;
        if (_slider.IsLoaded)
        {
            ObserveScrollOwners();
            return;
        }

        CancelDrag();
        DetachThumb();
    }

    /// <summary>Closes feedback anchored to a previous scroll position without changing playback or seeking.</summary>
    /// <param name="sender">An actual ancestor scrolling container.</param>
    /// <param name="args">The native scroll or zoom notification.</param>
    private void OnScrollViewChanging(object? sender, ScrollViewerViewChangingEventArgs args)
    {
        DismissTransientUi();
    }

    /// <summary>Moves scroll observations to the slider's current ancestors without retaining a previous row.</summary>
    private void ObserveScrollOwners()
    {
        ForgetScrollOwners();
        for (DependencyObject? ancestor = VisualTreeHelper.GetParent(_slider); ancestor is not null;
             ancestor = VisualTreeHelper.GetParent(ancestor))
        {
            if (ancestor is not ScrollViewer scroll) continue;
            scroll.ViewChanging += OnScrollViewChanging;
            _scrollOwners.Add(scroll);
        }
    }

    /// <summary>Releases only scroll handlers installed by this presentation attachment.</summary>
    private void ForgetScrollOwners()
    {
        foreach (var scroll in _scrollOwners) scroll.ViewChanging -= OnScrollViewChanging;
        _scrollOwners.Clear();
    }

    /// <summary>Opens the existing timestamp tooltip when a pointer rests on a usable native marker.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native pointer notification.</param>
    private void OnPointerEntered(object sender, PointerRoutedEventArgs args)
    {
        if (_disposed || IsCancelingDrag || !ReferenceEquals(sender, _thumb) || _toolTip is null || !_canShow()) return;
        RefreshFormat();
        _toolTip.IsOpen = true;
    }

    /// <summary>Closes stationary hover while leaving ordinary drag tooltip lifetime with the native slider.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native pointer notification.</param>
    private void OnPointerExited(object sender, PointerRoutedEventArgs args)
    {
        if (!IsDragging) DismissTransientUi();
    }

    /// <summary>Reports actual native drag admission without supplying a seek command.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native gesture start.</param>
    private void OnDragStarted(object sender, DragStartedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _thumb)) return;
        _dragging = true;
        DragStarted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Reports actual native drag completion, including cancellation, without committing a second seek.</summary>
    /// <param name="sender">The current native thumb.</param>
    /// <param name="args">The native gesture completion.</param>
    private void OnDragCompleted(object sender, DragCompletedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _thumb)) return;
        _dragging = false;
        if (args.Canceled) DismissTransientUi();
        DragCompleted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Borrows the pinned horizontal thumb and its converter-backed native tooltip.</summary>
    private void AttachThumb()
    {
        _slider.ApplyTemplate();
        DetachThumb();
        _thumb = FindThumb(_slider);
        if (_thumb is null) return;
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
        }

        RefreshFormat();
        TrackLayoutChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes only owned observers and leaves the SDK's attached tooltip in place.</summary>
    private void DetachThumb()
    {
        DismissTransientUi();
        ForgetScrollOwners();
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
            if (child is Thumb { Name: "HorizontalThumb" } thumb) return thumb;
            if (FindThumb(child) is { } descendant) return descendant;
        }

        return null;
    }
}
