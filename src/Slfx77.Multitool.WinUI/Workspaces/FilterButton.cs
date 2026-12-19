// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Styles;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A full-width map filter: neutral while off, tinted in its category's color with a check mark while on.</summary>
public sealed partial class FilterButton : UserControl
{
    private const byte Tint = 60;
    private const byte HoverTint = 82;
    private readonly ToggleButton _button;
    private readonly TextBlock _label = new() { TextWrapping = TextWrapping.Wrap };

    /// <summary>Creates one filter row.</summary>
    /// <param name="label">The category's name, with its count when known.</param>
    /// <param name="color">The category's map color.</param>
    /// <param name="on">Whether the category starts visible.</param>
    public FilterButton(string label, Color color, bool on = true)
    {
        _button = CreateToggle(_label, color);
        _button.Checked += (_, _) => Toggled?.Invoke(this, EventArgs.Empty);
        _button.Unchecked += (_, _) => Toggled?.Invoke(this, EventArgs.Empty);
        _button.IsChecked = on;
        Label = label;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _button;
    }

    /// <summary>Creates the toggle every filter row is: neutral while off, tinted with a check mark at its end while on.</summary>
    /// <param name="label">The text that shows the name; the row keeps it as its first part.</param>
    /// <param name="color">The tint while on.</param>
    /// <returns>The toggle, off.</returns>
    internal static ToggleButton CreateToggle(TextBlock label, Color color)
    {
        var check = new FontIcon { Glyph = "\uE73E", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(check, 1);
        row.Children.Add(label);
        row.Children.Add(check);
        var button = new ToggleButton
        {
            Content = row,
            MinHeight = WorkspaceMetrics.ControlHeight,
            Padding = new Thickness(11, 5, 11, 5),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        var border = new SolidColorBrush(color);
        foreach (var (state, alpha) in new[] { ("Checked", Tint), ("CheckedPointerOver", HoverTint), ("CheckedPressed", Tint) })
        {
            button.Resources["ToggleButtonBackground" + state] =
                new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
            button.Resources["ToggleButtonBorderBrush" + state] = border;
            button.Resources["ToggleButtonForeground" + state] = ThemeBrush.Create(button, "TextFillColorPrimaryBrush");
        }
        void Mark() => check.Visibility = button.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        button.Checked += (_, _) => Mark();
        button.Unchecked += (_, _) => Mark();
        return button;
    }

    /// <summary>The visible and accessible name.</summary>
    public string Label
    {
        get => _label.Text;
        set
        {
            _label.Text = value;
            AutomationProperties.SetName(_button, value);
        }
    }

    /// <summary>Whether the category is visible on the map.</summary>
    public bool IsOn
    {
        get => _button.IsChecked == true;
        set => _button.IsChecked = value;
    }

    /// <summary>Raised after the filter changed, by the user or the application.</summary>
    public event EventHandler? Toggled;
}
