// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private const string Library = "Review library";
    private const string Sample = "Sample files";
    private const string Meshes = "Fallout - Meshes.bsa";
    private const string Textures = "Fallout - Textures.bsa";

    private sealed class Asset(string kind, string size, string parent) : ThumbnailItem<string>
    {
        public string Kind => kind;
        public ZoneFile? MapFile { get; init; }
        public BethesdaMember? Member { get; init; }
        public string Size => size;
        public string Parent => parent;
        public override string AutomationKey => DisplayName;
        public override string Caption => kind + " · " + size;
        public override string Badge => "";
        public override bool CanRequestThumbnail => MapFile is not null ? MapFile.Zone is not null && Reference.EndsWith(".png", StringComparison.Ordinal) : Member is null ? kind != "Binary" : kind == "Texture";
        public override string NoArtworkGlyph => kind switch
        {
            "Audio" => "\uE8D6", "Video" => "\uE8B2", "Texture" or "Image" => "\uEB9F",
            "Map" => "\uE707", "Mesh" => "\uF158", "XML" or "Papyrus" => "\uE943", _ => "\uE8A5"
        };
    }

    private readonly Asset[] _files =
    [
        new("Mesh", "78 KiB", Meshes) { DisplayName = "lantern01.nif", Reference = Media + "jukeboxclean01-se.webp" },
        new("Texture", "683 KiB", Textures) { DisplayName = "harborsign-large01.dds", Reference = Media + "freeside.png" },
        new("Mesh", "28 KiB", Meshes) { DisplayName = "compass02.nif", Reference = Media + "hamradio02-sw.webp" },
        new("Video", "336.9 MiB", "Video") { DisplayName = "intro.bik", Reference = Media + "intro.png" },
        new("Mesh", "109 KiB", Meshes) { DisplayName = "ticketmachine.nif", Reference = Media + "vendingmachine-sw.webp" },
        new("Texture", "85 KiB", Textures) { DisplayName = "lighthouse_01_n.dds", Reference = Media + "monument.png" },
        new("Image", "298 KiB", "Reference") { DisplayName = "map-640.png", Reference = Revised + "mojave-640.png" },
        new("Audio", "258 KiB", "Sound") { DisplayName = "keeper.wav", Reference = Media + "peaks.json" },
        new("Texture", "171 KiB", Textures) { DisplayName = "ferrytimetable.dds", Reference = Media + "bison.png" },
        new("Binary", "2 KiB", Sample) { DisplayName = "index-tail.bin", Reference = Media + "index-tail.bin" }
    ];

    private readonly ThumbnailGallery _tiles = new();
    private readonly BrowserViewSelector _assetViews = new(thumbnailsFirst: true);
    private ThumbnailLoader<string>? _thumbnails;
    private readonly HashSet<Asset> _checkedFiles = [];
    private readonly PanelRailPage _exportPage = new() { AutomationId = "Gallery.Assets.Export", CaptionKey = "Gallery.Export", Glyph = "\uE74E" };
    private readonly Grid _exportHost = new();
    private readonly Dictionary<string, string> _formats = [];
    private bool _keepPaths = true;
    private bool _expandArchives = true;
    private readonly HashSet<string> _checkedContainers = [];

    private sealed class FileRows<T> : ITableRows<T> where T : class
    {
        public IReadOnlyList<T> Roots { get; private set; } = [];
        public bool CanExpand(T row) => false;
        public ValueTask<IReadOnlyList<T>> ChildrenAsync(T row, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<T>>([]);
        public bool CanCheck(T row) => false;
        public string? CheckBlockedReason(T row) => null;
        public TableStatus? Status(T row) => null;
        public event EventHandler? RowsChanged;

        public void Show(T[] items)
        {
            Roots = items;
            RowsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Assets()
    {
        _tiles.UseExploreTiles();
        _tiles.ViewMode = BrowserViewMode.Thumbnails;
        _tiles.RevealUncheckedCheckForSelection = false;
        var strings = Slfx77.Multitool.Core.Localization.SharedStrings.Create(
            _localization.Language.Culture, _localization.Language.IsPseudoLocalized);
        _assetViews.Initialize(_tiles, strings);
        var location = new AssetLocationBar();
        var rows = new FileRows<Asset>();
        var table = new ItemTable { Visibility = Visibility.Collapsed };
        _tables.Add(table);
        var details = table.Bind<Asset>(
        [
            new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, f => f.Kind)
                { Width = 64, MinWidth = 64, Sortable = false },
            new("name", "Gallery.Column.Name", TableColumnKind.Text, f => f.DisplayName)
                { Star = true, Width = 2, MinWidth = 135, ToolTip = f => f.DisplayName },
            new("kind", "Gallery.Column.Type", TableColumnKind.Text, f => f.Kind) { Width = 76, MinWidth = 64 },
            new("size", "Gallery.Column.Size", TableColumnKind.Text, f => f.Size) { Width = 90, MinWidth = 64 },
            new("folder", "Gallery.Column.Folder", TableColumnKind.Text, f => f.Parent)
                { Star = true, Width = 1, MinWidth = 110, ToolTip = f => f.Parent }
        ], rows, new TableOptions(), _localization, new Dictionary<string, DataTemplate> { ["mark"] = _assets.FileMarkTemplate });
        details.ContextRequested += (_, e) => AddZoneCommand(e.Item, e.Items);
        _tiles.ItemContextRequested += (_, e) =>
        {
            if (e.Tile is Asset file) AddZoneCommand(file, e.Items);
        };
        InstallZoneShortcut();
        var results = new Grid();
        results.Children.Add(_tiles);
        results.Children.Add(table);
        var pane = new AssetResultsView(_assetViews, results) { FilterLabel = "Filter" };
        _tiles.ViewModeChanged += (_, _) =>
        {
            bool list = _tiles.ViewMode == BrowserViewMode.List;
            _tiles.Visibility = list ? Visibility.Collapsed : Visibility.Visible;
            table.Visibility = list ? Visibility.Visible : Visibility.Collapsed;
            if (list) details.SelectedItem = _tiles.ItemsView.SelectedItem as Asset;
        };
        details.SelectionChanged += (_, row) =>
        {
            if (_tiles.ViewMode == BrowserViewMode.List && row is not null)
                _tiles.ItemsView.SelectedItem = row;
        };
        void Activate(Asset file)
        {
            _assets.ShowRailPage(_assets.PreviewPage);
            if (_tiles.ItemsView.SelectedItem != file) _tiles.ItemsView.SelectedItem = file;
            UpdatePlayback();
            if (file.Kind == "Audio") _assetAudio?.Play();
            if (file.Kind == "Video") _assetVideo?.Play();
        }
        details.ItemActivated += (_, row) => Activate(row);
        NameCommand(pane.ToggleTree, "Show or hide folders", "Gallery.Assets.Tree");
        NameCommand(location.Up, "Up one level", "Gallery.Assets.Up");
        pane.Search.PlaceholderText = "Search this location";
        AutomationProperties.SetAutomationId(pane.Search, "Gallery.Assets.Search");
        pane.Recursive.Content = "Recursive";
        pane.Recursive.IsChecked = true;
        pane.FoldersHeading.Text = "Folders and containers";
        pane.SelectVisible.Content = "Select visible";
        pane.Shortcuts.SetCaptions(strings);
        pane.SelectFolder.Content = strings.GetString("Browser.SelectFolderContents");
        AutomationProperties.SetAutomationId(pane.SelectFolder, "Gallery.Assets.SelectAll");
        var help = strings.GetString("Browser.SelectFolderContentsHelp");
        ToolTipService.SetToolTip(pane.SelectFolder, help);
        AutomationProperties.SetHelpText(pane.SelectFolder, help);
        var tree = _assets.CreateFolderTree();
        string current = Sample;
        string type = "All files";
        Asset[] visible = [];
        var nodes = new Dictionary<string, TreeViewNode>();
        string[] children = [Meshes, Textures, "Reference", "Video", "Sound"];
        // Optional review fixture. It leaves the file set unchanged so row positions can be compared.
        if (int.TryParse(Environment.GetEnvironmentVariable("MULTITOOL_DESIGN_ARCHIVES"), out int count) &&
            count is > 0 and <= 10000)
        {
            children = [.. children, .. Enumerable.Range(1, count).Select(i => $"CS_{i:0000}.pak")];
        }
        var parents = new Dictionary<string, string>();
        var labels = new Dictionary<string, string>();
        string root = Library;
        tree.ItemInvoked += (_, e) =>
        {
            if (e.InvokedItem is TreeViewNode { Content: FrameworkElement { Tag: string name } }) NavigateFolder(name);
            else if (e.InvokedItem is FrameworkElement { Tag: string folder }) NavigateFolder(folder);
        };
        _assets.LocationBar = location;
        _assets.TreeContent = tree;
        _assets.TreePanel.HeaderContent = new TextBlock
        {
            Text = "Folders", Margin = new Thickness(10, 0, 0, 0), Style = StyleFor("BodyStrongTextBlockStyle")
        };
        _assets.GalleryContent = pane;
        _assets.UseTreeToolbarButton(pane.ToggleTree);
        _exportPage.Content = _exportHost;
        _assets.RailPages.Add(_exportPage);
        _assets.Initialize(_localization, null, "GalleryAssets");
        _assets.RailPageChanged += (_, _) => UpdatePlayback();
        _assets.PreviewPanel.CollapsedChanged += (_, _) => UpdatePlayback();

        void ResetBrowser()
        {
            ClearAssetPreview();
            _assets.ShowRailPage(_assets.PreviewPage);
            _checkedFiles.Clear();
            _checkedContainers.Clear();
            _previousRun = null;
            type = "All files";
            pane.FilterLabel = "Filter";
            pane.Recursive.IsChecked = true;
            tree.RootNodes.Clear();
            nodes.Clear();
            parents.Clear();
            labels.Clear();
            var source = _assetSource;
            root = _zoneAssets?.Path ?? (source is null ? Library : source.Folder ? source.DirectoryName : source.Source.Name);
            current = root;
            var first = FolderNode(root, root);
            tree.RootNodes.Add(first);
            void Add(string parent, string key, string name)
            {
                parents.Add(key, parent);
                nodes[parent].Children.Add(FolderNode(key, name));
            }
            if (_zoneAssets is { } zones)
            {
                if (zones.Parent != root) Add(root, zones.Parent, zones.Parent);
            }
            else if (source is null)
            {
                Add(root, Sample, Sample);
                foreach (var folder in children) Add(Sample, folder, folder);
                nodes[Sample].IsExpanded = true;
            }
            else
            {
                var pack = source.Source.Name;
                if (source.Folder) Add(root, pack, pack);
                foreach (var path in source.Files.Select(f => f.Parent).Distinct().Order(StringComparer.OrdinalIgnoreCase))
                {
                    string key = "", parent = pack;
                    foreach (var segment in path.Split('/'))
                    {
                        key = key.Length == 0 ? segment : key + "/" + segment;
                        if (!nodes.ContainsKey(key)) Add(parent, key, segment);
                        parent = key;
                    }
                }
                nodes[pack].IsExpanded = true;
            }
            first.IsExpanded = true;
            var menu = new MenuFlyout();
            foreach (string kind in BrowseFiles.Select(f => f.Kind).Distinct().Prepend(type))
            {
                var item = new RadioMenuFlyoutItem { Text = kind, GroupName = "GalleryFileType", IsChecked = kind == type };
                item.Click += (_, _) =>
                {
                    type = kind;
                    pane.FilterLabel = kind == "All files" ? "Filter" : kind;
                    ApplyFilter();
                };
                menu.Items.Add(item);
            }
            pane.Filter.Flyout = menu;
            foreach (var asset in BrowseFiles)
                asset.BindExportCheck(() => _checkedFiles.Contains(asset), value => SetGroup([asset], value));
            pane.Search.Text = "";
            AssetSourceHeader();
            NavigateFolder(_zoneAssets?.Parent ?? (source is null ? Sample : root));
        }
        pane.Search.TextChanged += (_, _) => ApplyFilter();
        pane.Recursive.Click += (_, _) => ApplyFilter();
        location.Up.Click += (_, _) => NavigateFolder(parents.GetValueOrDefault(current, root));
        pane.SelectVisible.Click += (_, _) => SetGroup(visible, !visible.All(_checkedFiles.Contains));
        pane.SelectFolder.Click += (_, _) =>
        {
            // Only selecting an entire container explicitly allows retaining the BSA as one output.
            if (_assetSource is null && _zoneAssets is null)
                foreach (var name in new[] { Meshes, Textures })
                    if (current == name || current == Sample || current == Library) _checkedContainers.Add(name);
            SetGroup(BrowseFiles.Where(file => InFolder(file, true)), true);
        };
        if (HasArtwork)
        {
            _thumbnails = new ThumbnailLoader<string>(_tiles.DispatcherQueue, 192, 1);
            _thumbnails.BeginSession((path, cell, token) =>
            {
                if (_assetSource is { } archive && path.StartsWith("archive/", StringComparison.Ordinal) &&
                    archive.Files.FirstOrDefault(f => f.Reference == path)?.Member is { HasTexture: true } texture)
                {
                    using var input = new MemoryStream(texture.ReadTexture(archive.Data), writable: false);
                    return ImageThumbnailFitter.Fit(DdsImageDecoder.Decode(input, cancellationToken: token), cell, token);
                }
                var source = Path.Combine(_artwork!, path);
                if (path.EndsWith("peaks.json", StringComparison.Ordinal)) return Waveform(source, cell);
                using var file = File.OpenRead(source);
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(file, 4096 * 4096, 4096, token), cell, token);
            });
            _tiles.ThumbnailRequested += (_, tile) =>
            {
                if (tile is Asset { CanRequestThumbnail: true } asset) _thumbnails.Request(asset);
            };
        }
        _tiles.ItemsView.SelectionChanged += (_, _) => ShowAsset(_tiles.ItemsView.SelectedItem as Asset);
        _tiles.ItemActivated += (_, row) => { if (row is Asset file) Activate(file); };
        _resetAssets = ResetBrowser;
        ResetBrowser();

        TreeViewNode FolderNode(string key, string name)
        {
            var row = pane.Shortcuts.CreateLocationLabel(name, 13);
            row.Tag = key;
            row.Margin = new Thickness(name is Sample or Library ? -7 : -12, 0, 0, 0);
            AutomationProperties.SetName(row, name);
            ToolTipService.SetToolTip(row, name);
            var node = new TreeViewNode { Content = row };
            nodes.Add(key, node);
            labels.Add(key, name);
            return node;
        }

        void NavigateFolder(string name)
        {
            current = name;
            var path = new Stack<string>();
            path.Push(name);
            while (parents.TryGetValue(path.Peek(), out var parent))
            {
                nodes[parent].IsExpanded = true;
                path.Push(parent);
            }
            tree.SelectedNode = nodes[name];
            location.Up.IsEnabled = name != root;
            location.Path.Children.Clear();
            foreach (var part in path)
            {
                if (location.Path.Children.Count > 0)
                    location.Path.Children.Add(new FontIcon { Glyph = "\uE76C", FontSize = 10, Opacity = .6 });
                var crumb = Command(labels[part], () => NavigateFolder(part));
                crumb.Style = StyleFor("SubtleButtonStyle");
                location.Path.Children.Add(crumb);
            }
            var folders = parents.Where(pair => pair.Value == current).Select(pair => pair.Key).ToArray();
            pane.Folders.Visibility = folders.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            pane.Shortcuts.Show(folders, folder => labels[folder], NavigateFolder,
                automationIdPrefix: "Gallery.Assets.Folder.");
            ApplyFilter();
        }

        bool InFolder(Asset file, bool recurse)
        {
            var key = file.Parent;
            if (key == current) return true;
            while (recurse && parents.TryGetValue(key, out var parent))
            {
                if (parent == current) return true;
                key = parent;
            }
            return false;
        }

        void ApplyFilter()
        {
            var old = _tiles.ItemsView.SelectedItem as Asset;
            visible = BrowseFiles.Where(file => InFolder(file, pane.Recursive.IsChecked == true) &&
                (type == "All files" || file.Kind == type) &&
                ($"{file.DisplayName} {file.Kind} {file.Parent}").Contains(pane.Search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            rows.Show(visible);
            _tiles.ItemsView.ItemsSource = visible;
            _tiles.ItemsView.SelectedItem = old is not null && visible.Contains(old) ? old :
                visible.FirstOrDefault(file => file.MapFile?.Name == _revealZoneFile) ?? visible.FirstOrDefault();
            if (_tiles.ViewMode == BrowserViewMode.List) details.SelectedItem = _tiles.ItemsView.SelectedItem as Asset;
            if (visible.Length == 0) ShowAsset(null);
            ShowSelection();
        }

        void SetGroup(IEnumerable<Asset> files, bool value)
        {
            foreach (var file in files)
            {
                if (value) _checkedFiles.Add(file);
                else
                {
                    _checkedFiles.Remove(file);
                    _checkedContainers.Remove(file.Parent);
                }
                file.RefreshExportCheck();
            }
            ShowSelection();
        }

        void ShowSelection()
        {
            int count = visible.Count(_checkedFiles.Contains);
            pane.SelectVisible.IsEnabled = visible.Length != 0;
            pane.SelectVisible.IsChecked = count == 0 ? false : count == visible.Length ? true : null;
            pane.Status.Text = $"{visible.Length} files · {pane.Shortcuts.Count} locations" +
                (_assetSource is { } a && a.Source.Count > a.Files.Length ? " · " + a.Scope : "");
            pane.CheckedStatus.Text = $"{_checkedFiles.Count} selected";
            ShowExport();
        }
    }

    private static void NameCommand(Button button, string name, string id)
    {
        AutomationProperties.SetAutomationId(button, id);
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
    }

    private static DecodedImage Waveform(string path, int width)
    {
        var peaks = System.Text.Json.JsonSerializer.Deserialize<double[]>(File.ReadAllBytes(path))!;
        int height = width * 3 / 5;
        byte[] pixels = new byte[width * height * 4];
        for (int x = 0; x < width; x++)
        {
            double peak = peaks[x * peaks.Length / width];
            for (int y = 0; y < height; y++)
            {
                int i = 4 * (y * width + x);
                bool bar = Math.Abs(y - height / 2) <= peak * height * .49;
                pixels[i] = bar ? (byte)128 : (byte)32;
                pixels[i + 1] = bar ? (byte)208 : (byte)47;
                pixels[i + 2] = bar ? (byte)210 : (byte)52;
                pixels[i + 3] = 255;
            }
        }
        return new DecodedImage(width, height, pixels);
    }
}
