// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents.Pages;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The bar over a document's pages: previous, the page, next and its place, then the zoom between its two steps.</summary>
/// <remarks>The host draws the page. It reads <see cref="Page" /> and <see cref="Zoom" />, and reports the scale it used with <see cref="ShownScale" />.</remarks>
public sealed partial class PageBar : UserControl
{
    private const double MostPageWidth = 420;
    private readonly LocalizationController _localization;
    private readonly Grid _items = new()
    {
        ColumnSpacing = WorkspaceMetrics.Gap,
        Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap - 1)
    };
    private readonly Button _previous;
    private readonly Button _next;
    private readonly Button _smaller;
    private readonly Button _larger;
    private readonly ComboBox _page = new() { HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 96, IsEnabled = false };
    private readonly ComboBox _zoom = new() { MinWidth = 96 };
    private readonly TextBlock _place = PanelRow.Note(string.Empty);
    private readonly ContentPresenter _end = new() { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private IReadOnlyList<string>? _names;
    private bool _filling;

    /// <summary>Creates a bar without pages.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public PageBar(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _previous = Step("\uE76B", "Pages.Previous", automationPrefix, () => Page--);
        _next = Step("\uE76C", "Pages.Next", automationPrefix, () => Page++);
        _smaller = Step("\uE71F", "Pages.ZoomOut", automationPrefix, () => StepZoom(larger: false));
        _larger = Step("\uE8A3", "Pages.ZoomIn", automationPrefix, () => StepZoom(larger: true));
        Label(_page, "Pages.Page", automationPrefix);
        Label(_zoom, "Pages.Zoom", automationPrefix);
        (_place.MinWidth, _place.TextAlignment, _place.FontSize) = (44, TextAlignment.Center, 14);
        _place.ClearValue(TextBlock.ForegroundProperty);
        foreach (var choice in PageZoom.Choices)
        {
            var item = new ComboBoxItem();
            localization.BindChoice(item, choice.Scale is { } scale ? _ => scale.ToString("P0", localization.Language.Culture)
                : localization.Shared(choice.Whole ? "Pages.FitPage" : "Pages.FitWidth"));
            _zoom.Items.Add(item);
        }
        _zoom.SelectedIndex = 0;
        var last = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap, Children = { _larger, _end } };
        FrameworkElement[] cells = [_previous, _page, _next, _place, _smaller, _zoom, last];
        for (int column = 0; column < cells.Length; column++)
        {
            _items.ColumnDefinitions.Add(column == 1
                ? new ColumnDefinition { MaxWidth = MostPageWidth } : new ColumnDefinition { Width = GridLength.Auto });
            cells[column].VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(cells[column], column);
            _items.Children.Add(cells[column]);
        }
        var bar = new Grid { Style = (Style)Application.Current.Resources["WorkspaceBarStyle"], Children = { _items } };
        bar.Paint(Panel.BackgroundProperty, "ExplorePaneBrush");
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        IsTabStop = false;
        Content = bar;
        _page.SelectionChanged += (_, _) =>
        {
            if (_filling)
            {
                return;
            }
            Refresh();
            PageChanged?.Invoke(this, EventArgs.Empty);
        };
        _zoom.SelectionChanged += (_, _) => ZoomChanged?.Invoke(this, EventArgs.Empty);
        Loaded += (_, _) =>
        {
            localization.Language.Changed += LanguageChanged;
            FillNames();
        };
        Unloaded += (_, _) => localization.Language.Changed -= LanguageChanged;
        Refresh();
    }

    /// <summary>The number of pages.</summary>
    public int Count { get; private set; }

    /// <summary>The open page, counted from zero; a page outside the document is left alone.</summary>
    public int Page
    {
        get => Math.Max(0, _page.SelectedIndex);
        set
        {
            if (value >= 0 && value < Count)
            {
                _page.SelectedIndex = value;
            }
        }
    }

    /// <summary>The chosen zoom.</summary>
    public PageZoom Zoom
    {
        get => PageZoom.Choices[Math.Max(0, _zoom.SelectedIndex)];
        set
        {
            for (int i = 0; i < PageZoom.Choices.Count; i++)
            {
                if (PageZoom.Choices[i] == value)
                {
                    _zoom.SelectedIndex = i;
                }
            }
        }
    }

    /// <summary>The scale the host drew the page at, which the two zoom steps start from.</summary>
    public double ShownScale
    {
        get;
        set
        {
            field = value;
            Refresh();
        }
    } = 1;

    /// <summary>A further choice after the zoom, such as smoothing for pages that are pictures, or null.</summary>
    public UIElement? End
    {
        get => _end.Content as UIElement;
        set
        {
            _end.Content = value;
            _end.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Raised when another page opens.</summary>
    public event EventHandler? PageChanged;

    /// <summary>Raised when another zoom is chosen.</summary>
    public event EventHandler? ZoomChanged;

    /// <summary>Lists a document's pages and opens one without raising <see cref="PageChanged" />.</summary>
    /// <param name="count">The number of pages.</param>
    /// <param name="open">The page to open, counted from zero.</param>
    /// <param name="names">The pages' own names, or null to number them.</param>
    public void SetPages(int count, int open = 0, IReadOnlyList<string>? names = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        (Count, _names) = (count, names);
        _filling = true;
        _page.SelectedIndex = -1;
        _filling = false;
        FillNames(Math.Clamp(open, 0, Math.Max(0, count - 1)));
    }

    /// <summary>Handles the page keys: Page Up and Page Down turn pages, Ctrl with plus, minus and 0 zooms.</summary>
    /// <param name="key">The pressed key.</param>
    /// <param name="control">Whether Ctrl is held.</param>
    /// <returns>Whether the key belongs to the bar.</returns>
    public bool HandleKey(VirtualKey key, bool control)
    {
        switch (key)
        {
            case VirtualKey.PageUp when !control: Page--; return true;
            case VirtualKey.PageDown when !control: Page++; return true;
            case (VirtualKey)187 or VirtualKey.Add when control: StepZoom(larger: true); return true;
            case (VirtualKey)189 or VirtualKey.Subtract when control: StepZoom(larger: false); return true;
            case VirtualKey.Number0 or VirtualKey.NumberPad0 when control: Zoom = PageZoom.FitWidth; return true;
            default: return false;
        }
    }

    private void StepZoom(bool larger)
    {
        if (PageZoom.Next(ShownScale, larger) is { } next)
        {
            Zoom = next;
        }
    }

    private void LanguageChanged(object? sender, EventArgs args) => FillNames();

    private void FillNames() => FillNames(Page);

    private void FillNames(int open)
    {
        _filling = true;
        var number = _localization.Shared("Pages.Number");
        string format = number(_localization.Language.Catalog);
        var culture = _localization.Language.Culture;
        _page.ItemsSource = Enumerable.Range(0, Count)
            .Select(page => _names is { } names && page < names.Count ? names[page] : string.Format(culture, format, page + 1)).ToArray();
        _page.SelectedIndex = Count == 0 ? -1 : open;
        _filling = false;
        Refresh();
    }

    private void Refresh()
    {
        bool any = Count > 0;
        _page.IsEnabled = Count > 1;
        _previous.IsEnabled = any && Page > 0;
        _next.IsEnabled = any && Page + 1 < Count;
        _smaller.IsEnabled = any && PageZoom.Next(ShownScale, larger: false) is not null;
        _larger.IsEnabled = any && PageZoom.Next(ShownScale, larger: true) is not null;
        _place.Text = any ? _localization.SharedFormat("Pages.Place", Page + 1, Count)(_localization.Language.Catalog) : string.Empty;
    }

    private Button Step(string glyph, string key, string automationPrefix, Action step)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12 },
            Style = (Style)Application.Current.Resources["WorkspaceIconButtonStyle"]
        };
        Label(button, key, automationPrefix);
        _localization.BindShared(button, ToolTipService.ToolTipProperty, key);
        button.Click += (_, _) => step();
        return button;
    }

    private void Label(FrameworkElement control, string key, string automationPrefix)
    {
        _localization.BindShared(control, AutomationProperties.NameProperty, key);
        AutomationProperties.SetAutomationId(control, automationPrefix + "." + key);
    }
}
