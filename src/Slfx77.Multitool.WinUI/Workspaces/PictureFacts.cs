// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A small picture with facts beside it, or below it where the page is too narrow for both.</summary>
public sealed partial class PictureFacts : UserControl
{
    private const double Space = 16;
    private const double LeastFacts = 260;
    private readonly FrameworkElement _facts;
    private readonly Grid _layout = new();
    private readonly double _pictureWidth;

    /// <summary>Composes the two.</summary>
    /// <param name="picture">The picture at its own size.</param>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">The picture's height.</param>
    /// <param name="facts">The facts.</param>
    public PictureFacts(UIElement picture, double width, double height, FrameworkElement facts)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(facts);
        _facts = facts;
        _pictureWidth = width + 2;
        var frame = new Border
        {
            Child = picture,
            Width = width + 2,
            Height = height + 2,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        _layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _layout.ColumnDefinitions.Add(new ColumnDefinition());
        _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _layout.Children.Add(frame);
        _layout.Children.Add(facts);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _layout;
        Arrange(beside: true);
        SizeChanged += (_, args) => Arrange(args.NewSize.Width >= _pictureWidth + Space + LeastFacts);
    }

    private void Arrange(bool beside)
    {
        _layout.ColumnSpacing = beside ? Space : 0;
        _layout.RowSpacing = beside ? 0 : WorkspaceMetrics.Gap;
        Grid.SetColumn(_facts, beside ? 1 : 0);
        Grid.SetColumnSpan(_facts, beside ? 1 : 2);
        Grid.SetRow(_facts, beside ? 0 : 1);
    }
}
