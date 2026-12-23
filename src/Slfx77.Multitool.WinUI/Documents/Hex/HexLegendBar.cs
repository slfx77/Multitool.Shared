// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Styles;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The bar above the bytes: the region colors legend, one swatch and label per <see cref="HexLegendEntry" />, and
///     the search toggle at its right.
/// </summary>
/// <remarks>
///     <para>
///         Ported from BMT Raw View's legend bar (HexViewerControl.xaml, and BuildLegend and PaintLegend of its code):
///         a surface card with 8 by 4 px of padding, the swatches and labels wrapping in <see cref="HexLegendPanel" />,
///         each swatch 12 px square with 2 px corners beside a 10 pt label, and a borderless toggle with the search
///         glyph (E721). The entries come from the host's <see cref="HexRegionSet.Legend" /> instead of BMT's fixed
///         file type list, so a source without regions shows only the toggle. A swatch takes the palette's mark color
///         for its entry (<see cref="HexViewPalette.RegionMark" />), with the palette's edge where its fill alone would
///         not stand out from the surface (<see cref="HexViewPalette.SwatchNeedsEdge" />, the gap). Hovering an entry
///         shows its label as a tooltip.
///     </para>
///     <para>
///         While the search bar is open the toggle takes the palette's translucent open fill, none under High Contrast,
///         as BMT drew it. The toggle only reports clicks; Ctrl+F reaches the view through its key table and the view's
///         own window-wide accelerator, so the toggle carries none. Every member may be called before
///         <see cref="Initialize" />; names apply and colors are drawn from then on. Use on the window's UI thread.
///     </para>
/// </remarks>
internal sealed class HexLegendBar : UserControl
{
    /// <summary>The search glyph of the toggle (Segoe Fluent Icons Search).</summary>
    private const string SearchGlyph = "\uE721";

    /// <summary>A swatch's width and height (BMT BuildLegend).</summary>
    private const double SwatchSize = 12;
    private const double DocumentSwatchSize = 10;

    private readonly Style _labelStyle;
    private readonly HexLegendPanel _panel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly List<(HexLegendEntry Entry, Border Swatch)> _swatches = [];

    private readonly Button _toggle = new()
    {
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Center
    };

    private HexLegendEntry[] _legend = [];
    private bool _searchOpen;
    private bool _showNames;
    private HexViewTheme? _theme;
    private LocalizationController? _localization;
    private string _automationPrefix = string.Empty;

    /// <summary>
    ///     Builds an empty legend and the toggle; they are named and colored by <see cref="Initialize" />.
    /// </summary>
    public HexLegendBar()
    {
        var resources = Application.Current.Resources;
        _labelStyle = (Style)resources[HexViewThemeRules.LegendTextStyleKey];
        _toggle.Style = (Style)resources[HexViewThemeRules.ToggleButtonStyleKey];
        _toggle.Content = new FontIcon
        {
            Style = (Style)resources[HexViewThemeRules.ToggleIconStyleKey],
            Glyph = SearchGlyph
        };
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_toggle, 1);
        layout.Children.Add(_panel);
        layout.Children.Add(_toggle);
        Content = new Border
        {
            Style = (Style)resources[HexViewThemeRules.SurfaceBorderStyleKey],
            Padding = new Thickness(8, 4, 8, 4),
            Child = layout
        };
        IsTabStop = false;
        _toggle.Click += (_, _) => SearchToggleRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Put zoom, display options and search beside the legend or on a separate row in narrow documents.</summary>
    internal void ShowDocumentCommands(FrameworkElement zoom, FrameworkElement viewOptions, Button cancel)
    {
        _showNames = true;
        var bar = (Border)Content;
        bar.Paint(Border.BackgroundProperty, "ExploreBarBrush").Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        bar.BorderThickness = new Thickness(0, 0, 0, 1);
        bar.Padding = new Thickness(12, 4, 12, 4);
        _panel.HorizontalSpacing = _panel.VerticalSpacing = 2;
        _toggle.ClearValue(StyleProperty);
        _toggle.FontSize = 12;
        _toggle.Padding = new Thickness(7, 2, 7, 3);
        _toggle.MinWidth = 0;
        _toggle.MinHeight = 26;
        var grid = (Grid)bar.Child;
        grid.RowSpacing = 6;
        grid.Children.Remove(_toggle);
        var commands = new ResponsiveCommandPanel
        {
            Gap = 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { zoom, viewOptions, cancel, _toggle }
        };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(commands);

        void Fit(double width)
        {
            bool stack = width < 600;
            // On a row of their own the commands start at the row's edge, as the rows above them do.
            commands.HorizontalAlignment = stack ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            Grid.SetColumnSpan(_panel, stack ? 2 : 1);
            Grid.SetRow(commands, stack ? 1 : 0);
            Grid.SetColumn(commands, stack ? 0 : 1);
            Grid.SetColumnSpan(commands, stack ? 2 : 1);
        }
        Fit(0);
        grid.SizeChanged += (_, e) => Fit(e.NewSize.Width);
    }

    /// <summary>Raised when the user clicks the search toggle; the view opens or closes the search bar.</summary>
    public event EventHandler? SearchToggleRequested;

    /// <summary>Raised by a legend entry of the full document, to go to its next region.</summary>
    public event EventHandler<HexLegendEntry>? EntryChosen;

    /// <summary>
    ///     Whether the toggle shows the search bar as open; setting it repaints the toggle and raises nothing.
    /// </summary>
    public bool IsSearchOpen
    {
        get => _searchOpen;
        set
        {
            _searchOpen = value;
            NameToggle();
            PaintToggle();
        }
    }

