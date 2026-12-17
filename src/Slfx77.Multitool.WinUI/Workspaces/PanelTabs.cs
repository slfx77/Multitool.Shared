// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Windows.Foundation;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Text tabs for a pane's bar with one retained, scrolling page each. A page that is left out has no tab.</summary>
public sealed class PanelTabs
{
    private const double TabPadding = 8;
    private const double CompactTabPadding = 4;
    private readonly LocalizationController _localization;
    private readonly string _automationPrefix;
    private readonly SelectorBar _strip = new();
    private readonly Grid _pages = new();
    private readonly List<(string Id, SelectorBarItem Tab, ScrollViewer Page)> _all = [];

    /// <summary>Creates an empty strip; <see cref="Add" /> appends pages in display order.</summary>
    public PanelTabs(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _automationPrefix = automationPrefix;
        _strip.Style = (Style)Application.Current.Resources["WorkspacePanelTabsStyle"];
        AutomationProperties.SetAutomationId(_strip, automationPrefix + ".Tabs");
        _strip.SelectionChanged += (_, _) => Show();
        Strip = new ScrollViewer
        {
            Content = _strip,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        Strip.SizeChanged += (_, args) => Fit(args.NewSize.Width);
    }

    /// <summary>The tabs, for <see cref="WorkspacePane.Header" />.</summary>
    public ScrollViewer Strip { get; }

    /// <summary>The pages, for <see cref="WorkspacePane.Body" />.</summary>
    public FrameworkElement Pages => _pages;

    /// <summary>The open page's identity, or null without pages.</summary>
    public string? SelectedId => _strip.SelectedItem is { } tab ? _all.First(p => ReferenceEquals(p.Tab, tab)).Id : null;

    /// <summary>Raised after another page opened.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Appends one page.</summary>
    /// <param name="id">The page's stable identity, also used for automation.</param>
    /// <param name="name">Reads the tab's localized text.</param>
    /// <param name="content">The retained page content, usually a stack of <see cref="PanelSection" />.</param>
    /// <param name="scrolls">Whether the page scrolls as a whole; a table or a viewer scrolls itself and fills the page.</param>
    public void Add(string id, Func<IStringCatalog, string> name, UIElement content, bool scrolls = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);
        var tab = new SelectorBarItem { Style = (Style)Application.Current.Resources["WorkspacePanelTabStyle"] };
        _localization.Bind(tab, SelectorBarItem.TextProperty, name);
        tab.RegisterPropertyChangedCallback(SelectorBarItem.TextProperty, (_, _) => Fit(Strip.ActualWidth));
        AutomationProperties.SetAutomationId(tab, _automationPrefix + "." + id);
        var page = new ScrollViewer
        {
            Content = content,
            Visibility = Visibility.Collapsed,
            VerticalScrollMode = scrolls ? ScrollMode.Auto : ScrollMode.Disabled,
            VerticalScrollBarVisibility = scrolls ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _all.Add((id, tab, page));
        _pages.Children.Add(page);
        _strip.Items.Add(tab);
        Fit(Strip.ActualWidth);
        _strip.SelectedItem ??= tab;
    }

    /// <summary>Opens a page by identity.</summary>
    /// <returns>False when the application left that page out or it doesn't apply now.</returns>
    public bool Select(string id)
    {
        foreach (var (key, tab, _) in _all)
        {
            if (key != id || !_strip.Items.Contains(tab))
            {
                continue;
            }
            _strip.SelectedItem = tab;
            return true;
        }
        return false;
    }

    /// <summary>Shows only some of the tabs; the open page stays open when it is among them, otherwise the first of them opens.</summary>
    /// <param name="ids">The identities of the pages to offer.</param>
    public void ShowOnly(IReadOnlyCollection<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        // The strip lays its items out virtually, so a tab without a page here leaves it instead of collapsing.
        int at = 0;
        foreach (var (id, tab, _) in _all)
        {
            if (!ids.Contains(id))
            {
                continue;
            }
            if (!_strip.Items.Contains(tab))
            {
                _strip.Items.Insert(Math.Min(at, _strip.Items.Count), tab);
            }
            at = _strip.Items.IndexOf(tab) + 1;
        }
        if (SelectedId is not { } open || !ids.Contains(open))
        {
            _strip.SelectedItem = _all.FirstOrDefault(page => ids.Contains(page.Id)).Tab;
        }
        foreach (var (id, tab, _) in _all)
        {
            if (!ids.Contains(id))
            {
                _strip.Items.Remove(tab);
            }
        }
        Fit(Strip.ActualWidth);
    }

    /// <summary>Scrolls a page back to its top.</summary>
    /// <param name="id">The page's identity.</param>
    public void ScrollToTop(string id) => _all.First(page => page.Id == id).Page.ChangeView(null, 0, null, disableAnimation: true);

    private void Show()
    {
        foreach (var (_, tab, page) in _all)
        {
            bool open = ReferenceEquals(tab, _strip.SelectedItem);
            page.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (open)
            {
                tab.StartBringIntoView();
            }
        }
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Fit(double width)
    {
        if (width <= 0)
        {
            return;
        }
        // Compact only when the tabs would not fit at their normal size.
        var ruler = new TextBlock { FontSize = 13 };
        double needed = WorkspaceMetrics.Inset - TabPadding;
        foreach (var tab in _strip.Items)
        {
            ruler.Text = tab.Text;
            ruler.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            needed += ruler.DesiredSize.Width + (2 * TabPadding);
        }
        bool compact = needed > width;
        double padding = compact ? CompactTabPadding : TabPadding;
        // The first name starts on the pane's inset at either size.
        _strip.Padding = new Thickness(WorkspaceMetrics.Inset - padding, 0, 0, 0);
        foreach (var (_, tab, _) in _all)
        {
            tab.FontSize = compact ? 12 : 13;
            tab.Padding = new Thickness(padding, 0, padding, 0);
        }
    }
}
