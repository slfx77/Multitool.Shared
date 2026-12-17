using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.Foundation;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Aligns an inspector label with a selectable value, link or application-supplied control.</summary>
public sealed partial class ExplorePropertyRow : UserControl
{
    private const double ColumnGap = 8;
    private const double MinimumColumnWidth = 60;
    private const double SwatchSize = 12;
    private const double SwatchGap = 7;
    private readonly TextBlock _label = new();
    private readonly ColumnDefinition _labelColumn = new();
    private readonly Grid _grid = new();
    private readonly Style _rowStyle;
    private readonly FrameworkElement _value;

    /// <summary>Creates a row using the same label and value proportions across inspectors.</summary>
    public ExplorePropertyRow(string label, FrameworkElement value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
        _rowStyle = (Style)Application.Current.Resources["ExplorePropertyStyle"];
        _label.Style = (Style)Application.Current.Resources["ExplorePropertyLabelStyle"];
        _label.IsTextSelectionEnabled = true;
        _grid.ColumnDefinitions.Add(_labelColumn);
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        _grid.RowDefinitions.Add(new RowDefinition());
        _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(value, 1);
        _grid.Children.Add(_label);
        _grid.Children.Add(value);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _grid;
        Label = label;
    }

    /// <summary>The label's width against the value's 1.3; a panel of short labels can lower it to leave its values more room.</summary>
    public double LabelShare { get; init; } = .9;

    /// <summary>A fixed label column for a wide page, so the rows of all its sections line up; null shares the width instead.</summary>
    public double? LabelWidth { get; init; }

    /// <summary>A color shown before the label, as in a map's key, or null for text alone.</summary>
    public Color? Swatch
    {
        get;
        init
        {
            field = value;
            if (value is not { } color)
            {
                return;
            }
            _label.Margin = new Thickness(SwatchSize + SwatchGap, 0, 0, 0);
            _grid.Children.Add(new Border
            {
                Width = SwatchSize,
                Height = SwatchSize,
                Background = new SolidColorBrush(color),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            }.Paint(Border.BorderBrushProperty, "TextFillColorSecondaryBrush"));
        }
    }

    /// <summary>Keeps the label at a text as the display language changes.</summary>
    internal ExplorePropertyRow Follow(LocalizationController localization, Func<IStringCatalog, string> label)
    {
        Label = label(localization.Language.Catalog);
        localization.Bind(_label, TextBlock.TextProperty, label);
        return this;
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
            _grid.Style = named ? _rowStyle : null;
            InvalidateMeasure();
        }
    }

    /// <summary>Gives the localized label room to fit before laying out the existing value.</summary>
    /// <param name="availableSize">The parent allocation for the property row.</param>
    /// <returns>The native grid's desired size after the columns or stacked rows are selected.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        bool named = _label.Visibility == Visibility.Visible;
        double labelMinimum = 0;
        bool stacked = false;
        if (named)
        {
            _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            labelMinimum = Math.Max(MinimumColumnWidth, Math.Ceiling(_label.DesiredSize.Width));
            double valueMinimum = Math.Max(MinimumColumnWidth, _value.MinWidth);
            if (!double.IsNaN(_value.Width))
            {
                valueMinimum = Math.Max(valueMinimum, _value.Width);
            }

            double horizontalInsets = _grid.Padding.Left + _grid.Padding.Right +
                                      _grid.BorderThickness.Left + _grid.BorderThickness.Right;
            stacked = labelMinimum + ColumnGap + valueMinimum > availableSize.Width - horizontalInsets;
        }

        bool sideBySide = named && !stacked;
        _labelColumn.Width = sideBySide ? LabelWidth is { } width ? new GridLength(width) : new GridLength(LabelShare, GridUnitType.Star) : new GridLength(0);
        _labelColumn.MinWidth = sideBySide ? labelMinimum : 0;
        _grid.ColumnSpacing = sideBySide ? ColumnGap : 0;
        _grid.RowSpacing = stacked ? 4 : 0;
        Grid.SetColumn(_label, stacked ? 1 : 0);
        Grid.SetRow(_value, stacked ? 1 : 0);
        return base.MeasureOverride(availableSize);
    }

    /// <summary>Creates an inspector row for plain text, preserving keyboard selection and wrapping.</summary>
    public static ExplorePropertyRow Text(string label, string value) => new(label,
        new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
}
