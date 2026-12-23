// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The side panel's pages, in the order every application shows them.</summary>
public enum MapPanelPage
{
    /// <summary>What the map draws.</summary>
    Settings,

    /// <summary>Which categories the map draws.</summary>
    Filters,

    /// <summary>Drawing cost and limits.</summary>
    Performance,

    /// <summary>The selected place or object.</summary>
    Inspection,

    /// <summary>Pictures and files made from the map.</summary>
    Export
}

/// <summary>The Maps page of every application: an optional list, the map with its bars, and the tabbed side panel.</summary>
/// <remarks>
///     The application supplies each part and leaves out what it doesn't have; the parts keep their own state. A part
///     the application collapses takes no room until it is shown again, and a collapsed page loses its tab meanwhile.
/// </remarks>
public sealed partial class MapWorkspace : UserControl, IDisposable
{
    private readonly PanelTabs? _tabs;
    private const double MostBelow = .57;
    private readonly WorkspaceColumns _columns;
    private readonly LocalizationController _localization;
    private readonly string _automationPrefix;
    private readonly FrameworkElement _map;
    private readonly Grid _stage;
    private Control? _before;
    private WorkspacePane? _browser;
    private readonly List<(UIElement Part, long Token)> _followed = [];
    private readonly HashSet<string> _offered = [];
    private readonly TextBlock? _listTitle;
    private readonly string _listFallback = string.Empty;
    private Func<IStringCatalog, string>? _listName;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">The parts this application has.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public MapWorkspace(LocalizationController localization, MapWorkspaceParts parts, string automationPrefix = "Map")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        (_localization, _automationPrefix, _map) = (localization, automationPrefix, parts.Map);
        _stage = new Grid { Children = { parts.Map } };
        var main = new WorkspacePane { Header = parts.Commands, Body = _stage, Footer = parts.Status };
        main.UseCanvas();
        if (parts.Commands is { } commands)
        {
            Follow(commands, shown => main.Header = shown ? commands : null);
        }
        if (parts.Status is { } status)
        {
            Follow(status, shown => main.Footer = shown ? status : null);
        }
        WorkspacePane? panel = null;
        if (parts.Pages.Count > 0)
        {
            _tabs = new PanelTabs(localization, automationPrefix + ".Panel");
            foreach (var page in Enum.GetValues<MapPanelPage>())
            {
                if (parts.Pages.TryGetValue(page, out var content))
                {
                    _tabs.Add(page.ToString(), Shared("World.Panel." + page), content,
                        scrolls: content is not MarkerInspection && !parts.FilledPages.Contains(page));
                    _offered.Add(page.ToString());
                }
            }
            foreach (var content in parts.Pages.Values)
            {
                Follow(content, _ => Offer(parts.Pages));
            }
            panel = new WorkspacePane { Header = _tabs.Strip, Body = _tabs.Pages };
            panel.EnableFold(localization, Shared("World.Panel.Name"), automationPrefix + ".Panel.Fold", foldsRight: true);
        }
        WorkspacePane? list = null;
        if (parts.List is { } entries)
        {
            (_listTitle, _listFallback) = (WorkspacePane.Title(parts.ListTitle), parts.ListTitle);
            if (parts.ListName is { } name)
            {
                _listName = name;
                localization.Bind(_listTitle, TextBlock.TextProperty, ListName);
            }
            var pane = list = new WorkspacePane { Header = _listTitle, Body = List(entries, parts.ListCommands), Footer = parts.ListFooter };
            list.EnableFold(localization, ListName, automationPrefix + ".List.Fold", foldsRight: false);
            Follow(entries, shown => pane.Visibility = shown ? Visibility.Visible : Visibility.Collapsed);
        }
        _columns = new WorkspaceColumns(list, main, panel, parts.Sizes);
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        if (parts.Modes is { } modes)
        {
            var bar = new ContentPresenter
            {
                Content = modes,
                Style = (Style)Application.Current.Resources["WorkspaceModeBarStyle"]
            };
            root.Children.Add(bar);
            Follow(modes, shown => bar.Visibility = shown ? Visibility.Visible : Visibility.Collapsed);
        }
        Grid.SetRow(_columns, 1);
        root.Children.Add(_columns);
        if (parts.Below is not null)
        {
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var scroll = new ScrollViewer { Content = parts.Below };
            var below = new Border { Child = scroll, BorderThickness = new Thickness(0, 1, 0, 0) };
            below.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExplorePaneBrush");
            Grid.SetRow(below, 2);
            root.Children.Add(below);
            root.SizeChanged += (_, size) => scroll.MaxHeight = Math.Floor(size.NewSize.Height * MostBelow);
            Follow(parts.Below, shown => below.Visibility = shown ? Visibility.Visible : Visibility.Collapsed);
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = root;

        Func<IStringCatalog, string> Shared(string key) => catalog => SharedStrings
            .Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key);
    }

    /// <summary>The panes, for a host that names their dividers and panes.</summary>
    internal WorkspaceColumns Columns => _columns;

    /// <summary>The side panel's tabs and pages, or null without a side panel.</summary>
    internal PanelTabs? Tabs => _tabs;

    /// <summary>Gives the list another title, for example after the application changed the list's words.</summary>
    /// <param name="name">Reads the title in the display language; it follows language changes.</param>
    /// <remarks>Changes nothing when the application has no list.</remarks>
    public void RenameList(Func<IStringCatalog, string> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (_listTitle is null || _columns.List is not { } list)
        {
            return;
        }
        _listName = name;
        _localization.Bind(_listTitle, TextBlock.TextProperty, ListName);
        list.RenameFold();
    }

    private string ListName(IStringCatalog catalog) => _listName?.Invoke(catalog) ?? _listFallback;

    /// <summary>The open side panel page, or null when the application has no side panel.</summary>
    public MapPanelPage? SelectedPage => _tabs?.SelectedId is { } id ? Enum.Parse<MapPanelPage>(id) : null;

    /// <summary>Unfolds the side panel and opens a page, for example Inspection after a click on the map.</summary>
    /// <returns>False when the application left that page out.</returns>
    public bool Show(MapPanelPage page)
    {
        if (_tabs is null || !_tabs.Select(page.ToString()))
        {
            return false;
        }
        _columns.Panel!.IsOpen = true;
        return true;
    }

    /// <summary>Whether the list is unfolded; false when the application has no list.</summary>
    public bool IsListOpen
    {
        get => _columns.List?.IsOpen ?? false;
        set
        {
            if (_columns.List is { } list)
            {
                list.IsOpen = value;
            }
        }
    }

    /// <summary>Whether the side panel is unfolded; false when the application has no side panel.</summary>
    public bool IsPanelOpen
    {
        get => _columns.Panel?.IsOpen ?? false;
        set
        {
            if (_columns.Panel is { } panel)
            {
                panel.IsOpen = value;
            }
        }
    }

    /// <summary>Whether a list of places stands in the map's place.</summary>
    public bool IsBrowsing => _browser is not null;

    /// <summary>Shows a list of places in the map's place, for example all interiors, until one is chosen or the list is closed.</summary>
    /// <remarks>The map keeps its state behind the list. Escape closes the list.</remarks>
    /// <param name="title">Reads the list's title.</param>
    /// <param name="list">The list, as a <see cref="TablePane" />. Its first control gets the focus.</param>
    public void Browse(Func<IStringCatalog, string> title, FrameworkElement list)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(list);
        var before = _browser is null && XamlRoot is not null ? FocusManager.GetFocusedElement(XamlRoot) as Control : _before;
        CloseBrowser();
        _before = before;
        var name = WorkspacePane.Title(string.Empty);
        _localization.Bind(name, TextBlock.TextProperty, title);
        var close = new Button { Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0), VerticalAlignment = VerticalAlignment.Center };
        _localization.BindShared(close, ContentControl.ContentProperty, "Map.Browse.Close");
        AutomationProperties.SetAutomationId(close, _automationPrefix + ".Browse.Close");
        close.Click += (_, _) => CloseBrowser();
        Grid.SetColumn(close, 1);
        _browser = new WorkspacePane
        {
            Header = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { name, close } },
            Body = list
        };
        _browser.KeyDown += (_, pressed) =>
        {
            if (pressed.Key == VirtualKey.Escape)
            {
                pressed.Handled = true;
                CloseBrowser();
            }
        };
        list.Loaded += Focus;
        _map.Visibility = Visibility.Collapsed;
        _stage.Children.Add(_browser);

        void Focus(object sender, RoutedEventArgs e)
        {
            list.Loaded -= Focus;
            (FocusManager.FindFirstFocusableElement(list) as Control)?.Focus(FocusState.Programmatic);
        }
    }

    /// <summary>Takes the list of places away and shows the map again.</summary>
    public void CloseBrowser()
    {
        if (_browser is not { } browser)
        {
            return;
        }
        _browser = null;
        _stage.Children.Remove(browser);
        browser.Body = null;
        _map.Visibility = Visibility.Visible;
        _before?.Focus(FocusState.Programmatic);
        _before = null;
        BrowserClosed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised after the list of places closed. The application can let go of the list.</summary>
    public event EventHandler? BrowserClosed;

    /// <summary>Stops the page's resizing; the application keeps its parts.</summary>
    public void Dispose()
    {
        foreach (var (part, token) in _followed)
        {
            part.UnregisterPropertyChangedCallback(VisibilityProperty, token);
        }
        _followed.Clear();
        _columns.Dispose();
    }

    /// <summary>Keeps a piece of the page in step with its part: a collapsed part takes no room until it is shown again.</summary>
    private void Follow(UIElement part, Action<bool> show)
    {
        show(part.Visibility == Visibility.Visible);
        _followed.Add((part, part.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => show(part.Visibility == Visibility.Visible))));
    }

    /// <summary>Offers a tab for each page that is shown, in the common order.</summary>
    private void Offer(IReadOnlyDictionary<MapPanelPage, UIElement> pages)
    {
        string[] shown = [.. Enum.GetValues<MapPanelPage>().Where(page => pages.TryGetValue(page, out var content) && content.Visibility == Visibility.Visible).Select(page => page.ToString())];
        if (_tabs is null || _offered.SetEquals(shown))
        {
            return;
        }
        _offered.Clear();
        _offered.UnionWith(shown);
        _tabs.ShowOnly(shown);
    }

    private static FrameworkElement List(FrameworkElement list, FrameworkElement? commands)
    {
        if (commands is null)
        {
            return list;
        }
        var bar = new Grid { Style = (Style)Application.Current.Resources["WorkspaceActionBarStyle"], Children = { commands } };
        Grid.SetRow(bar, 1);
        return new Grid
        {
            RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } },
            Children = { list, bar }
        };
    }
}
