// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The Actors page of every application: the actors with their portraits, the open actor and its pages.</summary>
/// <remarks>The application fills <see cref="Gallery" /> with its actors and supplies the portraits the gallery requests.</remarks>
public sealed partial class ActorWorkspace : UserControl, IAsyncDisposable
{
    private const double CardWidth = 104;
    private readonly LocalizationController _localization;
    private readonly WorkspaceColumns _columns;
    // The rows it draws call back into it, so it must live as long as the page.
    private readonly ActorRows _rows;
    private readonly PanelTabs _tabs;
    private readonly SelectorBar _kinds = new();
    private readonly ModelStage _stage;
    private readonly TextBlock _status = new();
    private readonly Button _selectAll = new();
    private readonly Button _deselectAll = new();

    /// <summary>Composes the page; call <see cref="InitializeAsync" /> once before the first actor is shown.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="parts">The parts this application has.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public ActorWorkspace(LocalizationController localization, ActorWorkspaceParts parts, string automationPrefix = "Actors")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        var resources = Application.Current.Resources;
        Gallery.RevealUncheckedCheckForSelection = false;
        Gallery.RequestsThumbnailsInList = true;
        Gallery.ViewMode = BrowserViewMode.List;
        _rows = new ActorRows(Gallery);
        Gallery.ListItemTemplate = _rows.Row;
        Gallery.RowContainerStyle = (Style)resources["WorkspaceRowContainerStyle"];
        Gallery.UseExploreTiles(CardWidth, squareArtwork: true, WorkspaceMetrics.Inset);
        Toolbar.UseLabeledViews();
        Toolbar.Filters = parts.Filters;
        _status.Style = (Style)resources["ExploreMetadataStyle"];
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_status, automationPrefix + ".Status");

        var list = new WorkspacePane { Header = Head(parts.Kinds, automationPrefix), Body = List(parts, automationPrefix), Footer = _status };
        list.EnableFold(localization, localization.Shared("Actors.Title"), automationPrefix + ".List.Fold", foldsRight: false);
        _stage = new ModelStage(parts.Stage, [parts.Display, parts.View], parts.Animation);
        _tabs = new PanelTabs(localization, automationPrefix + ".Panel");
        foreach (var page in parts.Pages)
        {
            _tabs.Add(page.Id, catalog => catalog.GetString(page.NameKey), page.Content);
        }
        var panel = new WorkspacePane { Header = _tabs.Strip, Body = _tabs.Pages };
        panel.EnableFold(localization, localization.Shared("Actors.Panel"), automationPrefix + ".Panel.Fold", foldsRight: true);
        _columns = new WorkspaceColumns(list, _stage, panel, parts.Sizes ?? new WorkspaceColumnSizes(List: 255, Panel: 304, Main: 503, PanelMinimum: 300));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _columns;
    }

    /// <summary>The actors as rows or portraits.</summary>
    public ThumbnailGallery Gallery { get; } = new();

    /// <summary>Search, Details or Thumbnails, and Filters.</summary>
    public BrowserFilterToolbar Toolbar { get; } = new();

    /// <summary>Raised when the person opens another kind of actor.</summary>
    public event EventHandler? KindChanged;

    /// <summary>Raised by Select all.</summary>
    public event EventHandler? SelectAllRequested;

    /// <summary>Raised by Deselect all.</summary>
    public event EventHandler? DeselectAllRequested;

    /// <summary>The open kind's identity, or null when the page has no kinds.</summary>
    public string? SelectedKind
    {
        get => _kinds.SelectedItem?.Tag as string;
        set => _kinds.SelectedItem = _kinds.Items.FirstOrDefault(item => item.Tag as string == value) ?? _kinds.SelectedItem;
    }

    /// <summary>The counts under the list, for example "102 shown · 1 checked".</summary>
    public string Status
    {
        get => _status.Text;
        set => _status.Text = value;
    }

    /// <summary>The line under the stage.</summary>
    public string StageStatus
    {
        get => _stage.Status;
        set => _stage.Status = value;
    }

    /// <summary>Connects search, the two views and their saved choice.</summary>
    /// <param name="settings">The application's saved view, or null to keep none.</param>
    public Task InitializeAsync(BrowserViewSettings? settings = null) => Toolbar.InitializeAsync(Gallery, _localization, settings);

    /// <summary>Names the open actor over the stage.</summary>
    /// <param name="name">The actor's name.</param>
    /// <param name="caption">Where it comes from, for example its file, type and ID.</param>
    public void ShowName(string name, string? caption) => _stage.ShowName(name, caption);

    /// <summary>Enables Select all and Deselect all.</summary>
    public void SetSelection(bool canSelect, bool canDeselect)
    {
        _selectAll.IsEnabled = canSelect;
        _deselectAll.IsEnabled = canDeselect;
    }

    /// <summary>Unfolds the side panel and opens one of its pages.</summary>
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

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Toolbar.DisposeAsync();
        Gallery.Dispose();
        _columns.Dispose();
    }

    private FrameworkElement Head(IReadOnlyList<WorkspaceChoice> kinds, string automationPrefix)
    {
        if (kinds.Count == 0)
        {
            var title = WorkspacePane.Title(string.Empty);
            _localization.BindShared(title, TextBlock.TextProperty, "Actors.Title");
            return title;
        }
        var resources = Application.Current.Resources;
        _kinds.Style = (Style)resources["WorkspacePanelTabsStyle"];
        _localization.BindShared(_kinds, AutomationProperties.NameProperty, "Actors.Title");
        foreach (var kind in kinds)
        {
            var tab = new SelectorBarItem { Style = (Style)resources["WorkspacePanelTabStyle"], Tag = kind.Id };
            _localization.Bind(tab, SelectorBarItem.TextProperty, kind.NameKey);
            AutomationProperties.SetAutomationId(tab, automationPrefix + ".Kind." + kind.Id);
            _kinds.Items.Add(tab);
        }
        _kinds.SelectedItem = _kinds.Items[0];
        _kinds.SelectionChanged += (_, _) => KindChanged?.Invoke(this, EventArgs.Empty);
        return _kinds;
    }

    private Grid List(ActorWorkspaceParts parts, string automationPrefix)
    {
        var page = new Grid();
        for (int i = 0; i < 3; i++)
        {
            page.RowDefinitions.Add(new RowDefinition { Height = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }
        var top = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset) };
        if (parts.Groups is not null)
        {
            top.Children.Add(parts.Groups);
        }
        top.Children.Add(Toolbar);
        page.Children.Add(top);
        Grid.SetRow(Gallery, 1);
        page.Children.Add(Gallery);
        _localization.BindShared(_selectAll, ContentControl.ContentProperty, "Selection.All");
        _localization.BindShared(_deselectAll, ContentControl.ContentProperty, "Actors.DeselectAll");
        AutomationProperties.SetAutomationId(_selectAll, automationPrefix + ".SelectAll");
        AutomationProperties.SetAutomationId(_deselectAll, automationPrefix + ".DeselectAll");
        _selectAll.Click += (_, _) => SelectAllRequested?.Invoke(this, EventArgs.Empty);
        _deselectAll.Click += (_, _) => DeselectAllRequested?.Invoke(this, EventArgs.Empty);
        var commands = ModelStage.Commands([_selectAll, _deselectAll, .. parts.Commands]);
        var bar = new Border
        {
            Child = commands,
            Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap),
            Style = (Style)Application.Current.Resources["WorkspaceRuleAboveStyle"]
        };
        Grid.SetRow(bar, 2);
        page.Children.Add(bar);
        return page;
    }
}
