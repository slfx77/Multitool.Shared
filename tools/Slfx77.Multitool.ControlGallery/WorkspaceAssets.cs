// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

using Node = Slfx77.Multitool.ControlGallery.WorkspaceAssetData.Node;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Files, Models, Textures and Audio pages of each tool: the tree, the open folder's tiles, the preview and the Extraction settings.</summary>
internal sealed class WorkspaceAssets : IAsyncDisposable
{
    private readonly LocalizationController _localization;
    private Action<ExtractionScope>? _extract;
    private readonly BrowserSession _session = new();
    private readonly AssetBrowserLayout _layout = new() { UseExploreLayout = true };
    private readonly AssetTreePane _tree = new();
    private readonly AssetLocationBar _location = new();
    private readonly ThumbnailGallery _tiles = new() { RevealUncheckedCheckForSelection = false };
    private readonly BrowserViewSelector _views = new(thumbnailsFirst: true);
    private readonly ImagePreviewControl _picture = new();
    private readonly WorkspaceAssetData _data;
    private readonly string _tool;
    private readonly BrowserFilterController<Tile> _shown = new(static tile => [tile.DisplayName]);
    private readonly BrowserTypeFilterSelection _types = new();
    private readonly BrowserTypeFilterControl _typeFilter = new();
    private TableSort _sort = TableSort.None;
    private WorkspaceVoice? _sound;
    private readonly ThumbnailLoader<Node> _loader;

    private WorkspaceAssets(WorkspaceAssetData data, LocalizationController localization, double scale, string tool)
    {
        (_data, _localization, _tool) = (data, localization, tool);
        _loader = new ThumbnailLoader<Node>(DispatcherQueue.GetForCurrentThread(), (int)Math.Round(128 * scale), scale);
    }

    private sealed class Tile : ThumbnailItem<Node>
    {
        /// <summary>What the tile shows; a container's tree node doesn't have its size.</summary>
        internal required Node Row { get; init; }
        public override string Caption => Row.Caption.Length > 0 ? Row.Caption : Row.Kind;
        public override string Detail => Row.SizeText;
        public override string TypeLabel => Path.GetExtension(Row.Name).TrimStart('.').ToUpperInvariant();
        public override string Badge => string.Empty;
        public override bool IsContainer => Row.Holds;
        public override bool CanRequestThumbnail => Row.Cell is not null;
        public override string AutomationKey => Reference.Path;
    }

    private sealed class Disc(WorkspaceAssetData data, AssetCheckSelection<Node> checks) : IBrowserTreeSource<Node>
    {
        public Node Root => data.Root;
        public bool StartsExpanded => true;
        public string SourceLabel => string.Join('/', data.Path.Select(static step => step.Name));
        public int FileCount => data.Files.Count;
        public int ShownFileCount => data.Files.Count;
        public AssetCheckSelection<Node>? Checks => checks;
        public Node? ListedLevel { get; set; }
        public bool Contains(Node node) => checks.ContainsNode(node);
        public IReadOnlyList<Node> Children(Node node) => [.. node.Children.Where(child => child.IsLevel)];
        public bool HasChildren(Node node) => node.HasLevels || node.Children.Exists(child => child.IsLevel);
        public Node? Parent(Node node) => node.Parent;
        public string Name(Node node) => node.Name;
        public string? Glyph(Node node) => node.Holds ? "\uE7B8" : "\uE8B7";
        public bool IsLevel(Node node) => node.IsLevel;
        public bool CanCheck(Node node) => true;
        public bool CanOpen(Node node) => node.Holds;
    }

    /// <summary>Reads what the concept's page shows and composes the page.</summary>
    /// <param name="site">The concept's folder.</param>
    /// <param name="localization">The window's display language.</param>
    /// <param name="scale">The window's scale, for the thumbnails' pixel size.</param>
    /// <param name="tool">The concept's name for the tool: nv, t2, jimmy or ot.</param>
    /// <param name="tab">files, models, textures, audio, or batch for the files with the Extraction settings open.</param>
    internal static async Task<(WorkspaceAssets Owner, AssetBrowserLayout View)> CreateAsync(string site, LocalizationController localization, double scale, string tool, string tab)
    {
        bool extracts = tab == "batch";
        var owner = new WorkspaceAssets(await WorkspaceAssetData.LoadAsync(site, tool, extracts ? "files" : tab), localization, scale, tool);
        await owner._session.ReplaceAsync(new FolderAssetSource(Path.Combine(site, "nmt-assets")));
        return (owner, await owner.BuildAsync(extracts));
    }

