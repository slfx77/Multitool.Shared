using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Wraps a small retained set of native commands at their measured widths.</summary>
/// <remarks>
///     Commands keep their native templates, focus and owners. Oversized groups are measured
///     again at the available width so nested command panels and status text can wrap too.
///     Collapsed children occupy no space. Each pass takes linear time and constant auxiliary
///     space; this panel is intended for short command rows, not asset collections.
/// </remarks>
public sealed class ResponsiveCommandPanel : Panel
{
    /// <summary>The distance between neighboring commands and rows.</summary>
    public double Gap { get; set; } = 8;

    /// <summary>Measures natural command widths and the complete height of the resulting rows.</summary>
    /// <param name="availableSize">The host constraint; infinite width keeps one natural row.</param>
    /// <returns>The widest occupied row and all occupied row heights, including spacing.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var width = availableSize.Width;
        var rowWidth = 0.0;
        var rowHeight = 0.0;
        var measuredWidth = 0.0;
        var top = 0.0;
        var hasRow = false;
        foreach (var child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }

            if (child.DesiredSize.Width > width)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
            }

            var desired = child.DesiredSize;
            if (hasRow && rowWidth + Gap + desired.Width > width)
            {
                measuredWidth = Math.Max(measuredWidth, rowWidth);
                top += rowHeight + Gap;
                rowWidth = 0;
                rowHeight = 0;
                hasRow = false;
            }

            rowWidth += (hasRow ? Gap : 0) + desired.Width;
            rowHeight = Math.Max(rowHeight, desired.Height);
            hasRow = true;
        }

        return new Size(Math.Max(measuredWidth, rowWidth), top + rowHeight);
    }

    /// <summary>Places retained commands in reading order with top-aligned, naturally sized rows.</summary>
    /// <param name="finalSize">The arranged host size after measurement.</param>
    /// <returns>The supplied arrangement size; no command or presentation state is replaced.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = 0.0;
        var top = 0.0;
        var rowHeight = 0.0;
        var hasRow = false;
        foreach (var child in Children)
        {
            if (child.Visibility == Visibility.Collapsed)
            {
                child.Arrange(new Rect());
                continue;
            }

            var desired = child.DesiredSize;
            if (hasRow && left + Gap + desired.Width > finalSize.Width)
            {
                left = 0;
                top += rowHeight + Gap;
                rowHeight = 0;
                hasRow = false;
            }

            if (hasRow)
            {
                left += Gap;
            }

            child.Arrange(new Rect(left, top, desired.Width, desired.Height));
            left += desired.Width;
            rowHeight = Math.Max(rowHeight, desired.Height);
            hasRow = true;
        }

        return finalSize;
    }
}
