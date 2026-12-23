// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Composes the world viewer's retained parts into the Maps page every application shares (<see cref="MapWorkspace" />).</summary>
/// <remarks>
///     The catalog is the list, with its count as the list's footer; the 2D/3D choice and the application's modes are
///     the modes row; the map's own choices and zoom are the main pane's commands; the loading ring, the status and the
///     map's coordinates its status line; the views its stage; the application's part below the map the area under it;
///     and the Settings, Filters, Performance, Inspection and Export pages the side panel. The page is composed once,
///     when the host first meets its window's display language, and keeps every part; what is set before then (the
///     panel's state, the open page, the application's parts and the column sizes) applies when it is composed. Use on
///     the UI thread.
/// </remarks>
internal sealed class WorldViewerFrame : IDisposable
{
    /// <summary>The automation prefix of the page's own controls: the tabs, the fold buttons and the splitters' panes.</summary>
    internal const string AutomationPrefix = "World";

    /// <summary>The space between the 2D/3D choice and the application's modes, as the gallery's modes row keeps it.</summary>
    private const double ModesGap = 18;

    /// <summary>The column sizes of every application's Maps page with a list, as the gallery draws them.</summary>
    internal static readonly WorkspaceColumnSizes DefaultSizes = new(List: 234, Main: 573, Panel: 255, ListMinimum: 190,
        PanelMinimum: 255, ListMaximum: 310, PanelMaximum: 310);