    public async ValueTask DisposeAsync()
    {
        _tree.Unbind();
        _typeFilter.Dispose();
        _shown.Dispose();
        _picture.Clear();
        if (_sound is not null) await _sound.DisposeAsync();
        await _views.DisposeAsync();
        _tiles.Dispose();
        await _loader.DisposeAsync();
        await _layout.DisposeAsync();
        await _session.DisposeAsync();
    }

    private async Task<AssetBrowserLayout> BuildAsync(bool extracts)
    {
        var (root, level, snapshot) = (_data.Root, _data.Level, _session.Current!);
        var checks = new AssetCheckSelection<Node>(snapshot, [root], node => node.Children,
            node => node.Children.Count > 0 ? null : new AssetReference(snapshot.Source.Id, node.Path));
        Tile[] tiles = [.. _data.Files.Select(file => new Tile { DisplayName = file.Name, Reference = file, Row = _data.Shown(file) })];
        foreach (var tile in tiles)
        {
            var node = tile.Reference;
            if (node.Children.Count > 0) tile.BindExportGroupCheck(() => checks.GetState(node), value => checks.SetChecked(snapshot, node, value));
            else tile.BindExportCheck(() => checks.GetState(node) == true, value => checks.SetChecked(snapshot, node, value));
        }

        var strings = SharedStrings.Create(_localization.Language.Culture, _localization.Language.IsPseudoLocalized);
        _tiles.UseExploreTiles();
        _tiles.ViewMode = BrowserViewMode.Thumbnails;
        _views.Initialize(_tiles, strings);
        var results = Results(strings);
        _loader.BeginSession((node, cell, token) => ImageThumbnailFitter.Fit(_data.Cut(_data.Shown(node)), cell, token));
        _tiles.ThumbnailRequested += (_, tile) => { if (tile is Tile { CanRequestThumbnail: true } item) _loader.Request(item); };
        _shown.ReplaceItems(tiles);
        _tiles.ItemsView.ItemsSource = _shown.VisibleItems;

        _tree.Initialize(_localization, "Workspace.Assets");
        _tree.Bind(new Disc(_data, checks) { ListedLevel = level });
        _tree.Reveal(level, unfold: true);
        foreach (var node in _data.Checked) checks.SetChecked(snapshot, node, true);
        // The page lists only the first files, so the count starts from the whole selection's.
        string[] selected = _data.Selected.Split(' ', 2);
        int others = int.Parse(selected[0], NumberStyles.AllowThousands, CultureInfo.InvariantCulture) - checks.SelectedCount;
        Count();
        checks.Changed += (_, _) => Count();
        results.SelectVisible.Click += (_, _) => checks.Apply(snapshot,
            [.. _shown.VisibleItems.Select(tile => new AssetCheckChange<Node>(tile.Reference, !_shown.VisibleItems.All(other => other.IsChecked)))]);
        results.SelectFolder.Click += (_, _) => checks.SetChecked(snapshot, level, true);
        results.Search.TextChanged += (_, _) => Narrow();
        _types.ReplaceOptions(tiles.GroupBy(tile => tile.Row.Kind).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => new BrowserTypeFilterOption(group.Key, group.Key, group.Count())));
        _types.Changed += (_, _) => Narrow();
        _typeFilter.Initialize(_types, _localization, "WorkspaceAssets.Types");
        results.Filter.Flyout = new Flyout { Content = _typeFilter };
        results.Sort.Flyout = BrowserSortMenu.Create(_localization, "WorkspaceAssets",
            [("name", "Workspace.Sort.Name"), ("type", "Workspace.Sort.Type"), ("size", "Workspace.Sort.Size")], () => _sort, Arrange);
        _tree.ShowStatus("Workspace.Assets.Total", _data.Total);
        _tree.OpenRequested += (_, _) => { };
        _tree.UpRequested += (_, _) => { };

