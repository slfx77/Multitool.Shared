// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;
using FontWeights = Microsoft.UI.Text.FontWeights;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // The bundled diagram projection comes from the same reader as the review site.
    // Keep Bethesda-specific layout data in the gallery, outside the reusable workspace.
    private sealed record DiagramPaint(Dictionary<string, DiagramStyle> Nodes, DiagramStroke[] Links);
    private sealed record DiagramStroke(int Z, string Stroke);
    private sealed record DiagramStyle(int Z, string Bg, string Fg, string Stroke, DiagramTable? Table);
    private sealed record DiagramTable(int Rows, int Columns, DiagramFont Font, DiagramPart[] Parts);
    private sealed record DiagramFont(string Family, double Size, bool Bold, bool Italic, bool Underline, bool Strikeout);
    private sealed record DiagramPart(double X, double Y, double W, double H, int Align, int Vertical,
        string Foreground, string Background, DiagramRun[] Runs);
    private sealed record DiagramRun(string Text, bool Bold, bool Italic, bool Underline);

    private static SolidColorBrush? DiagramBrush(string? css)
    {
        // JS normalizes XML #AARRGGBB to CSS #RRGGBBAA, including transparent solid fills.
        if (css is not { Length: 9 } || css[0] != '#' ||
            !uint.TryParse(css.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgba))
        {
            return null;
        }
        return new SolidColorBrush(Windows.UI.Color.FromArgb((byte)rgba, (byte)(rgba >> 24),
            (byte)(rgba >> 16), (byte)(rgba >> 8)));
    }

    private static Canvas DiagramCells(DiagramTable table, double width, double height, bool original)
    {
        var canvas = new Canvas { Width = width, Height = height };
        var font = table.Font;
        var line = font.Size * 1.12;
        foreach (var part in table.Parts)
        {
            var text = new TextBlock
            {
                FontSize = font.Size,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                LineHeight = line,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                MaxLines = Math.Max(1, (int)(part.H / line)),
                TextAlignment = part.Align switch { 1 => TextAlignment.Center, 2 => TextAlignment.Right, _ => TextAlignment.Left },
                VerticalAlignment = part.Vertical switch { 1 => VerticalAlignment.Center, 2 => VerticalAlignment.Bottom, _ => VerticalAlignment.Top },
                Foreground = (original ? DiagramBrush(part.Foreground) : null) ?? DiagramBrush("#F4F4F4FF")
            };
            if (font.Family.Length > 0)
            {
                text.FontFamily = new FontFamily(font.Family);
            }
            foreach (var run in part.Runs)
            {
                text.Inlines.Add(new Run
                {
                    Text = run.Text,
                    FontWeight = run.Bold || font.Bold ? FontWeights.Bold : FontWeights.Normal,
                    FontStyle = run.Italic || font.Italic ? FontStyle.Italic : FontStyle.Normal,
                    TextDecorations = (font.Underline || run.Underline ? TextDecorations.Underline : TextDecorations.None) |
                                      (font.Strikeout ? TextDecorations.Strikethrough : TextDecorations.None)
                });
            }
            var cell = new Border
            {
                Width = part.W,
                Height = part.H,
                Child = text,
                Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, part.W, part.H) },
                Background = original ? DiagramBrush(part.Background) : DiagramBrush(part.Y == 0 ? "#424951FF" : "#33363AFF")
            };
            Canvas.SetLeft(cell, part.X);
            Canvas.SetTop(cell, part.Y);
            canvas.Children.Add(cell);
        }
        return canvas;
    }

    private static Expander DiagramTableDetails(DiagramTable table)
    {
        var stack = Column();
        for (var i = 0; i < table.Parts.Length; i++)
        {
            var part = table.Parts[i];
            var name = i == 0 ? "Caption" : $"Cell {i}";
            stack.Children.Add(Label($"{name} · {part.W} × {part.H}", "ExploreMetadataStyle"));
            var full = string.Concat(part.Runs.Select(r => r.Text));
            if (full.Length > 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = full,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true
                });
            }
        }
        return new Expander
        {
            Header = $"{table.Rows} × {table.Columns} · XML",
            Content = stack,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
    }
}
