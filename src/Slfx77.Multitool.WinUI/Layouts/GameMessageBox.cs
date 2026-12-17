// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>A game's message box: its title, its text and its buttons between two lines in the game's color.</summary>
public sealed partial class GameMessageBox : UserControl
{
    private readonly StackPanel _buttons = new() { Spacing = 10 };
    private readonly GameTextLines _text;

    /// <summary>Creates a message box without buttons.</summary>
    /// <param name="colors">The game's colors.</param>
    /// <param name="title">Its title, or null.</param>
    /// <param name="text">Its text.</param>
    public GameMessageBox(GameTextColors colors, string? title, string text)
    {
        ArgumentNullException.ThrowIfNull(colors);
        _text = new GameTextLines(colors);
        var body = new StackPanel { Spacing = 10 };
        if (!string.IsNullOrEmpty(title))
        {
            var name = _text.Text(title.ToUpperInvariant());
            (name.FontWeight, name.CharacterSpacing) = (FontWeights.Bold, 40);
            body.Children.Add(new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = GameTextLines.Brush(Color.FromArgb(102, colors.Ink.R, colors.Ink.G, colors.Ink.B)),
                Padding = new Thickness(0, 0, 0, 6),
                Child = name
            });
        }
        body.Children.Add(_text.Text(text));
        body.Children.Add(_buttons);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new Border
        {
            Background = GameTextLines.Brush(Color.FromArgb(184, 0, 0, 0)),
            BorderBrush = GameTextLines.Brush(colors.Ink),
            BorderThickness = new Thickness(0, 2, 0, 2),
            Child = new ScrollViewer { Content = body, Padding = new Thickness(20, 16, 20, 16) }
        };
    }

    /// <summary>Adds a button.</summary>
    /// <param name="text">What the game writes on it.</param>
    /// <param name="press">What pressing it does, or null.</param>
    /// <param name="isConditional">Whether the game shows it only under conditions.</param>
    /// <param name="hint">Hover text, such as the number of conditions, or null.</param>
    public void AddButton(string text, Action? press = null, bool isConditional = false, string? hint = null) =>
        _buttons.Children.Add(_text.Choice(text, press, isConditional, hint));
}
