using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     Keeps a two- or three-panel column layout inside the window. The side panels
///     are pixel-sized (so on large windows every extra pixel goes to the star
///     middle column), which means a too-narrow window would push content off
///     the right edge. When the panels plus the middle column's minimum cannot
///     fit, this shrinks the left panel toward its MinWidth, then the right
///     panel toward its MinWidth. A host can opt in to restoring its left pane
///     when the available space returns.
/// </summary>
public sealed class PanelWidthClamp : IDisposable
{
    private readonly Grid _grid;
    private readonly ColumnDefinition _left;
    private readonly ColumnDefinition _middle;
    private readonly ColumnDefinition? _right;
    private (double Preferred, double Applied)? _leftConstraint;
    private bool _disposed;
    private bool _updating;

    /// <summary>
    ///     Keeps a pixel-sized left panel and a star-sized preview inside their allocated layout slots.
    ///     The left column only shrinks, down to its declared minimum; widening remains a splitter action.
    ///     The caller must choose column minima whose sum fits the smallest supported content area.
    /// </summary>
    /// <param name="grid">The two-pane grid, including any splitter columns.</param>
    /// <param name="left">The pixel-sized column that yields width when space is constrained.</param>
    /// <param name="preview">The flexible preview column, whose minimum reserves accessible controls.</param>
    /// <exception cref="ArgumentNullException">A required grid or column is null.</exception>
    public PanelWidthClamp(Grid grid, ColumnDefinition left, ColumnDefinition preview)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(preview);
        _grid = grid;
        _left = left;
        _middle = preview;
        grid.LayoutUpdated += OnLayoutUpdated;
    }

    /// <summary>Connects the existing layout controls without replacing their content or selection.</summary>
    /// <param name="grid">The three-panel grid, including its existing gaps and splitters.</param>
    /// <param name="left">The left column that first yields width toward its minimum.</param>
    /// <param name="middle">The flexible middle column whose minimum remains reserved.</param>
    /// <param name="right">The right column that yields remaining overflow toward its minimum.</param>
    /// <exception cref="ArgumentNullException">A required grid or column is null.</exception>
    public PanelWidthClamp(
        Grid grid,
        ColumnDefinition left,
        ColumnDefinition middle,
        ColumnDefinition right)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(middle);
        ArgumentNullException.ThrowIfNull(right);
        _grid = grid;
        _left = left;
        _middle = middle;
        _right = right;
        // LayoutUpdated (not SizeChanged): once the columns overflow, the grid
        // is arranged at its inflated desired width, which no longer changes
        // when the window shrinks further — SizeChanged would stay silent.
        grid.LayoutUpdated += OnLayoutUpdated;
    }

    /// <summary>Detaches the one native layout subscription without restoring or otherwise changing column widths.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _grid.LayoutUpdated -= OnLayoutUpdated;
        MinimumWidthExceeded = null;
    }

    /// <summary>Requests retained-panel collapse when the declared minima cannot fit the visible allocation.</summary>
    /// <remarks>The owning workspace decides which content yields; standalone clamps retain their existing behavior.</remarks>
    internal event EventHandler? MinimumWidthExceeded;

    /// <summary>
    ///     A middle width the left pane gives way for, above the middle column's minimum. It never folds a pane and the
    ///     right pane doesn't give way for it. Zero turns it off.
    /// </summary>
    internal double PreferredMiddleWidth { get; init; }

    /// <summary>Retains the left pane's requested width across temporary constraints while it is expanded.</summary>
    /// <remarks>A collapsed pane keeps its remembered width, while a new splitter width replaces the preference.</remarks>
    internal Func<bool>? IsLeftPaneExpanded { private get; init; }

    /// <summary>Applies the existing width calculation after native layout while this owner remains active.</summary>
    /// <param name="sender">The native layout-event sender.</param>
    /// <param name="args">The framework layout notification.</param>
    private void OnLayoutUpdated(object? sender, object args)
    {
        if (!_disposed)
        {
            Apply();
        }
    }

    /// <summary>Shrinks side columns toward their minima when the available window width decreases.</summary>
    private void Apply()
    {
        if (_disposed || _updating)
        {
            return;
        }

        // Retained content slots can add several ancestor insets. Use their
        // actual allocation for both layouts instead of assuming a direct parent.
        var available = AvailableColumnWidth();
        if (available <= 0)
        {
            return;
        }

        // A splitter can assign an absolute width to the preview. Keep all extra
        // space with that column on the next resize, including after a drag.
        if (_right is null && !_middle.Width.IsStar)
        {
            _middle.Width = new GridLength(1, GridUnitType.Star);
        }

        var fixedGaps = _grid.ColumnDefinitions
            .Where(column => column != _left && column != _middle && column != _right)
            .Sum(column => column.Width.IsAbsolute ? column.Width.Value : column.ActualWidth);
        fixedGaps += _grid.ColumnSpacing * Math.Max(0, _grid.ColumnDefinitions.Count - 1);

        // A retained tab can still report the previous window's ActualWidth. Grid will redistribute
        // star columns when the tab returns. Reserve only their minima, preserving their weights.
        var currentLeftWidth = ReservedWidth(_left);
        var leftWidth = currentLeftWidth;
        var rememberLeft = IsLeftPaneExpanded?.Invoke() == true && _left.Width.IsAbsolute;
        if (rememberLeft)
        {
            if (_leftConstraint is { } constraint && constraint.Applied == currentLeftWidth)
            {
                leftWidth = constraint.Preferred;
            }
            else
            {
                _leftConstraint = null;
            }
        }

        var rightWidth = _right is null ? 0 : ReservedWidth(_right);
        var taken = leftWidth + rightWidth + fixedGaps;
        var overflow = Math.Max(0, taken + _middle.MinWidth - available);
        var wanted = Math.Max(overflow, taken + PreferredMiddleWidth - available);
        if (wanted == 0 && leftWidth == currentLeftWidth)
        {
            return;
        }

        _updating = true;
        try
        {
            var leftGive = Math.Min(wanted, Math.Max(0, leftWidth - _left.MinWidth));
            var fittedLeftWidth = leftWidth - leftGive;
            if (rememberLeft)
            {
                _leftConstraint = leftGive > 0 ? (leftWidth, fittedLeftWidth) : null;
            }

            if (fittedLeftWidth != currentLeftWidth)
            {
                _left.Width = new GridLength(fittedLeftWidth);
            }

            overflow = Math.Max(0, overflow - leftGive);
            if (overflow > 0 && _right is not null)
            {
                var rightGive = Math.Min(overflow, Math.Max(0, rightWidth - _right.MinWidth));
                if (rightGive > 0)
                {
                    _right.Width = new GridLength(rightWidth - rightGive);
                }

                overflow -= rightGive;
            }
        }
        finally
        {
            _updating = false;
        }

        // Notify only after the width mutation finishes. The owner may dispose this
        // clamp and install another when it collapses a retained panel.
        if (!_disposed && overflow > 0.5)
        {
            MinimumWidthExceeded?.Invoke(this, EventArgs.Empty);
        }
    }

    private static double ReservedWidth(ColumnDefinition column)
    {
        if (column.Width.IsStar)
        {
            return column.MinWidth;
        }

        return column.Width.IsAbsolute ? column.Width.Value : column.ActualWidth;
    }

    /// <summary>
    ///     Finds the visible column allocation without trusting an inflated DesiredSize or ActualWidth.
    ///     Each ancestor's parent-assigned slot constrains the right edge independently, so shell margins
    ///     and content padding remain respected even when a child minimum overflows its own slot.
    /// </summary>
    /// <returns>The finite width available for columns, excluding this grid's padding and border.</returns>
    internal double AvailableColumnWidth()
    {
        var root = _grid.XamlRoot;
        if (root is null || root.Size.Width <= 0)
        {
            return 0;
        }

        var right = root.Size.Width;
        for (DependencyObject? current = _grid; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is not FrameworkElement element || VisualTreeHelper.GetParent(current) is not UIElement parent)
            {
                continue;
            }

            var slot = LayoutInformation.GetLayoutSlot(element);
            if (slot.Width <= 0 || !double.IsFinite(slot.Width))
            {
                continue;
            }

            var inset = RightContentInset(element);
            var edge = parent.TransformToVisual(null).TransformPoint(
                new Point(slot.Right - element.Margin.Right - inset, slot.Top)).X;
            right = Math.Min(right, edge);
        }

        var left = _grid.TransformToVisual(null).TransformPoint(new Point(
            _grid.Padding.Left + _grid.BorderThickness.Left, 0)).X;
        return right - left;
    }

    /// <summary>Reads public content insets without inspecting or replacing native control templates.</summary>
    /// <param name="element">An ancestor that may reserve space inside its arranged bounds.</param>
    /// <returns>The right padding and border that precede the ancestor's content edge.</returns>
    private static double RightContentInset(FrameworkElement element)
    {
        return element switch
        {
            Grid grid => grid.Padding.Right + grid.BorderThickness.Right,
            Border border => border.Padding.Right + border.BorderThickness.Right,
            Control control => control.Padding.Right + control.BorderThickness.Right,
            ContentPresenter presenter => presenter.Padding.Right + presenter.BorderThickness.Right,
            _ => 0
        };
    }
}
