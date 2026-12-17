using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Shell;
using Slfx77.Multitool.WinUI.Workflows;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Connects the reviewed sample data to Shared's shell, Data tabs and retained workspaces.</summary>
internal sealed partial class ExploreGallery : IAsyncDisposable
{
    private const string Game = "Fallout: New Vegas";
    private readonly ApplicationShell _shell;
    private readonly LocalizationController _localization;
    private readonly ExploreShell _explore = new();
    private readonly DataTabHost _tabs = new();
    private readonly List<BrowserWorkspace> _workspaces = [];
    private readonly AssetBrowserLayout _assets = new() { UseExploreLayout = true };
    private readonly NavigationViewItem _studio = new() { Icon = new FontIcon { Glyph = "\uE809" } };
    private readonly Examples _data = Read<Examples>("ExploreExamples");
    private readonly string? _artwork = Environment.GetEnvironmentVariable("MULTITOOL_DESIGN_PUBLIC");
    private readonly object? _actions;
    private FrameworkElement? _mesh;
    private bool _galleryClosing;

    private sealed record Examples(Table[] Tables, Terminal[] Terminals, Dictionary<string, GoodspringsTopic> Topics, string[][] Findings);
    private sealed record Table(string Label, string[] Columns, Row[] Rows);
    private sealed record Row(string[] Cells, string Title, string Subtitle, string[][] Fields);
    private sealed record Terminal(string Title, string Subtitle, string[] Pages, string[][] Fields);

    public Grid View { get; } = new() { Visibility = Visibility.Collapsed };
    public bool HasArtwork => Directory.Exists(_artwork);
    public NavigationViewItem DataItem { get; }

    public ExploreGallery(ApplicationShell shell, LocalizationController localization, ActorBrowserPreview actors, Window window)
    {
        _actorBrowser = actors;
        actors.OpenRecord = form =>
        {
            if (_tabs.TrySelect("Records")) { _openActorRecord?.Invoke(form); }
        };
        actors.OpenInventoryItem = (form, item) =>
        {
            if (_tabs.TrySelect("Records")) { _openInventoryItem?.Invoke(form, item); }
        };
        _shell = shell;
        _localization = localization;
        _actions = shell.TitleActions;
        _picker = new WindowWorkflowServices(window, _localization, _ => { }, (_, _) => { }, (_, _) => { });
        _header.SourceLabel = Game;
        _header.PlatformLabel = "PC";
        _header.Toolbar = SourceCommands(window);
        _explore.SourceHeader = _header;
        shell.MountExploreNavigation(_explore);
        DataItem = _explore.SelectedNavigationItem;
        localization.Bind(shell.ExploreNavigationItem, ContentControl.ContentProperty, "Gallery.Tools");
        shell.ExploreNavigationItem.Icon = new FontIcon { Glyph = "\uE74C" };
        localization.Bind(_studio, ContentControl.ContentProperty, "Gallery.Mesh");
        AutomationProperties.SetAutomationId(_studio, "Gallery.Mesh");
        shell.ExploreNavigationItem.MenuItems.Insert(0, _studio);
        RegisterSamples();
        RegisterApplications();

        _tabs.Initialize(localization);
        var reports = ReportSample("data", _tabs);
        reports.Open("master");
        _tabs.SetTabs([
            new("Records", "Data.Tab.Records", () => Records(ScriptTables(TerminalTables(Read<Table[]>("RecordTables"))), "Records", "Record types")),
            new("Layouts", "Data.Tab.Layouts", Layouts),
            new("Dialogue", "Data.Tab.Dialogue", Dialogue),
            new("Actors", "Data.Tab.Actors", () => actors.View),
            new("Unused", "Gallery.Unused", Unused),
            reports.Tab
        ]);
        _tabs.TrySelect("Actors");
        _tabs.SelectionChanged += (_, _) =>
        {
            UpdateTerminalHeader();
            if (_tabs.SelectedKey != "Unused") { _findings?.Pause(); }
        };
        _explore.DataContent = _tabs;
        _explore.AssetsContent = _assets;
        _pages.Children.Add(_explore);
    }

