// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Workflows;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record TerrainStyle(int Palette = 0, double Hour = 12, bool Lighting = true, bool Vertex = true, bool Hill = false);

    private sealed partial class BethesdaMapSample
    {
        private Atlas? _atlas;
        public void SetActive(bool active) => _atlas?.SetActive(active);

        public void AttachAtlas(ExploreGallery gallery, string folder, ComboBox mode)
        {
            HasMap = true;
            _wide = new GridLength(360);
            View.ColumnDefinitions[2].Width = _wide;
            View.SizeChanged += (_, _) =>
            {
                // Preserve the user's chosen width while reserving room for the canvas at snapped sizes.
                double limit = View.ActualWidth <= 710 ? View.ActualWidth * .36 : View.ActualWidth - 260;
                View.ColumnDefinitions[2].MaxWidth = Math.Max(220, limit);
            };
            _atlas = new Atlas(this, gallery, folder, mode);
        }

        private sealed partial class Atlas : IAsyncDisposable
        {
            private readonly BethesdaMapSample _host;
            private readonly ExploreGallery _app;
            private readonly string _folder;
            private readonly ComboBox _mode;
            private readonly Grid _surface = new();
            private readonly StackPanel _inspection = Column();
            private readonly TextBlock _caption = Label("", "ExploreMetadataStyle"), _status = Label("", "ExploreMetadataStyle");
            private readonly TextBlock _zoomText = Label("100%", "ExploreMetadataStyle");
            private readonly ComboBox _layer = Options("Map.Layer", "Map data layer", ReviewMapPlan.Names);
            private readonly ComboBox _palette = Options("Map.Palette", "Color scheme", ["Amber", "Green", "White", "Blue", "HUD alt", "Colorful"]);
            private readonly CheckBox _grid = ToolCheck("Cell grid", true), _water = ToolCheck("Water", true),
                _nav = ToolCheck("Nav mesh", false), _models = ToolCheck("Rendered models", true),
                _disabled = ToolCheck("Initially disabled", false), _names = ToolCheck("Names", false),
                _vertex = ToolCheck("Vertex colors", true), _hill = ToolCheck("Hill-shade (diagnostic)", false),
                _showMarks = ToolCheck("Map markers", true);
            private readonly Slider _hour = new() { Minimum = 0, Maximum = 23.75, StepFrequency = .25, Value = 12 };
            private readonly ToggleSwitch _lighting = new() { Header = "Lighting", IsOn = true };
            private readonly Dictionary<string, (int Index, Windows.UI.Color Color)> _inks = [];
            private readonly Button _worlds, _interiors, _cells, _locations;
            private readonly Task _loading;
            private readonly CancellationTokenSource _life = new();
            private CancellationTokenSource? _worldJob;
            private Task _reading = Task.CompletedTask;
            private AtlasIndex? _index;
            private WorldArea? _area;
            private WorldCell? _cell;
            private WorldPoint? _point;
            private WorldPoint[] _objects = [];
            private Dictionary<(int, int), WorldCell> _coordinates = [];
            private WorldExportInput? _input;
            private bool _closed, _active = true;
            private readonly FrameworkElement _zoomTools;

            public Atlas(BethesdaMapSample host, ExploreGallery app, string folder, ComboBox mode)
            {
                _host = host;
                _app = app;
                _folder = folder;
                _mode = mode;
                _presenter = new NativeScenePresenter(_scene, _graphics, app._picker);
                SetupBrowser();
                SetupViewport();
                Button CatalogButton(string title, ListKind kind, string id)
                {
                    var button = new Button { Content = title, IsEnabled = false, MinWidth = 0 };
                    AutomationProperties.SetAutomationId(button, "Map." + id);
                    button.Click += (_, _) => Browse(kind, button);
                    return button;
                }
                _worlds = CatalogButton("Worldspaces", ListKind.Worlds, "Worldspaces");
                _interiors = CatalogButton("Interiors", ListKind.Interiors, "Interiors");
                _cells = CatalogButton("All Cells", ListKind.Cells, "Cells");
                _locations = CatalogButton("Find a map location", ListKind.Locations, "Locations");
                _palette.Width = 106;
                _layer.Width = 155;
                AutomationProperties.SetAutomationId(_zoomText, "Map.World.Zoom");
                _zoomText.VerticalAlignment = VerticalAlignment.Center;
                Button Icon(string name, string glyph, Action action)
                {
                    var button = Command(name, action);
                    button.Content = new FontIcon { Glyph = glyph, FontSize = 14 };
                    AutomationProperties.SetName(button, name);
                    ToolTipService.SetToolTip(button, name);
                    return button;
                }
                _zoomTools = ToolBar(_zoomText, Icon("Zoom out", "\uE71F", () => Zoom(1 / ZoomStep)),
                    Icon("Zoom in", "\uE8A3", () => Zoom(ZoomStep)), Icon("Fit map", "\uE740", Fit));
                var toolbar = ToolBar(_worlds, _interiors, _cells, _zoomTools, _layer, _palette);
                toolbar.Margin = new Thickness(8, 4, 8, 4);
                var body = new Grid();
                body.Children.Add(_surface);
                body.Children.Add(_scene);
                body.Children.Add(_browser);
                AutomationProperties.SetAutomationId(_caption, "Map.World.Status");
                AutomationProperties.SetAutomationId(_status, "Map.World.Hint");
                var map = JobLayout(toolbar, body, MapFooter());
                map.RowSpacing = 3;
                host._map.Children.Add(map);
                var refs = ToolCheck("Show sampled placed references", true);
                refs.Click += (_, _) => { _models.IsChecked = refs.IsChecked; Invalidate(); };
                _models.Click += (_, _) => refs.IsChecked = _models.IsChecked;
                host._pages[0].Content = Settings();
                host._pages[1].Content = Filters();
                host._pages[2].Content = host.Performance(_surface, _canvas, refs,
                    async () => await app._picker.PickSaveFileAsync("Bethesda-world-render-plan.json", "Render plan", [".json"]), () => _scale);
                host._pages[3].Content = _inspection;
                host._pages[4].Content = Label("Reading worldspace…");
                host.OnRailChanged(null, EventArgs.Empty);
                _mode.SelectionChanged += (_, _) =>
                {
                    if (_mode.SelectedIndex == 0 && _input != null)
                        _status.Text = "References appear from 200% zoom. Select a cell or marker to inspect it.";
                    SetMode();
                };
                _loading = LoadAsync();
            }

            private StackPanel Settings()
            {
                var time = new TimePicker { SelectedTime = TimeSpan.FromHours(12), MinuteIncrement = 15, ClockIdentifier = "24HourClock",
                    HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 0, Header = "Time of day" };
                AutomationProperties.SetAutomationId(time, "Map.Time");
                time.SelectedTimeChanged += (_, _) =>
                {
                    if (time.SelectedTime is { } value) _hour.Value = value.TotalHours;
                };
                AutomationProperties.SetName(_hour, "Time of day");
                _hour.ValueChanged += (_, _) =>
                {
                    time.SelectedTime = TimeSpan.FromHours(_hour.Value);
                    Repaint();
                };
                _lighting.Toggled += (_, _) => { time.IsEnabled = _hour.IsEnabled = _lighting.IsOn; Repaint(); };
                var shading = Group("Shading", Column(_vertex, _hill), true);
                shading.Visibility = Visibility.Collapsed;
                _layer.SelectionChanged += (_, _) =>
                {
                    _palette.IsEnabled = _layer.SelectedIndex == 0;
                    shading.Visibility = _layer.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
                    Repaint();
                };
                _palette.SelectionChanged += (_, _) => Repaint();
                foreach (var check in new[] { _vertex, _hill, _water, _nav }) check.Click += (_, _) => Repaint();
                foreach (var check in new[] { _grid, _models, _disabled, _names }) check.Click += (_, _) => Invalidate();
                _status.Text = "References appear from 200% zoom. Select a cell or marker to inspect it.";
                var settings = Column(Group("Lighting", Column(_lighting, time, _hour), true),
                    Group("Layers", Column(_grid, _nav)), Group("Visibility", Column(_water, _showMarks, _names, _models, _disabled)),
                    shading, Group("Rendering", Column(_brightness, Label("Background"), _backing, _opacity)), _locations, _status);
                settings.Spacing = 5;
                return settings;
            }

            private StackPanel Filters()
            {
                var filters = new StackPanel { Spacing = 4 };
                foreach (var (name, hex) in _host._colors)
                {
                    var rgb = Convert.ToUInt32(hex[1..], 16);
                    _inks.Add(name, (_inks.Count, Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)));
                    var button = MapOverlayButton(name, hex, "Map.Filter." + name.Replace(" ", ""), true, out _);
                    void Apply()
                    {
                        if (button.IsChecked == true) _host._hidden.Remove(name); else _host._hidden.Add(name);
                        if (name == "Map Marker") _showMarks.IsChecked = button.IsChecked;
                        Invalidate();
                    }
                    if (name == "Map Marker") _showMarks.Click += (_, _) => button.IsChecked = _showMarks.IsChecked;
                    button.Checked += (_, _) => Apply();
                    button.Unchecked += (_, _) => Apply();
                    filters.Children.Add(button);
                }
                return filters;
            }

            private async Task LoadAsync()
            {
                _caption.Text = "Reading FalloutNV.esm catalog…";
                try
                {
                    var index = await Task.Run(() => AtlasIndex.Load(_folder));
                    if (_closed) return;
                    _index = index;
                    _worlds.Content = $"Worldspaces ({index.Areas.Length:N0})";
                    _interiors.Content = $"Interiors ({index.Cells.Count(c => c.Interior):N0})";
                    _cells.Content = $"All Cells ({index.Cells.Length:N0})";
                    _worlds.IsEnabled = _interiors.IsEnabled = _cells.IsEnabled = true;
                    Choose(index.Main);
                }
                catch (Exception ex) { _caption.Text = ex.Message; }
            }

            private void Choose(WorldArea area, WorldCell? cell = null)
            {
                _worldJob?.Cancel();
                _worldJob = new CancellationTokenSource();
                _reading = ReadAsync(_reading, area, cell, _worldJob);
            }

            private async Task ReadAsync(Task previous, WorldArea area, WorldCell? cell, CancellationTokenSource job)
            {
                var token = job.Token;
                try
                {
                    await previous;
                    token.ThrowIfCancellationRequested();
                    _area = area;
                    _cell = null;
                    _point = null;
                    _objects = [];
                    _worldCamera = null;
                    _hits.Clear();
                    _visibleReferences.Clear();
                    _input = null;
                    _references = [];
                    // The index can contain both the persistent record and a gridded cell at (0,0).
                    // Keep every catalog row and use the last match for hit testing, as the board does.
                    _coordinates = [];
                    foreach (var entry in area.Cells) _coordinates[(entry.X!.Value, entry.Y!.Value)] = entry;
                    _caption.Text = "Loading " + area.Name + "…";
                    _locations.IsEnabled = area.Marks.Length > 0;
                    _host._pages[4].Content = Label("Loading " + area.Name + "…");
                    _host.OnRailChanged(null, EventArgs.Empty);
                    ResetTerrain();
                    Fit();
                    var loaded = await Task.Run(async () =>
                    {
                        var input = area.Land == null ? null : await WorldExportInput.ReadAsync(_folder, area);
                        token.ThrowIfCancellationRequested();
                        var refs = area.ObjectCount > 0
                            ? await File.ReadAllBytesAsync(Path.Combine(_folder, area.Id + "-references.bin"), token) : Array.Empty<byte>();
                        if (refs.Length != area.ObjectCount * 18) throw new InvalidDataException("Incomplete reference sample.");
                        for (int i = 0; i < refs.Length; i += 18)
                        {
                            uint id = BinaryPrimitives.ReadUInt32LittleEndian(refs.AsSpan(i + 12));
                            if (_index!.Categories.TryGetValue(id, out var name))
                            {
                                refs[i + 16] = checked((byte)_inks[name].Index);
                            }
                        }
                        return (input, refs);
                    }, token);
                    token.ThrowIfCancellationRequested();
                    (_input, _references) = loaded;
                    var output = ViewOutput(area);
                    _host._pages[4].Content = _input == null ? output : _app.WorldExport(_input, output);
                    _host.OnRailChanged(null, EventArgs.Empty);
                    _status.Text = _input == null ? "No terrain sample for this worldspace." :
                        "References appear from 200% zoom. Select a cell or marker to inspect it.";
                    _caption.Text = area.Name + " · " + area.Editor;
                    Inspect(cell, null, cell != null, reveal: cell != null);
                    Repaint();
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception ex) { if (!token.IsCancellationRequested) _caption.Text = ex.Message; }
                finally
                {
                    if (_worldJob == job) _worldJob = null;
                    job.Dispose();
                }
            }

            private WorldCell? CellAt(int x, int y) => _coordinates.GetValueOrDefault((x >> 12, y >> 12));

            private void Inspect(WorldCell? cell, WorldPoint? point, bool focus, bool reveal = true)
            {
                var previous = _cell;
                _cell = cell;
                _point = point;
                RefreshCellExport();
                _objects = cell != null ? _index!.Objects.GetValueOrDefault(cell.Id) ?? [] : [];
                ChangeExtent(previous);
                if (focus && cell is { Interior: false })
                {
                    _zoom = Math.Max(4, _zoom);
                    _centerX = point == null ? cell.X!.Value + .5 : point.X / 4096d;
                    _centerY = point == null ? cell.Y!.Value + .5 : point.Y / 4096d;
                }
                _inspection.Children.Clear();
                var area = _area!;
                _caption.Text = cell?.Interior == true ? cell.Title : area.Name + " · " + area.Editor;
                _inspection.Children.Add(Label(point?.Name ?? cell?.Title ?? area.Name, "ExploreSectionHeadingStyle"));
                static FrameworkElement Row(string key, string value) => ExplorePropertyRow.Text(key, value);
                if (point != null)
                {
                    var identity = Column(Row("Form ID", point.Id));
                    if (point.Type != null)
                    {
                        identity.Children.Add(Row("Type", point.Type));
                    }
                    identity.Children.Add(Row("Category", point.Category));
                    if (point.Disabled)
                    {
                        identity.Children.Add(Row("Initially disabled", "Yes"));
                    }
                    _inspection.Children.Add(Group("Identity", identity, true));
                    _inspection.Children.Add(Group("Position", Column(
                        Row("X", $"{point.X:N0}"), Row("Y", $"{point.Y:N0}"), Row("Z", $"{point.Z:N0}")), true));
                }
                if (cell != null)
                {
                    _inspection.Children.Add(Group("Cell", Column(Row("Form ID", cell.Id), Row("Editor ID", cell.Editor),
                        Row("Grid", cell.GridText), Row("Placed objects", $"{cell.Placed:N0}"), Row("Nav meshes", $"{cell.Navigation:N0}")), true));
                    if (_objects.Length > 0)
                    {
                        var list = Column();
                        foreach (var item in _objects)
                            list.Children.Add(Command(item.Name + " · " + item.Id, () => Inspect(cell, item, false)));
                        _inspection.Children.Add(Group($"Sampled objects ({_objects.Length:N0})", list));
                    }
                    if (!cell.Interior) _inspection.Children.Add(Command("View cell", () => Inspect(cell, null, true)));
                    else _inspection.Children.Add(Command("Return to world", () => Inspect(null, null, false)));
                }
                if (cell?.Interior != true)
                    _inspection.Children.Add(Group("Worldspace", Column(Row("Name", area.Name), Row("Editor ID", area.Editor),
                        Row("Form ID", area.Id), Row("Cells", $"{area.Cells.Length:N0}")), cell == null));
                _inspection.Children.Add(Group("Source", Column(Row("Plugin", "FalloutNV.esm"), Row("Platform", "PC"))));
                if (reveal) _host.Inspect();
                SetMode();
            }

            public void SetActive(bool active)
            {
                _active = active;
                SetMode();
            }

            private void SetMode()
            {
                if (_closed) return;
                bool visible = _browser.Visibility != Visibility.Visible;
                _mode.IsEnabled = _input != null && _cell?.Interior != true;
                if (_mode.SelectedIndex == 1 && (_cell?.Interior == true || _area?.Land == null)) _mode.SelectedIndex = 0;
                bool scene = visible && _mode.SelectedIndex == 1 && _input != null && _cell?.Interior != true;
                _layer.Visibility = _palette.Visibility = _cell?.Interior == true ? Visibility.Collapsed : Visibility.Visible;
                foreach (var command in new Control[] { _grid, _showMarks, _names, _models, _disabled, _opacity, _brightness, _backing })
                    command.IsEnabled = !scene;
                if (scene || !visible || !_active)
                {
                    StopPan();
                    _cursor = null;
                    _cursorPosition.Text = "";
                }
                _scene.Visibility = scene ? Visibility.Visible : Visibility.Collapsed;
                _surface.Visibility = visible && !scene ? Visibility.Visible : Visibility.Collapsed;
                _zoomTools.Visibility = scene || !visible ? Visibility.Collapsed : Visibility.Visible;
                _presenter.SetPresentationActive(scene && _active);
                if (_active && scene) ShowTerrain();
                Invalidate();
            }

            public async ValueTask DisposeAsync()
            {
                _closed = true;
                var cancellations = new[] { _life, _worldJob, _paintJob, _sceneJob }.OfType<CancellationTokenSource>();
                await Task.WhenAll(cancellations.Select(job => job.CancelAsync()));
                await Task.WhenAll(_loading, _reading, _painting, _presenting, _saving);
                await _presenter.DisposeAsync();
                _graphics.Dispose();
                _table.Dispose();
                ReleaseViewport();
                _life.Dispose();
            }
        }
    }
}
