// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A page for files of many kinds: where they are, the list with checks, the open file in one of its views, and its panel.</summary>
public sealed partial class FileWorkspace : UserControl, IAsyncDisposable
{
    // The rows it draws call back into it, so it must live as long as the page.
    private readonly FileRows _rows;
    private readonly LocalizationController _localization;
    private readonly WorkspaceColumns _columns;
    private readonly PaneHeading _heading = new();
    private readonly ContentPresenter _command = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly PanelTabs _views;
    private readonly PanelTabs _tabs;
    private readonly TextBlock _status = new();
    private readonly TextBlock _empty = new()
    {
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Center,
        MaxWidth = 420,
        Margin = new Thickness(24),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly Grid _viewer = new();
    private readonly Button _selectAll = new();
    private readonly Button _deselectAll = new();

    /// <summary>Composes the page; <see cref="InitializeAsync" /> connects the list's toolbar.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">The application's parts.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public FileWorkspace(LocalizationController localization, FileWorkspaceParts parts, string automationPrefix = "Files")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        var resources = Application.Current.Resources;
        Gallery.RevealUncheckedCheckForSelection = false;
        Gallery.ViewMode = BrowserViewMode.List;
        _rows = new FileRows(Gallery);
        Gallery.ListItemTemplate = _rows.Row;
        Gallery.RowContainerStyle = (Style)resources["WorkspaceRowContainerStyle"];
        Toolbar.UseLabeledViews();
        // The list is the first of three panels, so its bar holds the two views and Filters and no size control.
        Toolbar.HideThumbnailSize();
        Toolbar.UseFilterIcon();
        Toolbar.Filters = parts.Filters;
        _status.Style = (Style)resources["ExploreMetadataStyle"];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");
        var title = WorkspacePane.Title(string.Empty);
        localization.BindShared(title, TextBlock.TextProperty, "Files.Title");
        var list = new WorkspacePane { Header = title, Body = List(parts, automationPrefix), Footer = _status };
        list.EnableFold(localization, localization.Shared("Files.Title"), automationPrefix + ".List.Fold", foldsRight: false);

        _views = new PanelTabs(localization, automationPrefix + ".View");
        foreach (var view in parts.Views)
        {
            _views.Add(view.Id, catalog => catalog.GetString(view.NameKey), view.Content, scrolls: false);
        }
        _views.SelectionChanged += (_, _) => ViewChanged?.Invoke(this, EventArgs.Empty);
        var bar = new Grid { Style = (Style)resources["WorkspaceBarStyle"], Padding = new Thickness(0), Children = { _views.Strip } };
        _viewer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _viewer.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(_views.Pages, 1);
        _viewer.Children.Add(bar);
        _viewer.Children.Add(_views.Pages);
        _empty.Style = (Style)resources["ExploreMetadataStyle"];
        var head = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } } };
        Grid.SetColumn(_command, 1);
        head.Children.Add(_heading);
        head.Children.Add(_command);
        var body = new Grid { Children = { _viewer, _empty } };
        if (parts.ViewOverlay is { } over)
        {
            body.Children.Add(over);
        }
        var main = new WorkspacePane { Header = head, Body = body };
        main.UseCanvas();

        _tabs = new PanelTabs(localization, automationPrefix + ".Panel");
        foreach (var page in parts.Pages)
        {
            _tabs.Add(page.Id, catalog => catalog.GetString(page.NameKey), page.Content);
        }
        var panel = new WorkspacePane { Header = _tabs.Strip, Body = _tabs.Pages };
        panel.EnableFold(localization, localization.Shared("Files.Panel"), automationPrefix + ".Panel.Fold", foldsRight: true);
        _columns = new WorkspaceColumns(list, main, panel, parts.Sizes ?? new WorkspaceColumnSizes(List: 245, Main: 562, Panel: 255, ListMinimum: 228, PanelMinimum: 222, ListMaximum: 310, PanelMaximum: 340));
        var layout = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        Grid.SetRow(_columns, 1);
        layout.Children.Add(Location);
        layout.Children.Add(_columns);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = layout;
        ShowName(string.Empty);
        ShowViews([]);
    }

    /// <summary>The bar over the panes: the commands that move between folders, the place, and choices for the whole source.</summary>
    public ToolBar Location { get; } = new();

    /// <summary>The list of files; its rows derive from the shared thumbnail tile and can name their kind with <see cref="IFileKindRow" />.</summary>
    public ThumbnailGallery Gallery { get; } = new();

    /// <summary>The list's search, views and filter button.</summary>
    public BrowserFilterToolbar Toolbar { get; } = new();

    /// <summary>The open view.</summary>
    public string? View => _views.SelectedId;

    /// <summary>The counts under the list.</summary>
    public string Status
    {
        get => _status.Text;
        set => _status.Text = value;
    }

    /// <summary>The line shown in the place of the views when no file is open.</summary>
    public string EmptyText
    {
        get => _empty.Text;
        set => _empty.Text = value;
    }

    /// <summary>Raised when another view opens.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>Raised when the person asks to check every file shown.</summary>
    public event EventHandler? SelectAllRequested;

    /// <summary>Raised when the person asks to clear the checks.</summary>
    public event EventHandler? DeselectAllRequested;

    /// <summary>Connects the toolbar to the list and reads the kept view.</summary>
    /// <param name="settings">Where the view is kept, or null.</param>
    public Task InitializeAsync(BrowserViewSettings? settings = null) => Toolbar.InitializeAsync(Gallery, _localization, settings);

    /// <summary>Names the open file.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="caption">A short text after it, or null.</param>
    /// <param name="command">A command for this file at the right end, such as opening an archive, or null.</param>
    public void ShowName(string name, string? caption = null, UIElement? command = null)
    {
        _heading.Show(name, caption);
        _command.Content = command;
    }

    /// <summary>Shows the tabs of the views the open file has, and the empty line when it has none.</summary>
    /// <param name="ids">The views' ids. The open view stays when it is among them.</param>
    public void ShowViews(IReadOnlyCollection<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        _views.ShowOnly(ids);
        _viewer.Visibility = ids.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = ids.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Opens a view.</summary>
    /// <returns>False when the application has no such view.</returns>
    public bool ShowView(string id) => _views.Select(id);

    /// <summary>Unfolds the panel and opens one of its pages.</summary>
    /// <returns>False when the application left that page out.</returns>
    public bool ShowPage(string id)
    {
        if (!_tabs.Select(id))
        {
            return false;
        }
        _columns.Panel!.IsOpen = true;
        return true;
    }

    /// <summary>Offers only some of the panel's pages, as when Settings turns one on.</summary>
    /// <param name="ids">The pages' ids. The open page stays when it is among them.</param>
    public void ShowPages(IReadOnlyCollection<string> ids) => _tabs.ShowOnly(ids);

    /// <summary>Enables Select all and Deselect all.</summary>
    /// <param name="canSelect">Whether a file shown is unchecked.</param>
    /// <param name="canDeselect">Whether any file is checked.</param>
    public void SetSelection(bool canSelect, bool canDeselect)
    {
        _selectAll.IsEnabled = canSelect;
        _deselectAll.IsEnabled = canDeselect;
    }

    /// <summary>Saves the pending view and retires the list.</summary>
    public async ValueTask DisposeAsync()
    {
        await Toolbar.DisposeAsync();
        Gallery.Dispose();
        _columns.Dispose();
    }

    private Grid List(FileWorkspaceParts parts, string automationPrefix)
    {
        var page = new Grid();
        for (int i = 0; i < 3; i++)
        {
            page.RowDefinitions.Add(new RowDefinition { Height = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }
        page.Children.Add(new Border { Child = Toolbar, Padding = new Thickness(WorkspaceMetrics.Inset) });
        Grid.SetRow(Gallery, 1);
        page.Children.Add(Gallery);
        if (parts.ListOverlay is { } over)
        {
            Grid.SetRow(over, 1);
            page.Children.Add(over);
        }
        _localization.BindShared(_selectAll, ContentControl.ContentProperty, "Selection.All");
        _localization.BindShared(_deselectAll, ContentControl.ContentProperty, "Actors.DeselectAll");
        AutomationProperties.SetAutomationId(_selectAll, automationPrefix + ".SelectAll");
        AutomationProperties.SetAutomationId(_deselectAll, automationPrefix + ".DeselectAll");
        _selectAll.Click += (_, _) => SelectAllRequested?.Invoke(this, EventArgs.Empty);
        _deselectAll.Click += (_, _) => DeselectAllRequested?.Invoke(this, EventArgs.Empty);
        var bar = new Border
        {
            Child = ModelStage.Commands([_selectAll, _deselectAll, .. parts.Commands]),
            Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap),
            Style = (Style)Application.Current.Resources["WorkspaceRuleAboveStyle"]
        };
        Grid.SetRow(bar, 2);
        page.Children.Add(bar);
        return page;
    }
}