        _location.Show(_data.Path, static node => node.Name, static _ => { });
        _location.Note = _data.Scope;
        _layout.UseTreeToolbarButton(results.ToggleTree.Named("Asset tree"));
        _location.Up.Named("Up one level");
        _layout.LocationBar = _location;
        _layout.TreeContent = _tree;
        _layout.GalleryContent = results;
        _layout.PreviewContent = await PreviewAsync();
        var settings = WorkspaceExtraction.Create(_localization, _tool);
        var extraction = new PanelRailPage { CaptionKey = "Workspace.Extraction", Glyph = "\uE713", FillsPane = true, Content = settings };
        _layout.RailPages.Add(extraction);
        _extract = scope =>
        {
            settings.SetCount(ExtractionScope.Opened, 1);
            settings.Scope = scope;
            _layout.ShowRailPage(extraction);
        };
        _layout.BottomCommands = Commands(() =>
        {
            others = 0;
            checks.Clear(snapshot);
        }, () => _extract(ExtractionScope.Checked));
        _layout.Initialize(_localization, null, "WorkspaceAssets");
        if (_data.Focus is not null) _tiles.ItemsView.SelectedItem = tiles.First(tile => tile.Reference == _data.Focus);
        if (extracts) _layout.ShowRailPage(extraction);
        return _layout;

        void Narrow()
        {
            _shown.SetFilter(results.Search.Text, tile => _types.IsSelected(tile.Row.Kind));
            results.Status.Text = _shown.VisibleItems.Count == tiles.Length ? _data.Items : string.Create(CultureInfo.InvariantCulture, $"{_shown.VisibleItems.Count:N0} of {_data.Items}");
            _tiles.ShowNoMatches(_localization, _shown.VisibleItems.Count == 0);
            Count();
        }

