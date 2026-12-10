// SPDX-License-Identifier: 0BSD

using Windows.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>A map's legend: one toggle per category that shows or hides its markers, with a collapsible header.</summary>
/// <remarks>
///     The look is the World tab's legend overlay (Bethesda Multitool <c>WorldMapLegendBuilder</c> and the
///     <c>LegendOverlay</c> of <c>WorldMapControl.xaml</c>): a dark rounded panel, a chevron header, rows with a
///     10-DIP swatch (round for categories with an icon key) in the category color, greyed while hidden, and no counts.
///     Unlike the World tab's plain borders, the rows are toggle buttons, reachable by keyboard and UI Automation, each
///     named after its category. A row changes the bound map's category visibility, which applies to drawing, hit
///     testing and hover alike; the rows follow the map's <see cref="MapPreviewControl.VisibilityChanged" />, so other
///     controls bound to the same map stay in sync. Use on the UI thread; dispose to detach from the map.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class MapLegendPanel : UserControl, IDisposable
{
    /// <summary>The lightweight-styling state suffixes a themed brush is set for.</summary>
    private static readonly string[] StateSuffixes = ["", "PointerOver", "Pressed"];

    private static readonly Color DimText = Color.FromArgb(128, 255, 255, 255);
    private static readonly Color HiddenBorder = Color.FromArgb(255, 100, 100, 100);
    private static readonly Color HiddenFill = Color.FromArgb(40, 128, 128, 128);
    private static readonly Color HoverFill = Color.FromArgb(40, 255, 255, 255);
    private static readonly Color PanelBackground = Color.FromArgb(0xE6, 0x19, 0x19, 0x20);
    private static readonly Color Transparent = Color.FromArgb(0, 0, 0, 0);
    private static readonly Color White = Color.FromArgb(255, 255, 255, 255);
    private readonly FontIcon _chevron = new() { Glyph = "\uE70D", FontSize = 10 };
    private readonly StackPanel _rows = new() { Spacing = 3, Margin = new Thickness(0, 4, 0, 0) };
    private readonly ScrollViewer _scroller;
    private readonly TextBlock _title = new() { FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _toggle = new();
    private bool _disposed;
    private bool _expanded = true;
    private LocalizationController? _localization;
    private MapPreviewControl? _map;
    private IStringCatalog _strings = SharedStrings.Create();
    private bool _updating;

    /// <summary>Creates an unbound, collapsed legend; <see cref="Bind" /> shows the rows of a map's legend.</summary>
    public MapLegendPanel()
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        header.Children.Add(_chevron);
        header.Children.Add(_title);
        _toggle.Content = header;
        _toggle.HorizontalAlignment = HorizontalAlignment.Left;
        _toggle.Padding = new Thickness(4, 2, 4, 2);
        _toggle.MinHeight = 0;
        _toggle.MinWidth = 0;
        _toggle.BorderThickness = new Thickness(0);
        UseBrushes(_toggle, "Button", (Transparent, HoverFill), White);
        _scroller = new ScrollViewer
        {
            Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_scroller, 1);
        layout.Children.Add(_toggle);
        layout.Children.Add(_scroller);
        Content = new Border
        {
            Background = new SolidColorBrush(PanelBackground), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 4, 6, 4), Child = layout
        };
        Visibility = Visibility.Collapsed;
        _toggle.Click += ToggleClicked;
        Loaded += OnLoaded;
        AutomationProperties.SetAutomationId(this, "Map.Legend");
        AutomationProperties.SetAutomationId(_toggle, "Map.Legend.Toggle");
        RefreshText();
    }

    /// <summary>Gets or sets whether the category rows are shown; true by default, as in the World tab.</summary>
    public bool IsExpanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value)
            {
                return;
            }

            _expanded = value;
            _scroller.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _chevron.Glyph = value ? "\uE70D" : "\uE70E";
            RefreshText();
        }
    }

    /// <summary>Detaches from the bound map and the window's localization.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Unbind();
        _disposed = true;
        _toggle.Click -= ToggleClicked;
        Loaded -= OnLoaded;
        if (_localization is not null)
        {
            _localization.Language.Changed -= LanguageChanged;
        }

        _localization = null;
    }

    /// <summary>Shows the legend of a map and keeps the rows in step with its category visibility.</summary>
    /// <param name="map">The map whose document legend and category visibility the rows present.</param>
    /// <exception cref="ArgumentNullException">The map is null.</exception>
    /// <exception cref="ObjectDisposedException">The legend was disposed.</exception>
    public void Bind(MapPreviewControl map)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(map);
        if (ReferenceEquals(map, _map))
        {
            return;
        }

        Unbind();
        _map = map;
        map.DocumentChanged += MapDocumentChanged;
        map.VisibilityChanged += MapVisibilityChanged;
        Rebuild();
    }

    /// <summary>Detaches from the bound map and removes the rows.</summary>
    public void Unbind()
    {
        if (_map is not { } map)
        {
            return;
        }

        map.DocumentChanged -= MapDocumentChanged;
        map.VisibilityChanged -= MapVisibilityChanged;
        _map = null;
        Rebuild();
    }

    /// <summary>Adopts the window's language owner once mounted.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed || Localization.Localization.GetContext(this) is not { } owner ||
            ReferenceEquals(owner, _localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= LanguageChanged;
        }

        _localization = owner;
        owner.Language.Changed += LanguageChanged;
        RefreshText();
    }

    /// <summary>Rebuilds the rows for a new document.</summary>
    private void MapDocumentChanged(object? sender, EventArgs args)
    {
        Rebuild();
    }

    /// <summary>Mirrors category visibility changed by any control bound to the map.</summary>
    private void MapVisibilityChanged(object? sender, EventArgs args)
    {
        Sync();
    }

    /// <summary>Collapses or expands the rows.</summary>
    private void ToggleClicked(object sender, RoutedEventArgs args)
    {
        IsExpanded = !IsExpanded;
    }

    /// <summary>Creates one toggle per legend category, or collapses the legend when the map has none.</summary>
    private void Rebuild()
    {
        foreach (var row in _rows.Children.OfType<ToggleButton>())
        {
            row.Checked -= RowToggled;
            row.Unchecked -= RowToggled;
        }

        _rows.Children.Clear();
        var categories = _map?.Document?.Legend.Categories ?? Array.Empty<MapCategory>();
        Visibility = categories.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var category in categories)
        {
            var swatch = new Border
            {
                Width = 10, Height = 10, CornerRadius = new CornerRadius(category.IconKey is null ? 2 : 5)
            };
            var label = new TextBlock
            {
                FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0)
            };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(swatch);
            content.Children.Add(label);
            var row = new ToggleButton
            {
                Content = content, Tag = category, FontSize = 10, MinHeight = 0, MinWidth = 0,
                Padding = new Thickness(6, 3, 8, 3), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            var color = MapMarkerRenderer.ToColor(category.Color);
            var fill = Color.FromArgb(60, color.R, color.G, color.B);
            UseBrushes(row, "ToggleButton", (HiddenFill, HiddenFill), DimText);
            UseBrushes(row, "ToggleButton", (fill, fill), White, "Checked");
            UseBorders(row, HiddenBorder, color);
            AutomationProperties.SetAutomationId(row, "Map.Legend.Category." + category.Id);
            row.Checked += RowToggled;
            row.Unchecked += RowToggled;
            _rows.Children.Add(row);
        }

        RefreshText();
        Sync();
    }

    /// <summary>Sets every row's state and swatch from the map without raising user gestures.</summary>
    private void Sync()
    {
        if (_map is not { } map)
        {
            return;
        }

        _updating = true;
        try
        {
            foreach (var row in _rows.Children.OfType<ToggleButton>())
            {
                var category = (MapCategory)row.Tag;
                var visible = map.VisibleCategories.Contains(category.Id);
                row.IsChecked = visible;
                var swatch = (Border)((StackPanel)row.Content).Children[0];
                swatch.Background =
                    new SolidColorBrush(visible ? MapMarkerRenderer.ToColor(category.Color) : HiddenBorder);
            }
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Applies a user's row toggle to the map, which then synchronizes every bound control.</summary>
    private void RowToggled(object sender, RoutedEventArgs args)
    {
        if (_updating || _map is not { } map || sender is not ToggleButton { Tag: MapCategory category } row ||
            map.Document is null)
        {
            return;
        }

        map.SetCategoryVisibility(category.Id, row.IsChecked == true);
    }

    /// <summary>Updates the shared catalog from the window's language.</summary>
    private void LanguageChanged(object? sender, EventArgs args)
    {
        RefreshText();
    }

    /// <summary>Refreshes the header, row labels and accessible names in the current display language.</summary>
    private void RefreshText()
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        var documentStrings = _localization?.Language.Catalog ?? _strings;
        _title.Text = _strings.GetString("Map.Legend");
        var toggleName = _strings.GetString(_expanded ? "Map.Legend.Collapse" : "Map.Legend.Expand");
        AutomationProperties.SetName(_toggle, toggleName);
        ToolTipService.SetToolTip(_toggle, toggleName);
        AutomationProperties.SetName(this, _title.Text);
        foreach (var row in _rows.Children.OfType<ToggleButton>())
        {
            var category = (MapCategory)row.Tag;
            var label = category.LabelResourceKey is { } key ? documentStrings.GetString(key) : category.Label;
            ((TextBlock)((StackPanel)row.Content).Children[1]).Text = label;
            var help = _strings.Format("Map.Legend.CategoryHelp", label);
            AutomationProperties.SetName(row, label);
            AutomationProperties.SetHelpText(row, help);
            ToolTipService.SetToolTip(row, help);
        }
    }

    /// <summary>Overrides a control's themed backgrounds and foregrounds through lightweight styling resources.</summary>
    /// <param name="control">The control.</param>
    /// <param name="prefix">The resource prefix of the control's template, such as "ToggleButton".</param>
    /// <param name="backgrounds">The resting and pointer-over backgrounds.</param>
    /// <param name="foreground">The text color.</param>
    /// <param name="state">An optional state infix, such as "Checked".</param>
    private static void UseBrushes(Control control, string prefix, (Color Resting, Color Over) backgrounds,
        Color foreground, string state = "")
    {
        control.Resources[prefix + "Background" + state] = new SolidColorBrush(backgrounds.Resting);
        control.Resources[prefix + "Background" + state + "PointerOver"] = new SolidColorBrush(backgrounds.Over);
        control.Resources[prefix + "Background" + state + "Pressed"] = new SolidColorBrush(backgrounds.Over);
        foreach (var suffix in StateSuffixes)
        {
            control.Resources[prefix + "Foreground" + state + suffix] = new SolidColorBrush(foreground);
        }
    }

    /// <summary>Sets a toggle's border to grey while unchecked and to the category color while checked.</summary>
    /// <param name="row">The toggle.</param>
    /// <param name="hidden">The unchecked border color.</param>
    /// <param name="visible">The checked border color.</param>
    private static void UseBorders(ToggleButton row, Color hidden, Color visible)
    {
        foreach (var suffix in StateSuffixes)
        {
            row.Resources["ToggleButtonBorderBrush" + suffix] = new SolidColorBrush(hidden);
            row.Resources["ToggleButtonBorderBrushChecked" + suffix] = new SolidColorBrush(visible);
        }
    }
}
