using Windows.Foundation;
using Microsoft.UI.Xaml.Controls;
using WinRT;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Wraps a small collection of native section items at their complete natural sizes.</summary>
/// <remarks>
///     Intended for short section selectors, not virtualized asset catalogs. Every pass visits all
///     retained native children. Each row uses its tallest measured child, preserving font scaling
///     and mixed item heights without shrinking labels. An item wider than the host remains at its
///     natural width; callers must provide enough width for their widest individual section.
///     No children, templates, fonts or selection state are created, replaced or retained by this layout.
///     The partial declaration supports the C#/WinRT generated native exposure metadata.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class NativeSectionWrapLayout : NonVirtualizingLayout
{
    /// <summary>Measures complete native items and accumulates natural-width rows under the host's width constraint.</summary>
    /// <param name="context">The native host's retained child elements; ownership stays with the host.</param>
    /// <param name="availableSize">Available host size; infinite width permits a single natural row.</param>
    /// <returns>The widest complete row and the sum of measured row heights.</returns>
    protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size availableSize)
    {
        var children = context.Children;
        var width = double.IsFinite(availableSize.Width) ? Math.Max(0, availableSize.Width) : double.PositiveInfinity;
        var rowWidth = 0.0;
        var rowHeight = 0.0;
        var rowHasItems = false;
        var measuredWidth = 0.0;
        var measuredHeight = 0.0;
        foreach (var child in children)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var desired = child.DesiredSize;
            if (rowHasItems && rowWidth + desired.Width > width)
            {
                measuredWidth = Math.Max(measuredWidth, rowWidth);
                measuredHeight += rowHeight;
                rowWidth = 0;
                rowHeight = 0;
            }

            rowWidth += desired.Width;
            rowHeight = Math.Max(rowHeight, desired.Height);
            rowHasItems = true;
        }

        return new Size(Math.Max(measuredWidth, rowWidth), measuredHeight + rowHeight);
    }

    /// <summary>Places whole items in ordered rows, giving each native child its row's measured maximum height.</summary>
    /// <param name="context">The same host-owned native children measured by this layout.</param>
    /// <param name="finalSize">The actual available arrangement; items keep their native desired widths.</param>
    /// <returns>The supplied host arrangement size.</returns>
    /// <remarks>Two linear visits per row determine its height before arranging; no per-row cache or allocation is retained.</remarks>
    protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize)
    {
        var children = context.Children;
        var width = double.IsFinite(finalSize.Width) ? Math.Max(0, finalSize.Width) : double.PositiveInfinity;
        var top = 0.0;
        var start = 0;
        while (start < children.Count)
        {
            var end = start;
            var rowWidth = 0.0;
            var rowHeight = 0.0;
            while (end < children.Count)
            {
                var desired = children[end].DesiredSize;
                if (end > start && rowWidth + desired.Width > width)
                {
                    break;
                }

                rowWidth += desired.Width;
                rowHeight = Math.Max(rowHeight, desired.Height);
                end++;
            }

            var left = 0.0;
            for (var index = start; index < end; index++)
            {
                var child = children[index];
                var desiredWidth = child.DesiredSize.Width;
                child.Arrange(new Rect(left, top, desiredWidth, rowHeight));
                left += desiredWidth;
            }

            top += rowHeight;
            start = end;
        }

        return finalSize;
    }
}
