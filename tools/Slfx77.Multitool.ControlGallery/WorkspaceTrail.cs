// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Oregon Trail's Maps page: the map with its route, the side panel, and the stops, the travel and the preview below both.</summary>
internal sealed class WorkspaceTrail : IAsyncDisposable
{
    private static readonly Dictionary<int, string> ShortNames = new()
    {
        [0] = "Independence", [1] = "Kansas River", [2] = "Big Blue River", [9] = "Green River", [12] = "Snake River", [14] = "Grande Ronde",
        [17] = "Willamette Valley"
    };

    private readonly LocalizationController _localization;
    private readonly Route[] _routes;
    private readonly Dictionary<int, string> _names;
    private readonly RouteStrip _strip;
    private readonly TravelBar _travel;
    private readonly ComboBox _choice;
    private readonly StackPanel _details = new();
    private readonly StackPanel _stops = new();
    private MapWorkspace? _view;
    private Route _route;
    private (int Stop, double Miles)? _selected;

    private sealed record Route(string Name, double Length, (int Stop, double Miles)[] Visits);

    private WorkspaceTrail(LocalizationController localization, JsonElement trail)
    {
        _localization = localization;
        _names = trail.GetProperty("stops").EnumerateArray().ToDictionary(stop => stop.GetProperty("id").GetInt32(), stop => stop.GetProperty("name").GetString()!.Trim());
        double step = trail.GetProperty("milesPerPoint").GetDouble();
        _routes =
        [
            .. trail.GetProperty("routes").EnumerateArray().Select(route =>
            {
                (int, double)[] visits = [.. route.GetProperty("visits").EnumerateArray().Select(visit => (visit[0].GetInt32(), visit[1].GetDouble()))];
                return new Route(route.GetProperty("name").GetString()!, Math.Max((route.GetProperty("points").GetArrayLength() - 1) * step, visits[^1].Item2), visits);
            })
        ];
        _route = _routes[^1];
        _strip = new RouteStrip(localization, "Workspace.Trail.Stops");
        _travel = new TravelBar(localization, "Workspace.Trail.Travel") { Step = step, Format = Miles };
        _choice = WorkspaceTool.Choice([.. _routes.Select(route => route.Name), "Hide route"]);
        (_choice.Width, _choice.SelectedIndex) = (248, _routes.Length - 1);
        AutomationProperties.SetName(_choice, "Trail route");
        _choice.SelectionChanged += (_, _) => Show(_choice.SelectedIndex < _routes.Length ? _routes[_choice.SelectedIndex] : null, _travel.Value);
        _travel.ValueChanged += (_, _) => _strip.Position = _travel.Value;
        _travel.StopRequested += (_, forward) => _travel.Value = forward
            ? _route.Visits.FirstOrDefault(visit => visit.Miles > _travel.Value, (Stop: 0, Miles: _route.Length)).Miles
            : _route.Visits.LastOrDefault(visit => visit.Miles < _travel.Value).Miles;
        _strip.StopChosen += (_, stop) => _travel.Value = stop.Distance!.Value;
        _strip.ForkChosen += (_, choice) =>
        {
            if (OtherWay(int.Parse(choice.Stop.Id, CultureInfo.InvariantCulture)) is { } other)
                (_travel.Value, _choice.SelectedIndex) = (Transfer(other), Array.IndexOf(_routes, other));
        };
        Show(_route, 0);
    }

    /// <summary>Reads the concept's trail data and composes the page.</summary>
    internal static async Task<(WorkspaceTrail Owner, MapWorkspace View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        var owner = new WorkspaceTrail(localization, await WorkspaceTool.ReadAsync(site, "otv-tools", "trail.json"));
        string preview = route.Contains("preview=Landmark", StringComparison.OrdinalIgnoreCase) ? "Landmark" : "Map only";
        if (route.Contains("inspect=16", StringComparison.Ordinal)) owner._selected = owner._route.Visits.First(visit => visit.Stop == 16);
        var view = owner._view = owner.Compose(site, preview);
        if (owner._selected is not null) view.Show(MapPanelPage.Inspection);
        return (owner, view);
    }

    public ValueTask DisposeAsync()
    {
        _travel.Stop();
        _view?.Dispose();
        return ValueTask.CompletedTask;
    }

