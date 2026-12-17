// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Documents;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private NeversoftFilesPane? _neversoftFiles;

    private FrameworkElement NeversoftFiles()
    {
        if (_artwork is null) return MissingModel();
        var path = Path.Combine(_artwork, "demo", "models", "neversoft-files");
        if (!File.Exists(Path.Combine(path, "catalog.json"))) return MissingModel();
        _neversoftFiles = new NeversoftFilesPane(this, path);
        return _neversoftFiles.View;
    }

    private sealed record CdCatalog(string Sha256, int Length, CdEntry[] Files);
    private static async Task<byte[]> ReadCdBytesAsync(string directory, CdCatalog catalog)
    {
        await using var file = File.OpenRead(Path.Combine(directory, "payload.gz"));
        await using var packed = new GZipStream(file, CompressionMode.Decompress);
        using var output = new MemoryStream();
        await packed.CopyToAsync(output);
        var data = output.ToArray();
        if (data.Length != catalog.Length || Convert.ToHexStringLower(SHA256.HashData(data)) != catalog.Sha256)
            throw new InvalidDataException("The Neversoft sample data did not match its catalog.");
        return data;
    }

    private sealed record CdTexture(string Id, string Hash, int Width, int Height, int Colors, int Pitch, int Palette, int Start);
    private sealed record CdSound(string Name, int Start, int End, int Rate);
    private sealed record CdEntry(string Path, int Offset, int Size, string? Loose, int Width, int Height,
        string? Sha256, CdTexture[]? Textures, CdSound[]? Sounds)
    {
        public CdTexture? Image { get; init; }
        public bool CanEnter => Kind == "Archive" || Textures is { Length: > 1 };
        public string Name => System.IO.Path.GetFileName(Path);
        public string Parent => Path[..Path.LastIndexOf('/')];
        public string Kind => Image != null ? "Texture" : System.IO.Path.GetExtension(Name) switch
        {
            ".pre" => "Archive", ".vab" => "Audio", ".trg" => "Script", ".bmp" => "Texture",
            ".rle" => "Image", ".psx" when Name == "skhan.psx" => "Level", ".psx" => "Model", _ => "File"
        };
        public string? Model => Name switch
        {
            "skhan.psx" => "thps2-hangar-skhan-psx",
            "barrel.psx" => "thps2-equipsel-barrel-psx",
            "truck.psx" => "thps2-equipsel-truck-psx",
            _ => null
        };
    }

    private sealed class CdTile : ThumbnailItem<CdEntry>
    {
        public CdTile? Container { get; init; }
        public CdTile Original => Container ?? this;
        public override string Caption => Reference.Image is { } t ? $"Texture · {t.Width} × {t.Height} · {Container?.DisplayName}" :
            $"{Reference.Kind} · {Reference.Size:N0} bytes";
        public override string Badge => "";
        public override bool CanRequestThumbnail => Reference.Kind is "Texture" or "Image" || Reference.Model != null || Reference.Textures is { Length: > 0 };
        public override string AutomationKey => Reference.Path;
    }

    private sealed partial class NeversoftFilesPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly string _path;
        private readonly AssetBrowserLayout _layout = new() { UseExploreLayout = true };
        private readonly ThumbnailGallery _tiles = new() { RevealUncheckedCheckForSelection = false };
        private readonly BrowserViewSelector _views = new(thumbnailsFirst: true);
        private readonly FileRows<CdTile> _rows = new();
        private readonly ItemTable _table = new() { Visibility = Visibility.Collapsed };
        private readonly ItemTableBinding<CdTile> _details;
        private readonly AssetResultsView _results;
        private readonly AssetLocationBar _location = new();
        private readonly StackPanel _tree = Column();
        private readonly TextBlock _title = Label("", "ExploreSectionHeadingStyle");
        private readonly TextBlock _info = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _feedback = Label("", "ExploreMetadataStyle");
        private readonly CheckBox _expand = new() { Content = "Recursively extract archives" };
        private readonly ImagePreviewControl _picture = new();
        private readonly AssetContentView _bytes = new();
        private readonly Button _extract = new() { Content = "Extract selected" };
        private readonly HashSet<CdTile> _checked = [];
        private readonly ThumbnailLoader<CdEntry> _loader;
        private readonly SourceToolbar _source;
        private readonly ExplorePageHeader _header;
        private readonly MenuFlyout _archives = new();
        private readonly Task _loading;
        private CdTile[] _all = [], _visible = [];
        private byte[] _data = [];
        private string _root = "t2", _current = "t2", _kind = "";
        private bool _updating, _closed;
        private CdTile? _focus;
        private Task _export = Task.CompletedTask;
        private CancellationTokenSource? _job;
        public FrameworkElement View { get; }

        public NeversoftFilesPane(ExploreGallery gallery, string path)
        {
            _gallery = gallery;
            _path = path;
            (_header, _source) = gallery.SampleSource("PS1");
            View = WithToolbar(_header, _layout);
            var file = _source.AddCommand("Gallery.Toolbar.File", "Nmt.Files.Archive", new SymbolIcon(Symbol.OpenFile), (_, _) => { });
            file.Flyout = _archives;
            var folder = _source.AddCommand("Gallery.Toolbar.Folder", "Nmt.Files.Folder", new SymbolIcon(Symbol.Folder), (_, _) => { });
            var folders = new MenuFlyout();
            AddChoice(folders, "THPS2 / CD", () => Open("t2"));
            AddChoice(folders, "Spider-Man / CD", () => Open("sm"));
            folder.Flyout = folders;
            _source.AddCommand("Gallery.Toolbar.Refresh", "Nmt.Files.Refresh", new SymbolIcon(Symbol.Refresh), (_, _) => Open(_root));
            _tiles.UseExploreTiles();
            _tiles.ViewMode = BrowserViewMode.Thumbnails;
            var strings = Slfx77.Multitool.Core.Localization.SharedStrings.Create(gallery._localization.Language.Culture,
                gallery._localization.Language.IsPseudoLocalized);
            _views.Initialize(_tiles, strings);
            _details = _table.Bind<CdTile>(
            [
                new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, t => t.Reference.Kind) { Width = 52, Sortable = false },
                new("name", "Gallery.Column.Name", TableColumnKind.Text, t => t.DisplayName) { Star = true, MinWidth = 130 },
                new("type", "Gallery.Column.Type", TableColumnKind.Text, t => t.Reference.Kind) { Width = 97 },
                new("size", "Gallery.Column.Size", TableColumnKind.Bytes, t => t.Reference.Size) { Width = 92 },
                new("folder", "Gallery.Column.Folder", TableColumnKind.Text, t => t.Reference.Parent == _current ? "" :
                    Path.GetFileName(t.Reference.Parent)) { Width = 112 }
            ], _rows, new TableOptions(), gallery._localization,
                new Dictionary<string, DataTemplate> { ["mark"] = _layout.FileMarkTemplate });
            var surface = new Grid();
            surface.Children.Add(_tiles);
            surface.Children.Add(_table);
            _results = new AssetResultsView(_views, surface) { FilterLabel = "Filters" };
            _results.Shortcuts.SetCaptions(strings);
            _results.Search.PlaceholderText = "Search this location";
            AutomationProperties.SetAutomationId(_results.Search, "Nmt.Files.Search");
            _results.Recursive.Content = "Recursive";
            _results.FoldersHeading.Text = "Folders and containers";
            _results.SelectVisible.Content = "Select visible";
            _results.SelectFolder.Content = "Select all";
            _results.SelectFolder.Click += (_, _) => Mark(Rows(true), true);
            _results.SelectVisible.Click += (_, _) => Mark(_visible, !_visible.All(t => _checked.Contains(t.Original)));
            _results.Search.TextChanged += (_, _) => Filter();
            _results.Recursive.Click += (_, _) => Filter();
            _layout.UseTreeToolbarButton(_results.ToggleTree);
            _layout.LocationBar = _location;
            _layout.TreePanel.HeaderContent = Label("Asset tree", "BodyStrongTextBlockStyle");
            _layout.TreeContent = Scroll(_tree);
            _layout.GalleryContent = _results;
            InitializePreview(gallery);
            AutomationProperties.SetAutomationId(_title, "Nmt.Files.SelectedName");
            _location.Up.Click += (_, _) =>
            {
                if (_current != _root) Enter(_current[.._current.LastIndexOf('/')]);
            };
            _extract.Click += (_, _) => { if (_job is null) _export = ExportAsync(); };
            _tiles.ViewModeChanged += (_, _) =>
            {
                bool list = _tiles.ViewMode == BrowserViewMode.List;
                _tiles.Visibility = list ? Visibility.Collapsed : Visibility.Visible;
                _table.Visibility = list ? Visibility.Visible : Visibility.Collapsed;
                if (list) _details.SelectedItem = _focus;
            };
            _tiles.ItemsView.SelectionChanged += (_, _) =>
            {
                if (!_updating && _tiles.ItemsView.SelectedItem is CdTile tile) Preview(tile);
            };
            _details.SelectionChanged += (_, tile) =>
            {
                if (!_updating && tile != null && _tiles.ViewMode == BrowserViewMode.List) Preview(tile);
            };
            _tiles.ItemActivated += (_, tile) => { if (tile is CdTile entry) Activate(entry); };
            _table.DoubleTapped += (_, _) => { if (_focus != null) Activate(_focus); };
            _loader = new ThumbnailLoader<CdEntry>(_tiles.DispatcherQueue, 192, 2);
            _tiles.ThumbnailRequested += (_, tile) => { if (tile is CdTile { CanRequestThumbnail: true } item) _loader.Request(item); };
            _loading = LoadAsync();
        }

        private static void AddChoice(MenuFlyout menu, string name, Action action)
        {
            var item = new MenuFlyoutItem { Text = name };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        private async Task LoadAsync()
        {
            try
            {
                var catalog = JsonSerializer.Deserialize<CdCatalog>(await File.ReadAllBytesAsync(Path.Combine(_path, "catalog.json")),
                    JsonSerializerOptions.Web) ?? throw new InvalidDataException("Missing file catalog.");
                _data = await ReadCdBytesAsync(_path, catalog);
                if (_closed) return;
                var originals = catalog.Files.Concat(catalog.Files.Where(row => row.Loose != null).Select(row => row with { Path = row.Loose! }))
                    .Select(row => new CdTile { Reference = row, DisplayName = row.Name }).ToArray();
                var textures = originals.Where(t => t.Reference.Textures is { Length: > 1 })
                    .SelectMany(t => t.Reference.Textures!.Select(image => new CdTile
                    {
                        DisplayName = image.Hash + ".png", Container = t,
                        Reference = t.Reference with { Path = t.Reference.Path + "/" + image.Hash + ".png",
                            Image = image, Loose = null, Textures = null, Width = image.Width, Height = image.Height }
                    }));
                _all = [.. originals, .. textures];
                foreach (var tile in _all)
                {
                    tile.BindExportCheck(() => _checked.Contains(tile.Original), value => Mark([tile], value));
                    if (tile.Reference.Kind == "Archive") AddChoice(_archives, tile.DisplayName, () => Open(tile.Reference.Path));
                }
                _loader.BeginSession((item, cell, token) => ImageThumbnailFitter.Fit(Decode(item, token), cell, token));
                Open(_root);
                _gallery.RevealPendingFile();
            }
            catch (Exception e) { _title.Text = e.Message; }
        }

        private DecodedImage Decode(CdEntry row, CancellationToken token)
        {
            if (row.Model is string model)
            {
                using var source = File.OpenRead(Path.Combine(_path, "..", "neversoft-mesh-art", model + ".png"));
                return ImageThumbnailDecoder.Decode(source, 4096 * 4096, 4096, token);
            }
            if ((row.Image ?? row.Textures?.FirstOrDefault()) is { } texture)
                return DecodeTexture(_data.AsSpan(row.Offset, row.Size), texture, token);
            if (row.Kind != "Image")
            {
                using var bmp = new MemoryStream(_data, row.Offset, row.Size, writable: false);
                return ImageThumbnailDecoder.Decode(bmp, 4096 * 4096, 4096, token);
            }
            var bytes = _data.AsSpan(row.Offset, row.Size);
            var pixels = new byte[checked(row.Width * row.Height * 4)];
            int pos = 12, index = 0;
            while (index < pixels.Length)
            {
                token.ThrowIfCancellationRequested();
                var run = BinaryPrimitives.ReadUInt16LittleEndian(bytes[pos..]);
                pos += 2;
                for (var i = 0; i < (run & 32767) && index < pixels.Length; i++)
                {
                    var color = BinaryPrimitives.ReadUInt16LittleEndian(bytes[pos..]);
                    if ((run & 32768) == 0) pos += 2;
                    pixels[index++] = (byte)((color & 31) << 3);
                    pixels[index++] = (byte)(((color >> 5) & 31) << 3);
                    pixels[index++] = (byte)(((color >> 10) & 31) << 3);
                    pixels[index++] = 255;
                }
                if ((run & 32768) != 0) pos += 2;
            }
            return new(row.Width, row.Height, pixels);
        }

        private void Open(string root)
        {
            _job?.Cancel();
            _omittedSounds.Clear();
            Mark(_checked.ToArray(), false);
            _root = root;
            _source.SourcePath = root switch { "t2" => "THPS2 / CD", "sm" => "Spider-Man / CD", _ => Path.GetFileName(root) };
            _header.SourceLabel = root == "sm" ? "Spider-Man" : "Tony Hawk’s Pro Skater 2";
            _tree.Children.Clear();
            _tree.Children.Add(Command(_source.SourcePath, () => Enter(root)));
            foreach (var name in Locations(root)) _tree.Children.Add(Command(Path.GetFileName(name), () => Enter(name)));
            _feedback.Text = "";
            Enter(root);
        }

        private string[] Locations(string root) => root != "t2" ? [] : _all.Where(f => f.Container is null).Select(f => f.Reference.Parent)
            .Where(p => p.StartsWith("t2/", StringComparison.Ordinal)).Distinct().Order().ToArray();

        private void Activate(CdTile tile)
        {
            if (tile.Reference.CanEnter) Enter(tile.Reference.Path);
            else
            {
                if (_focus != tile) Preview(tile);
                _layout.ShowRailPage(_layout.PreviewPage);
                if (tile.Reference.Sounds is { Length: > 0 }) _ = PlayWhenReadyAsync(tile, _showing);
            }
        }

        private void Enter(string path, CdTile? selected = null)
        {
            _layout.ShowRailPage(_layout.PreviewPage);
            _current = path;
            _focus = null;
            _kind = "";
            _results.FilterLabel = "Filters";
            _results.Search.Text = "";
            _location.Up.IsEnabled = path != _root;
            _location.Path.Children.Clear();
            _location.Path.Children.Add(Command(_root is "t2" or "sm" ? "CD" : Path.GetFileName(_root), () => Enter(_root)));
            if (path != _root)
            {
                var parent = path[..path.LastIndexOf('/')];
                if (parent != _root) _location.Path.Children.Add(Command("› " + Path.GetFileName(parent), () => Enter(parent)));
                _location.Path.Children.Add(Label("› " + Path.GetFileName(path)));
            }
            var places = Locations(path);
            _results.Recursive.Visibility = _results.Folders.Visibility = places.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _results.Shortcuts.Show(places, name => Path.GetFileName(name), place => Enter(place),
                automationIdPrefix: "Nmt.Files.Shortcut.");
            var menu = new MenuFlyout();
            foreach (var type in Rows(true).Select(tile => tile.Reference.Kind).Distinct().Order().Prepend("All files"))
            {
                AddChoice(menu, type, () =>
                {
                    _kind = type == "All files" ? "" : type;
                    _results.FilterLabel = _kind.Length == 0 ? "Filters" : type;
                    Filter();
                });
            }
            _results.Filter.Flyout = menu;
            Filter(selected);
        }

        private IEnumerable<CdTile> Rows(bool deep) => _all.Where(f => f.Reference.Parent == _current ||
            deep && _current == "t2" && f.Reference.Loose == f.Reference.Path);

        private void Filter(CdTile? selected = null)
        {
            _visible = Rows(_results.Recursive.IsChecked == true).Where(tile =>
                (_kind.Length == 0 || tile.Reference.Kind == _kind) &&
                tile.Reference.Path.Contains(_results.Search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            _updating = true;
            _rows.Show(_visible);
            _tiles.ItemsView.ItemsSource = _visible;
            var next = selected ?? (_focus != null && _visible.Contains(_focus) ? _focus : _visible.FirstOrDefault());
            _tiles.ItemsView.SelectedItem = next;
            if (_tiles.ViewMode == BrowserViewMode.List) _details.SelectedItem = next;
            _updating = false;
            Preview(next);
            Sync();
        }

        private void Mark(IEnumerable<CdTile> items, bool value)
        {
            var changed = items.Select(item => item.Original).ToHashSet();
            foreach (var item in changed)
            {
                if (value) _checked.Add(item);
                else _checked.Remove(item);
            }
            foreach (var item in _all.Where(t => changed.Contains(t.Original))) item.RefreshExportCheck();
            Sync();
        }

        private void Sync()
        {
            var count = _visible.Count(t => _checked.Contains(t.Original));
            SyncOptions();
            _results.SelectVisible.IsEnabled = _visible.Length > 0;
            _results.SelectVisible.IsChecked = count == 0 ? false : count == _visible.Length ? true : null;
            _results.Status.Text = $"{_visible.Length} items";
            _results.CheckedStatus.Text = $"{_checked.Count} selected";
            _extract.IsEnabled = _checked.Count > 0 && _job == null && _validBanks;
        }

        public async ValueTask DisposeAsync()
        {
            _closed = true;
            _selection?.Cancel();
            _lifetime.Cancel();
            _job?.Cancel();
            StopSound();
            _surfaces.Bind(null);
            await Task.WhenAll(_loading, _export, _showing, _saving);
            await _presenter.DisposeAsync();
            _graphics.Dispose();
            _lifetime.Dispose();
            _picture.Clear();
            await _bytes.DisposeAsync();
            await _views.DisposeAsync();
            _table.Dispose();
            _tiles.Dispose();
            await _loader.DisposeAsync();
            await _layout.DisposeAsync();
        }
    }
}
