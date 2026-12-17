// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Path = System.IO.Path;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ZoneLayer(string Label, string Color, bool On);
    private sealed record ZoneMarker(string Name, int Layer, int X, int Y, string Position, string Target,
        string Entrance, int Width, int Height, bool Disabled = false, bool PathStart = false);
    private sealed record ZoneEntry(string Id, string Name, int Count, ZoneMarker[]? Points, string? Scene, byte[]? Relief);
    private sealed record ZoneGame(string Id, ZoneLayer[] Layers, ZoneEntry[] Zones, ZoneFile[] Files);

    private readonly Dictionary<string, ZonePane> _zonePanes = [];
    private static string ZonePath(string id, bool folder) => id == "shadowkey"
        ? folder ? "Shadowkey/system/apps/6R51" : "6r51.app"
        : folder ? "Oblivion/2007-01-31" : "iND-TESTO310107.chd";

    private FrameworkElement ZoneMapView(string id)
    {
        if (!_zonePanes.TryGetValue(id, out var pane))
        {
            if (ZoneCatalog(id) is not { } game)
            {
                return MissingModel();
            }
            pane = new ZonePane(this, game, Workspace("Zones." + id, "Zones", "Settings", .42, .62));
            _zonePanes.Add(id, pane);
        }
        return pane.Root;
    }

    // Marker positions come from the card or pack. Three zones also have recorded scenes.
    private sealed class ZonePane : IDisposable
    {
        private const string Folder = "demo/models/travels-maps/";
        private const int Side = 512;
        private static readonly string[] Sections = ["Settings", "Filters", "Inspection", "Export"];
        private readonly ExploreGallery _host;
        private readonly ZoneGame _game;
        private readonly BrowserWorkspace _view;
        private readonly PanelRail _rail = new() { CornerRadius = new CornerRadius(0) };
        private readonly PanelRailPage[] _pages;
        private readonly TextBox _search = new() { PlaceholderText = "Find a zone", MinWidth = 0 };
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _title = Label("", "BodyStrongTextBlockStyle");
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly ComboBox _mode = Options("Zones.Mode", "View", ["2D Map", "3D View", "2D + 3D"]);
        private readonly Grid _stage = new() { MinHeight = 140, RowSpacing = 1 };
        private readonly ListView _list = new();
        private readonly bool[] _on;
        private readonly ScenePaletteEntry[] _palette;
        private ZoneEntry _zone;
        private ZoneMarker? _selected;
        private int _preferredMode = 2;
        private bool _changingMode;
        private bool _missingTable, _showDisabled, _changing, _grid, _surface = true;
        public Grid Root { get; } = new();

        public ZonePane(ExploreGallery host, ZoneGame game, BrowserWorkspace view)
        {
            _host = host;
            _game = game;
            _view = view;
            _on = game.Layers.Select(l => l.On).ToArray();
            _grid = game.Id == "shadowkey";
            _zone = game.Zones.First(z => z.Id == (_grid ? "azra" : "rhalta_2"));
            _palette = Enumerable.Range(0, 192).Select(i => new ScenePaletteEntry(
                (byte)(i + 20), (byte)(i + 23), (byte)(i + 28), 255)).ToArray();
            _palette = [.. _palette, .. game.Layers.Select(l =>
            {
                var rgb = Convert.ToUInt32(l.Color[1..], 16);
                return new ScenePaletteEntry((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }), new ScenePaletteEntry(255, 255, 255, 255)];
            _view.BrowserContent = WithToolbar(Column(_search, _count), _list);
            _mode.SelectedIndex = 2;
            _view.PreviewHeader = ToolBar(_title, Label("View"), _mode);
            var center = new Grid { RowSpacing = 8 };
            center.RowDefinitions.Add(new RowDefinition());
            center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_status, 1);
            center.Children.Add(_stage);
            center.Children.Add(_status);
            _view.PreviewContent = center;
            AutomationProperties.SetAutomationId(_search, "Zones.Search");
            AutomationProperties.SetName(_search, "Find a zone");
            AutomationProperties.SetAutomationId(_status, "Zones.Status");
            AutomationProperties.SetAutomationId(_count, "Zones.Count");
            string[] icons = ["\uE790", "\uE71C", "\uE8B0", "\uEDE1"];
            _pages = Sections.Select((name, i) => new PanelRailPage
            {
                CaptionKey = "Gallery.World." + name,
                Glyph = icons[i],
                AutomationId = "Zones.Rail." + name
            }).ToArray();
            _rail.Initialize(host._localization);
            _rail.SetPages(_pages);
            _rail.Changed += Changed;
            _view.InspectorPanel.CollapsedChanged += Fold;
            Root.ColumnDefinitions.Add(new ColumnDefinition());
            Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PanelRail.DefaultWidth) });
            Grid.SetColumn(_rail, 1);
            Root.Children.Add(view);
            Root.Children.Add(_rail);
            _search.TextChanged += (_, _) => Filter();
            _list.SelectionChanged += (_, _) =>
            {
                if (!_changing && _list.SelectedItem is ListViewItem { Tag: ZoneEntry entry })
                {
                    Open(entry);
                }
            };
            _mode.SelectionChanged += (_, _) =>
            {
                if (!_changingMode && _mode.SelectedIndex >= 0)
                {
                    _preferredMode = _mode.SelectedIndex;
                    Draw();
                }
            };
            Filter();
            _list.Loaded += (_, _) => Reveal();
            Draw();
        }

        private void Changed(object? sender, EventArgs e)
        {
            _view.InspectorPanel.SetCollapsed(_rail.IsCollapsed);
            Inspect();
        }

        private void Fold(object? sender, EventArgs e)
        {
            if (_rail.IsCollapsed != _view.InspectorPanel.IsCollapsed)
            {
                _rail.SetCollapsed(_view.InspectorPanel.IsCollapsed);
            }
        }

        public void Dispose()
        {
            _rail.Changed -= Changed;
            _view.InspectorPanel.CollapsedChanged -= Fold;
            _rail.Dispose();
        }

        private void Reveal()
        {
            if (_list.SelectedItem is { } item)
            {
                _list.ScrollIntoView(item);
            }
        }

        private void Filter()
        {
            _changing = true;
            _list.Items.Clear();
            foreach (var z in _game.Zones.Where(z => z.Name.Contains(_search.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                var row = new Grid { ColumnSpacing = 6 };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var count = Label(z.Count.ToString("N0"), "ExploreMetadataStyle");
                Grid.SetColumn(count, 1);
                row.Children.Add(Label(z.Name));
                row.Children.Add(count);
                var item = new ListViewItem
                {
                    Content = row,
                    Tag = z,
                    Padding = new Thickness(8, 4, 6, 4),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                AutomationProperties.SetName(item, $"{z.Name}, {z.Count} placements");
                AutomationProperties.SetAutomationId(item, "Zones.Entry." + z.Id);
                _list.Items.Add(item);
                if (z == _zone)
                {
                    _list.SelectedItem = item;
                }
            }
            _count.Text = _list.Items.Count == 0 ? "No matching zones" : $"{_list.Items.Count} of {_game.Zones.Length} zones · Placements";
            _changing = false;
        }

        public string CurrentId => _zone.Id;

        public void FromAsset(string id, bool requestScene)
        {
            if (_game.Zones.FirstOrDefault(z => z.Id == id) is not { } entry) return;
            if (requestScene && _preferredMode != 2) _preferredMode = 1;
            if (_zone == entry)
            {
                if (requestScene) Draw();
                return;
            }
            Open(entry);
        }

        private void Open(ZoneEntry entry, ZoneMarker? marker = null)
        {
            _zone = entry;
            _selected = marker;
            if (marker is not null)
            {
                _on[marker.Layer] = true;
            }
            if (!ReferenceEquals((_list.SelectedItem as ListViewItem)?.Tag, entry))
            {
                _search.Text = "";
                Filter();
                Reveal();
            }
            Draw();
        }

        private IEnumerable<ZoneMarker> Markers()
        {
            foreach (var p in _zone.Points ?? [])
            {
                if (p.Disabled && !_showDisabled)
                {
                    continue;
                }
                yield return _missingTable && p.Layer is >= 2 and <= 10
                    ? p with { Layer = 11, Name = "Entity " + p.Name.Split('·')[^1].Trim() } : p;
            }
        }

        private IEnumerable<ZoneMarker> Visible() => Markers().Where(p => _on[p.Layer]);

        private byte[] Plan()
        {
            var data = new byte[Side * Side];
            if (_surface && _zone.Relief is { } relief)
            {
                if (relief.Length == data.Length) relief.CopyTo(data, 0);
                else if (relief.Length == 256 * 256)
                {
                    for (int i = 0; i < data.Length; i++)
                    {
                        data[i] = relief[(i / Side / 2) * 256 + i % Side / 2];
                    }
                }
            }
            void Pixel(int x, int y, byte value)
            {
                if ((uint)x < Side && (uint)y < Side)
                {
                    data[y * Side + x] = value;
                }
            }
            if (_grid)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (i % 32 == 0 || i / Side % 32 == 0)
                    {
                        data[i] = (byte)Math.Min(191, data[i] + 18);
                    }
                }
            }
            // The file stores each path in traversal order, independent of marker selection.
            if (_game.Id == "shadowkey" && _on[1])
            {
                ZoneMarker? previous = null;
                foreach (var point in Visible().Where(p => p.Layer == 1))
                {
                    if (previous is not null && !point.PathStart)
                    {
                        var dx = point.X - previous.X;
                        var dy = point.Y - previous.Y;
                        var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        for (int step = 0; step < steps; step++)
                        {
                            Pixel(previous.X + (int)Math.Round((double)dx * step / steps),
                                previous.Y + (int)Math.Round((double)dy * step / steps), 193);
                        }
                    }
                    previous = point;
                }
            }
            foreach (var m in Visible().OrderBy(p => p == _selected))
            {
                byte ink = (byte)(192 + m.Layer);
                int w = m.Width / 2, h = m.Height / 2;
                for (int x = -w; x <= w; x++)
                {
                    Pixel(m.X + x, m.Y - h, ink);
                    Pixel(m.X + x, m.Y + h, ink);
                }
                for (int y = -h; y <= h; y++)
                {
                    Pixel(m.X - w, m.Y + y, ink);
                    Pixel(m.X + w, m.Y + y, ink);
                }
                int r = m == _selected ? 7 : 4;
                for (int y = -r; y <= r; y++)
                {
                    for (int x = -r; x <= r; x++)
                    {
                        int d = x * x + y * y;
                        if (d <= r * r)
                        {
                            Pixel(m.X + x, m.Y + y, d <= 9 ? ink : (byte)(r > 4 ? _palette.Length - 1 : 0));
                        }
                    }
                }
            }
            return data;
        }

        private void Draw()
        {
            _title.Text = _zone.Name;
            _changingMode = true;
            _mode.IsEnabled = _zone.Scene is not null;
            _mode.SelectedIndex = _mode.IsEnabled ? _preferredMode : 0;
            _changingMode = false;
            _stage.Children.Clear();
            _stage.RowDefinitions.Clear();
            _status.Text = $"{_zone.Count:N0} placements";
            if (_zone.Points is null)
            {
                var choices = Column(Label("Catalog entry only", "BodyStrongTextBlockStyle"),
                    Label("Choose a zone with a recorded preview."));
                foreach (var entry in _game.Zones.Where(z => z.Scene is not null))
                {
                    choices.Children.Add(Command(entry.Name, () => Open(entry)));
                }
                choices.VerticalAlignment = VerticalAlignment.Center;
                _stage.Children.Add(choices);
                Inspect();
                return;
            }
            if (_zone.Scene is null)
            {
                _status.Text += _zone.Relief is null ? " · 2D positions only" : " · 2D tile map";
            }
            bool split = _mode.SelectedIndex == 2;
            if (split)
            {
                _stage.RowDefinitions.Add(new RowDefinition());
                _stage.RowDefinitions.Add(new RowDefinition());
            }
            if (_mode.SelectedIndex != 1)
            {
                var rgb = new byte[Side * Side * 3];
                int index = 0;
                foreach (var key in Plan())
                {
                    var c = _palette[key];
                    rgb[index++] = c.R;
                    rgb[index++] = c.G;
                    rgb[index++] = c.B;
                }
                var plan = new Image { Source = BitmapHelper.CreateFromRgb(Side, Side, rgb), Stretch = Stretch.Uniform };
                AutomationProperties.SetName(plan, "Select a marker on the terrain projection");
                plan.Tapped += (_, e) =>
                {
                    var pos = e.GetPosition(plan);
                    double size = Math.Min(plan.ActualWidth, plan.ActualHeight);
                    if (size <= 0)
                    {
                        return;
                    }
                    double x = (pos.X - plan.ActualWidth / 2) * Side / size + Side / 2;
                    double y = (pos.Y - plan.ActualHeight / 2) * Side / size + Side / 2;
                    double Distance(ZoneMarker m) => Math.Pow(m.X - x, 2) + Math.Pow(m.Y - y, 2);
                    _selected = Visible().Where(p => Distance(p) <= 100).MinBy(Distance);
                    _rail.Reveal(_pages[2]);
                    Draw();
                };
                _stage.Children.Add(plan);
                _status.Text += $" · {Visible().Count()} markers shown";
            }
            if (_mode.SelectedIndex > 0 && _zone.Scene is not null)
            {
                var scene = _host.Picture(Folder + _zone.Scene, _zone.Name + " · Recorded 3D view");
                Grid.SetRow(scene, split ? 1 : 0);
                _stage.Children.Add(scene);
                _status.Text += " · Recorded 3D view";
            }
            Inspect();
        }

        private void Inspect()
        {
            int page = Array.IndexOf(_pages, _rail.OpenPage ?? _pages[0]);
            _view.InspectorHeader = Label(Sections[page], "BodyStrongTextBlockStyle");
            var box = Column();
            _view.InspectorContent = Scroll(box);
            void Header(string text) => box.Children.Add(Label(text, "BodyStrongTextBlockStyle"));
            void Help(string text) => box.Children.Add(Label(text, "ExploreMetadataStyle"));
            if (_zone.Points is null)
            {
                Header(_zone.Name);
                Help($"{_zone.Count:N0} placements · No preview in this sample");
                return;
            }
            var points = Markers().ToArray();
            if (page == 1)
            {
                Header("2D markers");
                if (_missingTable)
                {
                    Help("Missing entities.txt · Placement types are unresolved.");
                }
                for (int i = 0; i < _on.Length; i++)
                {
                    int layer = i;
                    int count = points.Count(p => p.Layer == layer);
                    if (count == 0)
                    {
                        continue;
                    }
                    var info = _game.Layers[i];
                    var button = MapOverlayButton($"{info.Label} · {count}", info.Color, "Zones.Layer." + i, _on[i], out _);
                    button.Click += (_, _) =>
                    {
                        _on[layer] = button.IsChecked == true;
                        if (_selected?.Layer == layer && !_on[layer])
                        {
                            _selected = null;
                        }
                        Draw();
                    };
                    box.Children.Add(button);
                }
                box.Children.Add(Command("Restore defaults", () =>
                {
                    for (int i = 0; i < _on.Length; i++)
                    {
                        _on[i] = _game.Layers[i].On;
                    }
                    _showDisabled = false;
                    if (_selected is { } m && (!_on[m.Layer] || m.Disabled))
                    {
                        _selected = null;
                    }
                    Draw();
                }));
                Help("Only categories present in this sample are shown.");
                if (_zone.Points?.Any(p => p.Disabled) == true)
                {
                    var disabled = ToolCheck("Show superseded start", _showDisabled);
                    disabled.Click += (_, _) =>
                    {
                        _showDisabled = disabled.IsChecked == true;
                        if (_selected?.Disabled == true && !_showDisabled)
                        {
                            _selected = null;
                        }
                        Draw();
                    };
                    box.Children.Add(disabled);
                }
            }
            else if (page == 2)
            {
                if (_selected is { } m)
                {
                    Header(m.Name);
                    Help(_game.Layers[m.Layer].Label);
                    Help(m.Position);
                    if (m.Entrance != "")
                    {
                        Help((m.Target == "" ? "Entrance " : "To " + m.Target + " · Entrance ") + m.Entrance);
                    }
                }
                else
                {
                    Help("Select a marker on the 2D map.");
                }
                var names = Visible().ToArray();
                if (names.Length > 0)
                {
                    Header("Visible markers");
                    var pick = Options("Zones.Marker", "Visible markers", names.Select(m => m.Name).ToArray());
                    pick.SelectedIndex = Array.IndexOf(names, _selected);
                    pick.SelectionChanged += (_, _) =>
                    {
                        if (pick.SelectedIndex < 0)
                        {
                            return;
                        }
                        _selected = names[pick.SelectedIndex];
                        Draw();
                    };
                    box.Children.Add(pick);
                }
                if (_game.Id == "psp")
                {
                    Header("Zone exits");
                    foreach (var exit in points.Where(m => m.Target != ""))
                    {
                        var dest = _game.Zones.FirstOrDefault(z => z.Id.Equals(exit.Target, StringComparison.OrdinalIgnoreCase));
                        var entry = dest?.Points?.FirstOrDefault(p => p.Layer == 0 && p.Entrance == exit.Entrance);
                        if (dest is null)
                        {
                            Help(exit.Target + " · Destination not found");
                        }
                        else if (entry is null)
                        {
                            Help("No matching entrance in " + dest.Name);
                            box.Children.Add(Command("Open zone " + dest.Name, () => Open(dest)));
                        }
                        else
                        {
                            box.Children.Add(Command("Open " + dest.Name + " · Entrance " + exit.Entrance, () => Open(dest, entry)));
                        }
                    }
                    Help("Spawners are marker positions. No NPC is placed.");
                }
            }
            else if (page == 3)
            {
                Header("Images");
                var status = Label("", "ExploreMetadataStyle");
                box.Children.Add(_host.SaveSample("Save 2D map", _zone.Id + ".png", status,
                    () => ScenePaletteIndexImage.EncodePng(Side, Side, Plan(), _palette)));
                if (_zone.Scene is { } scene)
                {
                    var file = Path.Combine(_host._artwork!, Folder, scene);
                    box.Children.Add(_host.SaveSample("Save recorded view", _zone.Id + "_3d.png", status, () => File.ReadAllBytes(file)));
                }
                box.Children.Add(status);
            }
            else
            {
                Header("2D map");
                var relief = ToolCheck(_zone.Scene is null ? "Solid and open tiles" : "Terrain relief", _surface);
                relief.Click += (_, _) => { _surface = relief.IsChecked == true; Draw(); };
                var grid = ToolCheck("Reference grid", _grid);
                grid.Click += (_, _) => { _grid = grid.IsChecked == true; Draw(); };
                if (_zone.Relief is not null) box.Children.Add(relief);
                box.Children.Add(grid);
                Help(_zone.Scene is not null ? "Top projection from the exported terrain. Select a marker for its position."
                    : _zone.Relief is null ? "Entity positions projected from above. Terrain is unavailable in this sample."
                    : "Dark cells are solid. Select a marker for its position.");
                box.Children.Add(Command("Filter markers", () => _rail.Reveal(_pages[1])));
                if (_game.Id == "shadowkey")
                {
                    Header("Sample data");
                    var table = ToolCheck("Missing entities.txt", _missingTable);
                    table.Click += (_, _) =>
                    {
                        _missingTable = table.IsChecked == true;
                        _selected = null;
                        Draw();
                    };
                    box.Children.Add(table);
                    if (_missingTable)
                    {
                        Help("The entity table is unavailable. Positions and IDs remain, but placement types are unresolved.");
                    }
                }
                Header("3D view");
                Help(_zone.Scene is not null ? "Recorded in Bethesda Multitool. Camera controls require the live renderer."
                    : "This zone has a 2D sample only. Choose a recorded view below.");
                foreach (var entry in _game.Zones.Where(z => z.Scene is not null))
                {
                    box.Children.Add(Command(entry.Name, () => FromAsset(entry.Id, true)));
                }
            }
        }
    }
}
