using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     Collapses a side-panel grid column down to a slim strip and restores it
///     on demand, preserving whatever width the user last dragged the splitter
///     to. The panel content and the strip swap visibility; the adjacent
///     splitter hides while collapsed so its gap column stays as card spacing.
/// </summary>
public sealed class PanelCollapseController : IDisposable
{
    private readonly ButtonBase _collapseButton;
    private readonly ColumnDefinition _column;
    private readonly UIElement _content;
    private readonly ButtonBase _expandButton;
    private readonly UIElement? _splitter;
    private readonly UIElement _strip;
    private readonly double _stripWidth;
    // Set by a host with a persistent toolbar toggle before the initial layout restore.
    internal ButtonBase? ExternalToggle { get; set; }
    private bool _disposed;
    private double _expandedMaxWidth;
    private double _expandedMinWidth;
    private Visibility _expandedSplitterVisibility;
    private GridLength _expandedWidth;
    private WeakReference<UIElement>? _lastContentFocus;
    private bool _requestedCollapsed;
    private bool _updating;

    /// <summary>Connects existing controls using the original 36-pixel collapsed width.</summary>
    /// <param name="column">The panel column whose exact expanded width, minimum and maximum are retained.</param>
    /// <param name="splitter">The adjacent splitter, or null when the panel has no splitter.</param>
    /// <param name="content">The existing expanded content, including its collapse command when applicable.</param>
    /// <param name="strip">The existing collapsed strip.</param>
    /// <param name="collapseButton">The retained command that hides the expanded content.</param>
    /// <param name="expandButton">The retained command that restores the expanded content.</param>
    /// <exception cref="ArgumentNullException">A required layout element or command is null.</exception>
    public PanelCollapseController(
        ColumnDefinition column,
        UIElement? splitter,
        UIElement content,
        UIElement strip,
        ButtonBase collapseButton,
        ButtonBase expandButton)
        : this(column, splitter, content, strip, collapseButton, expandButton, 36)
    {
    }

