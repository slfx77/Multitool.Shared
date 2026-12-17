// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>A bar with commands at its left end and at its right end, for example a map's lists and its zoom.</summary>
/// <remarks>The last child is the right end. When both ends don't fit in one row it moves to a row of its own.</remarks>
public sealed partial class CommandEnds : Panel
{
    /// <summary>The distance between the ends and between rows.</summary>
    public double Gap { get; set; } = 6;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }
        if (Children.Count < 2)
        {
            return Children.Count == 0 ? new Size() : Children[0].DesiredSize;
        }
        Size start = Children[0].DesiredSize, end = Children[^1].DesiredSize;
        bool oneRow = OneRow(availableSize.Width);
        return new Size(oneRow ? start.Width + Gap + end.Width : Math.Max(start.Width, end.Width),
            oneRow ? Math.Max(start.Height, end.Height) : start.Height + Gap + end.Height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0)
        {
            return finalSize;
        }
        Size start = Children[0].DesiredSize;
        if (Children.Count < 2)
        {
            Children[0].Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
            return finalSize;
        }

        Size end = Children[^1].DesiredSize;
        bool oneRow = OneRow(finalSize.Width);
        double height = oneRow ? finalSize.Height : start.Height;
        Children[0].Arrange(new Rect(0, 0, Math.Min(start.Width, finalSize.Width), height));
        Children[^1].Arrange(new Rect(Math.Max(0, finalSize.Width - end.Width), oneRow ? 0 : start.Height + Gap,
            Math.Min(end.Width, finalSize.Width), oneRow ? height : end.Height));
        return finalSize;
    }

    private bool OneRow(double width) => Children[0].DesiredSize.Width + Gap + Children[^1].DesiredSize.Width <= width + .5;
}