        void Arrange(TableSort sort)
        {
            _sort = sort;
            var open = _tiles.ItemsView.SelectedItem;
            IComparer<Tile> order = Comparer<Tile>.Create((a, b) => (sort.Ascending ? 1 : -1) * (sort.ColumnId switch
            {
                "type" => string.Compare(a.Row.Kind, b.Row.Kind, StringComparison.CurrentCultureIgnoreCase),
                "size" => (a.Row.Size ?? 0).CompareTo(b.Row.Size ?? 0),
                _ => string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase)
            }));
            _shown.ReplaceItems(tiles.Order(order).ThenBy(tile => tile.DisplayName, StringComparer.CurrentCultureIgnoreCase));
            if (open is Tile tile && _shown.VisibleItems.Contains(tile)) _tiles.ItemsView.SelectedItem = tile;
        }

        void Count()
        {
            var visible = _shown.VisibleItems;
            int count = visible.Count(tile => tile.IsChecked);
            foreach (var tile in tiles) tile.RefreshExportCheck();
            bool some = count > 0 || visible.Any(tile => tile.ExportCheckState is null);
            results.SelectVisible.IsChecked = !some ? false : count == visible.Count ? true : null;
            results.CheckedStatus.Text = string.Create(CultureInfo.InvariantCulture, $"{checks.SelectedCount + others:N0} {selected[1]}");
        }
    }

    private AssetResultsView Results(IStringCatalog strings)
    {
        var results = new AssetResultsView(_views, _tiles) { FilterLabel = "Filters" };
        results.Shortcuts.SetCaptions(strings);
        results.Search.PlaceholderText = "Search this location";
        results.Sort.Named("Sort").Visibility = Visibility.Visible;
        results.Recursive.Content = "Recursive";
        results.Recursive.Visibility = _data.Recursive is null ? Visibility.Collapsed : Visibility.Visible;
        results.Recursive.IsChecked = _data.Recursive == true;
        results.FoldersHeading.Text = "Folders and containers";
        results.SelectVisible.Content = "Select visible";
        results.SelectVisible.IsThreeState = true;
        results.SelectFolder.Content = "Select all";
        results.Shortcuts.Show(_data.Shortcuts, static place => place.Name, static _ => { }, isContainer: static place => place.IsContainer);
        results.Status.Text = _data.Items;
        return results;
    }

    private static string Text(JsonElement element, string name) => WorkspaceAssetData.Text(element, name);

    private async Task<AssetInspectorView> PreviewAsync()
    {
        var preview = _data.Preview;
        if (Text(preview, "name").Length == 0)
        {
            var folder = AssetInspectorView.ForFolder($"{_data.Level.Name}: {_data.Items}");
            folder.AddSection("Properties", PanelRow.Facts(_data.Facts));
            return folder;
        }
        var page = new AssetInspectorView(Text(preview, "kind"), Text(preview, "name"));
        if (Text(preview, "note") is { Length: > 0 } note) page.Body.Children.Add(PanelRow.Note(note));
        if (Text(preview, "sound") is { Length: > 0 } sound)
        {
            // The recording itself stays with the concept: the sample hums one of the same length.
            string[] length = sound.Split('/')[1].Trim().Split(':');
            _sound = WorkspaceVoice.Create(_localization, int.Parse(length[0], CultureInfo.InvariantCulture) * 60 + double.Parse(length[1], CultureInfo.InvariantCulture), volume: true);
            _sound.View.Volume = .8;
            page.Body.Children.Add(_sound.View);
        }
        else if (preview.GetProperty("stage").ValueKind == JsonValueKind.Array) page.Body.Children.Add(await ModelAsync());
        else if (_data.Picture is { } picture)
        {
            _picture.CommandsBelow = true;
            _picture.SetLocalization(_localization);
            _picture.SetSource(await WorkspaceAssetData.DecodeAsync(picture));
            page.Body.Children.Add(_picture);
            page.Body.Children.Add(new Button { Content = _tool == "jimmy" ? "Export displayed image PNG…" : "Save PNG", HorizontalAlignment = HorizontalAlignment.Stretch });
        }
        var facts = Pairs(preview.GetProperty("facts"));
        if (facts.Length > 0) page.Body.Children.Add(PanelRow.Facts(facts));
        if (_tool == "jimmy" && preview.GetProperty("stage").ValueKind == JsonValueKind.Array)
            page.Body.Children.Add(PanelRow.Check("Include collision volumes", false, "The game never draws these."));
        foreach (var section in preview.GetProperty("sections").EnumerateArray())
            if (Text(section, "title") is { Length: > 0 } title) page.AddDetails(title, section.GetProperty("open").GetBoolean(), [.. Parts(section.GetProperty("parts"))]);
        if (preview.GetProperty("mode").GetBoolean()) page.Body.Children.Add(Modes());
        var actions = WorkspaceTool.Row();
        foreach (var action in preview.GetProperty("actions").EnumerateArray())
        {
            if (action.GetProperty("link").GetBoolean())
            {
                var link = WorkspaceTool.Link(Text(action, "text"));
                link.MinHeight = WorkspaceMetrics.ControlHeight;
                actions.Children.Add(link);
            }
            else
            {
                var button = new Button { Content = Text(action, "text") };
                if (Text(action, "text").StartsWith("Extract this", StringComparison.Ordinal)) button.Click += (_, _) => _extract?.Invoke(ExtractionScope.Opened);
                actions.Children.Add(button);
            }
        }
        page.Body.Children.Add(actions);
        page.AddSection("Properties", PanelRow.Facts(_data.Facts));
        return page;
    }

    private static (string, string)[] Pairs(JsonElement facts) => [.. facts.EnumerateArray().Select(static fact => (fact[0].GetString()!, fact[1].GetString()!))];

    private static SelectorBar Modes()
    {
        var tabs = new SelectorBar { Style = (Style)Application.Current.Resources["WorkspacePanelTabsStyle"], Padding = new Thickness(0) };
        foreach (string name in new[] { "Preview", "Contents" })
            tabs.Items.Add(new SelectorBarItem { Text = name, MinHeight = 32, Style = (Style)Application.Current.Resources["WorkspacePanelTabStyle"] });
        tabs.SelectedItem = tabs.Items[0];
        return tabs;
    }

    /// <summary>The model's picture with the tool's camera and animation commands.</summary>
    private async Task<ModelPreview> ModelAsync()
    {
        var still = new Image { Stretch = Stretch.UniformToFill };
        var pixels = await WorkspaceAssetData.DecodeAsync(_data.Picture!);
        still.Source = BitmapHelper.CreateFromRgba(pixels.Width, pixels.Height, pixels.Pixels.Span);
        var play = new Button { Content = "Play", IsEnabled = false };
        IReadOnlyList<FrameworkElement>[] camera = _tool switch
        {
            "nv" => [[WorkspaceTool.Choice("Front", "Isometric", "Side", "Back", "Top").Named("View"), new Button { Content = "Frame" }, new Button { Content = "Save view as PNG" }]],
            "jimmy" => [[WorkspaceTool.Choice("Front", "Back", "Left", "Right", "Top", "Bottom").Named("View"), WorkspaceTool.Choice("Orbit", "Fly", "Walk").Named("Navigation"), WorkspaceActorSource.Toggle("Wireframe", false)]],
            _ =>
            [
                [WorkspaceTool.Choice("Perspective", "Orthographic").Named("Projection"), new Button { Content = "Frame" }],
                [WorkspaceTool.Choice("Front", "Back", "Left", "Right", "Top").Named("View"), new Button { Content = "Save image" }],
                [
                    new ChoiceButtons(_localization, "Workspace.Navigation",
                        [new WorkspaceChoice("orbit", "Workspace.Navigation.Orbit"), new WorkspaceChoice("fly", "Workspace.Navigation.Fly"), new WorkspaceChoice("walk", "Workspace.Navigation.Walk")], "Preview.Navigation"),
                    ModelPreview.Equal(Turn("\u27F2 90°", "Rotate 90° left"), Turn("90° \u27F3", "Rotate 90° right"))
                ]
            ]
        };
        return new ModelPreview(still,
        [
            .. camera, [WorkspaceTool.Choice("No sequence").Named("Sequence"), play], [new Slider { IsEnabled = false }, new TextBlock()], [PanelRow.Check("Loop", true)]
        ]) { Status = "Drag to orbit · Scroll to zoom" };
    }

    private static Button Turn(string face, string name)
    {
        var button = new Button { Content = face };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    /// <summary>A section's rows: consecutive facts share one block and consecutive commands one line.</summary>
    private static IEnumerable<UIElement> Parts(JsonElement parts)
    {
        var all = parts.EnumerateArray().ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            string type = Text(all[i], "type"), text = Text(all[i], "text");
            int next = i + 1;
            while (next < all.Length && Text(all[next], "type") == type) next++;
            switch (type)
            {
                case "field":
                    yield return PanelRow.Facts([.. all[i..next].Select(static part => (Text(part, "text"), Text(part, "value")))]);
                    i = next - 1;
                    break;
                case "command" when text.Split('\n') is [var name, var detail]:
                    yield return PanelRow.Link(name, static () => { }, detail);
                    break;
                case "command":
                    var line = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap };
                    foreach (var part in all[i..next].TakeWhile(static part => !Text(part, "text").Contains('\n', StringComparison.Ordinal)))
                    {
                        line.Children.Add(new Button { Content = Text(part, "text"), IsEnabled = part.GetProperty("on").GetBoolean() });
                        i++;
                    }
                    i--;
                    yield return line;
                    break;
                case "head":
                    var head = WorkspaceTool.Text(text, strong: true);
                    (head.FontSize, head.Margin) = (13, new Thickness(0, WorkspaceMetrics.Gap, 0, 0));
                    yield return head;
                    break;
                case "check":
                    yield return PanelRow.Check(text, all[i].GetProperty("on").GetBoolean());
                    break;
                case "choice":
                    yield return PanelRow.Entry(text, WorkspaceTool.Choice(Text(all[i], "value")));
                    break;
                case "entry" when text.Length > 22:
                    yield return PanelRow.Above(text, new TextBox { PlaceholderText = Text(all[i], "value") });
                    break;
                case "entry":
                    yield return PanelRow.Entry(text, new TextBox { Text = Text(all[i], "value") });
                    break;
                default:
                    yield return PanelRow.Note(text);
                    break;
            }
        }
    }

    private static Border Commands(Action clear, Action extract)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
        var none = new Button { Content = "Select none" };
        none.Click += (_, _) => clear();
        row.Children.Add(none);
        var chosen = new Button { Content = "Extract selected" };
        chosen.Click += (_, _) => extract();
        row.Children.Add(chosen);
        return new Border
        {
            Child = row, Padding = new Thickness(12, 6, 12, 6), BorderThickness = new Thickness(0, 1, 0, 0)
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }
}