    private readonly ContentPresenter _appModes = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed
    };

    private readonly ContentPresenter _below = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch,
        Visibility = Visibility.Collapsed
    };

    private readonly WorldCatalogPane _catalog;
    private readonly CommandEnds _commands;
    private readonly TextBlock _coordinates;
    private readonly ContentControl _inspection;
    private readonly Grid _modes = new();
    private readonly Border _stage;
    private readonly Grid _statusLine = new() { ColumnSpacing = 8 };
    private readonly ColumnDefinition _statusColumn = new() { Width = GridLength.Auto };
    private readonly TextBlock _status;
    private readonly long _statusToken;
    private readonly FrameworkElement _viewChoice;
    private readonly long _viewChoiceToken;
    private readonly StackPanel _viewGroup;
    private readonly TextBlock _viewLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private FrameworkElement? _appModesPart;
    private long _appModesToken;
    private FrameworkElement? _belowPart;
    private long _belowToken;
    private bool _disposed;
    private DisplayLanguage? _language;
    private LocalizationController? _ownLocalization;
    private bool _panelOpen = true;
    private MapPanelPage? _pendingPage;
    private WorkspaceColumnSizes _sizes = DefaultSizes;
    private IStringCatalog? _strings;

    /// <summary>Takes the host's retained parts; nothing is composed until <see cref="Compose" />.</summary>
    /// <param name="catalog">The catalog, the list's body.</param>
    /// <param name="views">The 2D and 3D views.</param>
    /// <param name="viewChoice">The 2D/3D choice, shown while it is visible.</param>
    /// <param name="loading">The loading ring.</param>
    /// <param name="status">The host's status line.</param>
    /// <param name="mapBars">The map's own commands at the bar's start and end, and its coordinates line.</param>
    /// <param name="inspection">The Inspection page, which fills the panel.</param>
    internal WorldViewerFrame(WorldCatalogPane catalog, FrameworkElement views, FrameworkElement viewChoice,
        ProgressRing loading, TextBlock status, (FrameworkElement Start, FrameworkElement End, TextBlock Coordinates) mapBars,
        ContentControl inspection)
    {
        var resources = Application.Current.Resources;
        (_catalog, _viewChoice, _status, _coordinates, _inspection) =
            (catalog, viewChoice, status, mapBars.Coordinates, inspection);
        _viewGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _viewLabel, viewChoice }
        };
        _modes.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _modes.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_appModes, 1);
        _modes.Children.Add(_viewGroup);
        _modes.Children.Add(_appModes);
        _viewChoiceToken = viewChoice.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => FitModes());
        _commands = new CommandEnds
        {
            Gap = WorkspaceMetrics.Gap,
            Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset,
                WorkspaceMetrics.Gap - 1),
            Children = { mapBars.Start, mapBars.End }
        };
        _stage = new Border
        {
            Style = (Style)resources["WorkspaceStageStyle"],
            BorderThickness = new Thickness(0),
            Child = views
        };
        // One line under the map: the ring and the status at its start, the map's coordinates at its end.
        (loading.Width, loading.Height) = (16, 16);
        loading.VerticalAlignment = VerticalAlignment.Center;
        status.Style = (Style)resources["ExploreMetadataStyle"];
        _coordinates.Style = status.Style;
        (_coordinates.TextWrapping, _coordinates.TextAlignment) = (TextWrapping.NoWrap, TextAlignment.Right);
        _coordinates.VerticalAlignment = VerticalAlignment.Center;
        _coordinates.ClearValue(TextBlock.FontSizeProperty);
        _statusLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _statusLine.ColumnDefinitions.Add(_statusColumn);
        _statusLine.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(status, 1);
        Grid.SetColumn(_coordinates, 2);
        _statusLine.Children.Add(loading);
        _statusLine.Children.Add(status);
        _statusLine.Children.Add(_coordinates);
        _statusToken = status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => FitStatus());
        FitModes();
        FitStatus();
        AutomationProperties.SetAutomationId(_stage, "World.Viewer");
        AutomationProperties.SetAutomationId(_modes, "World.Modes");
        AutomationProperties.SetAutomationId(_below, "World.Below");
    }

    /// <summary>The Settings page: the view's own settings, then the application's.</summary>
    internal WorldPanelPage Settings { get; } = new(alwaysOffered: true);

    /// <summary>The application's Filters page, without a tab while it is empty.</summary>
    internal WorldPanelPage Filters { get; } = new(alwaysOffered: false);

    /// <summary>The application's Performance page, without a tab while it is empty.</summary>
    internal WorldPanelPage Performance { get; } = new(alwaysOffered: false);

    /// <summary>The Export page: the application's export, or the host's note that the view has none.</summary>
    internal WorldPanelPage Export { get; } = new(alwaysOffered: true);

    /// <summary>The composed page, or null before <see cref="Compose" />.</summary>
    internal MapWorkspace? Workspace { get; private set; }

    /// <summary>The application's part of the modes row, after the 2D/3D choice; null for none.</summary>
    internal FrameworkElement? Modes
    {
        get => _appModesPart;
        set
        {
            _appModesPart = Follow(_appModesPart, value, ref _appModesToken, _appModes, FitModes);
            FitModes();
        }
    }

    /// <summary>The application's part under the map and the panel; null for none.</summary>
    internal FrameworkElement? Below
    {
        get => _belowPart;
        set
        {
            _belowPart = Follow(_belowPart, value, ref _belowToken, _below, FitBelow);
            FitBelow();
        }
    }

    /// <summary>The page's column sizes; they apply when the page is composed.</summary>
    internal WorkspaceColumnSizes? Sizes
    {
        get => _sizes;
        set => _sizes = value ?? DefaultSizes;
    }

    /// <summary>Whether the side panel is unfolded.</summary>
    internal bool IsPanelOpen
    {
        get => Workspace?.IsPanelOpen ?? _panelOpen;
        set
        {
            _panelOpen = value;
            if (Workspace is { } workspace)
            {
                workspace.IsPanelOpen = value;
            }
            else if (!value)
            {
                _pendingPage = null;
            }
        }
    }

    /// <summary>Shows the map's commands and coordinates while the 2D map is on screen.</summary>
    internal bool ShowsMapBars
    {
        set => _commands.Visibility = _coordinates.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Unfolds the side panel and opens a page.</summary>
    /// <param name="page">The page.</param>
    /// <returns>False when the page has no tab now.</returns>
    internal bool Show(MapPanelPage page)
    {
        if (Workspace is { } workspace)
        {
            return workspace.Show(page);
        }

        (_pendingPage, _panelOpen) = (page, true);
        return true;
    }

    /// <summary>Composes the page from the parts, once.</summary>
    /// <param name="window">The window's display language, or null to follow Shared's words in the system language.</param>
    /// <returns>The page, for the host's content.</returns>
    internal MapWorkspace Compose(LocalizationController? window)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Workspace is { } composed)
        {
            return composed;
        }

        var localization = window ?? (_ownLocalization =
            new LocalizationController(new DisplayLanguage(static (culture, pseudo) => SharedStrings.Create(culture, pseudo))));
        _language = localization.Language;
        var workspace = new MapWorkspace(localization, new MapWorkspaceParts
        {
            Modes = _modes,
            Commands = _commands,
            Map = _stage,
            Status = _statusLine,
            List = _catalog,
            ListTitle = _catalog.Title,
            ListName = RenderListTitle,
            ListFooter = _catalog.Count,
            Below = _below,
            Pages = new Dictionary<MapPanelPage, UIElement>
            {
                [MapPanelPage.Settings] = Settings.View,
                [MapPanelPage.Filters] = Filters.View,
                [MapPanelPage.Performance] = Performance.View,
                [MapPanelPage.Inspection] = _inspection,
                [MapPanelPage.Export] = Export.View
            },
            FilledPages = [MapPanelPage.Inspection],
            Sizes = _sizes
        }, AutomationPrefix);
        Workspace = workspace;
        var columns = workspace.Columns;
        AutomationProperties.SetAutomationId(columns.ListSplitter, "World.CatalogSplitter");
        AutomationProperties.SetAutomationId(columns.PanelSplitter, "World.PanelSplitter");
        if (columns.Panel is { } panel)
        {
            AutomationProperties.SetAutomationId(panel, "World.InspectorPanel");
            panel.OpenChanged += OnPanelFolded;
        }

        if (workspace.Tabs is { } tabs)
        {
            AutomationProperties.SetAutomationId(tabs.Pages, "World.Panel.Content");
        }

        if (_pendingPage is { } page)
        {
            workspace.Show(page);
        }

        workspace.IsPanelOpen = _panelOpen;
        _pendingPage = null;
        NameFold();
        if (_strings is { } strings)
        {
            SetStrings(strings);
        }

        return workspace;
    }

    /// <summary>Reads the list's title again, after the application gave the list other words.</summary>
    internal void RenameList()
    {
        Workspace?.RenameList(RenderListTitle);
    }

    /// <summary>Names the page's own parts in the display language.</summary>
    /// <param name="strings">Shared's words in the display language.</param>
    internal void SetStrings(IStringCatalog strings)
    {
        _strings = strings;
        // The choice names itself with the same words.
        _viewLabel.Text = strings.GetString("World.ViewMode");
        if (Workspace is not { } workspace)
        {
            return;
        }

        AutomationProperties.SetName(workspace.Columns.ListSplitter, strings.GetString("World.CatalogSplitter"));
        AutomationProperties.SetName(workspace.Columns.PanelSplitter, strings.GetString("World.PanelSplitter"));
        if (workspace.Tabs is { } tabs)
        {
            AutomationProperties.SetName(tabs.Pages, strings.GetString("World.Panels"));
            // The tab strip is a tab stop of its own and carries the same name.
            if (tabs.Strip.Content is SelectorBar bar)
            {
                AutomationProperties.SetName(bar, strings.GetString("World.Panels"));
            }
        }
    }

    /// <summary>Lets go of the page's groups for contents no longer shown.</summary>
    internal void ForgetPages()
    {
        Settings.Forget();
        Filters.Forget();
        Performance.Forget();
        Export.Forget();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _viewChoice.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, _viewChoiceToken);
        _status.UnregisterPropertyChangedCallback(TextBlock.TextProperty, _statusToken);
        Modes = null;
        Below = null;
        if (Workspace is { } workspace)
        {
            if (workspace.Columns.Panel is { } panel)
            {
                panel.OpenChanged -= OnPanelFolded;
            }

            workspace.Dispose();
        }

        // The pages keep their contents: taking them off while the window closes stopped the application with an
        // access violation, and nothing shows them again after disposal.
        _ownLocalization?.Dispose();
        (_ownLocalization, _language) = (null, null);
    }

    /// <summary>The list's title: the application's words under its captions key in the window's words, or Shared's for worlds.</summary>
    private string RenderListTitle(IStringCatalog catalog) =>
        _catalog.TitleIn(_ownLocalization is null ? catalog : null,
            SharedStrings.Create(catalog.Culture, _language?.IsPseudoLocalized ?? false));

    /// <summary>
    ///     Keeps the panel's fold button under the names the World tab's checks know: Collapse while the panel is open,
    ///     Expand while it is folded.
    /// </summary>
    private void NameFold()
    {
        if (Workspace?.Columns.Panel is { } panel)
        {
            AutomationProperties.SetAutomationId(panel.FoldButton,
                panel.IsOpen ? "World.InspectorPanel.Collapse" : "World.InspectorPanel.Expand");
        }
    }

    private void OnPanelFolded(object? sender, EventArgs args) => NameFold();

    /// <summary>Shows the 2D/3D choice and the application's modes; the row folds while both are hidden.</summary>
    private void FitModes()
    {
        bool choice = _viewChoice.Visibility == Visibility.Visible;
        bool own = _appModesPart is { Visibility: Visibility.Visible };
        _viewGroup.Visibility = choice ? Visibility.Visible : Visibility.Collapsed;
        _appModes.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
        _appModes.Margin = new Thickness(choice && own ? ModesGap : 0, 0, 0, 0);
        _modes.Visibility = choice || own ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Shows the area under the map while the application's part is shown.</summary>
    private void FitBelow() =>
        _below.Visibility = _belowPart is { Visibility: Visibility.Visible } ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gives the status the line's start while it has words; the coordinates take the whole line otherwise.</summary>
    private void FitStatus() =>
        _statusColumn.Width = _status.Text.Length == 0 ? GridLength.Auto : new GridLength(1, GridUnitType.Star);

    /// <summary>Puts an application's part into its place and follows whether it is shown.</summary>
    private static FrameworkElement? Follow(FrameworkElement? former, FrameworkElement? part, ref long token,
        ContentPresenter place, Action fit)
    {
        if (ReferenceEquals(former, part))
        {
            return part;
        }

        former?.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token);
        token = part?.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => fit()) ?? 0;
        place.Content = part;
        return part;
    }
}
