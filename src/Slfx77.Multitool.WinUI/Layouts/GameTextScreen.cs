// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>A game's text screen, such as a terminal or a note on the Pip-Boy: its lines and choices in the game's colors.</summary>
public sealed partial class GameTextScreen : UserControl
{
    // The width of one monospaced character, as a share of the font's size.
    private const double CharacterWidth = .5565;
    private const double TitleShare = .94;
    private readonly StackPanel _lines = new();
    private readonly Border _screen;
    private readonly GameTextLines _text;
    private readonly int _columns;
    private double _size = GameTextLines.Size;

    /// <summary>Creates an empty screen.</summary>
    /// <param name="colors">The game's colors.</param>
    /// <param name="columns">
    ///     The characters the game fits in a row. On a narrow pane the text gets smaller, to 11 px, before it wraps. Zero for a screen that wraps its text.
    /// </param>
    public GameTextScreen(GameTextColors colors, int columns = 0)
    {
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentOutOfRangeException.ThrowIfNegative(columns);
        (_text, _columns) = (new GameTextLines(colors), columns);
        _screen = new Border
        {
            Background = GameTextLines.Brush(colors.Background),
            BorderBrush = GameTextLines.Brush(colors.Edge),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            MinHeight = 320,
            Child = _lines
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Top;
        Content = _screen;
        SizeChanged += (_, args) => Fit(args.NewSize.Width);
    }

    /// <summary>Removes every line.</summary>
    public void Clear() => _lines.Children.Clear();

    /// <summary>Adds the centered lines at the top of the screen.</summary>
    public void AddTitle(string text)
    {
        var title = _text.Text(text);
        (title.TextAlignment, title.Margin, title.Tag) = (TextAlignment.Center, new Thickness(0, 0, 0, 18), _columns == 0 ? TitleShare : 1);
        Add(title, title);
    }

    /// <summary>Adds text.</summary>
    /// <param name="text">What the game writes.</param>
    /// <param name="below">The space under it.</param>
    public void AddText(string text, double below = 12)
    {
        var line = _text.Text(text);
        line.Margin = new Thickness(0, 0, 0, below);
        Add(line, line);
    }

    /// <summary>Adds a choice.</summary>
    /// <param name="text">What the game writes.</param>
    /// <param name="open">What choosing it does, or null.</param>
    /// <param name="isConditional">Whether the game shows it only under conditions.</param>
    /// <param name="hint">Hover text, such as the number of conditions, or null.</param>
    public void AddChoice(string text, Action? open = null, bool isConditional = false, string? hint = null)
    {
        var choice = _text.Choice(text, open, isConditional, hint);
        Add(choice, (TextBlock)choice.Content);
    }

    private void Add(FrameworkElement line, TextBlock text)
    {
        GameTextLines.Fit(text, SizeOf(text));
        _lines.Children.Add(line);
    }

    private double SizeOf(TextBlock text) => _size * (text.Tag as double? ?? 1);

    private void Fit(double width)
    {
        double inset = Math.Round(Math.Clamp(width * .052, 12, 32));
        _screen.Padding = new Thickness(inset);
        double size = _columns == 0 ? GameTextLines.Size : Math.Clamp((width - (2 * inset) - 2) / (_columns * CharacterWidth), 11, GameTextLines.Size);
        if (Math.Abs(size - _size) < .1)
        {
            return;
        }
        _size = size;
        foreach (var child in _lines.Children)
        {
            var text = child as TextBlock ?? (TextBlock)((Button)child).Content;
            GameTextLines.Fit(text, SizeOf(text));
        }
    }
}