    private SourceToolbar SourceCommands(Window window)
    {
        const string sample = "FalloutNV.esm";
        var notice = new InfoBar();
        var toolbar = new SourceToolbar { SourcePath = sample, ContextContent = notice };
        toolbar.SetLocalization(_localization, "Gallery.Toolbar.Empty", sourceNameKey: "Gallery.Toolbar.Path");
        var picker = new WindowWorkflowServices(window, _localization, _ => { }, (_, _) => { },
            (_, error) => ShowError(error));
        toolbar.AddCommand("Gallery.Toolbar.File", "Explore.OpenFile", new SymbolIcon(Symbol.OpenFile),
            async (sender, _) => await ChooseAsync((FrameworkElement)sender, folder: false));
        toolbar.AddCommand("Gallery.Toolbar.Folder", "Explore.OpenFolder", new SymbolIcon(Symbol.Folder),
            async (sender, _) => await ChooseAsync((FrameworkElement)sender, folder: true));
        if (Plugins is not null)
        {
            _orderCommand = toolbar.AddCommand("Gallery.Toolbar.LoadOrder", "Explore.LoadOrder",
                new SymbolIcon(Symbol.List), async (_, _) =>
                {
                    if (await EditOrderAsync(View.XamlRoot, _exploreOrder, false) is not { } result) return;
                    _exploreOrder = result;
                    notice.Severity = InfoBarSeverity.Informational;
                    notice.Message = PreviewOrder(Plugins, result).Message + "\nThe gallery uses the bundled New Vegas views.";
                    notice.IsOpen = result.Files.Length > 0 || result.Csv.Length > 0;
                });
        }
        notice.Closed += (_, _) =>
        {
            toolbar.SourcePath = sample;
            if (_assetSource is not null || _zoneAssets is not null) AssetSourceHeader();
            if (_orderCommand is not null) _orderCommand.IsEnabled = true;
            UpdateTerminalHeader();
        };
        return toolbar;

        void ShowError(Exception error)
        {
            notice.Severity = InfoBarSeverity.Error;
            notice.Message = error.Message;
            notice.IsOpen = true;
        }

        async Task ChooseAsync(FrameworkElement anchor, bool folder)
        {
            if (_pathBeforeMap is not null && _mapSource == "ot" && _oregonMap is not null)
            {
                _oregonMap.PickSource(anchor, folder);
                return;
            }

            if (LevelMapPicker(anchor, folder, () => BrowseAsync(folder)) ||
                TravelMapPicker(anchor, folder, () => BrowseAsync(folder)))
            {
                return;
            }
            if (DialoguePicker(anchor, folder, () => BrowseAsync(folder))) return;
            if (TerminalPicker(anchor, folder, () => BrowseAsync(folder))) return;
            if (AssetPicker(anchor, folder, () => BrowseAsync(folder), ShowError)) return;
            await BrowseAsync(folder);
        }

        async Task BrowseAsync(bool folder)
        {
            toolbar.IsEnabled = false;
            try
            {
                var path = folder ? await picker.PickFolderAsync() : await picker.PickFileAsync(["*"]);
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                toolbar.SourcePath = path;
                if (_orderCommand is not null) _orderCommand.IsEnabled = false;
                notice.Severity = InfoBarSeverity.Informational;
                notice.Message = _localization.Language.Catalog.GetString("Gallery.Toolbar.Preview");
                notice.IsOpen = true;
            }
            catch (Exception error)
            {
                ShowError(error);
            }
            finally
            {
                toolbar.IsEnabled = true;
            }
        }
    }

