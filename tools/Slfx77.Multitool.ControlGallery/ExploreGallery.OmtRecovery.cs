// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Numerics;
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

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private RecoverySamples? _omtRecovery;
    private FrameworkElement OmtRecoverySample()
    {
        var model = PrivateModel<ReviewPack<RecoveredContainer>>("awe-recovery/index");
        if (model == null) { return MissingModel(); }
        _omtRecovery = new RecoverySamples(this, model);
        return _omtRecovery.View;
    }
    private sealed record RecoveredContainer(string Path, int Unreferenced, RecoveredEntry[] Rows);
    private sealed record RecoveredEntry(string Kind, int Offset, int Size, string Origin, bool Duplicate,
        bool Silent, int Start, int Length, int Vertices, int Triangles, int Width, int Height, int Rate,
        int Channels, int Bits, int Frames, int Samples, int[][]? Loops, int[]? Cues)
    {
        public string State => Duplicate ? "Duplicate" : Silent ? "Silent" : "Unique";
        public string Extension => Kind switch { "Canvas" => ".png", "Wave" => ".wav", _ => ".bin" };
        public string Name => $"{Kind.ToLowerInvariant()}_{Offset:x8}{Extension}";
        public string Description => Kind switch
        {
            "Canvas" => $"{Width} × {Height}", "Wave" => $"{Rate:N0} Hz · {Bits}-bit · {(double)Frames / Rate:F2} s",
            _ => $"{Vertices} vertices · {Triangles} triangles"
        };
    }
    private sealed record FoundAsset(string Path, RecoveredEntry Entry);
    private sealed class FoundTile : ThumbnailItem<FoundAsset>
    {
        public override string Caption => Reference.Entry.Description;
        public override string Badge => Reference.Entry.State;
        public override bool CanRequestThumbnail => true;
    }

    private sealed class RecoverySamples : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly ReviewPack<RecoveredContainer> _model;
        private readonly ReviewWavePlayer _audio;
        private readonly ImagePreviewControl _picture = new();
        private readonly ThumbnailGallery _tiles = new();
        private readonly ThumbnailLoader<FoundAsset> _loader;
        private readonly ItemTable _table = new();
        private readonly FileRows<FoundTile> _rows = new();
        private readonly ItemTableBinding<FoundTile> _binding;
        private readonly TextBox _input = new() { IsReadOnly = true, Text = "DATA1" };
        private readonly TextBox _query = new() { PlaceholderText = "Search results" };
        private readonly ComboBox _kind = Options("Recovery.Kind", "Kind", ["All kinds", "Canvas", "Shape", "Wave"]);
        private readonly CheckBox _all = new() { Content = "Include duplicates and silence" };
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _output = Label("", "ExploreMetadataStyle");
        private readonly StackPanel _details = Column();
        private readonly Slider _rotate = new() { Minimum = -180, Maximum = 180, Value = 32, Header = "Orbit" };
        private readonly Button _single = new() { Content = "Export selected" };
        private readonly Button _every = new() { Content = "Export all" };
        private readonly Button _cancel = new() { Content = "Cancel" };
        private readonly Button _scan = new() { Content = "Scan", Style = StyleFor("AccentButtonStyle") };
        private readonly ProgressBar _bar = new();
        private readonly ContentControl _sources;
        private readonly Task _load;
        private Task _job = Task.CompletedTask;
        private CancellationTokenSource? _stop;
        private byte[] _pack = [];
        private FoundTile[] _results = [];
        private FoundTile? _focus;
        private bool _updating, _closed;
        public FrameworkElement View { get; }

        public RecoverySamples(ExploreGallery gallery, ReviewPack<RecoveredContainer> model)
        {
            _gallery = gallery;
            _model = model;
            var view = gallery.Workspace("OmtRecovery", "Results", "Details");
            view.InitialBrowserWidth = new GridLength(385);
            view.InitialInspectorWidth = new GridLength(238);
            var choose = SampleBrowse("Omt.File", "Pick a source", model.Sources.Select(f =>
                (f.Path, (Action)(() => _input.Text = f.Path))));
            var folder = SampleBrowse("Omt.Folder", "Pick a folder", new[] { "DATA1", "omt" }.Select(f =>
                (f, (Action)(() => _input.Text = f))));
            choose.Content = "File…";
            folder.Content = "Folder…";
            _input.MinWidth = 160;
            _sources = new ContentControl
            {
                IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = Column(ToolButtons(_input, choose, folder), ToolButtons(_kind, _all, _scan))
            };
            _tiles.UseExploreTiles(124);
            _tiles.ViewMode = BrowserViewMode.Thumbnails;
            _tiles.Visibility = Visibility.Collapsed;
            _loader = new ThumbnailLoader<FoundAsset>(_tiles.DispatcherQueue, 192, 2);
            _tiles.ThumbnailRequested += (_, tile) =>
            {
                if (tile is FoundTile { CanRequestThumbnail: true } t) { _loader.Request(t); }
            };
            _binding = _table.Bind<FoundTile>(
            [
                new("file", "Gallery.Column.FileName", TableColumnKind.Text, t => t.DisplayName) { MinWidth = 175, Star = true },
                new("kind", "Gallery.Column.Kind", TableColumnKind.Text, t => t.Reference.Entry.Kind) { Width = 85 },
                new("offset", "Gallery.Column.Sourceoffset", TableColumnKind.Text, t => $"0x{t.Reference.Entry.Offset:X8}") { Width = 116 },
                new("size", "Gallery.Column.Size", TableColumnKind.Bytes, t => t.Reference.Entry.Size) { Width = 90 },
                new("origin", "Gallery.Column.Origin", TableColumnKind.Text, t => t.Reference.Entry.Origin) { Width = 104 },
                new("state", "Gallery.Column.State", TableColumnKind.Text, t => t.Reference.Entry.State) { Width = 96 },
                new("source", "Gallery.Column.Source", TableColumnKind.Text, t => t.Reference.Path) { Width = 202 }
            ], _rows, new TableOptions(), gallery._localization);
            _binding.SelectionChanged += (_, row) =>
            {
                if (!_updating && row != null && _table.Visibility == Visibility.Visible) { Inspect(row); }
            };
            _tiles.ItemsView.SelectionChanged += (_, _) =>
            {
                if (!_updating && _tiles.Visibility == Visibility.Visible && _tiles.ItemsView.SelectedItem is FoundTile row) { Inspect(row); }
            };
            var surface = new Grid();
            surface.Children.Add(_table);
            surface.Children.Add(_tiles);
            var toggles = ToolButtons(Command("Details", () => Mode(false)), Command("Thumbnails", () => Mode(true)));
            view.BrowserContent = WithToolbar(Column(toggles, _query), surface);
            _audio = new ReviewWavePlayer(gallery, "Awe.Recovery.Audio", _output);
            _audio.View.Visibility = Visibility.Collapsed;
            _binding.ItemActivated += (_, row) => Activate(row);
            _tiles.ItemActivated += (_, tile) => { if (tile is FoundTile row) Activate(row); };
            _picture.SetLocalization(gallery._localization);
            var preview = new Grid();
            preview.Children.Add(_picture);
            preview.Children.Add(_audio.View);
            view.PreviewContent = WithToolbar(_rotate, preview);
            view.InspectorContent = Scroll(_details);
            _rotate.ValueChanged += (_, _) =>
            {
                if (_focus?.Reference.Entry.Kind == "Shape") { _picture.SetSource(Shape(_focus.Reference.Entry, (float)_rotate.Value)); }
            };
            _query.TextChanged += (_, _) => Project();
            _scan.Click += (_, _) => _job = RunAsync(true, false);
            _single.Click += (_, _) => _job = RunAsync(false, false);
            _every.Click += (_, _) => _job = RunAsync(false, true);
            _cancel.Click += (_, _) => _stop?.Cancel();
            var layout = JobLayout(Column(Label("OMT carving", "ExploreSectionHeadingStyle"), _sources, _status), view,
                Column(_bar, Label("Export replaces matching files in the chosen folder.", "ExploreMetadataStyle"), _output, ToolButtons(_single, _every, _cancel)));
            layout.Padding = new Thickness(12);
            View = layout;
            _load = LoadAsync();
        }

        private async Task LoadAsync()
        {
            Sync();
            try
            {
                _pack = await _gallery.RecoveryPayload(_model);
                if (_closed) { return; }
                await _loader.BeginContentSessionAsync(async (f, size, token) =>
                {
                    var entry = f.Entry;
                    if (entry.Kind == "Wave")
                        return await WaveThumbnailAsync(_pack.AsSpan(entry.Start, entry.Length).ToArray(), size, token);
                    return new ThumbnailContent(ImageThumbnailFitter.Fit(Pixels(entry, token), size, token));
                });
                await RunAsync(true, false);
            }
            catch (Exception e) { _status.Text = e.Message; }
        }
        private void Mode(bool tiles)
        {
            _tiles.Visibility = tiles ? Visibility.Visible : Visibility.Collapsed;
            _table.Visibility = tiles ? Visibility.Collapsed : Visibility.Visible;
            Project();
        }
        private void Project()
        {
            var query = _query.Text.Trim();
            var visible = _results.Where(t =>
            {
                var f = t.Reference.Entry;
                return $"{t.DisplayName} {f.Kind} {t.Reference.Path} {f.Offset} 0x{f.Offset:X8} {f.Size} {f.Origin} {f.State} {f.Description}"
                    .Contains(query, StringComparison.OrdinalIgnoreCase);
            }).ToArray();
            _updating = true;
            _rows.Show(visible);
            _tiles.ItemsView.ItemsSource = visible;
            var selection = _focus != null && visible.Contains(_focus) ? _focus : null;
            _binding.SelectedItem = selection;
            _tiles.ItemsView.SelectedItem = selection;
            _updating = false;
            if (_focus != null && selection == null) Inspect(null);
        }
        private void Sync()
        {
            bool ready = _stop == null && _pack.Length > 0;
            _sources.IsEnabled = ready;
            _single.IsEnabled = ready && _focus != null;
            _every.IsEnabled = ready && _results.Length > 0;
            _cancel.Visibility = _bar.Visibility = _stop == null ? Visibility.Collapsed : Visibility.Visible;
        }
        private bool _singleSource;
        private string _scannedFolder = "";
        private async Task RunAsync(bool scan, bool every)
        {
            if (_closed || _stop != null) { return; }
            using var job = _stop = new CancellationTokenSource();
            Sync();
            _bar.Value = 0;
            _output.Text = "";
            try
            {
                if (scan)
                {
                    var input = _scannedFolder = _input.Text;
                    _singleSource = input.EndsWith(".omt", StringComparison.OrdinalIgnoreCase);
                    var containers = _model.Sources.Where(s => input == "DATA1" || s.Path == input ||
                        s.Path.StartsWith(input + "/", StringComparison.Ordinal)).ToArray();
                    _results = [];
                    Inspect(null);
                    Project();
                    var results = new List<FoundTile>();
                    _bar.Maximum = Math.Max(1, containers.Length);
                    int repeated = 0, quiet = 0;
                    foreach (var s in containers)
                    {
                        if (_bar.Value % 5 == 0) { await Task.Delay(18, job.Token); }
                        foreach (var entry in s.Rows)
                        {
                            if (_kind.SelectedIndex > 0 && entry.Kind != _kind.SelectedItem as string) { continue; }
                            if (_all.IsChecked != true && entry.Duplicate) { repeated++; continue; }
                            if (_all.IsChecked != true && entry.Silent) { quiet++; continue; }
                            results.Add(new FoundTile { DisplayName = entry.Name, Reference = new FoundAsset(s.Path, entry) });
                        }
                        _bar.Value++;
                    }
                    _results = results.ToArray();
                    _status.Text = $"{results.Count} results · {containers.Length} containers · {repeated} duplicates and {quiet} silent omitted · {containers.Sum(c => c.Unreferenced):N0} unreferenced bytes";
                    Inspect(_results.FirstOrDefault());
                    Project();
                }
                else
                {
                    FoundTile[] items = every ? _results : [_focus!];
                    var directory = await _gallery._picker.PickFolderAsync();
                    if (directory == null) { return; }
                    int written = 0, failed = 0;
                    _bar.Maximum = items.Length;
                    foreach (var item in items)
                    {
                        job.Token.ThrowIfCancellationRequested();
                        var f = item.Reference.Entry;
                        var path = _singleSource ? Path.GetFileName(item.Reference.Path) : item.Reference.Path;
                        if (_scannedFolder == "omt") { path = Path.GetFileName(path); }
                        try
                        {
                            await SaveOriginalAsync(directory, path[..^4] + "/" + f.Name, _pack.AsMemory(f.Start, f.Length), true, job.Token);
                            written++;
                        }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed++; _output.Text = e.Message; }
                        _bar.Value++;
                    }
                    _output.Text = $"{written} saved · {failed} failed";
                }
            }
            catch (OperationCanceledException) { _output.Text = scan ? "Scan canceled" : "Export canceled"; }
            catch (Exception e) { _output.Text = e.Message; }
            finally { _stop = null; Sync(); }
        }

        private DecodedImage Pixels(RecoveredEntry entry, CancellationToken token)
        {
            if (entry.Kind == "Shape") { return Shape(entry, 32); }
            using var source = new MemoryStream(_pack, entry.Start, entry.Length, false);
            return ImageThumbnailDecoder.Decode(source, 4096 * 4096, 4096, token);
        }

        // The verified revision-two 3DSP samples have at most 192 triangles.
        // Display their original face geometry without resolving orphan material links.
        private DecodedImage Shape(RecoveredEntry entry, float orbit)
        {
            const int size = 320;
            var pixels = new byte[size * size * 4];
            var depth = new float[size * size];
            Array.Fill(depth, float.NegativeInfinity);
            var data = _pack.AsSpan(entry.Start, entry.Length);
            int p = 50;
            var vertices = new Vector3[entry.Vertices];
            var matrix = Matrix4x4.CreateRotationY(orbit * MathF.PI / 180) * Matrix4x4.CreateRotationX(.36f);
            Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
            for (int i = 0; i < vertices.Length; i++, p += 12)
            {
                var point = new Vector3(BinaryPrimitives.ReadSingleBigEndian(data[p..]),
                    -BinaryPrimitives.ReadSingleBigEndian(data[(p + 4)..]), BinaryPrimitives.ReadSingleBigEndian(data[(p + 8)..]));
                vertices[i] = Vector3.Transform(point, matrix);
                min = Vector3.Min(min, vertices[i]);
                max = Vector3.Max(max, vertices[i]);
            }
            var center = (min + max) / 2;
            var span = max - min;
            float scale = (size - 30) / Math.Max(.0001f, Math.Max(span.X, span.Y));
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = (vertices[i] - center) * scale + new Vector3(size / 2, size / 2, 0);
            }
            int faces = BinaryPrimitives.ReadInt32BigEndian(data[p..]);
            p += 4;
            for (int f = 0; f < faces; f++)
            {
                int count = BinaryPrimitives.ReadUInt16BigEndian(data[(p + 20)..]);
                p += 22;
                var a = vertices[BinaryPrimitives.ReadInt32BigEndian(data[p..])];
                var b = vertices[BinaryPrimitives.ReadInt32BigEndian(data[(p + 16)..])];
                for (int i = 2; i < count; i++)
                {
                    var c = vertices[BinaryPrimitives.ReadInt32BigEndian(data[(p + 16 * i)..])];
                    Draw(a, b, c);
                    b = c;
                }
                p += count * 16 + 12;
                if (BinaryPrimitives.ReadUInt16BigEndian(data[p..]) != 0)
                {
                    p += 2;
                    if (BinaryPrimitives.ReadUInt16BigEndian(data[p..]) != 0) { p += 8; }
                }
                p += 2;
            }
            return new DecodedImage(size, size, pixels);

            void Draw(Vector3 a, Vector3 b, Vector3 c)
            {
                var u = b - a;
                var v = c - a;
                var normal = Vector3.Cross(u, v);
                if (MathF.Abs(normal.Z) < 1e-5f) { return; }
                float light = MathF.Abs(Vector3.Dot(Vector3.Normalize(normal), Vector3.Normalize(new Vector3(-1, -2, 2))));
                var left = Vector3.Min(a, Vector3.Min(b, c));
                var right = Vector3.Max(a, Vector3.Max(b, c));
                for (int y = Math.Max(0, (int)left.Y); y <= Math.Min(size - 1, right.Y); y++)
                {
                    for (int x = Math.Max(0, (int)left.X); x <= Math.Min(size - 1, right.X); x++)
                    {
                        float i = ((x - a.X) * v.Y - (y - a.Y) * v.X) / normal.Z;
                        float j = ((y - a.Y) * u.X - (x - a.X) * u.Y) / normal.Z;
                        if (i < 0 || j < 0 || i + j > 1) { continue; }
                        int index = x + size * y;
                        float z = a.Z + i * u.Z + j * v.Z;
                        if (z <= depth[index]) { continue; }
                        depth[index] = z;
                        pixels[index * 4] = (byte)(68 + light * 145);
                        pixels[index * 4 + 1] = (byte)(80 + light * 150);
                        pixels[index * 4 + 2] = (byte)(90 + light * 150);
                        pixels[index * 4 + 3] = 255;
                    }
                }
            }
        }

        private void Inspect(FoundTile? row)
        {
            if (_focus?.Reference.Entry.Kind == "Wave" && row?.Reference.Entry.Kind != "Wave") _audio.Load(null);
            _focus = row;
            _picture.Clear();
            _details.Children.Clear();
            _rotate.Visibility = _audio.View.Visibility = _picture.Visibility = Visibility.Collapsed;
            Sync();
            if (row == null) { return; }
            var f = row.Reference.Entry;
            _details.Children.Add(Label(f.Name, "BodyStrongTextBlockStyle"));
            _details.Children.Add(Label(row.Reference.Path));
            _details.Children.Add(Label($"{f.Kind} · {f.State}\n0x{f.Offset:X8} · {f.Size:N0} bytes\n{f.Origin}\n{f.Description}"));
            if (f.Kind == "Wave")
            {
                _details.Children.Add(Label($"{f.Channels} ch · {f.Frames:N0} frames"));
                if (f.Cues is { Length: > 0 }) _details.Children.Add(Label("Cue points · " + string.Join(", ", f.Cues)));
                _audio.View.Visibility = Visibility.Visible;
                _audio.Load(_ => Task.FromResult(_pack.AsSpan(f.Start, f.Length).ToArray()));
            }
            else
            {
                _picture.Visibility = Visibility.Visible;
                if (f.Kind == "Shape")
                {
                    _rotate.Visibility = Visibility.Visible;
                    _rotate.Value = 32;
                    _details.Children.Add(Label("Recovered geometry · Original 3DSP export", "ExploreMetadataStyle"));
                }
                _picture.SetSource(Pixels(f, CancellationToken.None));
            }
        }
        private void Activate(FoundTile row)
        {
            if (_focus != row) Inspect(row);
            if (row.Reference.Entry.Kind == "Wave") _audio.Play();
        }

        public void SetActive(bool active) => _audio.SetActive(active);

        public async ValueTask DisposeAsync()
        {
            _closed = true;
            _stop?.Cancel();
            await Task.WhenAll(_load, _job);
            await _audio.DisposeAsync();
            _picture.Clear();
            _tiles.Dispose();
            _table.Dispose();
            await _loader.DisposeAsync();
        }
    }
}