    private MapWorkspace Compose(string site, string preview)
    {
        var zoom = new ZoomBar(_localization, "Workspace.Trail.Zoom", showsActual: true) { Zoom = 2.3 };
        var commands = new CommandEnds
        {
            Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap - 1),
            Children = { WorkspaceTool.Line(_choice, WorkspaceTool.Check("Filtering")), zoom }
        };
        var map = WorkspaceTool.Still(site, "trail-map");
        if (map is not null) map.Stretch = Stretch.Uniform;
        ShowDetails();
        return new MapWorkspace(_localization, new MapWorkspaceParts
        {
            Commands = commands,
            Map = new Border
            {
                Style = (Style)Application.Current.Resources["WorkspaceStageStyle"], BorderThickness = new Thickness(0), Child = map is null ? null : new WorkspaceZoom(map, zoom)
            },
            Status = Key("Choose a dashed route"),
            Below = new StackPanel { Children = { Ruled(_strip), Ruled(_travel), Preview(site, preview) } },
            Pages = new Dictionary<MapPanelPage, UIElement>
            {
                [MapPanelPage.Settings] = Settings(), [MapPanelPage.Inspection] = Page(_details, _stops), [MapPanelPage.Export] = Export()
            },
            Sizes = new WorkspaceColumnSizes(Panel: 298)
        }, "Workspace.Trail");
    }

    private static string Miles(double miles) => miles.ToString("N0", CultureInfo.CurrentCulture) + " miles";

    private string Name(int stop) => ShortNames.GetValueOrDefault(stop, _names[stop]);

    private void Show(Route? route, double miles)
    {
        _travel.Stop();
        if (route is null)
        {
            _strip.Show([], 0);
            _travel.Visibility = Visibility.Collapsed;
            return;
        }
        _route = route;
        _travel.Visibility = Visibility.Visible;
        _travel.Maximum = route.Length;
        _travel.Value = miles;
        var distances = route.Visits.ToDictionary(visit => visit.Stop, visit => visit.Miles);
        _strip.Show(
        [
            .. _routes.MaxBy(all => all.Visits.Length)!.Visits.Select(visit =>
            {
                var other = OtherWay(visit.Stop);
                double? at = distances.TryGetValue(visit.Stop, out double distance) ? distance : null;
                return new RouteStop(visit.Stop.ToString(CultureInfo.InvariantCulture), Name(visit.Stop),
                    _names[visit.Stop] + (at is { } here ? " · " + Miles(here) : string.Empty), at,
                    other is null ? null : "+" + Miles(Math.Abs(other.Visits[^1].Miles - route.Visits[^1].Miles)));
            })
        ], _travel.Value);
        ShowStops();
    }

    // The route that differs from the shown one only in this stop.
    private Route? OtherWay(int stop)
    {
        int[] Others(Route route) => [.. route.Visits.Select(visit => visit.Stop).Where(other => other != stop)];
        int[] shown = Others(_route);
        return _routes.FirstOrDefault(route => route.Visits.Length != _route.Visits.Length && Others(route).SequenceEqual(shown));
    }

    // The same place between the stops that both routes share.
    private double Transfer(Route to)
    {
        var target = to.Visits.ToDictionary(visit => visit.Stop, visit => visit.Miles);
        (int Stop, double Miles)[] common = [.. _route.Visits.Where(visit => target.ContainsKey(visit.Stop))];
        int right = Array.FindIndex(common, visit => visit.Miles >= _travel.Value);
        if (right < 0) return to.Length;
        var (a, b) = (common[Math.Max(0, right - 1)], common[right]);
        double part = b.Miles == a.Miles ? 0 : (_travel.Value - a.Miles) / (b.Miles - a.Miles);
        return Math.Round((target[a.Stop] * (1 - part)) + (target[b.Stop] * part));
    }

    private static StackPanel Settings() => Page(
        new PanelSection("Layers", WorkspaceTool.Check("Trail map", true), WorkspaceTool.Check("Other routes", true),
            WorkspaceTool.Check("Landmarks", true), WorkspaceTool.Check("Cell grid")),
        new PanelSection("Display", PanelRow.Field("Landmark names", WorkspaceTool.Choice("Auto", "On", "Off")),
            PanelRow.Field("Color scheme", WorkspaceTool.Choice("Original", "Grayscale", "High contrast")),
            PanelRow.Field("Image brightness", Brightness())));

    private static Slider Brightness()
    {
        var slider = new Slider { Minimum = 25, Maximum = 100, Value = 100 };
        AutomationProperties.SetName(slider, "Image brightness");
        return slider;
    }

    private void ShowDetails()
    {
        _details.Children.Clear();
        _details.Children.Add(_selected is { } selected
            ? new PanelSection(_names[selected.Stop],
                PanelRow.Facts(("Hit", "map marker"), ("Distance", Miles(selected.Miles)), ("Map position", "47, 10"),
                    ("From here", "Overland, 100 miles, or rafting")),
                WorkspaceTool.Row(WorkspaceTool.Command("Center"), WorkspaceTool.Command("Clear")), Link("Open guidebook"))
            : PanelSection.Untitled(PanelRow.Note("Click the map to inspect an object or cell."), Link("Open guidebook")));
    }

    private void ShowStops()
    {
        var rows = new ListView
        {
            ItemsSource = _route.Visits.Select(StopRow).ToArray(), SelectedIndex = _selected is { } open ? Array.IndexOf(_route.Visits, open) : -1,
            ItemContainerStyle = (Style)Application.Current.Resources["WorkspaceListRowStyle"],
            Margin = new Thickness(-WorkspaceMetrics.Inset, 0, -WorkspaceMetrics.Inset, -WorkspaceMetrics.Inset)
        };
        AutomationProperties.SetName(rows, "Stops");
        rows.SelectionChanged += (_, _) =>
        {
            if (rows.SelectedIndex < 0) return;
            _selected = _route.Visits[rows.SelectedIndex];
            ShowDetails();
        };
        _stops.Children.Clear();
        _stops.Children.Add(new PanelSection("Stops", new TextBox { PlaceholderText = "Find a stop" }, rows));
    }

    private Grid StopRow((int Stop, double Miles) visit)
    {
        var miles = PanelRow.Note(visit.Miles.ToString("N0", CultureInfo.CurrentCulture));
        (miles.FontSize, miles.VerticalAlignment) = (13, VerticalAlignment.Center);
        Grid.SetColumn(miles, 1);
        return new Grid
        {
            ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            Children = { new TextBlock { Text = _names[visit.Stop], FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }, miles }
        };
    }

    private static StackPanel Export() => Page(
        new PanelSection("Map image", PanelRow.Field("Resolution", WorkspaceTool.Choice("1×", "2×", "4×")), WorkspaceTool.Command("Save PNG")),
        new PanelSection("Stops", WorkspaceTool.Command("Save visible stops")));

    private static StackPanel Preview(string site, string preview)
    {
        bool landmark = preview == "Landmark";
        var bar = WorkspaceTool.Line(WorkspaceWorld.Labeled("Map preview", 120, preview, "Travel", "Crossing", "Hunting"));
        bar.Spacing = 12;
        bar.Margin = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap);
        var part = new StackPanel { Children = { bar } };
        if (!landmark) return part;
        bar.Children.Add(WorkspaceWorld.Labeled("Landmark", 272, "The Dalles"));
        bar.Children.Add(WorkspaceWorld.Labeled("Weather", 132, "Clear", "Partly cloudy", "Cloudy", "Rainy"));
        bar.Children.Add(WorkspaceWorld.Labeled("Ground", 106, "Bare", "Autumn", "Snow"));
        if (WorkspaceTool.Still(site, "trail-landmark") is { } picture)
        {
            (picture.Stretch, picture.Height, picture.HorizontalAlignment) = (Stretch.Uniform, 112, HorizontalAlignment.Left);
            picture.Margin = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, WorkspaceMetrics.Inset);
            part.Children.Add(picture);
        }
        return part;
    }

    private static HyperlinkButton Link(string text) => WorkspaceTool.Link(text);

    private static StackPanel Page(params UIElement[] items)
    {
        var page = new StackPanel();
        foreach (var item in items) page.Children.Add(item);
        return page;
    }

    private static Border Ruled(UIElement part) =>
        new Border { Child = part, BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");

    // What the dashed lines in the map are.
    private static StackPanel Key(string text)
    {
        var dashes = new Line { X2 = 25, Y1 = 8, Y2 = 8, StrokeThickness = 2, StrokeDashArray = [2.5, 2] };
        var key = WorkspaceTool.Line(dashes.Paint(Shape.StrokeProperty, "AccentTextFillColorPrimaryBrush"), PanelRow.Note(text));
        key.Spacing = 8;
        return key;
    }
}
