// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Styles;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One of the colors a <see cref="ColorField" /> offers.</summary>
/// <param name="Name">The localized name, such as "Color 17".</param>
/// <param name="Color">The color.</param>
/// <param name="Hint">A longer description, shown on hover, or null for the name.</param>
public sealed record ColorChoice(string Name, Color Color, string? Hint = null);

/// <summary>A field for one of a game's own colors: the chosen one in a row of a panel, and all of them below it when the row is open.</summary>
public sealed partial class ColorField : UserControl
{
    private const int SwatchesInRow = 12;
    private readonly IReadOnlyList<ColorChoice> _colors;
    private readonly Border _chosen = new() { Width = 20, Height = 20, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1) };
    private readonly TextBlock _name;
    private readonly Grid _grid = new() { ColumnSpacing = 1, RowSpacing = 1, Padding = new Thickness(6), Visibility = Visibility.Collapsed };
    private readonly FontIcon _arrow = new() { FontSize = 12, Glyph = "\uE70D" };
    private readonly List<Border> _frames = [];
    private readonly string _label;
    private readonly Button _head;

    /// <summary>Creates the field, folded.</summary>
    /// <param name="label">The localized label.</param>
    /// <param name="colors">The game's colors in its own order.</param>
    /// <param name="selected">The chosen color's index.</param>
    public ColorField(string label, IReadOnlyList<ColorChoice> colors, int selected = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentOutOfRangeException.ThrowIfZero(colors.Count);
        (_label, _colors) = (label, colors);
        var resources = Application.Current.Resources;
        var title = new TextBlock
        {
            Text = label,
            Style = (Style)resources["BodyTextBlockStyle"],
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        _name = new TextBlock { Style = (Style)resources["ExploreMetadataStyle"], VerticalAlignment = VerticalAlignment.Center };
        _chosen.Paint(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
        var line = new Grid { ColumnSpacing = 8 };
        foreach (var width in (GridLength[])[new(20), new(84), new(1, GridUnitType.Star), GridLength.Auto])
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        foreach (var part in (FrameworkElement[])[_chosen, title, _name, _arrow])
        {
            Grid.SetColumn(part, line.Children.Count);
            line.Children.Add(part);
        }
        _head = new Button
        {
            Content = line,
            Style = (Style)resources["WorkspaceSectionButtonStyle"],
            Height = WorkspaceMetrics.ControlHeight - 2,
            Padding = new Thickness(6, 0, 10, 0),
            Margin = new Thickness(0)
        };
        _head.Click += (_, _) => IsOpen = !IsOpen;
        AddSwatches();
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new Border
        {
            Child = new StackPanel { Children = { _head, _grid } },
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4)
        }.Paint(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush").Paint(Border.BackgroundProperty, "ControlFillColorDefaultBrush");
        Show(Math.Clamp(selected, 0, colors.Count - 1));
    }

    /// <summary>The chosen color's index. Setting it raises no event.</summary>
    public int SelectedIndex { get; private set; }

    /// <summary>Raised when the person chose another color.</summary>
    public event EventHandler<int>? SelectionChanged;

    /// <summary>Whether all colors are shown below the row.</summary>
    public bool IsOpen
    {
        get => _grid.Visibility == Visibility.Visible;
        set
        {
            _grid.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _arrow.Glyph = value ? "\uE70E" : "\uE70D";
        }
    }

    /// <summary>Shows a saved choice.</summary>
    /// <param name="index">The color's index.</param>
    public void Show(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _colors.Count);
        _frames[SelectedIndex].BorderBrush = null;
        SelectedIndex = index;
        _frames[index].Paint(Border.BorderBrushProperty, "ExploreAccentBrush");
        _chosen.Background = new SolidColorBrush(_colors[index].Color);
        _name.Text = _colors[index].Name;
        AutomationProperties.SetName(_head, $"{_label}, {_colors[index].Name}");
    }

    private void AddSwatches()
    {
        for (int i = 0; i < SwatchesInRow; i++)
        {
            _grid.ColumnDefinitions.Add(new ColumnDefinition());
        }
        for (int i = 0; i < _colors.Count; i++)
        {
            int index = i;
            var color = _colors[i];
            var button = new Button
            {
                Height = 18,
                MinWidth = 0,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Content = new Border { Background = new SolidColorBrush(color.Color), CornerRadius = new CornerRadius(2) }
            };
            AutomationProperties.SetName(button, color.Name);
            ToolTipService.SetToolTip(button, color.Hint ?? color.Name);
            button.Click += (_, _) =>
            {
                if (index == SelectedIndex)
                {
                    return;
                }
                Show(index);
                SelectionChanged?.Invoke(this, index);
            };
            var frame = new Border { Child = button, Padding = new Thickness(1), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
            if (i % SwatchesInRow == 0)
            {
                _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            Grid.SetColumn(frame, i % SwatchesInRow);
            Grid.SetRow(frame, i / SwatchesInRow);
            _frames.Add(frame);
            _grid.Children.Add(frame);
        }
        AutomationProperties.SetName(_grid, _label);
        AutomationProperties.SetAccessibilityView(_grid, AccessibilityView.Control);
    }
}
