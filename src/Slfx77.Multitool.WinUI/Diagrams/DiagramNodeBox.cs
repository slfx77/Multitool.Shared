// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Diagrams;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Diagrams;

/// <summary>The look of a diagram's boxes.</summary>
internal static class DiagramNodeBox
{
    /// <summary>Builds a node's inside, in the author's colors where they are given.</summary>
    internal static Grid Create(DiagramNode node, DiagramColors? colors, LocalizationController localization)
    {
        var (fill, line) = (node.Kind, node.IsEmpty) switch
        {
            (DiagramNodeKind.Area, _) => ("ExploreNodeAreaBrush", "ExploreNodeAreaLineBrush"),
            (DiagramNodeKind.Source, _) => ("ExploreNodeSourceBrush", "ExploreNodeLineBrush"),
            (_, true) => ("ExploreNodeEmptyBrush", "ExploreNodeEmptyLineBrush"),
            _ => ("ExploreNodeBrush", "ExploreNodeLineBrush")
        };
        double radius = colors is null ? 3 : 0;
        var edge = new Rectangle { StrokeThickness = 1, RadiusX = radius, RadiusY = radius };
        Tint(edge, Shape.FillProperty, colors?.Fill, fill);
        Tint(edge, Shape.StrokeProperty, colors?.Line, line);
        if (node.IsEmpty)
        {
            edge.StrokeDashArray = [3, 2];
        }
        var box = new Grid { Children = { edge } };
        box.Children.Add(node.Kind switch
        {
            DiagramNodeKind.Area => Area(node, colors),
            DiagramNodeKind.Text => Words(node, colors),
            _ => Record(node, colors, localization)
        });
        return box;
    }

    /// <summary>A brush in one of the author's colors.</summary>
    internal static SolidColorBrush Brush(uint color) => new(new Color { R = (byte)(color >> 24), G = (byte)(color >> 16), B = (byte)(color >> 8), A = (byte)color });

    private static TextBlock Area(DiagramNode node, DiagramColors? colors)
    {
        var title = Line(node.Title, 12, 15);
        title.Margin = new Thickness(8, 4, 8, 0);
        Tint(title, TextBlock.ForegroundProperty, colors?.Ink, "TextFillColorPrimaryBrush");
        return title;
    }

    private static StackPanel Words(DiagramNode node, DiagramColors? colors)
    {
        var title = Line(node.Title, 13, 15);
        title.FontWeight = FontWeights.SemiBold;
        title.Padding = new Thickness(8, 1, 8, 1);
        Tint(title, TextBlock.ForegroundProperty, colors?.HeadInk, "TextFillColorPrimaryBrush");
        var head = new Border { Child = title, Margin = new Thickness(1, 1, 1, 0) };
        Tint(head, Border.BackgroundProperty, colors?.HeadFill, "ExploreNodeHeadBrush");
        var text = Line(node.Text ?? string.Empty, 13, 15);
        (text.TextWrapping, text.MaxLines, text.Padding) = (TextWrapping.Wrap, 2, new Thickness(9, 0, 9, 0));
        Tint(text, TextBlock.ForegroundProperty, colors?.Ink, "TextFillColorPrimaryBrush");
        if (colors is not null)
        {
            title.TextAlignment = text.TextAlignment = TextAlignment.Center;
        }
        return new StackPanel { Children = { head, text } };
    }

    private static StackPanel Record(DiagramNode node, DiagramColors? colors, LocalizationController localization)
    {
        var title = Line(node.Title, 14, 20);
        title.FontWeight = FontWeights.SemiBold;
        Tint(title, TextBlock.ForegroundProperty, colors?.HeadInk, "TextFillColorPrimaryBrush");
        var kind = Line(node.Text ?? string.Empty, 12, 17);
        kind.Margin = new Thickness(0, 2, 0, 4);
        Tint(kind, TextBlock.ForegroundProperty, colors?.Ink, node.IsEmpty ? "ExploreWarningTextBrush" : "ExploreMutedBrush");
        var rows = new StackPanel { Padding = new Thickness(13, 11, 13, 0), Children = { title, kind } };
        int shown = node.Lines.Count > DiagramTree.LineLimit ? DiagramTree.LineLimit - 1 : node.Lines.Count;
        foreach (var line in node.Lines.Take(shown))
        {
            rows.Children.Add(Row(Line(line.Text, 13, 22), line.Detail));
        }
        if (shown < node.Lines.Count)
        {
            var more = Line(string.Empty, 13, 22);
            localization.Bind(more, TextBlock.TextProperty, localization.SharedFormat("Diagram.More", node.Lines.Count - shown));
            more.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
            rows.Children.Add(Row(more, null));
        }
        return rows;
    }

    private static Border Row(TextBlock name, string? detail)
    {
        var fact = Line(detail ?? string.Empty, 13, 22);
        fact.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        Grid.SetColumn(fact, 1);
        var row = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Height = 23,
            Child = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { name, fact } }
        };
        return row.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }

    private static TextBlock Line(string text, double size, double height) => new()
    {
        Text = text,
        FontSize = size,
        LineHeight = height,
        LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static void Tint(FrameworkElement element, DependencyProperty property, uint? color, string key)
    {
        if (color is { } own)
        {
            element.SetValue(property, Brush(own));
        }
        else
        {
            element.Paint(property, key);
        }
    }
}
