// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Workflows;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Slfx77.Multitool.WinUI.Worlds;
using Windows.Graphics.Imaging;
using Windows.UI;
using System.Text.Json;
using Path = System.IO.Path;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private readonly ExplorePageHeader _header = new();
    private readonly WindowWorkflowServices _picker;
    private static readonly string[] MapCodes = { "nv", "ot", "t2", "genius", "employee", "nightmare", "lights",
        "om-en0714", "om-en0908", "om-cn0910", "om-cn0920", "om-cn1204", "gbc1", "gbc2", "gbc3", "gba2", "stormhold", "dawnstar", "shadowkey", "psp", "thaw" };
    private string _mapSource = "nv";
    private string? _pathBeforeMap;
    private WorldViewerHost? _mobileHost;
    private Task _mobileLoad = Task.CompletedTask;
    private void ShowMapSource(bool showing)
    {
        _mobileHost?.SetPresentationActive(showing && _mapSource.StartsWith("om-", StringComparison.Ordinal));
        _aweWorldHost?.SetPresentationActive(showing && _mapSource is ("genius" or "employee" or "nightmare" or "lights"));
        if (!showing || _mapSource != "genius") _levelPanels?.Cancel();
        if (!showing || _mapSource != "nightmare") _gridPanels?.Cancel();
        if (!showing || _mapSource is not ("lights" or "employee")) _roomPanels?.Cancel();
        _aweReviewChapters?.SetActive(showing && _mapSource == "lights");
        _worldSample?.SetActive(showing && _mapSource == "nv");
        _oregonMap?.SetActive(showing && _mapSource == "ot");
        _hangar?.SetActive(showing && _mapSource == "t2");
        _cartridge?.SetActive(showing && _mapSource.StartsWith("gbc",StringComparison.Ordinal));
        _advance?.SetActive(showing && _mapSource == "gba2");
        if (_orderCommand is not null)
            _orderCommand.Visibility = showing && _mapSource != "nv" ? Visibility.Collapsed : Visibility.Visible;
        if (showing) _pathBeforeMap ??= _header.Toolbar!.SourcePath;
        else if (_pathBeforeMap is null) return;
        var (game, platform, file) = (showing ? _mapSource : "nv") switch
        {
            var id when id.StartsWith("om-", StringComparison.Ordinal) =>
                ("The Elder Scrolls Travels: Oblivion", "J2ME", "Oblivion / " + id[3..] + " / Unpacked"),
            "shadowkey" => ("The Elder Scrolls Travels: Shadowkey", "N-Gage", ZonePath("shadowkey", _tourFolders.GetValueOrDefault(_mapSource))),
            "psp" => ("The Elder Scrolls Travels: Oblivion", "PSP", ZonePath("psp", _tourFolders.GetValueOrDefault(_mapSource))),
            "stormhold" or "dawnstar" => (_mapSource == "stormhold"
                ? "The Elder Scrolls Travels: Stormhold" : "The Elder Scrolls Travels: Dawnstar", "J2ME",
                (_mapSource == "stormhold" ? "Stormhold" : "Dawnstar") + (_tourFolders.GetValueOrDefault(_mapSource) ? " / J2ME" : ".jar")),
            "ot" => (string.IsNullOrEmpty(_oregonMap?.Edition) ? "" : "The Oregon Trail", _oregonMap?.Edition ?? "", _oregonMap?.SourcePath ?? "OTWIN32"),
            "thaw" => ("Tony Hawk’s American Wasteland", "PS2", "DATAP.WAD"),
            "t2" => ("Tony Hawk’s Pro Skater 2", "PS1", "SKHAN.PSX"),
            "gba2" => (_advance?.Game?.Title ?? "", "GBA", _advance?.Game?.File ?? ""),
            "gbc1" or "gbc2" or "gbc3" => (_cartridge?.Game?.Title ?? "", "GBC", _cartridge?.Game?.File ?? ""),
            "genius" => ("Jimmy Neutron: Boy Genius", "PC", "Jimmy Neutron Boy Genius/DATA1"),
            "employee" => ("SpongeBob SquarePants: Employee of the Month", "PC", "Employee of the Month/DATA1"),
            "lights" => ("SpongeBob SquarePants: Lights, Camera, Pants!", "PC", "Lights, Camera, Pants!/DATA1"),
            "nightmare" => ("SpongeBob SquarePants: Nighty Nightmare", "PC", "Nighty Nightmare/DATA1"),
            _ => (Game, "PC", _pathBeforeMap ?? "FalloutNV.esm")
        };
        if (showing && _levelFolders.Contains(_mapSource))
        {
            file = LevelFolder(_mapSource);
        }
        _header.Toolbar!.SourcePath = file;
        _header.SourceLabel = game;
        _header.PlatformLabel = platform;
        if (!showing) _pathBeforeMap = null;
    }

    private static StackPanel Column(params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = 10 };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    private static ComboBox Options(string id, string name, string[] items)
    {
        var selector = new ComboBox { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = items, SelectedIndex = 0 };
        AutomationProperties.SetAutomationId(selector, id);
        AutomationProperties.SetName(selector, name);
        return selector;
    }

    private Grid Maps()
    {
        var view = Workspace("Maps", "Browse", "Map options", .48, .62);
        var host = new Grid();
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        host.RowDefinitions.Add(new RowDefinition());
        var body = new Grid();
        Grid.SetRow(body, 1);
        var maps = Read<Dictionary<string, Map>>("ExploreMaps");
        var catalogPath = Path.Combine(_artwork ?? "", "demo/models/bethesda-world/gallery.json");
        if (HasArtwork && File.Exists(catalogPath))
        {
            using var stream = File.OpenRead(catalogPath);
            maps["nv"] = JsonSerializer.Deserialize<Map>(stream, JsonSerializerOptions.Web) ?? maps["nv"];
        }
        maps["t2"] = new Map("thps2-hangar.png", []);
        var source = Options("Map.Source", "Sample map", ["Mojave", "Oregon Trail", "Hangar", "Boy Genius · Levels",
            "Employee of the Month · Scenes", "Nighty Nightmare · Gen4 grids", "Lights, Camera, Pants! · Chapters",
            "Oblivion · EN 2006-07-14", "Oblivion · EN 2006-09-08", "Oblivion · CN 2007-09-10",
            "Oblivion · CN 2007-09-20", "Oblivion · CN 2007-12-04",
            "THPS1 · Game Boy Color", "THPS2 · Game Boy Color", "THPS3 · Game Boy Color", "THPS2 · Game Boy Advance",
            "Stormhold · J2ME", "Dawnstar · J2ME", "Shadowkey · N-Gage", "Oblivion · PSP", "Santa Monica · PS2"]);
        var heading = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(10, 4, 10, 4) };
        heading.Children.Add(new TextBlock { Text = "Sample map", VerticalAlignment = VerticalAlignment.Center });
        _mapPicker = source;
        source.SelectedIndex = Array.IndexOf(MapCodes, _lastMap[_application]);
        heading.Children.Add(source);
        _aweReviewChapters = new AweReviewChapters(Path.Combine(_artwork ?? "", "demo/models/awe-chapters"), _picker, () => _aweWorldHost);
        heading.Children.Add(_aweReviewChapters.Button);
        host.Children.Add(heading);
        host.Children.Add(body);
        var world = new BethesdaMapSample(_localization);
        _worldSample = world;
        var folderPath = Path.GetDirectoryName(catalogPath)!;
        bool hasAtlas = HasArtwork && File.Exists(Path.Combine(folderPath, "catalog.json"));
        var mode = Options("Map.Mode", "View", ["2D Map", "3D View"]);
        var modes = ToolBar(Label("View"), mode);
        if (hasAtlas) heading.Children.Add(modes);
        void Switch()
        {
            if (source.SelectedIndex < 0) return;
            _mapSource = MapCodes[source.SelectedIndex];
            modes.Visibility = _mapSource == "nv" ? Visibility.Visible : Visibility.Collapsed;
            RememberMap(_mapSource);
            ShowMapSource(true);
            bool awe = _mapSource is "genius" or "employee" or "nightmare" or "lights";
            if (!awe || _aweWorldHost is null || !body.Children.Contains(_aweWorldHost))
                body.Children.Clear();
            if (_mapSource == "nv")
            {
                if (!world.HasMap)
                {
                    if (hasAtlas) world.AttachAtlas(this, folderPath, mode);
                    else PopulateMap(null, maps[_mapSource], source, world);
                }
                body.Children.Add(world.View);
            }
            else if (_mapSource is "shadowkey" or "psp")
            {
                body.Children.Add(ZoneMapView(_mapSource));
            }
            else if (_mapSource is "stormhold" or "dawnstar")
            {
                body.Children.Add(TravelMapView(_mapSource));
            }
            else if (_mapSource.StartsWith("om-", StringComparison.Ordinal))
            {
                var folder = Path.Combine(_artwork ?? "", "demo/models/oblivion-mobile");
                if (!HasArtwork || !File.Exists(Path.Combine(folder, "maps.gz")))
                {
                    body.Children.Add(MissingModel());
                    return;
                }
                _mobileHost ??= new WorldViewerHost();
                body.Children.Add(_mobileHost);
                _mobileHost.SetPresentationActive(true);
                _mobileLoad = LoadSampleWorldAsync(_mobileHost, folder, _mapSource, body);
            }
            else if (_mapSource == "ot" && HasArtwork && File.Exists(Path.Combine(_artwork!, "demo/models/oregon-trail/catalog.json")))
            {
                _oregonMap ??= new OregonMapPane(this, _artwork!);
                body.Children.Add(_oregonMap.View);
                ShowMapSource(true);
            }
            else if (_mapSource == "ot") body.Children.Add(MissingModel());
            else if (_mapSource == "t2" && HasArtwork &&
                PrivateModel<NmtCatalog>("neversoft-mesh/catalog")?.Files.FirstOrDefault(f => f.Id == "thps2-hangar-skhan-psx") is { } park &&
                PrivateModel<HangarIndex>("neversoft-levels/index") is { } levels)
            {
                _hangar ??= new HangarPane(this, park, levels);
                body.Children.Add(_hangar.View);
                _hangar.SetActive(true);
            }
            else if (_mapSource == "thaw")
            {
                if (HasWorldzone())
                {
                    _worldzone ??= new WorldzonePane(this);
                    body.Children.Add(_worldzone.View);
                }
                else body.Children.Add(MissingModel());
            }
            else if (_mapSource == "gba2")
            {
                var path = Path.Combine(_artwork ?? "", "demo/models/neversoft-gba/maps.bin");
                if (!HasArtwork || !File.Exists(path) || PrivateModel<CartridgeIndex>("neversoft-gba/index") is not { Games.Length: 1 } advance)
                {
                    body.Children.Add(MissingModel());
                    return;
                }
                _advance ??= new CartridgePane(this, path, advance: true);
                body.Children.Add(_advance.View);
                _advance.Open(advance.Games[0]);
                ShowMapSource(true);
            }
            else if (_mapSource.StartsWith("gbc",StringComparison.Ordinal))
            {
                var path = Path.Combine(_artwork ?? "", "demo/models/neversoft-gbc/maps.bin");
                if (!HasArtwork || !File.Exists(path) || PrivateModel<CartridgeIndex>("neversoft-gbc/index") is not { Games.Length: 3 } index)
                {
                    body.Children.Add(MissingModel());
                    return;
                }
                _cartridge ??= new CartridgePane(this,path);
                body.Children.Add(_cartridge.View);
                _cartridge.Open(index.Games[_mapSource[^1]-'1']);
                ShowMapSource(true);
            }
            else if (awe)
            {
                var folder = Path.Combine(_artwork ?? "", _mapSource == "lights" ? "demo/models/awe-chapters" : "demo/models/awe-worlds");
                if (!HasArtwork || !File.Exists(Path.Combine(folder, "catalog.json")))
                {
                    body.Children.Add(MissingModel());
                    return;
                }
                if (_aweWorldHost is null)
                {
                    var graphics = _aweWorldGraphics = new Direct3D12Graphics();
                    var worldHost = _aweWorldHost = new WorldViewerHost();
                    worldHost.SetScenePresenterFactory(_ => worldHost.Scene ?? new NativeWorldScenePresenter(graphics));
                }
                if (!body.Children.Contains(_aweWorldHost)) body.Children.Add(_aweWorldHost);
                _aweWorldHost.SetPresentationActive(true);
                _aweWorldLoad = LoadSampleWorldAsync(_aweWorldHost, folder, _mapSource, body);
            }
            else
            {
                view.BrowserContent = null;
                PopulateMap(view, maps[_mapSource], source);
                body.Children.Add(view);
            }
        }
        source.SelectionChanged += (_, _) => Switch();
        Switch();
        return host;
    }

    private BethesdaMapSample? _worldSample;
    private AweReviewChapters? _aweReviewChapters;
    private WorldViewerHost? _aweWorldHost;
    private Direct3D12Graphics? _aweWorldGraphics;
    private Task _aweWorldLoad = Task.CompletedTask;

    private async Task LoadSampleWorldAsync(WorldViewerHost host, string folder, string source, Grid body)
    {
        try
        {
            var awe = new AweReviewWorldSource(folder, source);
            if (ReferenceEquals(host, _aweWorldHost))
            {
                _levelPanels?.Dispose();
                _levelPanels = null;
                _gridPanels?.Dispose();
                _gridPanels = null;
                _roomPanels?.Dispose();
                _roomPanels = null;
                if (source == "genius" && awe.Story is { } story)
                {
                    _levelPanels = new LevelPanels(this, host, folder, awe, story);
                    host.SetPanelProvider(_levelPanels);
                }
                if (source is "employee" or "lights")
                {
                    _roomPanels = new RoomPanels(this, host, folder, source, awe);
                    host.SetPanelProvider(_roomPanels);
                }
                if (source == "nightmare")
                {
                    _gridPanels = new GridPanels(this, host, folder);
                    host.SetPanelProvider(_gridPanels);
                }
            }
            await host.SetSourceAsync(source.StartsWith("om-", StringComparison.Ordinal)
                ? new OblivionReviewWorldSource(folder, source[3..])
                : awe);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (_mapSource == source && body.Children.Contains(host))
            {
                body.Children.Clear();
                body.Children.Add(Label(ex.Message, "ExploreMetadataStyle"));
            }
        }
    }

    private void PopulateMap(BrowserWorkspace? view, Map map, ComboBox source, BethesdaMapSample? world = null)
    {
        bool trail = _mapSource == "ot", level = _mapSource == "t2";
        var title = trail || level ? source.SelectedItem.ToString()! : "Sample world";
        var primary = new SolidColorBrush(Color.FromArgb(255, 94, 211, 255));
        var normal = new SolidColorBrush(Color.FromArgb(255, 250, 234, 189));
        var ink = new SolidColorBrush(Color.FromArgb(255, 26, 26, 26));
        bool fullWorld = world is not null && map.Image.StartsWith("demo/", StringComparison.Ordinal);
        var art = Picture(fullWorld ? map.Image : Revised + map.Image, title);
        var names = new Canvas { IsHitTestVisible = false };
        var stage = new Grid { Background = ink, VerticalAlignment = VerticalAlignment.Top };
        var grid = new Canvas { IsHitTestVisible = false };
        var route = new Canvas { IsHitTestVisible = false };
        var pins = new Canvas();
        stage.Children.Add(art);
        if (fullWorld) world!.AddReferenceLayers(stage, _artwork!);
        stage.Children.Add(grid);
        stage.Children.Add(route);
        var markers = new Grid();
        markers.Children.Add(names);
        markers.Children.Add(pins);
        stage.Children.Add(markers);
        var viewport = new ScrollViewer
        {
            Content = stage, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Top, HorizontalContentAlignment = HorizontalAlignment.Center
        };
        AutomationProperties.SetAutomationId(viewport, "Map.Viewport");
        var browse = new TextBox { PlaceholderText = level ? "Find a level" : "Find a location", MinWidth = 0 };
        AutomationProperties.SetAutomationId(browse, "Map.Search");
        var entries = new ListView { MinWidth = 0 };
        var caption = Label("", "ExploreMetadataStyle");
        var details = Column();
        var markerSummary = Column();
        var zoom = Options("Map.Zoom", "Map zoom", ["Fit", "125%", "150%", "200%", "300%"]);
        var factor = new[] { 1d, 1.25, 1.5, 2, 3 };
        double ratio = level ? 850d / 1200 : trail ? 133d / 300 : fullWorld ? 129d / 128 : 675d / 640;
        int selected = trail ? 4 : 0;
        void Fit()
        {
            if (viewport.ActualWidth < 1) return;
            stage.Width = Math.Floor(viewport.ActualWidth * factor[zoom.SelectedIndex]);
            stage.Height = Math.Round(stage.Width * ratio);
        }
        void FocusPoint()
        {
            var x = level ? .5 : map.Marks[selected].X;
            var y = level ? .5 : map.Marks[selected].Y;
            viewport.ChangeView(Math.Max(0, stage.ActualWidth * x - viewport.ViewportWidth / 2),
                Math.Max(0, stage.ActualHeight * y - viewport.ViewportHeight / 2), null, true);
        }
        void Select(int index)
        {
            selected = index;
            details.Children.Clear();
            var mark = level ? new Mark("Hangar", .5, .5, null) : map.Marks[index];
            foreach (ListViewItem item in entries.Items)
                if ((int)item.Tag == index) { entries.SelectedItem = item; entries.ScrollIntoView(item); break; }
            for (int i = 0; i < pins.Children.Count; i++)
            {
                var pin = (Button)pins.Children[i];
                pin.Background = i == index ? primary : normal;
                pin.BorderThickness = new Thickness(i == index ? 3 : 1);
                Canvas.SetZIndex(pin, i == index ? 2 : 0);
            }
            var position = trail ? $"Stop {index + 1} of {map.Marks.Length}" :
                level ? "SKHAN.PSX" : $"{mark.X:P1}, {mark.Y:P1}";
            caption.Text = mark.Name + "  ·  " + position;
            markerSummary.Children.Clear();
            markerSummary.Children.Add(Label(mark.Name, "BodyStrongTextBlockStyle"));
            markerSummary.Children.Add(Label(position, "ExploreMetadataStyle"));
            if (trail && mark.Image != null)
            {
                var preview = Picture(Revised + mark.Image, mark.Name);
                preview.MaxHeight = 154;
                markerSummary.Children.Add(preview);
            }
            details.Children.Add(Label(mark.Name, "ExploreSectionHeadingStyle"));
            if (trail && mark.Image != null)
            {
                var picture = Picture(Revised + mark.Image, mark.Name);
                picture.MaxHeight = 170;
                details.Children.Add(picture);
            }
            details.Children.Add(ExplorePropertyRow.Text(trail ? "Route" : level ? "Level" : "Worldspace",
                trail ? "Oregon Trail" : level ? "SKHAN.PSX" : "WastelandNV"));
            if (!level)
            {
                details.Children.Add(ExplorePropertyRow.Text("Map X", $"{mark.X:P1}"));
                details.Children.Add(ExplorePropertyRow.Text("Map Y", $"{mark.Y:P1}"));
            }
            details.Children.Add(Command("Center selection", FocusPoint));
            if (zoom.SelectedIndex > 0) FocusPoint();
        }
        var labels = level ? new[] { "Hangar" } : map.Marks.Select(m => m.Name).ToArray();
        void Filter()
        {
            entries.Items.Clear();
            for (int i = 0; i < labels.Length; i++)
            {
                bool match = labels[i].Contains(browse.Text.Trim(), StringComparison.OrdinalIgnoreCase);
                if (!level) pins.Children[i].Visibility = match && !(trail && i == 14) ? Visibility.Visible : Visibility.Collapsed;
                if (!level) names.Children[i].Visibility = pins.Children[i].Visibility;
                if (!match) continue;
                entries.Items.Add(new ListViewItem { Tag = i, Content = Label(labels[i]), Padding = new Thickness(8, 5, 6, 5) });
            }
            if (entries.Items.Count == 0)
            {
                details.Children.Clear();
                markerSummary.Children.Clear();
                caption.Text = "No matches";
                details.Children.Add(Command("Clear search", () => browse.Text = string.Empty));
                return;
            }
            Select(entries.Items.Cast<ListViewItem>().Any(x => (int)x.Tag == selected)
                ? selected : (int)((ListViewItem)entries.Items[0]).Tag);
        }
        for (int i = 0; i < map.Marks.Length; i++)
        {
            int index = i;
            var pin = Command("", () => { Select(index); world?.Inspect(); });
            pin.Padding = new Thickness(0);
            pin.Width = pin.Height = pin.MinWidth = pin.MinHeight = 15;
            pin.CornerRadius = new CornerRadius(8);
            pin.BorderBrush = ink;
            AutomationProperties.SetName(pin, map.Marks[i].Name);
            ToolTipService.SetToolTip(pin, map.Marks[i].Name);
            pins.Children.Add(pin);
            names.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(200, 22, 22, 22)),
                Padding = new Thickness(4, 1, 4, 2),
                Child = new TextBlock { Text = map.Marks[i].Name, FontSize = 11, Foreground = normal }
            });
        }
        stage.SizeChanged += (_, args) =>
        {
            var w = args.NewSize.Width;
            var h = args.NewSize.Height;
            grid.Children.Clear();
            route.Children.Clear();
            var pen = new SolidColorBrush(Color.FromArgb(88, 242, 242, 242));
            for (var i = 1; i < 16; i++)
            {
                grid.Children.Add(new Line { X1 = w*i/16, X2 = w*i/16, Y2 = h, Stroke = pen });
                grid.Children.Add(new Line { Y1 = h*i/16, Y2 = h*i/16, X2 = w, Stroke = pen });
            }
            for (int i = 0; i < map.Marks.Length; i++)
            {
                Canvas.SetLeft(pins.Children[i], w * map.Marks[i].X - 7.5);
                Canvas.SetTop(pins.Children[i], h * map.Marks[i].Y - 7.5);
                Canvas.SetLeft(names.Children[i], Math.Clamp(w * map.Marks[i].X - 20, 0, Math.Max(0, w - 125)));
                Canvas.SetTop(names.Children[i], Math.Max(0, h * map.Marks[i].Y - 29));
            }
            if (!trail) return;
            foreach (var leg in new int[][] { [0,1,2,3,4,5,6,7,8,10,11,12,13,15,16,17], [7,9,10] })
            {
                var path = new Polyline { Stroke = new SolidColorBrush(Color.FromArgb(230, 120, 36, 20)), StrokeThickness = 2 };
                foreach (var i in leg) path.Points.Add(new Windows.Foundation.Point(w * map.Marks[i].X, h * map.Marks[i].Y));
                route.Children.Add(path);
            }
        };
        entries.SelectionChanged += (_, _) =>
        {
            if (entries.SelectedItem is ListViewItem { Tag: int n } && selected != n) Select(n);
        };
        browse.TextChanged += (_, _) => Filter();
        viewport.SizeChanged += (_, _) => Fit();
        zoom.SelectionChanged += (_, _) => { Fit(); viewport.DispatcherQueue.TryEnqueue(FocusPoint); };
        var bar = new Grid { ColumnSpacing = 5 };
        foreach (var child in new FrameworkElement[] {
            Command("−", () => zoom.SelectedIndex = Math.Max(0, zoom.SelectedIndex - 1)), zoom,
            Command("+", () => zoom.SelectedIndex = Math.Min(factor.Length - 1, zoom.SelectedIndex + 1)),
            Command("Fit", () => { zoom.SelectedIndex = 0; viewport.ChangeView(0, 0, null, true); }) })
        {
            Grid.SetColumn(child, bar.Children.Count);
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = child == zoom ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            bar.Children.Add(child);
        }
        var browser = WithToolbar(browse, entries);
        if (view is not null)
        {
            view.BrowserContent = browser;
            view.PreviewHeader = bar;
        }
        var canvas = new Grid { RowSpacing = 8 };
        canvas.RowDefinitions.Add(new RowDefinition());
        canvas.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        canvas.Children.Add(viewport);
        Grid.SetRow(caption, 1);
        canvas.Children.Add(caption);
        if (view is not null)
        {
            view.PreviewContent = canvas;
            view.InspectorHeader = Label(level ? "Level options" : "Map options", "ExploreSectionHeadingStyle");
        }
        var layers = Column(markerSummary, Label("Overlays", "BodyStrongTextBlockStyle"));
        void Layer(string name, UIElement overlay, bool visible)
        {
            var box = new CheckBox { Content = name, MinWidth = 0, IsChecked = visible };
            void Apply() => overlay.Visibility = box.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            box.Click += (_, _) => Apply();
            Apply();
            layers.Children.Add(box);
        }
        if (!level && world is null) Layer(trail ? "Landmarks" : "Map markers", pins, true);
        if (!level) Layer("Names", names, false);
        if (trail) Layer("Trail and forks", route, true);
        Layer(trail || level ? "Reference grid" : "Cell grid", grid, !trail && !level);
        layers.Children.Add(Label("Image brightness", "BodyStrongTextBlockStyle"));
        var brightness = new Slider { Minimum = 25, Maximum = 100, Value = 100, StepFrequency = 5 };
        AutomationProperties.SetName(brightness, "Image brightness");
        brightness.ValueChanged += (_, e) => art.Opacity = e.NewValue / 100;
        layers.Children.Add(brightness);
        var rendering = Column();
        var display = Options("Map.Backing", "Image background", ["Charcoal", "Black", "Slate"]);
        display.SelectionChanged += (_, _) => stage.Background = new SolidColorBrush(display.SelectedIndex switch
        {
            1 => Color.FromArgb(255, 0, 0, 0),
            2 => Color.FromArgb(255, 48, 65, 81),
            _ => Color.FromArgb(255, 26, 26, 26)
        });
        rendering.Children.Add(Label("Background"));
        rendering.Children.Add(display);
        var opacity = new Slider { Minimum = 10, Maximum = 100, Value = 100, StepFrequency = 5 };
        AutomationProperties.SetName(opacity, "Overlay opacity");
        opacity.ValueChanged += (_, args) =>
            grid.Opacity = route.Opacity = pins.Opacity = names.Opacity = args.NewValue / 100;
        rendering.Children.Add(Label("Overlay opacity"));
        rendering.Children.Add(opacity);
        layers.Children.Add(new Expander { Header = "Rendering", Content = rendering,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });
        layers.Children.Add(Label("Saved render · overlays are for layout review.", "ExploreMetadataStyle"));
        var status = Label("", "ExploreMetadataStyle");
        var save = new Button { Content = "Save PNG" };
        save.Click += async (_, _) =>
        {
            save.IsEnabled = false;
            try
            {
                var file = await _picker.PickSaveFileAsync(title + ".png", "PNG image", [".png"]);
                if (file == null) return;
                var bitmap = new RenderTargetBitmap();
                await bitmap.RenderAsync(stage);
                var pixels = await bitmap.GetPixelsAsync();
                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                var bytes = new byte[pixels.Length];
                using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(pixels)) reader.ReadBytes(bytes);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth,
                    (uint)bitmap.PixelHeight, 96, 96, bytes);
                await encoder.FlushAsync();
                stream.Seek(0);
                using var input = stream.AsStreamForRead();
                await using var output = File.Create(file);
                await input.CopyToAsync(output);
                status.Text = "Saved " + Path.GetFileName(file);
            }
            catch (Exception error) { status.Text = error.Message; }
            finally { save.IsEnabled = true; }
        };
        var export = Column(Label("Map image", "BodyStrongTextBlockStyle"),
            Label("Use the current zoom and visible overlays.", "ExploreMetadataStyle"), save, status);
        if (world is not null)
            world.Attach(bar, canvas, browser, entries, markers, layers, details, export, fullWorld ? stage : null,
                async () => await _picker.PickSaveFileAsync("Bethesda-world-render-plan.json", "Render plan", [".json"]));
        else
            view!.InspectorContent = new ExploreInspector("Map options", "Map.Inspector",
                ("Display", layers), ("Details", details), ("Export", export));
        Filter();
    }
}