    /// <summary>Connects one borrowed layout and its commands without changing its initial presentation.</summary>
    /// <param name="column">The panel column whose exact expanded width, minimum and maximum are retained.</param>
    /// <param name="splitter">The adjacent splitter, or null when no splitter is present.</param>
    /// <param name="content">The expanded content whose native focus is remembered weakly.</param>
    /// <param name="strip">The collapsed strip that replaces the expanded content.</param>
    /// <param name="collapseButton">The collapse command and fallback focus target after expansion.</param>
    /// <param name="expandButton">The focus target when collapse hides the current focused element.</param>
    /// <param name="stripWidth">The finite positive width, minimum and maximum of the collapsed strip.</param>
    /// <exception cref="ArgumentNullException">A required layout element or command is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The strip width is nonpositive or nonfinite.</exception>
    /// <remarks>Construct, change state and dispose on the elements' owning UI thread.</remarks>
    public PanelCollapseController(
        ColumnDefinition column,
        UIElement? splitter,
        UIElement content,
        UIElement strip,
        ButtonBase collapseButton,
        ButtonBase expandButton,
        double stripWidth = 36)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(strip);
        ArgumentNullException.ThrowIfNull(collapseButton);
        ArgumentNullException.ThrowIfNull(expandButton);
        if (!double.IsFinite(stripWidth) || stripWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stripWidth), "The strip width must be finite and positive.");
        }

        _column = column;
        _splitter = splitter;
        _content = content;
        _strip = strip;
        _collapseButton = collapseButton;
        _expandButton = expandButton;
        _stripWidth = stripWidth;
        collapseButton.Click += OnCollapseClick;
        expandButton.Click += OnExpandClick;
        content.GotFocus += OnContentGotFocus;
        RememberContentFocus(GetFocusedElement());
    }

    /// <summary>Whether the existing column currently presents its collapsed strip.</summary>
    public bool IsCollapsed { get; private set; }

    /// <summary>Detaches native commands, routed focus and subscribers once without changing the borrowed layout.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _collapseButton.Click -= OnCollapseClick;
        _expandButton.Click -= OnExpandClick;
        _content.GotFocus -= OnContentGotFocus;
        _lastContentFocus = null;
        ExternalToggle = null;
        CollapsedChanged = null;
    }

    /// <summary>Raised once after an actual collapsed-state transition, never for unchanged requests.</summary>
    public event EventHandler? CollapsedChanged;

    /// <summary>Changes presentation while retaining expanded dimensions and focus outside the panel.</summary>
    /// <param name="collapsed">True shows the strip; false restores the expanded content.</param>
    /// <exception cref="ObjectDisposedException">The controller has been disposed.</exception>
    /// <remarks>Reentrant requests from native or state callbacks are applied after the current transition.</remarks>
    public void SetCollapsed(bool collapsed)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _requestedCollapsed = collapsed;
        if (_updating)
        {
            return;
        }

        _updating = true;
        try
        {
            while (!_disposed && IsCollapsed != _requestedCollapsed)
            {
                ApplyCollapsed(_requestedCollapsed);
            }
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Applies fixed collapsed bounds or restores all expanded width constraints before notifying observers.</summary>
    /// <param name="collapsed">The next distinct presentation state.</param>
    private void ApplyCollapsed(bool collapsed)
    {
        var focused = GetFocusedElement();
        var moveFocus = collapsed
            ? IsWithin(focused, _content) || IsWithin(focused, _collapseButton)
            : IsWithin(focused, _strip) || IsWithin(focused, _expandButton);
        if (collapsed)
        {
            RememberContentFocus(focused);
        }

        IsCollapsed = collapsed;

        if (collapsed)
        {
            _expandedWidth = _column.Width;
            _expandedMinWidth = _column.MinWidth;
            _expandedMaxWidth = _column.MaxWidth;
            _expandedSplitterVisibility = _splitter?.Visibility ?? Visibility.Collapsed;
            // Both bounds protect the strip: a second adjacent splitter may remain
            // visible in layouts with two neighboring collapsible navigation panels.
            var width = ExternalToggle is null ? _stripWidth : 0;
            _column.MinWidth = width;
            _column.MaxWidth = width;
            _column.Width = new GridLength(width);
            if (_splitter is not null)
            {
                _splitter.Visibility = Visibility.Collapsed;
            }

            _content.Visibility = Visibility.Collapsed;
            _strip.Visibility = ExternalToggle is null ? Visibility.Visible : Visibility.Collapsed;
            if (!_disposed && moveFocus)
            {
                (ExternalToggle ?? _expandButton).Focus(FocusState.Programmatic);
            }
        }
        else
        {
            _column.MaxWidth = _expandedMaxWidth;
            _column.MinWidth = _expandedMinWidth;
            _column.Width = _expandedWidth;
            if (_splitter is not null)
            {
                _splitter.Visibility = _expandedSplitterVisibility;
            }

            _strip.Visibility = Visibility.Collapsed;
            _content.Visibility = Visibility.Visible;
            if (!_disposed && moveFocus)
            {
                RestoreContentFocus();
            }
        }

        if (!_disposed)
        {
            CollapsedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Reads this panel's native focus domain without using another window's focused element.</summary>
    /// <returns>The focused native UI element, or null before mounting or for a nonvisual focus target.</returns>
    private UIElement? GetFocusedElement()
    {
        return _content.XamlRoot is { } root
            ? FocusManager.GetFocusedElement(root) as UIElement
            : null;
    }

    /// <summary>Retains a content target weakly without replacing it with either disclosure command.</summary>
    /// <param name="focused">The actual or routed native focus target.</param>
    private void RememberContentFocus(UIElement? focused)
    {
        if (IsCollapsed || focused is null || !IsWithin(focused, _content) ||
            IsWithin(focused, _collapseButton) || IsWithin(focused, _expandButton))
        {
            return;
        }

        _lastContentFocus = new WeakReference<UIElement>(focused);
    }

    /// <summary>Tests native ancestry without enumerating siblings or retaining an additional visual tree.</summary>
    /// <param name="element">The element whose ancestry is inspected, including itself.</param>
    /// <param name="ancestor">The panel region or command being tested.</param>
    /// <returns>True when the element is still inside the supplied region.</returns>
    private static bool IsWithin(DependencyObject? element, UIElement ancestor)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Rejects a removed, disabled, hidden or differently rooted retained focus target.</summary>
    /// <param name="element">The still-live target from a previous expanded-content focus event.</param>
    /// <returns>True only for a visible enabled descendant in the panel's current mounted XAML root.</returns>
    private bool CanRestoreFocus(UIElement element)
    {
        if (_content.XamlRoot is not { } root || !ReferenceEquals(element.XamlRoot, root) ||
            !IsWithin(element, _content))
        {
            return false;
        }

        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: not Visibility.Visible } || current is Control { IsEnabled: false })
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Restores valid remembered content focus, otherwise the existing collapse command.</summary>
    private void RestoreContentFocus()
    {
        if (_lastContentFocus is { } weak && weak.TryGetTarget(out var target) &&
            CanRestoreFocus(target) && target.Focus(FocusState.Programmatic))
        {
            return;
        }

        _lastContentFocus = null;
        _collapseButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Tracks bubbled focus before the user moves onto the panel's collapse command.</summary>
    /// <param name="sender">The expanded region receiving the routed notification.</param>
    /// <param name="args">The original focus target; focus may have moved again before this asynchronous event arrives.</param>
    private void OnContentGotFocus(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            RememberContentFocus(args.OriginalSource as UIElement);
        }
    }

    /// <summary>Handles the retained native collapse command while the controller is active.</summary>
    /// <param name="sender">The original collapse button.</param>
    /// <param name="args">The native activation notification.</param>
    private void OnCollapseClick(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            SetCollapsed(true);
        }
    }

    /// <summary>Handles the retained native expand command while the controller is active.</summary>
    /// <param name="sender">The original expand button.</param>
    /// <param name="args">The native activation notification.</param>
    private void OnExpandClick(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            SetCollapsed(false);
        }
    }
}
