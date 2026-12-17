// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>Places a small mark, such as a color, right after a text that may wrap.</summary>
internal sealed partial class TrailingMarkPanel : Panel
{
    internal TrailingMarkPanel(UIElement text, UIElement mark)
    {
        Children.Add(text);
        Children.Add(mark);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Children[1].Measure(availableSize);
        double mark = Children[1].DesiredSize.Width;
        Children[0].Measure(new Size(Math.Max(0, availableSize.Width - mark), availableSize.Height));
        return new Size(Children[0].DesiredSize.Width + mark, Math.Max(Children[0].DesiredSize.Height, Children[1].DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double mark = Children[1].DesiredSize.Width;
        double text = Math.Min(Children[0].DesiredSize.Width, Math.Max(0, finalSize.Width - mark));
        Children[0].Arrange(new Rect(0, 0, text, finalSize.Height));
        Children[1].Arrange(new Rect(text, 0, mark, finalSize.Height));
        return finalSize;
    }
}
