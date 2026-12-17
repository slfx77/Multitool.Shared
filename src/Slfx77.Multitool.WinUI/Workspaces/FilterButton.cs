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
        var check = new FontIcon { Glyph = "\uE73E", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(check, 1);
        row.Children.Add(_label);
        row.Children.Add(check);
        _button = new ToggleButton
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
            _button.Resources["ToggleButtonBackground" + state] =
                new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
            _button.Resources["ToggleButtonBorderBrush" + state] = border;
            _button.Resources["ToggleButtonForeground" + state] = ThemeBrush.Create(_button, "TextFillColorPrimaryBrush");
        }
        void Mark() => check.Visibility = _button.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        _button.Checked += (_, _) => { Mark(); Toggled?.Invoke(this, EventArgs.Empty); };
        _button.Unchecked += (_, _) => { Mark(); Toggled?.Invoke(this, EventArgs.Empty); };
        _button.IsChecked = on;
        Mark();
        Label = label;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _button;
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
