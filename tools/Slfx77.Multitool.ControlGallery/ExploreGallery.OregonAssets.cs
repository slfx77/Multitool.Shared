// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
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
    private OregonAssetsPane? _oregonAssets;

    private FrameworkElement OregonAssets()
    {
        if (_artwork is null) return MissingModel();
        var root = Path.Combine(_artwork, "demo", "models", "oregon-assets");
        if (!File.Exists(Path.Combine(root, "index.json.gz"))) return MissingModel();
        _oregonAssets = new OregonAssetsPane(this, root);
        return _oregonAssets.View;
    }

    private sealed record OregonPicture(int Width, int Height, int Pixels, int Length, string File, bool Direct = false);
    private sealed record OregonResource(string Id, string Kind, JsonElement Type, JsonElement Name,
        int Lang, int Size, int Start, bool Convertible, OregonPicture? Image, string? TextLabel, string? Directory = null, string? ModuleDir = null)
    {
        public static string Identifier(JsonElement value) => value.ValueKind == JsonValueKind.Number
            ? $"0x{value.GetInt32():X4}" : value.GetString()!;
        public string? ModuleName => Directory is not null ? null : ModuleDir is null ? "OREGON32.DLL" : "Oregon32.exe";
        public string Title => Directory is not null ? Id : Image is not null ? Path.GetFileNameWithoutExtension(Image.File).Replace('_', ' ')
            : TextLabel ?? Identifier(Name);
        private static string Segment(JsonElement value)
        {
            var name = Identifier(value);
            if (value.ValueKind == JsonValueKind.Number) return name + "-id";
            if (name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')) return name + "-name";
            var clean = new string(name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray());
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name));
            return $"asset-{clean}-{Convert.ToHexStringLower(hash)[..16]}-name";
        }
        public string OriginalPath => Directory is { } path ? Path.Combine(path, "original" + Path.GetExtension(Id)) : Path.Combine(ModuleDir ?? "OREGON32.DLL-f0a7df8cb5361dfe",
            Segment(Type), Segment(Name), $"{Lang:x4}.bin");
    }

    private sealed class ResourceTile : ThumbnailItem<OregonResource>
    {
        public override string Caption => Reference.Directory is not null ? Reference.TextLabel! : Reference.Image is not null || Reference.TextLabel is not null
            ? Reference.Title : $"{Reference.Kind} · {Reference.Size:N0} B";
        public override string ListCaption => $"{OregonResource.Identifier(Reference.Type)} · {Caption}";
        public override string Badge => "";
        public override string AutomationKey => Reference.Id;
        public override bool CanRequestThumbnail => Reference.Image is not null || Reference.Kind is "LooseWav" or "LooseMid" or "EmbeddedWav" or "Cursor";
    }

    private sealed partial class OregonAssetsPane : IAsyncDisposable
    {
        private const string Module = "OREGON32.DLL";
        private readonly ExploreGallery _gallery;
        private readonly AssetBrowserLayout _layout = new() { UseExploreLayout = true };
        private readonly ThumbnailGallery _tiles = new() { RevealUncheckedCheckForSelection = false };
        private readonly BrowserViewSelector _views = new(thumbnailsFirst: true);
        private readonly AssetResultsView _results;
        private readonly FileRows<ResourceTile> _rows = new();
        private readonly ItemTable _table = new() { Visibility = Visibility.Collapsed };
        private readonly ItemTableBinding<ResourceTile> _details;
        private readonly SourceToolbar _source;
        private readonly StackPanel _locations = Column();
        private readonly TextBlock _title = Label("", "ExploreSectionHeadingStyle");
        private readonly TextBlock _info = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _feedback = Label("", "ExploreMetadataStyle");
        private readonly ImagePreviewControl _picture = new();
        private readonly ReviewWavePlayer _audio;
        private readonly TextBlock _description = Label("");
        private readonly ScrollViewer _descriptionHost;
        private readonly PanelRailPage _contentsPage = new() { CaptionKey = "Gallery.Assets.Contents", Glyph = "\uE943" };
        private readonly AssetContentView _bytes = new();
        private readonly Button _extract = new() { Content = "Extract checked originals" };
        private readonly CheckBox _replace = new() { Content = "Replace extracted originals" };
        private readonly Button _cancel = new() { Content = "Cancel" };
        private readonly HashSet<ResourceTile> _checked = [];
        private readonly ThumbnailLoader<OregonResource> _loader;
        private readonly Task _loading;
        private Task _work = Task.CompletedTask;
        private CancellationTokenSource? _job;
        private byte[] _data = [], _palette = [];
        private ResourceTile[] _all = [], _visible = [];
        private string? _kind;
        private bool _folder, _inside = true, _closed, _filtering;
        private ResourceTile? _focused;
        private bool _preparingAudio, _playWhenReady;
        private bool _active = true;
        public FrameworkElement View { get; }

        public OregonAssetsPane(ExploreGallery gallery, string root)
        {
            _gallery = gallery;
            _root = root;
            SetupMidi(root);
            var (header, bar) = gallery.SampleSource("Win95");
            _source = bar;
            header.SourceLabel = "The Oregon Trail";
            View = WithToolbar(header, WithOutputReport());
            _source.AddCommand("Gallery.Toolbar.File", "Oregon.Assets.File", new SymbolIcon(Symbol.OpenFile), (_, _) => Open(false));
            _source.AddCommand("Gallery.Toolbar.Folder", "Oregon.Assets.Folder", new SymbolIcon(Symbol.Folder), (_, _) => Open(true));
            _source.AddCommand("Gallery.Toolbar.Refresh", "Oregon.Assets.Reload", new SymbolIcon(Symbol.Refresh), (_, _) => Open(_folder));
            _tiles.UseExploreTiles();
            _tiles.ViewMode = BrowserViewMode.Thumbnails;
            var strings = Slfx77.Multitool.Core.Localization.SharedStrings.Create(
                gallery._localization.Language.Culture, gallery._localization.Language.IsPseudoLocalized);
            _views.Initialize(_tiles, strings);
            _details = _table.Bind<ResourceTile>(
            [
                new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, tile => tile.Reference.Kind)
                    { Width = 60, MinWidth = 60, Sortable = false },
                new("name", "Gallery.Column.Name", TableColumnKind.Text, tile => tile.DisplayName)
                    { Star = true, MinWidth = 150, ToolTip = tile => tile.Reference.Id },
                new("type", "Gallery.Column.Type", TableColumnKind.Text,
                    tile => $"{tile.Reference.Kind} · {OregonResource.Identifier(tile.Reference.Type)}")
                    { Width = 155, MinWidth = 85 },
                new("size", "Gallery.Column.Size", TableColumnKind.Bytes, tile => tile.Reference.Size)
                    { Width = 86, MinWidth = 65 }
            ], _rows, new TableOptions(), gallery._localization,
            new Dictionary<string, DataTemplate> { ["mark"] = _layout.FileMarkTemplate });
            var results = new Grid();
            results.Children.Add(_tiles);
            results.Children.Add(_table);
            _results = new AssetResultsView(_views, results) { FilterLabel = "Filter" };
            _tiles.ViewModeChanged += (_, _) =>
            {
                bool details = _tiles.ViewMode == BrowserViewMode.List;
                _table.Visibility = details ? Visibility.Visible : Visibility.Collapsed;
                _tiles.Visibility = details ? Visibility.Collapsed : Visibility.Visible;
                if (details) _details.SelectedItem = _tiles.ItemsView.SelectedItem as ResourceTile;
            };
            _details.SelectionChanged += (_, row) =>
            {
                if (!_filtering && _tiles.ViewMode == BrowserViewMode.List && row is not null)
                    _tiles.ItemsView.SelectedItem = row;
            };
            _results.Folders.Visibility = Visibility.Collapsed;
            _results.Search.PlaceholderText = "Search resources";
            _results.Recursive.Content = "Include subfolders";
            _results.Recursive.IsChecked = true;
            _results.SelectVisible.Content = "Select visible";
            _results.SelectFolder.Content = "Select all";
            _results.SelectFolder.Click += (_, _) => Mark(_all.Where(item => !_inside || item.Reference.ModuleName == _module), true);
            _results.SelectVisible.Click += (_, _) => Mark(_visible, !_visible.All(_checked.Contains));
            _results.Search.TextChanged += (_, _) => Filter();
            _results.Recursive.Click += (_, _) => Filter();
            _layout.TreeContent = _locations;
            _layout.TreePanel.HeaderContent = Label("Folders", "BodyStrongTextBlockStyle");
            _layout.GalleryContent = _results;
            _layout.UseTreeToolbarButton(_results.ToggleTree);
            _layout.PreviewHeader = Column(_title, _info, _bankButton, _bankStatus);
            _bytes.Initialize(gallery._localization, "Oregon.Assets.Bytes", alignCommands: true);
            _contentsPage.Content = _bytes;
            _layout.RailPages.Add(_contentsPage);
            _picture.SetLocalization(gallery._localization);
            _audio = new ReviewWavePlayer(gallery, "Oregon.Assets.Audio", _info);
            var preview = new Grid();
            preview.Children.Add(_picture);
            preview.Children.Add(_audio.View);
            _descriptionHost = Scroll(_description);
            preview.Children.Add(_descriptionHost);
            _layout.PreviewContent = preview;
            var output = OutputControls();
            _layout.RailPages.Add(new PanelRailPage { CaptionKey = "Gallery.Export", Glyph = "\uE74E", Content = Scroll(output) });
            _layout.Initialize(gallery._localization, null, "Gallery.Oregon.Assets");
            _layout.RailPageChanged += (_, _) => UpdatePresentation();
            _layout.PreviewPanel.CollapsedChanged += (_, _) => UpdatePresentation();
            UpdatePresentation();
            _tiles.ItemActivated += (_, row) => { if (row is ResourceTile tile) Activate(tile); };
            _details.ItemActivated += (_, row) => Activate(row);
            _loader = new ThumbnailLoader<OregonResource>(_tiles.DispatcherQueue, 192, 2);
            _tiles.ThumbnailRequested += (_, tile) => { if (tile is ResourceTile { CanRequestThumbnail: true } row) _loader.Request(row); };
            _tiles.ItemsView.SelectionChanged += (_, _) =>
            {
                if (!_filtering && _tiles.ItemsView.SelectedItem is ResourceTile tile) Inspect(tile);
            };
            _loading = LoadAsync(root);
            Open(false);
        }

        private async Task LoadAsync(string root)
        {
            try
            {
                var model = await Task.Run(() =>
                {
                    using var indexFile = File.OpenRead(Path.Combine(root, "index.json.gz"));
                    using var index = new GZipStream(indexFile, CompressionMode.Decompress);
                    var rows = JsonSerializer.Deserialize<OregonResource[]>(index, JsonSerializerOptions.Web)!;
                    using var resourceFile = File.OpenRead(Path.Combine(root, "resources.gz"));
                    using var resources = new GZipStream(resourceFile, CompressionMode.Decompress);
                    using var stream = new MemoryStream();
                    resources.CopyTo(stream);
                    var executable = ReadExecutable(root, stream);
                    var tracks = Path.Combine(root, "tracks.json");
                    var recordings = File.Exists(tracks)
                        ? JsonSerializer.Deserialize<Recording[]>(File.ReadAllBytes(tracks), JsonSerializerOptions.Web)!
                        : Array.Empty<Recording>();
                    rows = [.. rows, .. executable, .. ReadLooseFiles(root, stream), .. recordings.Select(LooseWave)];
                    var songs = Array.Empty<Song>();
                    MeltySynth.SoundFont? bank = null;
                    var midi = Path.Combine(root, "midi.json");
                    if (File.Exists(midi))
                    {
                        songs = JsonSerializer.Deserialize<Song[]>(File.ReadAllBytes(midi), JsonSerializerOptions.Web)!;
                        try
                        {
                            using var font = File.OpenRead(Path.Combine(root, "Frontier.sf2"));
                            bank = new MeltySynth.SoundFont(font);
                        }
                        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
                        {
                            // Preserve browsing and original extraction if the optional review bank is missing.
                            System.Diagnostics.Debug.WriteLine(error);
                        }
                        rows = [.. rows, .. songs.Select(song => AppendSong(stream, song))];
                    }
                    return (Recordings: recordings, Songs: songs, Bank: bank, Rows: rows, Data: stream.ToArray(), Palette: File.ReadAllBytes(Path.Combine(root, "palette.rgb")));
                });
                if (_closed) return;
                foreach (var clip in model.Recordings) _recordings.Add(clip.Name, clip);
                foreach (var song in model.Songs) _songs.Add(song.Name, song);
                _soundFont = model.Bank;
                _bankStatus.Text = _soundFont is null ? "Choose a sound bank to render MIDI." : _bankName;
                _data = model.Data;
                _palette = model.Palette;
                await _loader.BeginContentSessionAsync(async (resource, size, token) =>
                {
                    if (resource.Kind == "EmbeddedWav")
                        return await WaveThumbnailAsync(_data.AsSpan(resource.Start, resource.Size).ToArray(), size, token);
                    var image = resource.Kind switch
                    {
                        "LooseMid" => NotePreview(_songs[resource.Id], token),
                        "LooseWav" => RecordingThumbnail(_recordings[resource.Id], token),
                        "Cursor" => CursorImage(resource, token),
                        _ => Decode(resource.Image!, token)
                    };
                    return new ThumbnailContent(ImageThumbnailFitter.Fit(image, size, token));
                });
                _items = model.Rows.Select(row => new ResourceTile { Reference = row, DisplayName = OregonResource.Identifier(row.Name) })
                    .OrderByDescending(tile => tile.Reference.Directory is not null)
                    .ThenBy(tile => tile.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(tile => tile.Reference.Id, StringComparer.Ordinal).ToArray();
                foreach (var tile in _items)
                    tile.BindExportCheck(() => _checked.Contains(tile), value => Mark([tile], value));
                SetScope();
                Filter();
            }
            catch (Exception error) { if (!_closed) _title.Text = error.Message; }
        }

        private DecodedImage Decode(OregonPicture picture, CancellationToken token)
        {
            var pixels = new byte[checked(picture.Width * picture.Height * 4)];
            if (picture.Direct)
            {
                _data.AsSpan(picture.Pixels, picture.Length).CopyTo(pixels);
                return new(picture.Width, picture.Height, pixels);
            }
            int stride = (picture.Width + 3) / 4 * 4;
            for (int y = 0; y < picture.Height; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < picture.Width; x++)
                {
                    int at = (picture.Height - 1 - y) * stride + x;
                    int color = (at < picture.Length ? _data[picture.Pixels + at] : 0) * 3;
                    int dst = 4 * (y * picture.Width + x);
                    if (color + 3 <= _palette.Length) _palette.AsSpan(color, 3).CopyTo(pixels.AsSpan(dst, 3));
                    pixels[dst + 3] = 255;
                }
            }
            return new(picture.Width, picture.Height, pixels);
        }

        private void SetScope()
        {
            _all = _folder ? _items : _items.Where(tile => tile.Reference.ModuleName == Module).ToArray();
            _bankButton.Visibility = _bankStatus.Visibility =
                _folder && _songs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            var menu = new MenuFlyout();
            foreach (var kind in _all.Select(tile => tile.Reference.Kind).Distinct().Order().Prepend("All types"))
            {
                var item = new MenuFlyoutItem { Text = kind };
                item.Click += (_, _) => { _kind = kind == "All types" ? null : kind; _results.FilterLabel = _kind ?? "Filter"; Filter(); };
                menu.Items.Add(item);
            }
            _results.Filter.Flyout = menu;
        }

        private void Open(bool folder)
        {
            if (!_converting) _job?.Cancel();
            Mark(_checked.ToArray(), false);
            _folder = folder;
            _inside = !folder;
            _module = Module;
            SetScope();
            _kind = null;
            _results.FilterLabel = "Filter";
            _results.Search.Text = "";
            _results.Recursive.IsChecked = true;
            _focused = null;
            _source.SourcePath = folder ? "OTWIN32" : Module;
            _locations.Children.Clear();
            if (folder) _locations.Children.Add(Command("OTWIN32", () => NavigateFolder(null)));
            _locations.Children.Add(Command(Module, () => NavigateFolder(Module)));
            if (folder && File.Exists(Path.Combine(_root, "exe-index.json.gz")))
                _locations.Children.Add(Command(ProgramModule, () => NavigateFolder(ProgramModule)));
            if (_job is null)
            {
                _feedback.Text = "";
                _report.Visibility = Visibility.Collapsed;
            }
            Filter();
        }

        private void Filter()
        {
            var query = _results.Search.Text.Trim();
            _visible = _all.Where(tile =>
                (_checkedOnly.IsChecked != true || _checked.Contains(tile)) &&
                (_inside ? tile.Reference.ModuleName == _module : tile.Reference.Directory is not null || _results.Recursive.IsChecked == true) &&
                (_kind is null || tile.Reference.Kind == _kind) &&
                (tile.DisplayName + " " + tile.Reference.Id + " " + tile.Caption).Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            _filtering = true;
            _rows.Show(_visible);
            _tiles.ItemsView.ItemsSource = _visible;
            var focus = (_focused is not null && _visible.Contains(_focused) ? _focused : null) ??
                _visible.FirstOrDefault(row => row.Reference.Id == "STEADY.MID") ??
                _visible.FirstOrDefault(row => row.Reference.Image?.File.Contains("shop_independence",
                StringComparison.OrdinalIgnoreCase) == true) ?? _visible.FirstOrDefault();
            _tiles.ItemsView.SelectedItem = focus is not null && _visible.Contains(focus) ? focus : null;
            if (_tiles.ViewMode == BrowserViewMode.List) _details.SelectedItem = _tiles.ItemsView.SelectedItem as ResourceTile;
            if (_focused is null && focus is not null) _tiles.ItemsView.ScrollIntoView(focus);
            _filtering = false;
            if (focus != _focused || focus is null) Inspect(focus);
            Sync();
        }

        private void Mark(IEnumerable<ResourceTile> tiles, bool value)
        {
            foreach (var tile in tiles)
            {
                if (value) _checked.Add(tile); else _checked.Remove(tile);
                tile.RefreshExportCheck();
            }
            if (_checkedOnly.IsChecked == true)
            {
                _checkedOnly.IsChecked = _checked.Count > 0;
                Filter();
                return;
            }
            Sync();
        }

        private void Sync()
        {
            var n = _visible.Count(_checked.Contains);
            _results.SelectVisible.IsEnabled = _visible.Length > 0;
            _results.SelectVisible.IsChecked = n == 0 ? false : n == _visible.Length ? true : null;
            _results.Status.Text = $"{_visible.Length} resources";
            _results.CheckedStatus.Text = $"{_checked.Count} checked · {_checked.Count(tile => tile.Reference.Convertible)} convertible";
            _extract.IsEnabled = _checked.Count > 0 && _job is null;
            _checkedOnly.IsEnabled = _checked.Count > 0;
            _single.IsEnabled = _focused is not null && _job is null;
            _replace.IsEnabled = _replaceConverted.IsEnabled = _job is null;
            int count = _checked.Count(tile => tile.Reference.Convertible);
            _convert.IsEnabled = _job is null && count > 0;
            _checkSummary.Text = $"{count:N0} convertible · {_checked.Count - count:N0} original only";
            if (count > 0)
            {
                var sources = _checked.Select(t => t.Reference).Where(r => r.Convertible).ToArray();
                int outputs = sources.Select(ConversionPath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                int manifests = sources.Where(r => r.ModuleName is not null).DistinctBy(ModuleFolder).Count();
                _checkSummary.Text += $" · {outputs:N0} output files";
                if (manifests > 0)
                {
                    _checkSummary.Text += manifests == 1 ? " + 1 manifest" : $" + {manifests:N0} manifests";
                }
            }
            _cancel.Visibility = _job is null ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void Inspect(ResourceTile? tile)
        {
            _render?.Cancel();
            using var render = new CancellationTokenSource();
            _render = render;
            _playWhenReady = false;
            _focused = tile;
            _single.IsEnabled = tile is not null && _job is null;
            var row = tile?.Reference;
            _title.Text = row?.Title ?? "Select a resource";
            _info.Text = row is null ? "" : $"{row.Id} · {row.Size:N0} bytes";
            _preparingAudio = row?.Kind is "EmbeddedWav" or "LooseMid" or "LooseWav";
            _audio.Load(null);
            _picture.Clear();
            bool hasImage = row?.Image is not null || row?.Kind == "Cursor";
            _picture.Visibility = hasImage ? Visibility.Visible : Visibility.Collapsed;
            _audio.View.Visibility = _preparingAudio ? Visibility.Visible : Visibility.Collapsed;
            _descriptionHost.Visibility = !hasImage && !_preparingAudio
                ? Visibility.Visible : Visibility.Collapsed;
            _description.Text = "";
            try
            {
                _description.Text = row?.Kind switch
                {
                    "RcDataText" => ResourceText(row),
                    "StringTable" => string.Join("\n\n", Strings(row).Select(item => $"{item.Id}  {item.Value}")),
                    null => "",
                    _ => $"{row.Kind} · {OregonResource.Identifier(row.Name)}\nOpen Contents to inspect the original bytes."
                };
                var source = _data;
                if (row?.Kind == "LooseWav")
                {
                    await _bytes.SetReaderAsync(null);
                    render.Token.ThrowIfCancellationRequested();
                    source = await ReadRecordingAsync(row, render.Token);
                    if (_closed || render.IsCancellationRequested) return;
                    _info.Text = $"{row.TextLabel} · 22.05 kHz · 8-bit";
                }
                if (row?.Kind == "Cursor")
                {
                    _picture.SetSource(CursorImage(row, render.Token));
                }
                else if (row?.Image is { } picture)
                {
                    _picture.SetSource(Decode(picture, CancellationToken.None));
                }
                else if (row?.Kind is "EmbeddedWav" or "LooseMid" or "LooseWav")
                {
                    byte[] playback;
                    if (row.Kind == "LooseMid")
                    {
                        var song = _songs[row.Id];
                        var bank = _soundFont ?? throw new InvalidOperationException("Select a MIDI sound bank.");
                        _info.Text = $"{row.TextLabel} · Rendering…";
                        await _bytes.SetReaderAsync(null);
                        render.Token.ThrowIfCancellationRequested();
                        playback = await Task.Run(() => RenderSong(song, bank, render.Token), render.Token);
                        if (_closed || render.IsCancellationRequested) return;
                        _info.Text = $"{row.TextLabel} · 44.1 kHz · Stereo";
                    }
                    else playback = row.Kind == "LooseWav" ? source : source.AsSpan(row.Start, row.Size).ToArray();
                    // Contents keeps the original MID or WAVE even when the player uses synthesized PCM.
                    _preparingAudio = false;
                    _audio.Load(_ => Task.FromResult(playback), _playWhenReady);
                }
                AssetContentReader? reader = null;
                if (row is not null)
                {
                    var stream = new MemoryStream(source, row.Start, row.Size, writable: false);
                    reader = new AssetContentReader(_ => ValueTask.FromResult<Stream>(stream), stream,
                        new AssetReference("oregon-review", row.ModuleName ?? row.Id, row.Id), row.Size, CancellationToken.None);
                }
                await _bytes.SetReaderAsync(reader);
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { if (!_closed && _render == render) _info.Text = error.Message; }
            finally
            {
                if (_render == render)
                {
                    _preparingAudio = false;
                    _render = null;
                }
            }
        }

        public void SetActive(bool active)
        {
            _active = active;
            UpdatePresentation();
            if (!active && (!_converting || _closed)) _job?.Cancel();
        }

        private void UpdatePresentation()
        {
            var showing = _active && !_layout.IsPreviewCollapsed;
            _bytes.SetPresentationActive(showing && _layout.OpenRailPage == _contentsPage);
            bool listening = showing && _layout.OpenRailPage == _layout.PreviewPage;
            if (!listening) _playWhenReady = false;
            _audio.SetActive(listening);
        }

        private void Activate(ResourceTile tile)
        {
            _layout.ShowRailPage(_layout.PreviewPage);
            if (_focused != tile) Inspect(tile);
            if (_preparingAudio) _playWhenReady = true;
            else _audio.Play();
        }

        public async ValueTask DisposeAsync()
        {
            _closed = true;
            _bankLifetime.Cancel();
            _render?.Cancel();
            SetActive(false);
            await _loading;
            await _bankChange;
            _bankLifetime.Dispose();
            await _work;
            await _audio.DisposeAsync();
            _picture.Clear();
            await _bytes.DisposeAsync();
            await _views.DisposeAsync();
            _receipt.Dispose();
            _table.Dispose();
            _tiles.Dispose();
            await _loader.DisposeAsync();
            await _layout.DisposeAsync();
        }
    }
}
