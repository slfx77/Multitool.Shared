// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Layout;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.UI.Text;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One stop of a route, as <see cref="RouteStrip" /> shows it.</summary>
/// <param name="Id">The application's own identity of the stop.</param>
/// <param name="Name">The short name beside the line.</param>
/// <param name="Caption">The full name and distance, for the pointer and for assistive technology.</param>
/// <param name="Distance">The distance from the start, or null when the route passes the stop by.</param>
/// <param name="Detour">What the way over this stop adds, for example "+94 miles", when a traveller may leave it out; otherwise null.</param>
public sealed record RouteStop(string Id, string Name, string Caption, double? Distance, string? Detour = null);

/// <summary>The way a person chose at a fork.</summary>
/// <param name="Stop">The stop that a traveller may leave out.</param>
/// <param name="Via">Whether the route now leads over that stop.</param>
public sealed record RouteChoice(RouteStop Stop, bool Via);

/// <summary>A route as a strip of stops, with its travelled part, the place reached and a choice of ways at each fork.</summary>
/// <remarks>The strip is a diagram for a page with a map. The application owns the routes; it shows another one after a choice.</remarks>
public sealed partial class RouteStrip : UserControl
{
    private const double StripHeight = 133;
    private const double MainLine = 50;
    private const double ForkLine = 100;
    private const double NameWidth = 108;
    private const double NarrowNameWidth = 74;
    private const double DirectWidth = 65;
    private const double KeepInView = 85;

    private readonly LocalizationController _localization;
    private readonly string _prefix;
    private readonly Canvas _track = new() { Height = StripHeight };
    private readonly ScrollViewer _scroll;
    private readonly Grid _marker = new() { Width = 19, Height = 19, IsHitTestVisible = false };
    private readonly List<Station> _stations = [];
    private readonly List<Leg> _legs = [];
    // Kept for the strip's life: the stops are repainted at every step of the travel.
    private readonly SolidColorBrush _route;
    private readonly SolidColorBrush _travelled;
    private readonly SolidColorBrush _ground;
    private readonly SolidColorBrush _text;
    private readonly SolidColorBrush _accent;
    private readonly SolidColorBrush _mark;
    private readonly SolidColorBrush _edge;
    private readonly SolidColorBrush _muted;
    private IReadOnlyList<RouteStop> _stops = [];

