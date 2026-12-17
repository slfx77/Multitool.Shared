// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private AweCabinetPane? _cabinet;

    private FrameworkElement AweCabinet()
    {
        if (_artwork is null) return MissingModel();
        var root = Path.Combine(_artwork, "demo", "models", "awe-cabinet");
        if (!File.Exists(Path.Combine(root, "index.json.gz"))) return MissingModel();
        _cabinet = new AweCabinetPane(this, root);
        return _cabinet.View;
    }

    private sealed record CabinetCatalog(string Volume, long VolumeBytes, int Sample, CabinetMember[] Members);
    private sealed record CabinetMember(string Path, int Offset, int Stored, int Size,
        bool Compressed, string Digest, JsonElement[][]? Children);
    private sealed record CabinetRow(int Member, int Child, string Path, string Name, string Kind, int Offset, int Size);
    private sealed class CabinetTile : ThumbnailItem<CabinetRow>
    {
        public override string Caption => $"{Reference.Kind} · {Reference.Size:N0} B";
        public override string Badge => "";
        public override string AutomationKey => $"{Reference.Member}:{Reference.Child}";
        public override bool CanRequestThumbnail => Reference is { Member: 1026, Child: 1 };
    }

    private sealed class AweCabinetPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly AssetBrowserLayout _layout = new() { UseExploreLayout = true };
        private readonly ThumbnailGallery _tiles = new() { RevealUncheckedCheckForSelection = false };
        private readonly BrowserViewSelector _views = new(thumbnailsFirst: true);
        private readonly ItemTable _table = new() { Visibility = Visibility.Collapsed };
        private readonly FileRows<CabinetTile> _rows = new();
        private readonly ItemTableBinding<CabinetTile> _details;
        private readonly AssetResultsView _results;
        private readonly SourceToolbar _source;
        private readonly StackPanel _tree = Column(), _preview = Column();
        private readonly TextBlock _title = Label("", "ExploreSectionHeadingStyle");
        private readonly TextBlock _feedback = Label("", "ExploreMetadataStyle");
        private readonly CheckBox _expand = new() { Content = "Expand checked OMT archives", IsChecked = true };
        private readonly ImagePreviewControl _picture = new();
        private readonly ThumbnailLoader<CabinetRow> _loader;
        private readonly Button _extract;
        private readonly HashSet<CabinetTile> _checked = [];
        private readonly Task _loading;
        private Task _work = Task.CompletedTask;
        private CancellationTokenSource? _job;
        private CabinetCatalog? _model;
        private CabinetTile[] _members = [], _visible = [];
        private CabinetTile[][] _children = [];
        private string[] _dirs = [];
        private byte[] _original = [];
        private DecodedImage? _decoded;
        private CabinetTile? _focus;
        private string _dir = "sceneart", _filter = "";
        private string? _volume;
        private int? _archive = 1026;
        private int _generation;
        private bool _standalone, _rendering, _closed;
        public FrameworkElement View { get; }

        public AweCabinetPane(ExploreGallery gallery, string root)
        {
            _gallery = gallery;
            var (header, source) = gallery.SampleSource("PC");
            header.SourceLabel = "SpongeBob SquarePants: Employee of the Month";
            _source = source;
            _source.SourcePath = "data1.cab";
            View = WithToolbar(header, _layout);
            var choose = _source.AddCommand("Gallery.Toolbar.File", "Awe.Cabinet.Source", new SymbolIcon(Symbol.OpenFile), (_, _) => { });
            var menu = new MenuFlyout();
            foreach (var name in new[] { "data1.cab", "c4l4s5.omt" })
            {
                var item = new MenuFlyoutItem { Text = name };
                item.Click += (_, _) => ReplaceSource(name == "c4l4s5.omt");
                menu.Items.Add(item);
            }
            choose.Flyout = menu;
            _source.AddCommand("Gallery.Toolbar.Folder", "Awe.Cabinet.Folder", new SymbolIcon(Symbol.Folder), (_, _) => ReplaceSource(false));
            _source.AddCommand("Gallery.Toolbar.Refresh", "Awe.Cabinet.Reload", new SymbolIcon(Symbol.Refresh), (_, _) => ReplaceSource(_standalone));
            var strings = Slfx77.Multitool.Core.Localization.SharedStrings.Create(gallery._localization.Language.Culture,
                gallery._localization.Language.IsPseudoLocalized);
            _tiles.UseExploreTiles();
            _tiles.ViewMode = BrowserViewMode.Thumbnails;
            _views.Initialize(_tiles, strings);
            _details = _table.Bind<CabinetTile>(
            [
                new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, t => t.Reference.Kind) { Width = 48, Sortable = false },
                new("name", "Gallery.Column.Name", TableColumnKind.Text, t => t.DisplayName) { Star = true, MinWidth = 120 },
                new("type", "Gallery.Column.Type", TableColumnKind.Text, t => t.Reference.Kind) { Width = 110 },
                new("size", "Gallery.Column.Size", TableColumnKind.Bytes, t => t.Reference.Size) { Width = 82 }
            ], _rows, new TableOptions(), gallery._localization,
                new Dictionary<string, DataTemplate> { ["mark"] = _layout.FileMarkTemplate });
            var surface = new Grid();
            surface.Children.Add(_tiles);
            surface.Children.Add(_table);
            _results = new AssetResultsView(_views, surface) { FilterLabel = "Filter" };
            _results.Shortcuts.SetCaptions(strings);
            _results.Search.PlaceholderText = "Search this location";
            _results.Recursive.Content = "Recursive";
            _results.FoldersHeading.Text = "Folders and containers";
            _results.SelectFolder.Content = "Select all";
            _results.SelectVisible.Content = "Select visible";
            _results.Search.TextChanged += (_, _) => RefreshRows();
            _results.Recursive.Click += (_, _) => Navigate(_dir, _archive, false);
            _results.SelectVisible.Click += (_, _) => Mark(_visible, !_visible.All(_checked.Contains));
            _results.SelectFolder.Click += (_, _) => Mark(ScopedMembers(true).SelectMany(m => _children[m.Reference.Member].Prepend(m)), true);
            _layout.UseTreeToolbarButton(_results.ToggleTree);
            _layout.GalleryContent = _results;
            _layout.TreeContent = Scroll(_tree);
            _layout.TreePanel.HeaderContent = Label("Folders", "BodyStrongTextBlockStyle");
            _layout.PreviewHeader = _title;
            _layout.PreviewContent = Scroll(_preview);
            _picture.SetLocalization(gallery._localization);
            _extract = Command("Extract checked originals", () => StartExport(ExportRows()));
            _expand.Click += (_, _) => Sync();
            var output = Column(_expand, _extract, Command("Clear checks", () => Mark(_checked.ToArray(), false)),
                Command("Attach data1.cab", Attach), _feedback);
            _layout.RailPages.Add(new PanelRailPage { CaptionKey = "Gallery.Export", Glyph = "\uE74E", Content = Scroll(output) });
            _layout.Initialize(gallery._localization, null, "Gallery.Awe.ArchiveAssets");
            _tiles.ViewModeChanged += (_, _) =>
            {
                bool details = _tiles.ViewMode == BrowserViewMode.List;
                _table.Visibility = details ? Visibility.Visible : Visibility.Collapsed;
                _tiles.Visibility = details ? Visibility.Collapsed : Visibility.Visible;
                if (details) _details.SelectedItem = _focus;
            };
            _details.SelectionChanged += (_, tile) => { if (!_rendering && _tiles.ViewMode == BrowserViewMode.List && tile is not null) Inspect(tile); };
            _tiles.ItemsView.SelectionChanged += (_, _) => { if (!_rendering && _tiles.ItemsView.SelectedItem is CabinetTile tile) Inspect(tile); };
            _tiles.ItemActivated += (_, tile) => { if (tile is CabinetTile c) Enter(c); };
            _table.DoubleTapped += (_, _) => { if (_focus is not null) Enter(_focus); };
            _loader = new ThumbnailLoader<CabinetRow>(_tiles.DispatcherQueue, 192, 1);
            _tiles.ThumbnailRequested += (_, tile) => { if (tile is CabinetTile { CanRequestThumbnail: true } c) _loader.Request(c); };
            _loading = LoadAsync(root);
        }

        private static async Task<byte[]> UnzipAsync(string path)
        {
            await using var file = File.OpenRead(path);
            await using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var stream = new MemoryStream();
            await gzip.CopyToAsync(stream);
            return stream.ToArray();
        }

        private async Task LoadAsync(string root)
        {
            try
            {
                var model = JsonSerializer.Deserialize<CabinetCatalog>(await UnzipAsync(Path.Combine(root, "index.json.gz")), JsonSerializerOptions.Web)!;
                _original = await UnzipAsync(Path.Combine(root, "sceneart-1026.omt.gz"));
                using var image = File.OpenRead(Path.Combine(root, "background.png"));
                using var stream = image.AsRandomAccessStream();
                var decoder = await BitmapDecoder.CreateAsync(stream);
                var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight,
                    new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
                if (_closed) return;
                _decoded = new((int)decoder.PixelWidth, (int)decoder.PixelHeight, pixels.DetachPixelData());
                _loader.BeginSession((_, size, token) => ImageThumbnailFitter.Fit(_decoded, size, token));
                _model = model;
                CabinetTile Tile(CabinetRow row)
                {
                    var t = new CabinetTile { Reference = row, DisplayName = row.Name };
                    t.BindExportCheck(() => _checked.Contains(t), v => Mark([t], v));
                    return t;
                }
                _members = model.Members.Select((m, i) => Tile(new(i, -1, m.Path, Path.GetFileName(m.Path),
                    m.Children is null ? Path.GetExtension(m.Path).TrimStart('.').ToUpperInvariant() : "OMT archive", 0, m.Size))).ToArray();
                _children = model.Members.Select((m, i) => (m.Children ?? []).Select((_, j) =>
                    Tile(ChildRecord(m, i, j))).ToArray()).ToArray();
                var dirs = new HashSet<string>(StringComparer.Ordinal) { "" };
                foreach (var m in _members)
                    for (var dir = Parent(m.Reference.Path); dir.Length > 0 && dirs.Add(dir); dir = Parent(dir)) { }
                _dirs = dirs.Order(StringComparer.OrdinalIgnoreCase).ToArray();
                ReplaceSource(_standalone, reviewLocation: true);
            }
            catch (Exception e) { if (!_closed) _title.Text = e.Message; }
        }

        private static string Parent(string path)
        {
            int lastSeparator = path.LastIndexOf('/');
            return lastSeparator < 0 ? "" : path[..lastSeparator];
        }
        private void Enter(CabinetTile tile)
        {
            int id = tile.Reference.Member;
            if (tile.Reference.Child < 0 && _model!.Members[id].Children is not null) Navigate(Parent(tile.Reference.Path), id);
        }
        private void ReplaceSource(bool standalone, bool reviewLocation = false)
        {
            _job?.Cancel();
            _volume = null;
            _standalone = standalone;
            _source.SourcePath = standalone ? "c4l4s5.omt" : "data1.cab";
            Mark(_checked.ToArray(), false);
            _feedback.Text = "";
            bool nested = standalone || reviewLocation;
            Navigate(nested ? "sceneart" : "", nested ? _model?.Sample ?? 1026 : null);
        }
        private IEnumerable<CabinetTile> ScopedMembers(bool recursive) => _archive is int id ? [_members[id]] :
            _members.Where(t => recursive ? _dir.Length == 0 || t.Reference.Path.StartsWith(_dir + "/", StringComparison.Ordinal)
                : Parent(t.Reference.Path) == _dir);

        private void Navigate(string dir, int? archive, bool reset = true)
        {
            if (_model is null) return;
            _generation++;
            _dir = dir;
            _archive = archive;
            _filter = "";
            if (reset) { _results.Search.Text = ""; _focus = archive == _model.Sample ? _children[_model.Sample][1] : null; }
            _tree.Children.Clear();
            if (!_standalone)
            {
                var up = Command("↑ Up", () => Navigate(archive.HasValue ? dir : Parent(dir), null));
                up.IsEnabled = dir.Length != 0 || archive.HasValue;
                _tree.Children.Add(up);
                _tree.Children.Add(Command(_model.Volume, () => Navigate("", null)));
                foreach (var p in _dirs.Where(p => p.Length > 0 && (Parent(p).Length == 0 || Parent(p) == dir || dir.StartsWith(Parent(p) + "/", StringComparison.Ordinal))))
                    _tree.Children.Add(Command(Path.GetFileName(p), () => Navigate(p, null)));
            }
            if (archive is int current) _tree.Children.Add(Command(_members[current].DisplayName, () => Navigate(dir, current)));
            var locations = archive.HasValue ? [] : _dirs.Where(p => p.Length > 0 && Parent(p) == dir)
                .Select(p => (Name: Path.GetFileName(p), Dir: p, Index: (int?)null))
                .Concat(ScopedMembers(false).Where(t => _model.Members[t.Reference.Member].Children is not null)
                    .Select(t => (t.DisplayName, dir, (int?)t.Reference.Member))).ToArray();
            var picks = locations.Select(loc => new CabinetLocation(loc.Item1, loc.Item2, loc.Item3)).ToArray();
            _results.Shortcuts.Show(picks, l => l.Name, l => Navigate(l.Dir, l.Member),
                automationIdPrefix: "Awe.Assets.Location.");
            _results.Folders.Visibility = picks.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            var available = _archive is int a ? _children[a] : ScopedMembers(_results.Recursive.IsChecked == true);
            var filter = new MenuFlyout();
            foreach (var kind in available.Select(t => t.Reference.Kind).Distinct().Order().Prepend("All types"))
            {
                var item = new MenuFlyoutItem { Text = kind };
                item.Click += (_, _) => { _filter = kind == "All types" ? "" : kind; _results.FilterLabel = kind; RefreshRows(); };
                filter.Items.Add(item);
            }
            _results.FilterLabel = "Filter";
            _results.Filter.Flyout = filter;
            RefreshRows();
        }
        private sealed record CabinetLocation(string Name, string Dir, int? Member);

        private void RefreshRows()
        {
            if (_model is null) return;
            var candidates = _archive is int id ? _children[id] : ScopedMembers(_results.Recursive.IsChecked == true);
            var query = _results.Search.Text.Trim();
            _visible = candidates.Where(t => (_filter.Length == 0 || t.Reference.Kind == _filter) &&
                (t.Reference.Path + " " + t.Reference.Kind).Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            _rendering = true;
            _rows.Show(_visible);
            _tiles.ItemsView.ItemsSource = _visible;
            var selected = _focus is not null && _visible.Contains(_focus) ? _focus : null;
            _tiles.ItemsView.SelectedItem = selected;
            _details.SelectedItem = selected;
            _rendering = false;
            Inspect(_focus);
            Sync();
        }
        private void Mark(IEnumerable<CabinetTile> rows, bool value)
        {
            foreach (var row in rows)
            {
                if (value) _checked.Add(row);
                else _checked.Remove(row);
                row.RefreshExportCheck();
            }
            Sync();
        }
        private CabinetTile[] ExportRows()
        {
            var expand = _expand.IsChecked == true;
            return _checked.Where(t => expand || t.Reference.Child < 0 || !_checked.Contains(_members[t.Reference.Member]))
                .SelectMany(t => expand && t.Reference.Child < 0 && _children[t.Reference.Member].Length > 0 ? _children[t.Reference.Member] : [t])
                .Distinct().OrderBy(t => t.Reference.Member).ThenBy(t => t.Reference.Child).ToArray();
        }
        private void Sync()
        {
            int n = _visible.Count(_checked.Contains);
            _results.SelectVisible.IsChecked = n == 0 ? false : n == _visible.Length ? true : null;
            _results.SelectVisible.IsEnabled = _visible.Length > 0;
            _results.Status.Text = $"{_visible.Length:N0} entries";
            _results.CheckedStatus.Text = $"{_checked.Count:N0} checked";
            _extract.IsEnabled = _job is null && _checked.Count > 0 && (_volume is not null || _checked.All(t => t.Reference.Member == _model?.Sample));
        }
        private void Inspect(CabinetTile? tile)
        {
            _focus = tile;
            _picture.Clear();
            _preview.Children.Clear();
            _title.Text = tile?.DisplayName ?? "Select an entry";
            if (tile is null) return;
            var r = tile.Reference;
            if (tile.CanRequestThumbnail && _decoded is not null) { _picture.SetSource(_decoded); _preview.Children.Add(_picture); }
            _preview.Children.Add(ExplorePropertyRow.Text("Type", r.Kind));
            _preview.Children.Add(ExplorePropertyRow.Text("Original path", _standalone && r.Child >= 0 ? $"{r.Kind}/{r.Name}" : r.Path));
            _preview.Children.Add(ExplorePropertyRow.Text("Bytes", $"{r.Size:N0}"));
            var occurrence = _standalone && r.Child >= 0 ? $"records/{r.Child:D8}" : $"records/{r.Member:D8}" + (r.Child < 0 ? "" : $"!records/{r.Child:D8}");
            _preview.Children.Add(ExplorePropertyRow.Text("Occurrence", occurrence));
            if (r.Child < 0 && _model!.Members[r.Member].Children is not null) _preview.Children.Add(Command("Open archive", () => Enter(tile)));
            if (r.Member == _model!.Sample || _volume is not null) _preview.Children.Add(Command("Extract original", () => StartExport([tile])));
            else _preview.Children.Add(Command("Attach data1.cab", Attach));
        }
        private async void Attach()
        {
            if (_model is null) return;
            int generation = _generation;
            try
            {
                var path = await _gallery._picker.PickFileAsync([".cab"]);
                if (path is null || _closed || generation != _generation) return;
                if (new FileInfo(path).Length != _model.VolumeBytes) throw new InvalidDataException("Choose the retail data1.cab for Employee of the Month.");
                await ReadPackedAsync(path, _model.Members[_model.Sample], CancellationToken.None);
                if (_closed || generation != _generation) return;
                _volume = path;
                _feedback.Text = "Retail cabinet attached.";
                Inspect(_focus);
                Sync();
            }
            catch (Exception e) { if (!_closed && generation == _generation) _feedback.Text = e.Message; }
        }
        private static async Task<byte[]> ReadPackedAsync(string path, CabinetMember member, CancellationToken token)
        {
            await using var stream = File.OpenRead(path);
            stream.Position = member.Offset;
            var packed = new byte[member.Stored];
            await stream.ReadExactlyAsync(packed, token);
            if (!Convert.ToHexString(SHA256.HashData(packed)).Equals(member.Digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The cabinet does not match this retail edition.");
            return packed;
        }
        private async Task<byte[]> ReadAsync(int index, string? volume, CancellationToken token)
        {
            if (index == _model!.Sample) return _original;
            return await ReadVolumeEntryAsync(volume!, _model.Members[index], token);
        }

        public static async Task<byte[]> ReadVolumeEntryAsync(string volume, CabinetMember m, CancellationToken token)
        {
            var packed = await ReadPackedAsync(volume, m, token);
            if (!m.Compressed) return packed;
            using var output = new MemoryStream(m.Size);
            for (int pos = 0; pos < packed.Length;)
            {
                int length = BinaryPrimitives.ReadUInt16LittleEndian(packed.AsSpan(pos));
                pos += 2;
                if (length == 0 || length > packed.Length - pos) throw new InvalidDataException("Invalid InstallShield block.");
                using var block = new MemoryStream(packed, pos, length, false);
                using var inflate = new DeflateStream(block, CompressionMode.Decompress);
                await inflate.CopyToAsync(output, token);
                pos += length;
            }
            if (output.Length != m.Size) throw new InvalidDataException("Incomplete cabinet entry.");
            return output.ToArray();
        }
        private void StartExport(CabinetTile[] rows)
        {
            if (_job is null && rows.Length > 0) _work = ExportAsync(rows, _volume);
        }
        private async Task ExportAsync(CabinetTile[] rows, string? volume)
        {
            using var job = new CancellationTokenSource();
            _job = job;
            Sync();
            try
            {
                var destination = await _gallery._picker.PickFolderAsync();
                if (destination is null) return;
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int current = -1, saved = 0, skipped = 0;
                byte[] bytes = [];
                foreach (var tile in rows)
                {
                    job.Token.ThrowIfCancellationRequested();
                    var r = tile.Reference;
                    if (current != r.Member)
                    {
                        bytes = await ReadAsync(r.Member, volume, job.Token);
                        current = r.Member;
                    }
                    var path = OutputPath(_model!.Members[r.Member], r, used, _standalone);
                    if (await SaveOriginalAsync(destination, path, bytes.AsMemory(r.Offset, r.Size), false, job.Token))
                    {
                        saved++;
                    }
                    else
                    {
                        skipped++;
                    }
                }
                _feedback.Text = $"{saved} extracted · {skipped} skipped";
            }
            catch (OperationCanceledException) when (job.IsCancellationRequested) { }
            catch (Exception e) { _feedback.Text = e.Message; }
            finally { _job = null; Sync(); }
        }

        // Archive Records and Assets export the same occurrences under the same container path.
        internal static CabinetRow ChildRecord(CabinetMember member, int index, int child)
        {
            var c = member.Children![child];
            var kind = c[0].GetString()!;
            var name = c[2].GetString();
            if (string.IsNullOrEmpty(name)) { name = $"{kind}_{c[1].GetInt32()}"; }
            var start = c[3].GetInt32();
            var size = c[4].GetInt32();
            if (start < 0 || size < 0 || start > member.Size - size)
            {
                throw new InvalidDataException("This record is outside the decoded OMT.");
            }
            return new(index, child, $"{member.Path}/{kind}/{name}", name, kind, start, size);
        }

        internal static string OutputPath(CabinetMember member, CabinetRow row, HashSet<string> used, bool standalone)
        {
            var path = member.Path;
            if (row.Child >= 0)
            {
                path = (standalone ? "" : path + "/") + SafeSegment(row.Kind) + "/" + SafeSegment(row.Name);
            }
            if (!used.Add(path))
            {
                path += $"~{row.Member}-{row.Child}";
                while (!used.Add(path)) { path += "_"; }
            }
            return path;
        }

        private static string SafeSegment(string name)
        {
            var value = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).TrimEnd('.', ' ');
            return value.Length == 0 ? "_" : value;
        }
        public void SetActive(bool active)
        {
            if (!active)
            {
                _generation++;
                _job?.Cancel();
            }
        }
        public async ValueTask DisposeAsync()
        {
            _closed = true;
            SetActive(false);
            await _loading;
            await _work;
            _picture.Clear();
            await _views.DisposeAsync();
            _table.Dispose();
            _tiles.Dispose();
            await _loader.DisposeAsync();
            await _layout.DisposeAsync();
        }
    }
}
