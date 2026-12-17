// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A list of documents or topics, the open one, and its facts: the Layouts page of every application and the modes of Dialogue.</summary>
public sealed partial class DocumentWorkspace : UserControl, IDisposable
{
    private readonly LocalizationController _localization;
    private readonly WorkspaceColumns _columns;
    private readonly PaneHeading _heading = new();
    private readonly TextBlock _count = new();
    private readonly TextBlock _page = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _number = new() { Height = WorkspaceMetrics.ControlHeight };
    private readonly Button _previous = new();
    private readonly Button _next = new();
    private readonly ResponsiveCommandPanel _bar = new() { Gap = WorkspaceMetrics.Gap };
    private readonly TextBlock _status = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Panel _foot;
    private readonly WorkspacePane _main;
    private readonly bool _fills;
    private readonly SelectorBar _views = new();
    private readonly PanelTabs? _tabs;

    /// <summary>Composes the page.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">The parts this application has.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public DocumentWorkspace(LocalizationController localization, DocumentWorkspaceParts parts, string automationPrefix = "Layouts")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _fills = parts.StageFills;
        List = new EntryList(localization, parts.Kinds, automationPrefix) { WrapsTitles = parts.WrapsTitles, Options = parts.ListOptions };
        List.RowsChanged += (_, _) => Count();
        _count.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        AutomationProperties.SetAutomationId(_count, automationPrefix + ".Count");
        AutomationProperties.SetLiveSetting(_count, AutomationLiveSetting.Polite);
        var title = WorkspacePane.Title(string.Empty);
        var listName = NameOf(parts.ListTitleKey, "Layouts.Documents");
        localization.Bind(title, TextBlock.TextProperty, listName);
        var list = new WorkspacePane { Header = title, Body = List, Footer = _count };
        list.EnableFold(localization, listName, automationPrefix + ".List.Fold", foldsRight: false);

