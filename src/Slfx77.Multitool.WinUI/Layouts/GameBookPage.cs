// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.Text;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>A page of a book in the game: its title over its text, on paper.</summary>
public sealed partial class GameBookPage : UserControl
{
    private static readonly Color Ink = Color.FromArgb(255, 42, 34, 23);

    /// <summary>Creates a page.</summary>
    /// <param name="title">The book's title.</param>
    /// <param name="text">The page's text, or null for a book without pages.</param>
    /// <param name="emptyText">The localized line for a book without pages.</param>
    public GameBookPage(string title, string? text, string emptyText)
    {
        var page = new Grid { RowSpacing = 14, RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        page.Children.Add(new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            BorderBrush = Brush(85),
            Padding = new Thickness(0, 0, 0, 10),
            Child = Line(title, 20, FontWeights.Bold, TextAlignment.Center)
        });
        bool hasText = !string.IsNullOrEmpty(text);
        var body = Line(hasText ? text! : emptyText, 15, FontWeights.Normal, hasText ? TextAlignment.Left : TextAlignment.Center);
        if (!hasText)
        {
            (body.FontStyle, body.Foreground, body.VerticalAlignment) = (FontStyle.Italic, Brush(168), VerticalAlignment.Center);
        }
        Grid.SetRow(body, 1);
        page.Children.Add(body);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        var paper = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 217, 203, 165)), CornerRadius = new CornerRadius(3), Padding = new Thickness(24, 26, 24, 26) };
        paper.Child = hasText ? new ScrollViewer { Content = page } : page;
        Content = paper;

        static SolidColorBrush Brush(byte alpha) => new(Color.FromArgb(alpha, Ink.R, Ink.G, Ink.B));
        static TextBlock Line(string text, double size, FontWeight weight, TextAlignment alignment) => new()
        {
            Text = text,
            FontFamily = new FontFamily("Georgia"),
            FontSize = size,
            LineHeight = size * 1.5,
            FontWeight = weight,
            TextAlignment = alignment,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Foreground = Brush(255)
        };
    }
}
