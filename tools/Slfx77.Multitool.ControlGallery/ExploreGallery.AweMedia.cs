// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private AweActorPane? _aweMeshes;
    private AweMediaPane? _aweSounds, _aweTextures;

    private FrameworkElement AweMedia(string kind)
    {
        if (_artwork is null) return MissingModel();
        var (header, bar) = SampleSource("PC");
        header.SourceLabel = "Jimmy Neutron vs. Jimmy Negatron";
        bar.SourcePath = "Negatron / DATA1 · Review sample";
        var files = new MenuFlyout();
        var extraImages = kind == "textures" ? PrivateModel<MediaEntry[]>("awe-media/planes/catalog") : null;
        var recovery = kind == "sounds" ? PrivateModel<ReviewPack<RecoveredContainer>>("awe-recovery/index") : null;
        bool hasRecovery = recovery != null && RecoveredSounds(recovery).Any();
        Action<string?> open;
        string[] paths;
        FrameworkElement body;
        if (kind == "meshes")
        {
            var pane = _aweMeshes = new AweActorPane(this, models: true);
            open = path => pane.Open("jimmy-negatron", path);
            paths = pane.ModelFiles();
            body = pane.View;
        }
        else
        {
            var rows = PrivateModel<MediaEntry[]>("awe-media/catalog")?.Where(r => r.Kind == kind).ToArray();
            if (rows is not { Length: > 0 }) return MissingModel();
            if (extraImages is { Length: > 0 }) rows = [.. rows, .. extraImages];
            if (hasRecovery) rows = [.. rows, .. RecoveredSounds(recovery!)];
            var pane = new AweMediaPane(this, rows, kind == "textures", recovery);
            if (kind == "textures") _aweTextures = pane;
            else _aweSounds = pane;
            paths = rows.Select(r => r.SourcePath).Distinct().Order().ToArray();
            open = pane.Open;
            body = pane.View;
        }
        string? scope = null;
        void ChangeSource(string? path)
        {
            scope = path;
            bool sample = path == "images" || path?.StartsWith("images/", StringComparison.Ordinal) == true;
            header.SourceLabel = sample ? "Loose images" : "Jimmy Neutron vs. Jimmy Negatron";
            bar.SourcePath = sample ? path == "images" ? "Image samples" : "Image samples / " + path![7..]
                : path is null ? "Negatron / DATA1 · Review sample" : "DATA1 / " + path;
            if (path == "recovery" || path?.StartsWith("recovery/", StringComparison.Ordinal) == true)
            {
                header.SourceLabel = "Jimmy Neutron: Boy Genius";
                bar.SourcePath = path == "recovery" ? "Boy Genius / DATA1 · OMT recovery" : "Boy Genius / DATA1 / " + path[9..];
            }
            open(path);
        }
        foreach (var path in paths)
        {
            var item = new MenuFlyoutItem { Text = path };
            item.Click += (_, _) => ChangeSource(path);
            files.Items.Add(item);
        }
        var prefix = "Awe.Media." + kind;
        var file = bar.AddCommand("Gallery.Toolbar.File", prefix + ".File", new SymbolIcon(Symbol.OpenFile), (_, _) => { });
        file.Flyout = files;
        var folders = bar.AddCommand("Gallery.Toolbar.Folder", prefix + ".Folder", new SymbolIcon(Symbol.Folder),
            (_, _) => { if (!hasRecovery && extraImages is not { Length: > 0 }) ChangeSource(null); });
        if (hasRecovery || extraImages is { Length: > 0 })
        {
            var menu = new MenuFlyout();
            var negatron = new MenuFlyoutItem { Text = "Negatron / DATA1" };
            negatron.Click += (_, _) => ChangeSource(null);
            var samples = new MenuFlyoutItem { Text = hasRecovery ? "Boy Genius / OMT recovery" : "Image samples · DDS and GIF" };
            samples.Click += (_, _) => ChangeSource(hasRecovery ? "recovery" : "images");
            menu.Items.Add(negatron);
            menu.Items.Add(samples);
            folders.Flyout = menu;
        }
        bar.AddCommand("Gallery.Toolbar.Refresh", prefix + ".Reload", new SymbolIcon(Symbol.Refresh), (_, _) => ChangeSource(scope));
        ChangeSource(null);
        return WithToolbar(header, body);
    }

    private sealed record MediaPlane(string File, int Width, int Height, bool Alpha);
    private sealed record MediaEntry(string Kind, string File, string Name, string Source, int Size, int? Chunk,
        int Width, int Height, int Depth, int? Key, int Stride, int Channels, int Bits, int Rate,
        int Frames, int Samples, int[][]? Loops, int[]? Cues, MediaPlane[]? Planes, string? Axis,
        string? Origin, string? Format, string? Warning, bool Alpha, string? Sha = null, long? Offset = null, RecoveredEntry? Recovered = null)
    {
        public string SourcePath => Recovered != null ? "recovery/omt/" + Source : Planes is not null ? "images/" + Name : Source == "Loose files" ? "png/" + Name : "omt/" + Source;
        public string OutputPath => Path.Combine(Source, Source == "Loose files" ? Name : Name + (Kind == "sounds" ? ".wav" : ".png"));
    }

    private sealed class MediaTile : ThumbnailItem<MediaEntry>
    {
        public override string AutomationKey => Reference.File;
        public override string Badge => Reference.Recovered is null ? "" : "Recovered";
        public override bool CanRequestThumbnail => true;
        public override string NoArtworkGlyph => "\uE8D6";
        public override string Caption => Reference.Kind == "textures"
            ? $"{Reference.Width} × {Reference.Height} · " + ImageCaption
            : $"{(double)Reference.Frames / Reference.Rate:F2} s · {Reference.Channels} ch";

        private string ImageCaption => Reference.Planes is { Length: > 1 } planes
            ? $"{planes.Length} {(Reference.Axis == "frame" ? "frames" : "levels")}"
            : Reference.Format ?? $"{Reference.Depth}-bit";
    }

    private sealed partial class AweMediaPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly bool _images;
        private readonly string _root;
        private readonly BrowserWorkspace _workspace = BrowserWorkspace.CreateExploreWorkspace();
        private readonly BrowserFilterToolbar _filters = new();
        private readonly ThumbnailGallery _tiles = new() { RevealUncheckedCheckForSelection = false };
        private readonly StackPanel _sources = Column(), _description = Column(), _export = Column();
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle"), _status = Label("", "ExploreMetadataStyle");
        private readonly ImagePreviewControl _image = new() { Height = 300 };
        private readonly CheckBox _loop = new() { Content = "Loop" };
        private readonly CheckBox _transparent = new() { Content = "Transparent" };
        private readonly ComboBox _depth = new() { Header = "Depth" }, _size = new() { Header = "Size" };
        private readonly SelectorBar _tabs = new();
        private readonly Button _single, _checked, _batch, _every, _displayed;
        private int _plane;
        private bool _bindingImage, _hasImage;
        private readonly HashSet<MediaTile> _marks = [];
        private readonly HashSet<string> _collapsed = [];
        private readonly Dictionary<string, CheckBox> _groupChecks = [];
        private readonly List<ThumbnailGroup> _groups = [];
        private readonly MediaTile[] _all;
        private readonly ThumbnailLoader<MediaEntry> _loader;
        private readonly Task _ready;
        private MediaTile[] _scope = [], _visible = [];
        private string _source = "";
        private MediaTile? _selection;
        private bool _projecting, _active = true, _closed;
        private CancellationTokenSource? _exporting;
        private Task _saving = Task.CompletedTask;
        public FrameworkElement View => _workspace;

        public AweMediaPane(ExploreGallery gallery, MediaEntry[] entries, bool images, ReviewPack<RecoveredContainer>? recovery)
        {
            _gallery = gallery;
            _images = images;
            _recovery = recovery;
            _root = Path.Combine(gallery._artwork!, "demo", "models", "awe-media");
            _all = entries.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(r => new MediaTile { Reference = r, DisplayName = r.Name }).ToArray();
            foreach (var tile in _all)
                tile.BindExportCheck(() => _marks.Contains(tile), value => Mark([tile], value));
            _loader = new ThumbnailLoader<MediaEntry>(_tiles.DispatcherQueue, 192, 2);
            var thumbnails = _loader.BeginContentSessionAsync(async (row, size, token) =>
            {
                if (_images) return new ThumbnailContent(ImageThumbnailFitter.Fit(Decode(row, token), size, token));
                return await WaveThumbnailAsync(await ReadSoundAsync(row, token), size, token);
            });
            _tiles.ThumbnailRequested += (_, tile) => { if (tile is MediaTile { CanRequestThumbnail: true } row) _loader.Request(row); };
            _tiles.ItemsView.SelectionChanged += (_, _) =>
            {
                if (!_projecting && _tiles.ItemsView.SelectedItem is MediaTile item) Inspect(item);
            };
            _tiles.ItemActivated += (_, tile) =>
            {
                if (tile is not MediaTile row) return;
                if (_selection != row) Inspect(row);
                if (_active) _player?.Play();
            };
            _tiles.GroupExpansionRequested += (_, group) =>
            {
                if (!_collapsed.Add(group.DisplayName)) _collapsed.Remove(group.DisplayName);
                Filter();
            };
            _tiles.UseExploreTiles(124);
            _filters.SelectionCommandsVisible = true;
            _filters.SelectAllRequested += (_, _) => Mark(_visible, true);
            _filters.SelectNoneRequested += (_, _) => Mark(_marks.ToArray(), false);
            _filters.SearchChanged += (_, _) => Filter();
            var browser = new Grid { RowSpacing = 6 };
            browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browser.RowDefinitions.Add(new RowDefinition());
            browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            browser.Children.Add(_filters);
            Grid.SetRow(_tiles, 1);
            browser.Children.Add(_tiles);
            Grid.SetRow(_count, 2);
            browser.Children.Add(_count);
            _workspace.BrowserHeader = Label(images ? "Containers" : "Audio", "BodyStrongTextBlockStyle");
            _workspace.BrowserContent = images ? Scroll(_sources) : browser;
            if (images) _workspace.PreviewContent = browser;
            else
            {
                _player = new ReviewWavePlayer(gallery, "Awe.Audio.Preview", _status);
                _workspace.BrowserHeader = _recovered;
                _workspace.PreviewContent = SoundPreview(_player);
                _workspace.InspectorHeader = _tabs;
                _workspace.BrowserMinimumWidth = 195;
            }
            _workspace.InitialBrowserWidth = new(images ? 209 : 360);
            _workspace.InitialInspectorWidth = new(images ? 408 : 340);
            _workspace.InspectorMinimumWidth = images ? 270 : 195;
            _image.SetLocalization(gallery._localization);
            if (images)
            {
                foreach (var option in new[] { "Any depth", "8-bit", "16-bit", "24-bit", "32-bit" }) _depth.Items.Add(option);
                foreach (var option in new[] { "Any size", "Tiny (≤16 px)", "Sprite (17–128)", "Large (>128)" }) _size.Items.Add(option);
                _depth.SelectedIndex = _size.SelectedIndex = 0;
                _depth.SelectionChanged += (_, _) => Filter();
                _size.SelectionChanged += (_, _) => Filter();
                _transparent.Click += (_, _) => Filter();
                _filters.Filters = Column(_depth, _size, _transparent);
            }
            _tabs.Items.Add(new SelectorBarItem { Text = "Details" });
            _tabs.Items.Add(new SelectorBarItem { Text = "Export" });
            _tabs.SelectedItem = _tabs.Items[0];
            _tabs.SelectionChanged += (_, _) =>
            {
                bool details = _tabs.SelectedItem == _tabs.Items[0];
                _description.Visibility = details ? Visibility.Visible : Visibility.Collapsed;
                _export.Visibility = details ? Visibility.Collapsed : Visibility.Visible;
            };
            _single = Command(images ? "Export this image" : "Export this sound", () => { if (_selection is not null) Save([_selection]); });
            _displayed = Command("Export displayed frame or mip", () =>
            {
                if (_selection is not null && _hasImage) Save([_selection], _plane);
            });
            _displayed.Visibility = Visibility.Collapsed;
            _image.FrameChanged += OnPlaneChanged;
            _image.MipLevelChanged += OnPlaneChanged;
            _checked = Command("Export checked", () => Save(_marks.ToArray()));
            _batch = Command(images ? "Export what is shown" : "Export this container", () =>
                Save(images ? _visible : IndexedSounds().Where(t => t.Reference.Source == _selection?.Reference.Source).ToArray()));
            _every = Command(images ? "Export every image" : "Export every sound", () => Save(images ? _scope : IndexedSounds().ToArray()));
            foreach (var button in new[] { _single, _displayed, _checked, _batch, _every })
                _export.Children.Add(button);
            if (images) _export.Children.Add(Command("Cancel", () => _exporting?.Cancel()));
            _export.Visibility = Visibility.Collapsed;
            var inspector = images ? Column(_image, _tabs, _description, _export, _status)
                : Column(_description, _export, _progress, _cancel, _status);
            _workspace.InspectorContent = Scroll(inspector);
            _workspace.Initialize(gallery._localization, "Explore.Assets", "SceneInspection.Details", images ? "Awe.Textures" : "Awe.Sounds");
            _ready = Task.WhenAll(thumbnails.AsTask(), _filters.InitializeAsync(_tiles, gallery._localization));
            _tiles.ViewMode = BrowserViewMode.Thumbnails;
        }

        private Slfx77.Multitool.Core.Media.DecodedImage Decode(MediaEntry row, CancellationToken token)
        {
            return DecodeFile(row.File, token);
        }

        private Slfx77.Multitool.Core.Media.DecodedImage DecodeFile(string path, CancellationToken token)
        {
            using var file = File.OpenRead(Path.Combine(_root, path));
            return ImageThumbnailDecoder.Decode(file, 4096 * 4096, 4096, token);
        }

        public void Open(string? path)
        {
            _exporting?.Cancel();
            _collapsed.Clear();
            _scope = _all.Where(t => path switch
            {
                null => t.Reference.Planes is null && t.Reference.Recovered is null,
                "recovery" => t.Reference.Recovered != null,
                "images" => t.Reference.Planes is not null,
                _ => t.Reference.SourcePath == path
            }).ToArray();
            var initial = path == "images" ? "rugsmall01.dds" : _images ? "jimycarl.png" : "Electro1b powerplant";
            _selection = _scope.FirstOrDefault(t => t.DisplayName == initial) ?? _scope.First();
            _source = _selection.Reference.Source;
            if (!_images)
            {
                _recovered.IsEnabled = _selection.Reference.Recovered != null;
                _recovered.IsChecked = _recovered.IsEnabled;
                if (_recovered.IsEnabled) _payload = _gallery.RecoveryPayload(_recovery!);
                ToolTipService.SetToolTip(_recovered, _recovered.IsEnabled ? "Unique, nonsilent recordings from free blocks"
                    : "Open folder → Boy Genius / OMT recovery to browse recovered audio.");
            }
            _loop.IsChecked = false;
            _status.Text = "";
            Mark(_marks.ToArray(), false);
            _filters.Query = "";
            if (_images)
            {
                _workspace.BrowserHeader = Label(_selection.Reference.Planes is null ? "Containers" : "Sources", "BodyStrongTextBlockStyle");
                _sources.Children.Clear();
                _groupChecks.Clear();
                foreach (var source in _scope.Select(t => t.Reference.Source).Distinct().OrderBy(s => s == "Loose files").ThenBy(s => s))
                {
                    var group = _scope.Where(t => t.Reference.Source == source).ToArray();
                    var tick = new CheckBox { MinWidth = 0, Width = 30, IsThreeState = false };
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tick, "Check " + source);
                    _groupChecks.Add(source, tick);
                    tick.Click += (_, _) => Mark(group, !group.All(_marks.Contains));
                    var button = Command($"{source} ({group.Length})", () =>
                    {
                        _source = source;
                        _selection = group[0];
                        _filters.Query = "";
                        ResetFilters();
                        Inspect(_selection);
                    });
                    _sources.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { tick, button } });
                }
            }
            ResetFilters();
            if (_selection != null) Inspect(_selection);
        }

        private void ResetFilters()
        {
            if (_images)
            {
                _depth.SelectedIndex = _size.SelectedIndex = 0;
                _transparent.IsChecked = false;
            }
            Filter();
        }

        private bool Matches(MediaEntry entry)
        {
            if (!_images) return entry.Recovered == null || _recovered.IsChecked == true;
            int extent = Math.Max(entry.Width, entry.Height);
            int size = extent <= 16 ? 1 : extent <= 128 ? 2 : 3;
            return entry.Source == _source && (_depth.SelectedIndex <= 0 || entry.Depth == _depth.SelectedIndex * 8)
                && (_size.SelectedIndex <= 0 || _size.SelectedIndex == size)
                && (_transparent.IsChecked != true || entry.Key.HasValue || entry.Alpha);
        }

        private void Filter()
        {
            string query = _filters.Query.Trim();
            var matches = _scope.Where(t => Matches(t.Reference) &&
                $"{t.DisplayName} {t.Reference.Source} {t.Reference.Chunk}".Contains(query, StringComparison.OrdinalIgnoreCase));
            _projecting = true;
            if (_images)
            {
                _visible = matches.ToArray();
                _tiles.ItemsView.ItemsSource = _visible;
            }
            else
            {
                _groups.Clear();
                var visible = new List<MediaTile>();
                foreach (var group in matches.GroupBy(t => t.Reference.Source).OrderBy(g => g.Key))
                {
                    bool expanded = query.Length > 0 || !_collapsed.Contains(group.Key);
                    var items = expanded ? group.ToArray() : [];
                    visible.AddRange(items);
                    var entire = _scope.Where(t => t.Reference.Source == group.Key).ToArray();
                    var header = new ThumbnailGroup(items) { DisplayName = group.Key, IsExpanded = expanded, CanCheck = true };
                    header.BindExportGroupCheck(() => Aggregate(entire), value => Mark(entire, value));
                    _groups.Add(header);
                }
                _visible = visible.ToArray();
                _tiles.SetGroupedSource(_groups);
                UpdateSoundSelection();
            }
            _tiles.ItemsView.SelectedItem = _selection is not null && _visible.Contains(_selection) ? _selection : null;
            _projecting = false;
            Sync();
        }

        private bool? Aggregate(MediaTile[] group)
        {
            int n = group.Count(_marks.Contains);
            return n == 0 ? false : n == group.Length ? true : null;
        }

        private void Mark(MediaTile[] entries, bool value)
        {
            foreach (var tile in entries)
            {
                if (value) _marks.Add(tile);
                else _marks.Remove(tile);
                tile.RefreshExportCheck();
            }
            Sync();
        }

        private IEnumerable<MediaTile> IndexedSounds() => _scope.Where(t => t.Reference.Recovered is null);

        private void Sync()
        {
            foreach (var pair in _groupChecks)
                pair.Value.IsChecked = Aggregate(_scope.Where(t => t.Reference.Source == pair.Key).ToArray());
            foreach (var group in _groups) group.RefreshExportCheck();
            _count.Text = $"{_visible.Length} visible · {_marks.Count} checked";
            _single.IsEnabled = _exporting is null && _selection is not null;
            _displayed.Visibility = _images ? Visibility.Visible : Visibility.Collapsed;
            if (_images)
            {
                var entry = _selection?.Reference;
                var multi = entry?.Planes is { Length: > 1 };
                bool frame = entry?.Axis == "frame";
                _single.Content = !multi ? "Export this image" : frame ? "Export first frame" : "Export top level";
                _displayed.Content = !multi ? "Export displayed PNG" : frame ? "Export displayed frame" : "Export displayed mip";
            }
            _displayed.IsEnabled = _exporting is null && _hasImage;
            _checked.IsEnabled = _exporting is null && _marks.Count > 0;
            _batch.IsEnabled = _exporting is null && (_images ? _visible.Length > 0 : _selection?.Reference is { Recovered: null });
            _every.IsEnabled = _exporting is null && (_images ? _scope.Length > 0 : IndexedSounds().Any());
            if (!_images)
            {
                UpdateSoundChecks();
                _progress.Visibility = _cancel.Visibility = _exporting is null ? Visibility.Collapsed : Visibility.Visible;
                _destination.IsEnabled = _exporting is null;
            }
        }

        private void Inspect(MediaTile selected)
        {
            _selection = selected;
            var row = selected.Reference;
            _description.Children.Clear();
            _description.Children.Add(Label(row.Name, "ExploreSectionHeadingStyle"));
            void Fact(string key, string value) => _description.Children.Add(ExplorePropertyRow.Text(key, value));
            Fact("Source", row.Source);
            if (row.Chunk.HasValue) Fact("Chunk ID", row.Chunk.Value.ToString());
            try
            {
                if (_images)
                {
                    _hasImage = false;
                    _image.Clear();
                    SetImage(row, 0, false);
                    return;
                }
                else
                {
                    Fact("Format", $"PCM · {row.Bits}-bit");
                    Fact("Channels", row.Channels.ToString());
                    Fact("Sample rate", $"{row.Rate:N0} Hz");
                    Fact("Duration", $"{(double)row.Frames / row.Rate:F3} s");
                    Fact("Sample frames", $"{row.Frames:N0}");
                    Fact("Loop frames", row.Loops is { Length: > 0 }
                        ? string.Join(", ", row.Loops.Select(range => $"{range[0]:N0} – {range[1]:N0}")) : "None");
                    Fact("Cue points", row.Cues is { Length: > 0 } ? string.Join(", ", row.Cues.Select(p => p.ToString("N0"))) : "None");
                    if (row.Offset.HasValue) Fact("Offset", $"0x{row.Offset:X8}");
                    if (row.Recovered != null) Fact("Recovered", row.Recovered.Origin);
                    LoadAudio(row, false);
                }
                Fact("Stored bytes", $"{row.Size:N0}");
            }
            catch (Exception error) { _status.Text = error.Message; }
            Sync();
        }

        private void SetImage(MediaEntry row, int index, bool preserve)
        {
            var choices = row.Planes;
            var plane = choices?[index];
            var image = DecodeFile(plane?.File ?? row.File, CancellationToken.None);
            _bindingImage = true;
            try
            {
                _image.SetSource(image, preserve);
                if (!preserve && choices is { Length: > 1 })
                {
                    if (row.Axis == "mip")
                        _image.SetMipLevels(choices.Select((p, i) => new ImageMipOption(i, p.Width, p.Height)));
                    else
                        _image.SetFrames(choices.Select((_, i) => new ImageFrameOption(i)));
                }
            }
            finally { _bindingImage = false; }
            _plane = index;
            _hasImage = true;
            _status.Text = row.Warning ?? "";
            _description.Children.Clear();
            _description.Children.Add(Label(row.Name, "ExploreSectionHeadingStyle"));
            void Fact(string key, string value) => _description.Children.Add(ExplorePropertyRow.Text(key, value));
            Fact("Source", row.Origin ?? row.Source);
            if (row.Chunk.HasValue) Fact("Chunk ID", row.Chunk.Value.ToString());
            if (row.Format is not null) Fact("Format", row.Format);
            if (choices is { Length: > 1 })
                Fact(row.Axis == "mip" ? "Mip level" : "Frame", row.Axis == "mip"
                    ? $"{index} · {choices.Length} levels" : $"{index + 1} of {choices.Length}");
            Fact("Dimensions", $"{image.Width} × {image.Height}");
            Fact(plane is null ? "Depth" : "Decoded depth", $"{row.Depth}-bit");
            Fact("Transparency", plane?.Alpha == true ? "Alpha" : row.Key is null ? "None" : $"Color key 0x{row.Key:X}");
            if (row.Stride > 0) Fact("Row bytes", $"{row.Stride:N0}");
            Fact("Decoded bytes", $"{image.Width * image.Height * 4:N0}");
            Fact("Stored bytes", $"{row.Size:N0}");
            Sync();
        }

        private void OnPlaneChanged(object? sender, int index)
        {
            if (_bindingImage || !_hasImage || _selection?.Reference is not { Planes.Length: > 1 } row) return;
            try { SetImage(row, index, true); }
            catch (Exception error)
            {
                _bindingImage = true;
                try
                {
                    if (row.Axis == "mip") _image.SetMipLevel(_plane);
                    else _image.SetFrame(_plane);
                }
                finally { _bindingImage = false; }
                _status.Text = error.Message;
            }
        }

        private void Save(MediaTile[] rows, int? plane = null)
        {
            if (_exporting is null && rows.Length > 0) _saving = SaveAsync(rows, plane);
        }
        private async Task SaveAsync(MediaTile[] rows, int? plane)
        {
            using var owner = new CancellationTokenSource();
            _exporting = owner;
            Sync();
            try
            {
                _progress.Value = 0;
                _progress.Maximum = rows.Length;
                var folder = _images ? await _gallery._picker.PickFolderAsync()
                    : await _destination.CaptureAsync(_gallery._picker.PickFolderAsync, () => _active && !_closed && !owner.IsCancellationRequested);
                if (folder is null) return;
                int saved = 0, skipped = 0;
                foreach (var row in rows)
                {
                    var source = row.Reference;
                    var file = source.File;
                    var path = source.OutputPath;
                    if (plane is int index)
                    {
                        file = source.Planes?[index].File ?? source.File;
                        var frame = source.Axis == "frame" ? index : 0;
                        var mip = source.Axis == "mip" ? index : 0;
                        path = Path.Combine(source.Source, $"{source.Name}.frame-{frame}.mip-{mip}.png");
                    }
                    var bytes = _images ? await File.ReadAllBytesAsync(Path.Combine(_root, file), owner.Token)
                        : await ReadSoundAsync(source, owner.Token);
                    if (await SaveOriginalAsync(folder, path, bytes, false, owner.Token)) saved++;
                    else skipped++;
                    _progress.Value = saved + skipped;
                    _status.Text = $"{saved} exported · {skipped} skipped";
                }
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { _status.Text = "Export canceled."; }
            catch (Exception error) { _status.Text = error.Message; }
            finally { _exporting = null; Sync(); }
        }

        public void SetActive(bool active)
        {
            _active = active;
            _player?.SetActive(active);
            if (!active)
            {
                _exporting?.Cancel();
            }
        }
        public async ValueTask DisposeAsync()
        {
            if (_closed) return;
            _closed = true;
            SetActive(false);
            await Task.WhenAll(_ready, _saving);
            if (_player != null) await _player.DisposeAsync();
            _image.Clear();
            await _filters.DisposeAsync();
            _tiles.Dispose();
            await _loader.DisposeAsync();
            _workspace.Dispose();
        }
    }
}
