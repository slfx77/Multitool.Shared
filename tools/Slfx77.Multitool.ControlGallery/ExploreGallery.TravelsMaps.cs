// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;
using Windows.System;
using Windows.UI.Core;
using Path = System.IO.Path;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private readonly Dictionary<string, TravelsMapsPane> _tours = [];
    private readonly Dictionary<string, bool> _tourFolders = [];
    private string? _pendingTour;
    private string? _pendingCell;

    private void SelectTravelMap(string code, bool folder)
    {
        _tourFolders[code] = folder;
        _pendingTour = code;
        _pendingCell = null;
        if (_mapPicker is not null && _pathBeforeMap is not null)
        {
            _mapPicker.SelectedIndex = Array.IndexOf(MapCodes, code);
            ShowMapSource(true);
            _pendingTour = null;
        }
    }

    private bool TravelMapPicker(FrameworkElement anchor, bool folder, Func<Task> browse)
    {
        if (_pathBeforeMap is null || _application != PreviewApp.Bethesda || _mapPicker is null)
        {
            return false;
        }
        var menu = new MenuFlyout();
        foreach (string title in new[] { "Stormhold", "Dawnstar" })
        {
            var item = new MenuFlyoutItem { Text = title + (folder ? " / J2ME" : ".jar") };
            AutomationProperties.SetAutomationId(item, "Travels.Map.Open." + title);
            item.Click += (_, _) => SelectTravelMap(title.ToLowerInvariant(), folder);
            menu.Items.Add(item);
        }
        foreach (string code in new[] { "shadowkey", "psp" })
        {
            var item = new MenuFlyoutItem { Text = ZonePath(code, folder) };
            AutomationProperties.SetAutomationId(item, "Zones.Open." + code);
            item.Click += (_, _) => SelectTravelMap(code, folder);
            menu.Items.Add(item);
        }
        var other = new MenuFlyoutItem { Text = folder ? "Browse for folder…" : "Browse for file…" };
        other.Click += async (_, _) => await browse();
        menu.Items.Add(other);
        menu.ShowAt(anchor);
        return true;
    }

    private FrameworkElement TravelMapView(string code)
    {
        if (!_tours.TryGetValue(code, out var pane))
        {
            if (PrivateModel<TourCatalog[]>("travels-maps/catalog")?.FirstOrDefault(g => g.Id == code) is not { } game)
            {
                return MissingModel();
            }
            // Workspace registers this view for disposal by the Gallery.
            var view = Workspace("TravelsMap", "Locations", "Settings", .42, .62);
            pane = new TravelsMapsPane(this, game, view);
            _tours.Add(code, pane);
        }
        return pane.Root;
    }

    // Recorded comparison positions only. No gameplay, asset conversion or live renderer in this sample.
    private sealed class TravelsMapsPane : IDisposable
    {
        private static readonly string[] Sections = ["Settings", "Filters", "Inspection", "Export"];
        private static readonly string[] Modes = ["2D Map", "3D View", "2D + 3D", "Original Art", "2D + Original Art"];
        private static readonly string[] Directions = ["North", "East", "South", "West"];
        private static readonly string[] Layers = ["Floor plans", "In-game map", "Objects", "Passages", "Unopened links"];
        private static readonly string[] Colors = ["#969EAA", "#BC87FF", "#F0B040", "#75D6A4", "#F09055"];
        private const string Folder = "demo/models/travels-maps/";
        private readonly ExploreGallery _host;
        private readonly TourCatalog _game;
        private readonly BrowserWorkspace _view;
        private readonly PanelRail _rail = new() { CornerRadius = new CornerRadius(0) };
        private readonly PanelRailPage[] _pages;
        private readonly bool[] _layers = [true, false, true, true, false];
        private readonly TextBox _search = new() { PlaceholderText = "Find a location", MinWidth = 0 };
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _position = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _message = Label("", "ExploreMetadataStyle");
        private readonly Grid _stage = new() { IsTabStop = true, MinHeight = 160 };
        private readonly StackPanel _below = Column();
        private readonly ComboBox _mode = Options("Travels.Map.Mode", "View", Modes);
        private readonly ListView _list = new();
        private TourMap? _map;
        private TourFrame? _pose;
        private bool _changing, _normal, _framed = true;
        private int _current = 3;
        private string _selection = "";
        public Grid Root { get; } = new();

        public TravelsMapsPane(ExploreGallery host, TourCatalog game, BrowserWorkspace view)
        {
            _host = host;
            _game = game;
            _view = view;
            _view.PreviewHeader = ToolBar(Label("View"), _mode);
            _view.BrowserContent = WithToolbar(Column(_search, _count), _list);
            AutomationProperties.SetAutomationId(_search, "Travels.Map.Search");
            AutomationProperties.SetName(_search, "Find a location");
            AutomationProperties.SetAutomationId(_count, "Travels.Map.Count");
            AutomationProperties.SetAutomationId(_position, "Travels.Map.Position");
            AutomationProperties.SetAutomationId(_message, "Travels.Map.Status");
            AutomationProperties.SetName(_stage, "Map preview");
            _stage.Tapped += (_, _) => _stage.Focus(FocusState.Pointer);
            _stage.KeyDown += (_, e) =>
            {
                if (_current < 3)
                {
                    return;
                }
                bool shift = (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
                    & CoreVirtualKeyStates.Down) != 0;
                int command = e.Key switch
                {
                    VirtualKey.W or VirtualKey.Up => 1,
                    VirtualKey.S or VirtualKey.Down => 4,
                    VirtualKey.A or VirtualKey.Left => shift ? 0 : 3,
                    VirtualKey.D or VirtualKey.Right => shift ? 2 : 5,
                    _ => -1
                };
                if (command >= 0)
                {
                    Move(command);
                    e.Handled = true;
                }
            };
            var center = new Grid { RowSpacing = 8 };
            center.RowDefinitions.Add(new RowDefinition());
            center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var footer = Column(_position, _below, _message);
            Grid.SetRow(footer, 1);
            center.Children.Add(_stage);
            center.Children.Add(footer);
            _view.PreviewContent = center;
            string[] icons = ["\uE790", "\uE71C", "\uE8B0", "\uEDE1"];
            _pages = Sections.Select((name, i) => new PanelRailPage
            {
                CaptionKey = "Gallery.World." + name,
                Glyph = icons[i],
                AutomationId = "Travels.Map.Rail." + name
            }).ToArray();
            _rail.Initialize(host._localization);
            _rail.SetPages(_pages);
            _rail.Changed += RailChanged;
            _view.InspectorPanel.CollapsedChanged += Fold;
            Root.ColumnDefinitions.Add(new ColumnDefinition());
            Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PanelRail.DefaultWidth) });
            Grid.SetColumn(_rail, 1);
            Root.Children.Add(_view);
            Root.Children.Add(_rail);
            _search.TextChanged += (_, _) => Filter();
            _list.SelectionChanged += (_, _) =>
            {
                if (!_changing && _list.SelectedItem is ListViewItem item)
                {
                    Open(item.Tag as TourMap);
                }
            };
            _mode.SelectionChanged += (_, _) =>
            {
                if (!_changing && _mode.SelectedIndex >= 0)
                {
                    _current = _mode.SelectedIndex;
                    if (_pose is not null && _current >= 3)
                    {
                        _pose = At(_pose.Map, _pose.X, _pose.Y, _pose.Facing);
                    }
                    Draw();
                }
            };
            Open(game.Maps[0]);
            Filter();
        }

        private void RailChanged(object? sender, EventArgs e)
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
            _rail.Changed -= RailChanged;
            _view.InspectorPanel.CollapsedChanged -= Fold;
            _rail.Dispose();
        }

        private void Filter()
        {
            _changing = true;
            _list.Items.Clear();
            int matches = 0;
            foreach (var map in _game.Maps.Cast<TourMap?>().Prepend(null))
            {
                string label = map is null ? "All locations" : $"{map.Number:00}   {map.Label}";
                if (!label.Contains(_search.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var item = new ListViewItem { Content = Label(label), Tag = map, Padding = new Thickness(8, 4, 6, 4) };
                AutomationProperties.SetAutomationId(item, "Travels.Map.Entry." + (map?.Number ?? 0));
                AutomationProperties.SetName(item, label);
                _list.Items.Add(item);
                if (map is not null)
                {
                    matches++;
                }
                if (map == _map)
                {
                    _list.SelectedItem = item;
                }
            }
            _count.Text = _list.Items.Count == 0 ? "No matching locations" : $"{matches} of {_game.Maps.Length} locations";
            _changing = false;
        }

        private TourFrame? At(int map, int x, int y, int facing) =>
            _game.Frames.FirstOrDefault(f => f.Map == map && f.X == x && f.Y == y && f.Facing == facing && f.Yaw == 0);

        public void FromSave(string cell)
        {
            if (cell.Split(',') is [var a, var b] && int.TryParse(a, out int x) && int.TryParse(b, out int y)
                && At(1, x, y, 0) is { } place)
            {
                _search.Text = "";
                _current = 4;
                Open(_game.Maps[0], place);
                Filter();
                _message.Text = "Recorded position from the selected save.";
            }
        }

        private void Open(TourMap? map, TourFrame? place = null)
        {
            _changing = true;
            _map = map;
            _pose = place ?? _game.Frames.FirstOrDefault(f => f.Map == map?.Number);
            _selection = "";
            _normal = false;
            if (_pose is null)
            {
                _current = 0;
            }
            _mode.ItemsSource = _pose is null ? new[] { Modes[0] } : Modes;
            _mode.SelectedIndex = _current;
            _changing = false;
            Draw();
        }

        private void Move(int command)
        {
            if (_pose is not { } pose)
            {
                return;
            }
            int facing = pose.Facing, x = pose.X, y = pose.Y, map = pose.Map;
            if (command is 3 or 5)
            {
                facing = (facing + (command == 3 ? 3 : 1)) % 4;
            }
            else
            {
                int d = (facing + (command switch { 0 => 3, 2 => 1, 4 => 2, _ => 0 })) % 4;
                x += d == 1 ? 1 : d == 3 ? -1 : 0;
                y += d == 2 ? 1 : d == 0 ? -1 : 0;
                if (map == 1 && y < 0)
                {
                    (map, x, y) = (2, 17, 34);
                }
                else if (map == 2 && y == 35)
                {
                    (map, x, y) = (1, 9, 0);
                }
            }
            if (At(map, x, y, facing) is not { } next)
            {
                var rows = _game.Maps[map - 1].Rows;
                _message.Text = (uint)y < rows.Length && (uint)x < rows.Length && rows[y][x] == '#'
                    ? "A wall blocks this step." : "No recorded view for that position. Try the starting view.";
                return;
            }
            if (map != pose.Map)
            {
                _search.Text = "";
                Open(_game.Maps[map - 1], next);
                Filter();
                _message.Text = "Crossed the doorway to " + _map!.Label + ".";
                return;
            }
            _pose = next;
            Draw();
        }

        private void Draw()
        {
            _message.Text = "";
            _stage.Children.Clear();
            _stage.RowDefinitions.Clear();
            _below.Children.Clear();
            bool split = _current is 2 or 4;
            if (split)
            {
                _stage.RowDefinitions.Add(new RowDefinition());
                _stage.RowDefinitions.Add(new RowDefinition());
            }
            if (_current == 0 || split)
            {
                var plan = new TourPlan(_game, _map, _pose, _layers);
                var image = new Image { Source = plan.Bitmap(), Stretch = Stretch.Uniform };
                AutomationProperties.SetName(image, "Floor plan");
                image.Tapped += (_, e) =>
                {
                    double side = Math.Min(image.ActualWidth, image.ActualHeight);
                    if (side <= 0)
                    {
                        return;
                    }
                    var p = e.GetPosition(image);
                    double u = (p.X - (image.ActualWidth - side) * .5) / side;
                    double v = (p.Y - (image.ActualHeight - side) * .5) / side;
                    if (u < 0 || v < 0 || u >= 1 || v >= 1)
                    {
                        return;
                    }
                    if (_map is null)
                    {
                        if (_game.Maps.FirstOrDefault(m => m.Col == (int)(11 * u) - 5 && m.Row == (int)(11 * v) - 5) is { } clicked)
                        {
                            _search.Text = "";
                            Open(clicked);
                            Filter();
                        }
                        return;
                    }
                    int x = (int)(u * _map.Rows.Length), y = (int)(v * _map.Rows.Length);
                    var hits = _map.Markers.Where(pin => pin.X == x && pin.Y == y).Select(pin => pin.Title);
                    _selection = $"Cell {x}, {y} · " + (_map.Rows[y][x] == '#' ? "Rock" : "Floor")
                        + string.Concat(hits.Select(name => " · " + name));
                    _rail.Reveal(_pages[2]);
                    Inspect();
                };
                _stage.Children.Add(image);
            }
            string title = _map?.Label ?? "All locations";
            _position.Text = title + (_map is null ? " · 37 locations" : $" · {_map.Rows.Length} × {_map.Rows.Length} cells");
            if (_current > 0 && _pose is { } frame)
            {
                bool art = _current >= 3;
                var name = art ? frame.Art : _normal && frame.Alt.Length > 0 ? frame.Alt : frame.Scene;
                var image = _host.Picture(Folder + name, title + " · Recorded " + (art ? "Original Art" : "3D view"));
                if (!art && !_framed && image is Image scene)
                {
                    scene.Stretch = Stretch.UniformToFill;
                }
                Grid.SetRow(image, split ? 1 : 0);
                _stage.Children.Add(image);
                _position.Text = $"{title} · Cell {frame.X}, {frame.Y} · {Directions[frame.Facing]}"
                    + (frame.Yaw > 0 ? $" + {frame.Yaw}°" : "") + " · Recorded view";
                if (art)
                {
                    var keys = new Grid { RowSpacing = 4, ColumnSpacing = 4 };
                    for (int col = 0; col < 3; col++)
                    {
                        keys.ColumnDefinitions.Add(new ColumnDefinition());
                    }
                    keys.RowDefinitions.Add(new RowDefinition());
                    keys.RowDefinitions.Add(new RowDefinition());
                    string[] captions = ["Step left", "Forward", "Step right", "Turn left", "Back", "Turn right"];
                    for (int i = 0; i < captions.Length; i++)
                    {
                        int move = i;
                        var key = Command(captions[i], () => Move(move));
                        AutomationProperties.SetAutomationId(key, "Travels.Map.Move." + i);
                        key.HorizontalAlignment = HorizontalAlignment.Stretch;
                        key.MinWidth = 0;
                        Grid.SetRow(key, i / 3);
                        Grid.SetColumn(key, i % 3);
                        keys.Children.Add(key);
                    }
                    _below.Children.Add(keys);
                }
            }
            Inspect();
        }

        private void Inspect()
        {
            int page = Array.IndexOf(_pages, _rail.OpenPage ?? _pages[0]);
            _view.InspectorHeader = Label(Sections[page], "BodyStrongTextBlockStyle");
            var box = Column();
            _view.InspectorContent = Scroll(box);
            void Header(string title) => box.Children.Add(Label(title, "BodyStrongTextBlockStyle"));
            void Help(string text) => box.Children.Add(Label(text, "ExploreMetadataStyle"));
            void Add(string title, Action click) => box.Children.Add(Command(title, click));
            if (page == 1)
            {
                Header("Floor plan");
                for (int i = 0; i < Layers.Length; i++)
                {
                    int layer = i;
                    var button = MapOverlayButton(Layers[i], Colors[i], "Travels.Map.Layer." + i, _layers[i], out _);
                    button.Click += (_, _) =>
                    {
                        _layers[layer] = button.IsChecked == true;
                        Draw();
                    };
                    box.Children.Add(button);
                }
                Help("In-game colors override floor shading. These layers apply to 2D.");
                return;
            }
            if (page == 3)
            {
                string prefix = _map is null ? "travels_layout" : "travels_dungeon_" + _map.Number;
                var status = Label("", "ExploreMetadataStyle");
                Header("Images");
                var plan = new TourPlan(_game, _map, null, _layers);
                box.Children.Add(_host.SaveSample("Save floor plan", prefix + ".png", status, plan.Png));
                if (_current is 1 or 2 && _pose is { } pose)
                {
                    string file = Path.Combine(_host._artwork!, Folder, pose.Art);
                    var screen = _host.SaveSample("Save game screen", prefix + "_screen.png", status, () => File.ReadAllBytes(file));
                    screen.IsEnabled = File.Exists(file);
                    box.Children.Add(screen);
                    Help("Recorded 176 × 156 reference at the nearest sample cell.");
                }
                if (_map is { } map)
                {
                    Header("Model");
                    foreach (var format in new[] { "GLB", "Blender" })
                    {
                        var options = new
                        {
                            game = _game.Name,
                            entry = "travels/dungeon/" + map.Number,
                            format,
                            includeMarkers = true,
                            sourceUnits = "Assumed",
                            reviewOnly = true
                        };
                        box.Children.Add(_host.SaveSample("Review " + format + " plan", prefix + "-" + format + ".json", status,
                            () => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(options)));
                    }
                    Help("Review plans include object cards. Model conversion runs in Bethesda Multitool.");
                }
                box.Children.Add(status);
                return;
            }
            if (_map is not { } current)
            {
                Header("37 locations");
                Help("Choose a location on the map or in the list. Green lines mark passages. Orange links have no doorway.");
                return;
            }
            if (page == 2)
            {
                Header(current.Label);
                Help($"Map {current.Number} · Slot ({current.Col}, {current.Row})");
                if (_selection.Length > 0)
                {
                    box.Children.Add(Label(_selection));
                }
                for (int i = 0; i < 4; i++)
                {
                    int to = current.Neighbors[i];
                    if (to > 0)
                    {
                        var destination = _game.Maps[to - 1];
                        Add(Directions[i] + " · " + destination.Label, () => { _search.Text = ""; Open(destination); Filter(); });
                    }
                    else if (to < 0)
                    {
                        Help(Directions[i] + " · " + _game.Maps[-to - 1].Label + " · No doorway");
                    }
                }
                Header("Starting objects · " + current.Markers.Length);
                foreach (var marker in current.Markers)
                {
                    Help($"{marker.Title} · {marker.X}, {marker.Y}");
                }
                return;
            }
            if (_pose is null)
            {
                Help("The first two locations have perspective captures. This map has a floor plan and object inspection.");
            }
            else
            {
                if (_current is 1 or 2)
                {
                    Header("Camera and display");
                    var frame = ToolCheck("Game’s frame", _framed);
                    frame.Click += (_, _) => { _framed = frame.IsChecked == true; Draw(); };
                    var lens = ToolCheck("Game lens", !_normal || _pose.Alt.Length == 0);
                    lens.IsEnabled = _pose.Alt.Length > 0;
                    lens.Click += (_, _) => { _normal = lens.IsChecked != true; Draw(); };
                    var fog = ToolCheck("Fog", true);
                    fog.IsEnabled = false;
                    box.Children.Add(frame);
                    box.Children.Add(lens);
                    box.Children.Add(fog);
                    Help("Fixed fog in recorded views. Compare lenses at the second map entrance. The app reopens the source to change lenses.");
                    if (current.Number == 2)
                    {
                        var turns = _game.Frames.Where(f => f.Map == 2 && f.Y == 34).ToArray();
                        var turn = Options("Travels.Map.Angle", "Camera angle", turns.Select(f => f.Yaw + "°").ToArray());
                        turn.SelectedIndex = Array.IndexOf(turns, _pose);
                        turn.SelectionChanged += (_, _) =>
                        {
                            if (turn.SelectedIndex >= 0)
                            {
                                _pose = turns[turn.SelectedIndex];
                                Draw();
                            }
                        };
                        Header("Entrance angle");
                        box.Children.Add(turn);
                    }
                    Header("Game screen");
                    var thumb = _host.Picture(Folder + _pose.Art, "Original Art at the recorded cell");
                    thumb.MaxHeight = 156;
                    box.Children.Add(thumb);
                }
                else if (_current >= 3)
                {
                    Header("Original Art");
                    Help("Recorded views only. Focus the preview and use W / S to step, A / D to turn or Shift + A / D to sidestep. Arrow keys also work.");
                }
                Add("Starting view", () => Open(current));
                if (current.Number == 1)
                {
                    Add("North doorway", () => Open(current, At(1, 9, 0, 0)));
                }
            }
            Help("Select a cell in 2D to inspect it. Filters adjust the floor plan.");
        }
    }
}
