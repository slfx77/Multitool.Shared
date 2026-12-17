// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>Draws a game's lines and choices in its colors and in one monospaced font.</summary>
internal sealed class GameTextLines(GameTextColors colors)
{
    internal const double Size = 15;
    private const double LineShare = 1.5;
    private static readonly SolidColorBrush Clear = new(Color.FromArgb(0, 0, 0, 0));
    private readonly SolidColorBrush _ink = new(colors.Ink);

    internal static SolidColorBrush Brush(Color color) => new(color);

    internal TextBlock Text(string text)
    {
        var line = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontFamily = new FontFamily("Consolas"), Foreground = _ink };
        Fit(line, Size);
        return line;
    }

    /// <summary>A line of the game that can be chosen.</summary>
    /// <param name="text">What the game writes.</param>
    /// <param name="open">What choosing it does, or null for a choice that leads nowhere.</param>
    /// <param name="isConditional">Whether the game shows it only under conditions.</param>
    /// <param name="hint">Hover text, such as the number of conditions, or null.</param>
    internal Button Choice(string text, Action? open, bool isConditional, string? hint)
    {
        var label = new TextBlock { Text = "> " + text, TextWrapping = TextWrapping.Wrap };
        Fit(label, Size);
        var button = new Button
        {
            Content = label,
            FontFamily = new FontFamily("Consolas"),
            Padding = new Thickness(9, 5, 9, 5),
            MinHeight = 0,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = Clear,
            BorderBrush = Clear,
            Foreground = isConditional ? Brush(colors.Conditional) : _ink
        };
        foreach (string state in new[] { "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = Brush(colors.Pointed);
            button.Resources["ButtonForeground" + state] = Brush(colors.PointedInk);
            button.Resources["ButtonBorderBrush" + state] = Clear;
        }
        AutomationProperties.SetName(button, text);
        if (hint is not null)
        {
            ToolTipService.SetToolTip(button, hint);
            AutomationProperties.SetHelpText(button, hint);
        }
        if (open is not null)
        {
            button.Click += (_, _) => open();
        }
        return button;
    }

    internal static void Fit(TextBlock line, double size) => (line.FontSize, line.LineHeight) = (size, size * LineShare);
}