    /// <summary>Creates a strip without stops.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public RouteStrip(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        (_localization, _prefix) = (localization, automationPrefix);
        (_route, _travelled) = (ThemeBrush.Create(this, "ExploreRouteBrush"), ThemeBrush.Create(this, "ExploreTravelledBrush"));
        (_ground, _text) = (ThemeBrush.Create(this, "SolidBackgroundFillColorBaseBrush"), ThemeBrush.Create(this, "TextFillColorPrimaryBrush"));
        (_accent, _mark) = (ThemeBrush.Create(this, "AccentTextFillColorPrimaryBrush"), ThemeBrush.Create(this, "ExploreMarkBrush"));
        (_edge, _muted) = (ThemeBrush.Create(this, "ControlStrokeColorDefaultBrush"), ThemeBrush.Create(this, "ExploreMutedBrush"));
        _marker.Children.Add(new Ellipse { Fill = _ground });
        _marker.Children.Add(new Ellipse { Width = 15, Height = 15, StrokeThickness = 3, Fill = _travelled, Stroke = _text });
        _scroll = new ScrollViewer
        {
            Content = _track,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled
        };
        localization.BindShared(_scroll, AutomationProperties.NameProperty, "RouteStrip.Name");
        AutomationProperties.SetAutomationId(_scroll, automationPrefix);
        _scroll.SizeChanged += (_, _) => Arrange();
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        IsTabStop = false;
        Content = _scroll;
    }

    /// <summary>The distance travelled.</summary>
    public double Position
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }
            field = value;
            Travel(follow: true);
        }
    }

    /// <summary>Raised when a person chooses a stop to go to.</summary>
    public event EventHandler<RouteStop>? StopChosen;

    /// <summary>Raised when a person chooses the other way at a fork.</summary>
    public event EventHandler<RouteChoice>? ForkChosen;

    /// <summary>Raised with a stop's identity while the pointer or the focus is on the way not taken there, and with null after it.</summary>
    public event EventHandler<string?>? ForkPointed;

    /// <summary>Shows a route.</summary>
    /// <param name="stops">All stops in travelling order, those the route passes by included. Fewer than two hide the strip.</param>
    /// <param name="position">The distance travelled.</param>
    public void Show(IReadOnlyList<RouteStop> stops, double position)
    {
        ArgumentNullException.ThrowIfNull(stops);
        _stops = stops;
        Visibility = stops.Count < 2 ? Visibility.Collapsed : Visibility.Visible;
        _track.Children.Clear();
        _stations.Clear();
        _legs.Clear();
        Position = position;
        if (stops.Count < 2)
        {
            return;
        }
        foreach (var (stop, index) in stops.Select((stop, index) => (stop, index)))
        {
            _stations.Add(stop.Detour is null ? Ordinary(stop) : Fork(stop, stops[index - 1], stops[index + 1]));
        }
        Arrange();
    }

    /// <summary>Marks the way not taken at one fork, for example while the pointer is on it in the map.</summary>
    /// <param name="stopId">The fork's stop, or null for none.</param>
    public void Highlight(string? stopId)
    {
        foreach (var station in _stations)
        {
            foreach (var way in station.Ways)
            {
                bool marked = way.IsChecked != true && station.Stop.Id == stopId;
                way.BorderThickness = new Thickness(marked ? 2 : 1);
                way.BorderBrush = marked ? _mark : _edge;
            }
        }
    }

    private Station Ordinary(RouteStop stop)
    {
        var name = new TextBlock
        {
            Text = stop.Name,
            FontSize = 13,
            LineHeight = 16,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var button = new Button
        {
            Content = name,
            Height = 36,
            Width = NameWidth,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent)
        };
        Describe(button, _ => stop.Caption, "Stop." + stop.Id);
        button.Click += (_, _) => StopChosen?.Invoke(this, stop);
        var pin = new Ellipse { Width = 11, Height = 11, StrokeThickness = 2, IsHitTestVisible = false };
        return new Station(stop, button, name, pin, []);
    }

    private Station Fork(RouteStop stop, RouteStop before, RouteStop after)
    {
        var small = new TextBlock { Text = stop.Detour, FontSize = 12, LineHeight = 16, TextAlignment = TextAlignment.Center, Foreground = _muted };
        var both = new StackPanel
        {
            Children = { new TextBlock { Text = stop.Name, FontSize = 13, LineHeight = 16, TextAlignment = TextAlignment.Center }, small }
        };
        var direct = new TextBlock { FontSize = 13, TextAlignment = TextAlignment.Center };
        _localization.BindShared(direct, TextBlock.TextProperty, "RouteStrip.Direct");
        return new Station(stop, null, null, null, [Way(stop, direct, via: false, before, after), Way(stop, both, via: true, before, after)]);
    }

    private ToggleButton Way(RouteStop stop, UIElement content, bool via, RouteStop before, RouteStop after)
    {
        bool taken = stop.Distance is not null == via;
        var way = new ToggleButton
        {
            Content = content,
            IsChecked = taken,
            Width = via ? NameWidth : DirectWidth,
            Height = via ? 42 : 32,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0)
        };
        // The dashed lines of the way end behind the button, so its ground is opaque.
        foreach (string state in new[] { "", "PointerOver", "Pressed" })
        {
            way.Resources["ToggleButtonBackground" + state] = ThemeBrush.Create(way, state.Length == 0 ? "ExploreForkBrush" : "SolidBackgroundFillColorBaseBrush");
            way.Resources["ToggleButtonBorderBrush" + state] = ThemeBrush.Create(way, "CardBorderBrush");
        }
        foreach (string state in new[] { "Checked", "CheckedPointerOver", "CheckedPressed" })
        {
            way.Resources["ToggleButtonBackground" + state] = ThemeBrush.Create(way, "ExploreChosenBrush");
            way.Resources["ToggleButtonBorderBrush" + state] = _accent;
            way.Resources["ToggleButtonForeground" + state] = _text;
        }
        Describe(way, _localization.SharedFormat(via ? "RouteStrip.Via" : "RouteStrip.Past", before.Name, via ? stop.Name : after.Name), (via ? "Via." : "Direct.") + stop.Id);
        // The route decides which way is taken; a click asks for the other one and leaves the mark to the next Show.
        way.Click += (_, _) =>
        {
            way.IsChecked = taken;
            if (!taken)
            {
                ForkChosen?.Invoke(this, new RouteChoice(stop, via));
            }
        };
        if (!taken)
        {
            way.PointerEntered += (_, _) => ForkPointed?.Invoke(this, stop.Id);
            way.PointerExited += (_, _) => ForkPointed?.Invoke(this, null);
            way.GotFocus += (_, _) => ForkPointed?.Invoke(this, stop.Id);
            way.LostFocus += (_, _) => ForkPointed?.Invoke(this, null);
        }
        return way;
    }

    private void Describe(ButtonBase control, Func<IStringCatalog, string> text, string id)
    {
        _localization.Bind(control, AutomationProperties.NameProperty, text);
        _localization.Bind(control, ToolTipService.ToolTipProperty, text);
        AutomationProperties.SetAutomationId(control, _prefix + "." + id);
    }

    private void Arrange()
    {
        if (_stations.Count < 2 || _scroll.ActualWidth <= 0)
        {
            return;
        }
        bool[] forks = [.. _stops.Select(stop => stop.Detour is not null)];
        double width = Math.Max(_scroll.ActualWidth, RouteStripLayout.LeastWidth(forks));
        var places = RouteStripLayout.Create(forks, width);
        _track.Width = width;
        _track.Children.Clear();
        _legs.Clear();
        for (int i = 0; i < _stations.Count; i++)
        {
            _stations[i].X = places[i].X;
            if (forks[i])
            {
                AddWayNotTaken(i, places);
            }
        }
        Station? last = null;
        foreach (var station in _stations.Where(station => station.Stop.Distance is not null))
        {
            if (last is not null)
            {
                var ahead = Line(last, station, _route);
                var travelled = Line(last, last, _travelled);
                _legs.Add(new Leg(last, station, travelled));
                _track.Children.Add(ahead);
                _track.Children.Add(travelled);
            }
            last = station;
        }
        for (int i = 0; i < _stations.Count; i++)
        {
            AddControls(_stations[i], places, i);
        }
        _track.Children.Add(_marker);
        Travel(follow: false);
    }

    private void AddWayNotTaken(int fork, IReadOnlyList<RouteStripPlace> places)
    {
        (double X, double Y) from = (places[fork - 1].X, MainLine), middle = (places[fork].X, ForkLine), to = (places[fork + 1].X, MainLine);
        (double X, double Y)[] way = _stations[fork].Stop.Distance is null ? [from, middle, to] : [from, to];
        for (int i = 1; i < way.Length; i++)
        {
            _track.Children.Add(new Line
            {
                X1 = way[i - 1].X,
                Y1 = way[i - 1].Y,
                X2 = way[i].X,
                Y2 = way[i].Y,
                StrokeThickness = 2,
                StrokeDashArray = [2, 2],
                Stroke = _muted,
                IsHitTestVisible = false
            });
        }
    }

    private void AddControls(Station station, IReadOnlyList<RouteStripPlace> places, int index)
    {
        if (station.Button is { } button)
        {
            bool above = places[index].Above;
            bool crowded = (index > 0 && _stations[index - 1].Button is not null && places[index - 1].Above == above) ||
                           (index + 1 < places.Count && _stations[index + 1].Button is not null && places[index + 1].Above == above);
            button.Width = crowded ? NarrowNameWidth : NameWidth;
            Place(button, station.X, above ? 22 : 78);
            Place(station.Pin!, station.X, MainLine);
            return;
        }
        Place(station.Ways[0], station.X, MainLine);
        Place(station.Ways[1], station.X, ForkLine);
    }

    private void Place(FrameworkElement element, double x, double middle)
    {
        Canvas.SetLeft(element, x - (element.Width / 2));
        Canvas.SetTop(element, middle - (element.Height / 2));
        _track.Children.Add(element);
    }

    private static Line Line(Station from, Station to, SolidColorBrush brush) => new()
    {
        X1 = from.X,
        Y1 = from.Y,
        X2 = to.X,
        Y2 = to.Y,
        StrokeThickness = 3,
        Stroke = brush,
        IsHitTestVisible = false
    };

    // The travelled part, the stops behind it and the marker. The route itself stays as Arrange drew it.
    private void Travel(bool follow)
    {
        if (_legs.Count == 0)
        {
            return;
        }
        double x = _legs[0].From.X, y = _legs[0].From.Y;
        foreach (var (from, to, line) in _legs)
        {
            double start = from.Stop.Distance!.Value, length = to.Stop.Distance!.Value - start;
            double part = length <= 0 ? 0 : Math.Clamp((Position - start) / length, 0, 1);
            (line.X2, line.Y2) = (from.X + ((to.X - from.X) * part), from.Y + ((to.Y - from.Y) * part));
            line.Visibility = part > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (Position >= start)
            {
                (x, y) = (line.X2, line.Y2);
            }
        }
        foreach (var station in _stations)
        {
            if (station.Pin is not { } pin)
            {
                continue;
            }
            bool passed = station.Stop.Distance < Position, here = station.Stop.Distance == Position;
            (pin.Fill, pin.Stroke) = passed ? (_travelled, _text) : (_ground, _route);
            station.Name!.TextDecorations = here ? TextDecorations.Underline : TextDecorations.None;
            station.Name.Foreground = here ? _accent : _text;
        }
        // The marker rises over a choice instead of covering its words.
        foreach (var station in _stations.Where(station => station.Ways.Count > 0))
        {
            double distance = Math.Abs(x - station.X);
            if (y == MainLine && distance < 38)
            {
                y = 26;
            }
            else if (distance < 59 && y > 72)
            {
                y = 72;
            }
        }
        Canvas.SetLeft(_marker, x - (_marker.Width / 2));
        Canvas.SetTop(_marker, y - (_marker.Height / 2));
        double left = _scroll.HorizontalOffset, view = _scroll.ViewportWidth;
        if (follow && (x < left + KeepInView || x > left + view - KeepInView))
        {
            _scroll.ChangeView(Math.Max(0, x - (view / 2)), null, null);
        }
    }

    private sealed record Leg(Station From, Station To, Line Travelled);

    private sealed record Station(RouteStop Stop, Button? Button, TextBlock? Name, Ellipse? Pin, IReadOnlyList<ToggleButton> Ways)
    {
        internal double X { get; set; }

        internal double Y => Ways.Count > 0 ? ForkLine : MainLine;
    }
}