        localization.BindShared(_previous, ContentControl.ContentProperty, "Layouts.Previous");
        localization.BindShared(_next, ContentControl.ContentProperty, "Layouts.Next");
        localization.BindShared(_previous, AutomationProperties.NameProperty, "Layouts.PreviousPage");
        localization.BindShared(_next, AutomationProperties.NameProperty, "Layouts.NextPage");
        AutomationProperties.SetAutomationId(_previous, automationPrefix + ".PreviousPage");
        AutomationProperties.SetAutomationId(_next, automationPrefix + ".NextPage");
        AutomationProperties.SetAutomationId(_page, automationPrefix + ".PageNumber");
        AutomationProperties.SetLiveSetting(_page, AutomationLiveSetting.Polite);
        _previous.Click += (_, _) => PageRequested?.Invoke(this, -1);
        _next.Click += (_, _) => PageRequested?.Invoke(this, 1);
        _number.Child = _page;
        foreach (var command in (UIElement[])[_previous, _number, _next, .. parts.Commands])
        {
            _bar.Children.Add(command);
        }
        _status.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        _foot = _fills
            ? new Grid { ColumnSpacing = WorkspaceMetrics.Inset, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } } }
            : new StackPanel { Spacing = WorkspaceMetrics.Inset };
        Grid.SetColumn(_bar, 1);
        _status.VerticalAlignment = VerticalAlignment.Center;
        _foot.Children.Add(_status);
        _foot.Children.Add(_bar);
        var stage = new Grid { RowSpacing = WorkspaceMetrics.Inset, Padding = new Thickness(_fills ? 0 : WorkspaceMetrics.Inset) };
        UIElement?[] rows = [parts.StageCommands.Count > 0 ? ModelStage.Commands(parts.StageCommands) : null, parts.Stage, _fills ? null : _foot];
        foreach (var row in rows.OfType<FrameworkElement>())
        {
            Grid.SetRow(row, stage.RowDefinitions.Count);
            stage.RowDefinitions.Add(new RowDefinition { Height = row == parts.Stage ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            stage.Children.Add(row);
        }
        _main = new WorkspacePane { Header = parts.Views.Count + parts.HeadCommands.Count > 0 ? Head(parts, automationPrefix) : _heading, Body = stage };
        _main.UseCanvas();

        WorkspacePane? panel = null;
        if (parts.Pages.Count > 0)
        {
            _tabs = new PanelTabs(localization, automationPrefix + ".Panel");
            foreach (var page in parts.Pages)
            {
                _tabs.Add(page.Id, catalog => catalog.GetString(page.NameKey), page.Content);
            }
            panel = new WorkspacePane { Header = _tabs.Strip, Body = _tabs.Pages };
            panel.EnableFold(localization, localization.Shared("Layouts.Details"), automationPrefix + ".Panel.Fold", foldsRight: true);
        }
        else if (parts.Details is { } details)
        {
            var name = WorkspacePane.Title(string.Empty);
            var detailsName = NameOf(parts.DetailsTitleKey, "Layouts.Details");
            localization.Bind(name, TextBlock.TextProperty, detailsName);
            panel = new WorkspacePane { Header = name, Body = new ScrollViewer { Content = details } };
            panel.EnableFold(localization, detailsName, automationPrefix + ".Panel.Fold", foldsRight: true);
        }
        if (parts.DetailsFolded && panel is not null)
        {
            panel.IsOpen = false;
        }
        _columns = new WorkspaceColumns(list, _main, panel, parts.Sizes ?? new WorkspaceColumnSizes(List: 245, Panel: 298, Main: 520));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
        Status = string.Empty;
        SetPage(0, 0);
        Count();
    }

    /// <summary>The documents.</summary>
    public EntryList List { get; }

    /// <summary>Raised by the page buttons with -1 or 1.</summary>
    public event EventHandler<int>? PageRequested;

    /// <summary>Raised when the person chooses another way to show the document.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>The chosen view's identity, or null on a page without views.</summary>
    public string? SelectedView
    {
        get => _views.SelectedItem?.Tag as string;
        set => _views.SelectedItem = _views.Items.FirstOrDefault(item => item.Tag as string == value) ?? _views.SelectedItem;
    }

    /// <summary>Whether the head offers the views. Turn it off for a document that has only one.</summary>
    public bool ShowsViews
    {
        get => _views.Visibility == Visibility.Visible;
        set => _views.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The line under the stage, such as a picture's size. Empty, it takes no space.</summary>
    public string Status
    {
        get => _status.Text;
        set
        {
            _status.Text = value;
            _status.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
            ShowFoot();
        }
    }

    /// <summary>Unfolds the side panel.</summary>
    public void ShowDetails()
    {
        if (_columns.Panel is { } panel)
        {
            panel.IsOpen = true;
        }
    }

    /// <summary>Unfolds the side panel and opens one of its pages.</summary>
    /// <returns>False when the application left that page out.</returns>
    public bool ShowPage(string id)
    {
        if (_tabs?.Select(id) != true)
        {
            return false;
        }
        _columns.Panel!.IsOpen = true;
        return true;
    }

    /// <summary>Names the open document over the stage.</summary>
    /// <param name="name">The document's name.</param>
    /// <param name="caption">Where it comes from, or null.</param>
    public void ShowName(string name, string? caption = null) => _heading.Show(name, caption);

    /// <summary>Shows the page position and enables the buttons; a document of fewer than two pages has none.</summary>
    /// <param name="number">The page's number, counted from one.</param>
    /// <param name="count">The number of pages.</param>
    /// <param name="busy">True while a page is being drawn.</param>
    public void SetPage(int number, int count, bool busy = false)
    {
        bool turns = count > 1;
        _previous.Visibility = _next.Visibility = _number.Visibility = turns ? Visibility.Visible : Visibility.Collapsed;
        _bar.Visibility = turns || _bar.Children.Skip(3).Any(static command => command.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        ShowFoot();
        _previous.IsEnabled = !busy && number > 1;
        _next.IsEnabled = !busy && number < count;
        _localization.Bind(_page, TextBlock.TextProperty, catalog => turns ? $"{number.ToString("N0", catalog.Culture)} / {count.ToString("N0", catalog.Culture)}" : string.Empty);
        _localization.Bind(_page, AutomationProperties.NameProperty, _localization.SharedFormat("Layouts.PageNumber", number, count));
        if (turns && !busy)
        {
            (FrameworkElementAutomationPeer.FromElement(_page) ?? FrameworkElementAutomationPeer.CreatePeerForElement(_page))
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _columns.Dispose();

    // Without a status and without commands the stage runs down to the pane's inset.
    private void ShowFoot()
    {
        bool shown = _status.Visibility == Visibility.Visible || _bar.Visibility == Visibility.Visible;
        _foot.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (_fills)
        {
            _main.Footer = shown ? _foot : null;
        }
    }

    private Func<IStringCatalog, string> NameOf(string? key, string sharedKey) => key is null ? _localization.Shared(sharedKey) : catalog => catalog.GetString(key);

    private Grid Head(DocumentWorkspaceParts parts, string automationPrefix)
    {
        var head = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto } },
            Children = { _heading }
        };
        if (parts.HeadCommands.Count > 0)
        {
            var commands = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = WorkspaceMetrics.Gap,
                Margin = new Thickness(0, 0, WorkspaceMetrics.Inset, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            foreach (var command in parts.HeadCommands)
            {
                commands.Children.Add(command);
            }
            Grid.SetColumn(commands, 1);
            head.Children.Add(commands);
        }
        if (parts.Views.Count == 0)
        {
            return head;
        }
        var resources = Application.Current.Resources;
        _views.Style = (Style)resources["WorkspacePanelTabsStyle"];
        _localization.BindShared(_views, AutomationProperties.NameProperty, "Layouts.View");
        foreach (var view in parts.Views)
        {
            var tab = new SelectorBarItem { Style = (Style)resources["WorkspacePanelTabStyle"], Tag = view.Id };
            _localization.Bind(tab, SelectorBarItem.TextProperty, view.NameKey);
            AutomationProperties.SetAutomationId(tab, automationPrefix + ".View." + view.Id);
            _views.Items.Add(tab);
        }
        _views.SelectedItem = _views.Items[0];
        _views.SelectionChanged += (_, _) => ViewChanged?.Invoke(this, EventArgs.Empty);
        Grid.SetColumn(_views, 2);
        head.Children.Add(_views);
        return head;
    }

    private void Count()
    {
        int shown = List.Shown.Count, total = List.Total;
        if (List.Kind is { CountKey: not null } kind)
        {
            _localization.Bind(_count, TextBlock.TextProperty, catalog => kind.Count(catalog, shown, total));
        }
        else
        {
            _localization.Bind(_count, TextBlock.TextProperty, _localization.SharedFormat("Entries.Count", shown, total));
        }
    }
}
