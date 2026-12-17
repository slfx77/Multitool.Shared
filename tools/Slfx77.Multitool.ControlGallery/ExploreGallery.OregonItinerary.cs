// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.ControlGallery.Worlds;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class OregonMapPane
    {
        private const double MinimumTrackWidth = 1096, MainLane = 50, FortLane = 100;
        private static readonly int[] ForkColumns = [8, 9, 15, 16];
        private readonly Polyline _trailInk = new()
        {
            Stroke = new SolidColorBrush(Microsoft.UI.Colors.Red),
            StrokeThickness = 3,
            StrokeLineJoin = PenLineJoin.Round
        };
        private readonly Canvas _track = new() { Width = MinimumTrackWidth, Height = 133 };
        private readonly Ellipse _traveller = new()
        {
            Width = 15,
            Height = 15,
            Fill = new SolidColorBrush(Microsoft.UI.Colors.Red),
            StrokeThickness = 3,
            Stroke = new SolidColorBrush(Microsoft.UI.Colors.White),
            IsHitTestVisible = false
        };
        private readonly SolidColorBrush _ahead = new(Color.FromArgb(255, 163, 220, 246));
        private readonly SolidColorBrush _past = new(Color.FromArgb(255, 255, 84, 73));
        private readonly SolidColorBrush _inactive = new(Color.FromArgb(255, 148, 148, 148));
        private readonly List<(Waypoint A, Waypoint B, Line Progress)> _legs = [];
        private readonly List<(int Miles, Ellipse Dot)> _stations = [];
        private readonly List<double> _forkPositions = [];
        private ScrollViewer _itinerary = null!;
        private OregonTrailRoute? _shownRoute;
        private int _lastMile = -1;
        private readonly record struct Waypoint(double X, double Y, int Miles);

        private void InitializeItinerary()
        {
            _itinerary = HorizontalStrip(_track);
            _itinerary.Visibility = Visibility.Collapsed;
            AutomationProperties.SetName(_itinerary, "Trail stops and route choices");
            AutomationProperties.SetAutomationId(_itinerary, "Oregon.Maps.Itinerary");
            _itinerary.SizeChanged += (_, args) =>
            {
                double width = Math.Max(MinimumTrackWidth, args.NewSize.Width);
                if (Math.Abs(width - _track.Width) < 1)
                {
                    return;
                }
                _track.Width = width;
                UpdateItinerary(true);
                MoveTraveller((int)_distance.Value);
            };
            _details.Children.Add(_itinerary);
        }

        private void UpdateItinerary(bool resize = false)
        {
            if (!resize && ReferenceEquals(_shownRoute, _route))
            {
                return;
            }
            _shownRoute = _route;
            _track.Children.Clear();
            _legs.Clear();
            _stations.Clear();
            _forkPositions.Clear();
            _lastMile = -1;
            if (_edition is not { } edition || _route is not { Visits.Length: > 1 } route)
            {
                _itinerary.Visibility = Visibility.Collapsed;
                return;
            }
            _itinerary.Visibility = Visibility.Visible;
            var full = edition.Routes.MaxBy(r => r.Visits.Length)!.Visits;
            // Schematic spacing gives labels room even on short legs. Travel uses CD stop mileage.
            double X(int i) => 56 + i * (_track.Width - 178) / (full.Length - 1)
                + 10 * ForkColumns.Count(n => n <= i) + (i >= 12 ? 26 : 0);
            var nodes = new List<Waypoint>();
            var actions = new List<FrameworkElement>();
            for (var i = 0; i < full.Length; i++)
            {
                var station = full[i];
                var visit = route.Visits.FirstOrDefault(v => v.StopId == station.StopId);
                var alternate = route.Alternate(edition.Routes, station.StopId);
                double x = X(i);
                if (visit is not null)
                {
                    nodes.Add(new(x, alternate is null ? MainLane : FortLane, visit.Miles));
                }
                if (alternate is not null)
                {
                    _forkPositions.Add(x);
                    var split = new Waypoint(X(i - 1), MainLane, 0);
                    var merge = new Waypoint(X(i + 1), MainLane, 0);
                    if (visit is not null)
                    {
                        Segment(split, merge, _inactive, true);
                    }
                    else
                    {
                        var spur = new Waypoint(x, FortLane, 0);
                        Segment(split, spur, _inactive, true);
                        Segment(spur, merge, _inactive, true);
                    }
                    var origin = full[i - 1].Label.Trim();
                    actions.Add(Fork(x, "Direct", origin + " direct to " + full[i + 1].Label.Trim(),
                        station.StopId, false, visit is null, route, alternate));
                    actions.Add(Fork(x, station.Label.Trim(), origin + " via " + station.Label.Trim(),
                        station.StopId, true, visit is not null, route, alternate));
                }
                else if (visit is not null)
                {
                    var text = visit.StopId switch
                    {
                        0 => "Independence",
                        1 => "Kansas River",
                        2 => "Big Blue River",
                        9 => "Green River",
                        12 => "Snake River",
                        14 => "Grande Ronde",
                        17 => "Willamette Valley",
                        _ => visit.Label.Trim()
                    };
                    var label = new TextBlock
                    {
                        Text = text,
                        FontSize = 13,
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    };
                    var button = new Button
                    {
                        Content = label,
                        Padding = new Thickness(0),
                        Width = i is 11 or 12 ? 74 : 108,
                        Height = 36,
                        BorderThickness = new Thickness(0),
                        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent)
                    };
                    Position(button, x, (i < 12 ? i % 2 == 1 : i % 2 == 0) ? 22 : 78);
                    var title = $"Go to {visit.Label.Trim()} · {visit.Miles:N0} miles";
                    AutomationProperties.SetName(button, title);
                    AutomationProperties.SetAutomationId(button, "Oregon.Maps.Visit." + visit.StopId);
                    ToolTipService.SetToolTip(button, title);
                    button.Click += (_, _) => { Stop(); _distance.Value = visit.Miles; };
                    var dot = new Ellipse { Width = 11, Height = 11, StrokeThickness = 2, Stroke = _ahead };
                    Position(dot, x, MainLane);
                    _stations.Add((visit.Miles, dot));
                    actions.Add(button);
                    actions.Add(dot);
                }
            }
            for (var i = 1; i < nodes.Count; i++)
            {
                var a = nodes[i - 1];
                var b = nodes[i];
                Segment(a, b, _ahead);
                _legs.Add((a, b, Segment(a, a, _past)));
            }
            foreach (var control in actions)
            {
                _track.Children.Add(control);
            }
            _track.Children.Add(_traveller);
        }

        private Line Segment(Waypoint a, Waypoint b, Brush brush, bool dashed = false)
        {
            var line = new Line
            {
                X1 = a.X,
                Y1 = a.Y,
                X2 = b.X,
                Y2 = b.Y,
                Stroke = brush,
                StrokeThickness = dashed ? 2 : 3,
                IsHitTestVisible = false
            };
            if (dashed)
            {
                line.StrokeDashArray = new DoubleCollection { 2, 2 };
            }
            _track.Children.Add(line);
            return line;
        }

        private static void Position(FrameworkElement e, double x, double y)
        {
            Canvas.SetLeft(e, x - e.Width / 2);
            Canvas.SetTop(e, y - e.Height / 2);
        }

        private Button Fork(double x, string label, string title, int id, bool via, bool selected,
            OregonTrailRoute route, OregonTrailRoute alternate)
        {
            var button = new Button
            {
                Content = new TextBlock
                {
                    Text = via ? $"{label}\n+{Math.Abs(alternate.End - route.End)} miles" : label,
                    TextAlignment = TextAlignment.Center,
                    FontSize = 13
                },
                Width = via ? 108 : 65,
                Height = via ? 42 : 32,
                Padding = new Thickness(0)
            };
            if (selected)
            {
                button.BorderBrush = _ahead;
                button.BorderThickness = new Thickness(1, 1, 1, 3);
                button.Background = new SolidColorBrush(Color.FromArgb(255, 33, 62, 75));
                button.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);
            }
            Position(button, x, via ? FortLane : MainLane);
            AutomationProperties.SetAutomationId(button, $"Oregon.Maps.Fork.{id}.{(via ? "Via" : "Direct")}");
            AutomationProperties.SetName(button, title);
            AutomationProperties.SetItemStatus(button, selected ? "Selected" : "Available");
            ToolTipService.SetToolTip(button, title);
            if (!selected)
            {
                button.PointerEntered += (_, _) => HighlightFork(id);
                button.PointerExited += (_, _) => HighlightFork(null);
                button.GotFocus += (_, _) => HighlightFork(id);
                button.LostFocus += (_, _) => HighlightFork(null);
            }
            button.Click += (_, _) =>
            {
                if (selected || _route != route)
                {
                    return;
                }
                var focus = button.FocusState;
                SwitchFork(alternate);
                if (focus == FocusState.Keyboard)
                {
                    _track.Children.OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == title)?.Focus(focus);
                }
            };
            return button;
        }

        private void MoveTraveller(int miles)
        {
            if (_legs.Count == 0 || miles == _lastMile)
            {
                return;
            }
            _lastMile = miles;
            double x = 0, y = 0;
            foreach (var (a, b, ink) in _legs)
            {
                double t = Math.Clamp((double)(miles - a.Miles) / (b.Miles - a.Miles), 0, 1);
                ink.X2 = a.X + (b.X - a.X) * t;
                ink.Y2 = a.Y + (b.Y - a.Y) * t;
                if (miles >= a.Miles) { x = ink.X2; y = ink.Y2; }
            }
            foreach (var (mile, dot) in _stations)
            {
                dot.Fill = mile < miles ? _past : _ahead;
            }
            foreach (var fork in _forkPositions)
            {
                double dx = Math.Abs(x - fork);
                if (y == MainLane && dx < 38)
                {
                    y = 26;
                }
                else if (dx < 59 && y > 72)
                {
                    y = 72;
                }
            }
            Position(_traveller, x, y);
            if (x < _itinerary.HorizontalOffset + 85 || x > _itinerary.HorizontalOffset + _itinerary.ViewportWidth - 85)
            {
                _itinerary.ChangeView(Math.Max(0, x - _itinerary.ViewportWidth / 2), null, null, true);
            }
        }
    }
}