    private static T Read<T>(string name)
    {
        using var stream = typeof(ExploreGallery).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException(name);
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web)!;
    }

    public bool Navigate(object? item)
    {
        item = ResolveApplicationPage(item);
        if (item is NavigationViewItem link)
        {
            var panel = _panelItems.GetValueOrDefault(link).Key;
            if (panel is "reports" or "bmt-views" || link.Tag is "actors")
            {
                RestoreDataTabs();
                if (panel == "bmt-views")
                {
                    _tabs.TrySelect("Dialogue");
                    ShowDialogueSource(DialogueSources.Single(s => s.Modes[0] == "Views"), false);
                }
                else
                {
                    LeaveSkyrim();
                    _tabs.TrySelect(panel == "reports" ? "Reports" : "Actors");
                }
                _shell.Navigation.SelectedItem = DataItem;
                item = DataItem;
            }
        }

        bool studio = ReferenceEquals(item, _studio);
        _fromMap = _application == PreviewApp.Bethesda && _explore.SelectedView == "maps";
        bool active = _explore.TrySelectView(item);
        if (active && _explore.SelectedView == "assets" && _assets.GalleryContent is null) Assets();
        if (active && _explore.SelectedView == "maps")
        {
            if ((_assetSource is not null || _zoneAssets is not null || _showingFallout3 || _terminalFolder || _booksActive || _travelsActive || _wasDialogue) && _pathBeforeMap is null) _header.Toolbar!.SourcePath = "FalloutNV.esm";
            if (_application == PreviewApp.Bethesda && _pendingTour is null && _zoneAssets is { } files)
            {
                _lastMap[_application] = files.Game.Id;
            }
            if (_application == PreviewApp.Bethesda && _pendingTour is not null)
            {
                _lastMap[_application] = _pendingTour;
            }
            _explore.MapsContent ??= Maps();
            if (_mapPicker is not null) _mapPicker.SelectedIndex = Array.IndexOf(MapCodes, _lastMap[_application]);
            if (_application == PreviewApp.Bethesda && _pendingTour is null) ApplyZoneSelection();
            if (_pendingTour == _mapSource)
            {
                if (_pendingCell is not null && _tours.TryGetValue(_mapSource, out var tour))
                {
                    tour.FromSave(_pendingCell);
                }
                _pendingTour = _pendingCell = null;
            }
        }
        ShowMapSource(active && _explore.SelectedView == "maps");
        if (active && _explore.SelectedView == "assets")
        {
            if (_application == PreviewApp.Bethesda) RestoreZoneSource();
            AssetSourceHeader();
        }
        else if (active && _explore.SelectedView == "data" && (_assetSource is not null || _zoneAssets is not null))
        {
            _header.SourceLabel = Game;
            _header.PlatformLabel = "PC";
            _header.Toolbar!.SourcePath = "FalloutNV.esm";
        }
        UpdateTerminalHeader();
        if (studio && _mesh is null)
        {
            _mesh = Mesh();
            _pages.Children.Add(_mesh);
        }
        if (_mesh is not null) _mesh.Visibility = studio ? Visibility.Visible : Visibility.Collapsed;
        _explore.SetHostActive(active);
        UpdateDialogueVoice();
        if (!active || _explore.SelectedView != "data") { _findings?.Pause(); }
        UpdatePlayback();
        _explore.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        bool sample = SelectSample(item);
        bool visible = active || studio || sample || ReferenceEquals(item, _shell.SettingsNavigationItem);
        View.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _shell.TitleActions = visible ? null : _actions;
        _shell.StatusElement.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        _shell.SourceLabel = studio ? Game : string.Empty;
        return visible;
    }

    private BrowserWorkspace Workspace(string name, string browserTitle, string detailsTitle,
        double? browserShare = null, double? inspectorShare = null, bool hasInspector = true)
    {
        var view = BrowserWorkspace.CreateExploreWorkspace();
        if (!hasInspector) view.HasInspector = false;
        if (browserShare is { } share)
        {
            view.InitialBrowserWidth = new GridLength(share, GridUnitType.Star);
        }

        if (inspectorShare is { } inspector)
        {
            view.InitialInspectorWidth = new GridLength(inspector, GridUnitType.Star);
        }

        view.BrowserHeader = Label(browserTitle, "BodyStrongTextBlockStyle");
        view.InspectorHeader = Label(detailsTitle, "ExploreSectionHeadingStyle");
        view.Initialize(_localization, "Explore.Data", "SceneInspection.Details", "Gallery." + name);
        _workspaces.Add(view);
        return view;
    }

    private static Style StyleFor(string key) => (Style)Application.Current.Resources[key];

    private static TextBlock Label(string text, string style = "BodyTextBlockStyle") =>
        new() { Style = StyleFor(style), Text = text, TextWrapping = TextWrapping.Wrap };

    private static ScrollViewer Scroll(UIElement element) => new()
    {
        Content = element, HorizontalScrollMode = ScrollMode.Disabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private static Grid WithToolbar(FrameworkElement toolbar, FrameworkElement body)
    {
        var grid = new Grid { RowSpacing = 10 };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(body, 1);
        grid.Children.Add(toolbar);
        grid.Children.Add(body);
        return grid;
    }

    private static ListView Picker(IEnumerable<string> labels, Action<int> select)
    {
        var list = new ListView();
        foreach (string label in labels)
        {
            var item = new ListViewItem { Content = Label(label), Padding = new Thickness(10, 6, 8, 6) };
            AutomationProperties.SetName(item, label);
            list.Items.Add(item);
        }
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0) select(list.SelectedIndex);
        };
        return list;
    }

    private static Button Command(string label, Action action)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) => action();
        return button;
    }

    private static void Inspect(BrowserWorkspace view, string title, string subtitle, IEnumerable<string[]> fields)
    {
        view.InspectorHeader = Label(title, "ExploreSectionHeadingStyle");
        var details = new StackPanel();
        var caption = Label(subtitle, "ExploreMetadataStyle");
        caption.Margin = new Thickness(0, 6, 0, 12);
        details.Children.Add(caption);
        foreach (var field in fields) details.Children.Add(ExplorePropertyRow.Text(field[0], field[1]));
        view.InspectorContent = Scroll(details);
    }

    private FrameworkElement Picture(string path, string description)
    {
        if (!HasArtwork || !File.Exists(Path.Combine(_artwork!, path)))
            return Label(description, "ExploreMetadataStyle");
        var image = new Image
        {
            Source = new BitmapImage(new Uri(Path.Combine(_artwork!, path))), Stretch = Stretch.Uniform
        };
        AutomationProperties.SetName(image, description);
        return image;
    }

    public async ValueTask DisposeAsync()
    {
        _galleryClosing = true;
        CloseDialogueVoice();
        if (_findings is not null) { await _findings.DisposeAsync(); }
        _orderDialog?.Hide();
        ++_bookRequest;
        await _openingBooks;
        if (_books is not null) await _books.DisposeAsync();
        ++_assetRequest;
        _assetOutput?.Cancel();
        await Task.WhenAll(_openingAssets, _savingAssets);
        _operationPlayback.Cancel();
        await DisposeToolsAsync();
        _catalogExport?.Cancel();
        _ddxJob?.Cancel();
        await _ddxWork;
        _preJob?.Cancel();
        await _preWork;
        _bsaJob?.Cancel();
        await _bsaWork;
        if (_omtRecovery is not null) { await _omtRecovery.DisposeAsync(); }
        await _hashLoad;
        _hashImage?.Clear();
        if (_nmtMesh is not null) await _nmtMesh.DisposeAsync();
        if (_scripts is not null) await _scripts.DisposeAsync();
        if (_aweScripts is not null) await _aweScripts.DisposeAsync();
        foreach (var pane in _reportPanes) await pane.DisposeAsync();
        await _catalogWork;
        if (_catalogTableHost is not null)
        {
            Slfx77.Multitool.WinUI.Tables.FileTableBehavior.SetProjectionChangedHandler(_catalogTableHost, null);
            Slfx77.Multitool.WinUI.Tables.FileTableBehavior.SetIsEnabled(_catalogTableHost, false);
        }
        if (_catalogContents is not null) await _catalogContents.DisposeAsync();
        if (_decodedRecords is not null) await _decodedRecords.DisposeAsync();
        if (_oregonRecords is not null) await _oregonRecords.DisposeAsync();
        if (_worldSample is not null) await _worldSample.DisposeAsync();
        foreach (var pane in _zonePanes.Values)
        {
            pane.Dispose();
        }
        foreach (var tour in _tours.Values)
        {
            tour.Dispose();
        }
        if (_oregonMap is not null) await _oregonMap.DisposeAsync();
        if (_hangar is not null) await _hangar.DisposeAsync();
        if (_worldzone is not null) await _worldzone.DisposeAsync();
        if (_cartridge is not null) await _cartridge.DisposeAsync();
        if (_advance is not null) await _advance.DisposeAsync();
        if (_aweMeshes is not null) await _aweMeshes.DisposeAsync();
        if (_aweTextures is not null) await _aweTextures.DisposeAsync();
        if (_aweSounds is not null) await _aweSounds.DisposeAsync();
        if (_cabinet is not null) await _cabinet.DisposeAsync();
        if (_neversoftFiles is not null) await _neversoftFiles.DisposeAsync();
        if (_oregonAssets is not null) await _oregonAssets.DisposeAsync();
        if (_mobileHost is not null)
        {
            await _mobileHost.DisposeAsync();
            await _mobileLoad;
        }
        _levelPanels?.Dispose();
        _gridPanels?.Dispose();
        _roomPanels?.Dispose();
        _aweReviewChapters?.SetActive(false);
        if (_aweWorldHost is not null)
        {
            await _aweWorldHost.DisposeAsync();
            await _aweWorldLoad;
            _aweWorldGraphics?.Dispose();
        }
        foreach (var table in _tables) table.Dispose();
        if (_recoveryHex is not null) await _recoveryHex.DisposeAsync();
        foreach (var workspace in _workspaces) workspace.Dispose();
        ClearAssetPreview();
        ReleaseExportClip();
        await _releasePreview;
        await _assetViews.DisposeAsync();
        _tiles.Dispose();
        if (_thumbnails is not null) await _thumbnails.DisposeAsync();
        await _assets.DisposeAsync();
    }
}
