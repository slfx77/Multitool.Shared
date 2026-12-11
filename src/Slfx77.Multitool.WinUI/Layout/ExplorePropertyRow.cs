using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Aligns an inspector label with a selectable value, link or application-supplied control.</summary>
public sealed partial class ExplorePropertyRow : UserControl
{
    private readonly TextBlock _label = new();
    private readonly ColumnDefinition _labelColumn = new();
    private readonly Grid _grid = new();
    private readonly Style _rowStyle;

    /// <summary>Creates a row using the same label and value proportions across inspectors.</summary>
    public ExplorePropertyRow(string label, FrameworkElement value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _rowStyle = (Style)Application.Current.Resources["ExplorePropertyStyle"];
        _label.Style = (Style)Application.Current.Resources["ExplorePropertyLabelStyle"];
        _label.IsTextSelectionEnabled = true;
        _grid.ColumnDefinitions.Add(_labelColumn);
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        Grid.SetColumn(value, 1);
        _grid.Children.Add(_label);
        _grid.Children.Add(value);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _grid;
        Label = label;
    }

    /// <summary>Sets a localized label. An empty label allows a heading or note to span the full width.</summary>
    public string Label
    {
        get => _label.Text;
        set
        {
            bool named = !string.IsNullOrEmpty(value);
            _label.Text = value;
            _label.Visibility = named ? Visibility.Visible : Visibility.Collapsed;
            _labelColumn.Width = named ? new GridLength(.9, GridUnitType.Star) : new GridLength(0);
            _labelColumn.MinWidth = named ? 60 : 0;
            _grid.ColumnSpacing = named ? 8 : 0;
            _grid.Style = named ? _rowStyle : null;
        }
    }

    /// <summary>Creates an inspector row for plain text, preserving keyboard selection and wrapping.</summary>
    public static ExplorePropertyRow Text(string label, string value) => new(label,
        new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
}