    /// <summary>Names the legend and the toggle under the host's prefix and takes the view's theme, once.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The host's automation prefix.</param>
    /// <param name="theme">The view's theme, borrowed; it gives the swatch and open fill brushes.</param>
    /// <exception cref="ArgumentNullException">The localization owner or the theme is null.</exception>
    /// <exception cref="ArgumentException">The prefix is blank.</exception>
    /// <exception cref="InvalidOperationException">The legend bar was already initialized.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix, HexViewTheme theme)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        ArgumentNullException.ThrowIfNull(theme);
        if (_theme is not null)
        {
            throw new InvalidOperationException("The legend bar is already initialized.");
        }

        _theme = theme;
        HexViewStrings.Identify(localization, _panel, automationPrefix, "Legend", "HexView.Legend", false);
        HexViewStrings.Identify(localization, _toggle, automationPrefix, "SearchToggle", "HexView.Search");
        _localization = localization;
        _automationPrefix = automationPrefix;
        NameToggle();
        ApplyTheme();
    }

    /// <summary>Shows a source's legend; the same entries again change nothing.</summary>
    /// <param name="legend">The entries in display order; empty for none. The bar copies the list.</param>
    /// <exception cref="ArgumentNullException">The legend is null.</exception>
    /// <exception cref="ArgumentException">An entry or its label is null.</exception>
    public void SetLegend(IReadOnlyList<HexLegendEntry> legend)
    {
        ArgumentNullException.ThrowIfNull(legend);
        var entries = new HexLegendEntry[legend.Count];
        for (var index = 0; index < entries.Length; index++)
        {
            if (legend[index] is not { Label: not null } entry)
            {
                throw new ArgumentException("Every legend entry must be present and have a label.", nameof(legend));
            }

            entries[index] = entry;
        }

        if (entries.SequenceEqual(_legend))
        {
            return;
        }

        _legend = entries;
        _panel.Children.Clear();
        _swatches.Clear();
        foreach (var entry in entries)
        {
            _panel.Children.Add(_showNames ? CreateCommand(entry, _automationPrefix) : CreateItem(entry));
        }

        PaintSwatches();
    }

    /// <summary>Draws the swatches and the toggle's open fill again in the theme's new palette.</summary>
    public void ApplyTheme()
    {
        PaintSwatches();
        PaintToggle();
    }

    /// <summary>Builds one legend item: its swatch, its label and the label as a tooltip.</summary>
    /// <param name="entry">The entry the item shows.</param>
    /// <returns>The item, ready for the panel.</returns>
    private StackPanel CreateItem(HexLegendEntry entry)
    {
        var swatch = new Border
        {
            Width = SwatchSize,
            Height = SwatchSize,
            CornerRadius = new CornerRadius(2),
            VerticalAlignment = VerticalAlignment.Center
        };
        _swatches.Add((entry, swatch));
        var item = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };
        item.Children.Add(swatch);
        item.Children.Add(new TextBlock { Style = _labelStyle, Text = entry.Label });
        ToolTipService.SetToolTip(item, entry.Label);
        return item;
    }

    /// <summary>Colors every swatch from the palette: its mark color, and its edge where it needs one.</summary>
    private Button CreateCommand(HexLegendEntry entry, string automationPrefix)
    {
        var swatch = new Border
        {
            Width = DocumentSwatchSize,
            Height = DocumentSwatchSize,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center
        }.Paint(Border.BorderBrushProperty, "ButtonBorderBrushPointerOver");
        _swatches.Add((entry, swatch));
        var command = new Button
        {
            Style = (Style)Application.Current.Resources[HexViewThemeRules.ToggleButtonStyleKey],
            FontSize = 12,
            MinHeight = 23,
            Padding = new Thickness(5, 2, 5, 3),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { swatch, new TextBlock { Text = entry.Label } } }
        };
        command.Click += (_, _) => EntryChosen?.Invoke(this, entry);
        AutomationProperties.SetName(command, entry.Label);
        AutomationProperties.SetAutomationId(command, HexViewStrings.AutomationId(automationPrefix, "Region." + entry.Label));
        if (_localization is { } localization)
        {
            HexViewStrings.Bind(localization, command, ToolTipService.ToolTipProperty, "HexView.GoToKind", entry.Label);
        }

        return command;
    }

    private void NameToggle()
    {
        if (_showNames && _localization is { } localization)
        {
            HexViewStrings.Bind(localization, _toggle, ContentControl.ContentProperty, _searchOpen ? "HexView.CloseSearch" : "HexView.Search");
        }
    }

    private void PaintSwatches()
    {
        if (_theme is not { } theme)
        {
            return;
        }

        var palette = theme.Palette;
        var edge = theme.Brush(palette.SwatchEdge);
        foreach (var (entry, swatch) in _swatches)
        {
            swatch.Background = theme.Brush(palette.RegionMark(entry.BaseColor, entry.Kind));
            if (_showNames)
            {
                continue;
            }

            swatch.BorderBrush = edge;
            swatch.BorderThickness = new Thickness(palette.SwatchNeedsEdge(entry.BaseColor, entry.Kind) ? 1 : 0);
        }
    }

    /// <summary>
    ///     Gives the toggle the palette's open fill while the search bar is open, else its style's clear fill.
    /// </summary>
    private void PaintToggle()
    {
        if (_searchOpen && !_showNames && _theme is { } theme && theme.Palette.Colors.SearchOpenFill is { } fill)
        {
            _toggle.Background = theme.Brush(fill);
        }
        else
        {
            _toggle.ClearValue(Control.BackgroundProperty);
        }
    }
}
