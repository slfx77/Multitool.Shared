// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Maps;
using Windows.Foundation;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private int? _pendingTrailPage;
    private Action<int>? _openTrailPage;

    private sealed partial class OregonMapPane
    {
        private sealed record ForkPath(int Stop, OregonTrailRoute Target, int[][] Points);
        private readonly Canvas _alternatives = new() { IsHitTestVisible = false };
        private readonly GuideBook? _trailBook;
        private List<ForkPath> _forks = [];
        private int? _litFork;
        private (uint Id, Point At, ForkPath Path)? _press;

        // A pair of routes differs at just one optional fort. Keep one common
        // point at either end to join the original map line at the fork.
        private static IEnumerable<ForkPath> ForkPaths(OregonTrailEdition edition, OregonTrailRoute route)
        {
            foreach (var stop in edition.Stops)
            {
                var target = route.Alternate(edition.Routes, stop.Id);
                if (target is null) continue;
                int common = Math.Min(route.Points.Length, target.Points.Length);
                int left = 0, right = 0;
                while (left < common && route.Points[left].SequenceEqual(target.Points[left])) left++;
                while (right < common - left && route.Points[^(right + 1)].SequenceEqual(target.Points[^(right + 1)])) right++;
                if (left > 0 && right > 0)
                    yield return new(stop.Id, target, target.Points[(left - 1)..(target.Points.Length - right + 1)]);
            }
        }

        private void SwitchFork(OregonTrailRoute target)
        {
            if (_route is not { } current || current == target) return;
            int mapped = current.TransferMiles(target, (int)_distance.Value);
            _host.Map.SetLayerVisibility(target.Id, true);
            _distance.Value = mapped;
        }

        private void ResetForks()
        {
            _litFork = null;
            _press = null;
            _forks = _edition is { } ed && _route is { } route ? ForkPaths(ed, route).ToList() : [];
            DrawForks();
        }

        private void HighlightFork(int? id)
        {
            if (_litFork == id) return;
            _litFork = id;
            DrawForks();
        }

        private void DrawForks()
        {
            _alternatives.Children.Clear();
            if (_host.Map.ViewState is not { } view || !_otherRoutes) return;
            foreach (var fork in _forks)
            {
                var outline = new PointCollection();
                var points = new PointCollection();
                foreach (var p in fork.Points)
                {
                    var xy = view.ToScreen(new MapPoint(p[0], p[1]));
                    var point = new Point(xy.X, xy.Y);
                    outline.Add(point);
                    points.Add(point);
                }
                var active = _litFork == fork.Stop;
                _alternatives.Children.Add(new Polyline
                {
                    Points = outline,
                    Stroke = new SolidColorBrush(Color.FromArgb(210, 26, 33, 40)),
                    StrokeThickness = 5,
                    StrokeLineJoin = PenLineJoin.Round
                });
                _alternatives.Children.Add(new Polyline
                {
                    Points = points,
                    Stroke = new SolidColorBrush(active ? Microsoft.UI.Colors.Gold : Color.FromArgb(255, 119, 222, 255)),
                    StrokeThickness = active ? 3 : 2,
                    StrokeDashArray = new DoubleCollection { 2.5, 1.5 },
                    StrokeLineJoin = PenLineJoin.Round
                });
            }
        }

        private bool _otherRoutes = true;
        private ForkPath? HitFork(Point point)
        {
            if (!_otherRoutes || _route is null || _host.Map.ViewState is not { } view ||
                point.X < 0 || point.X >= view.ViewportWidth || point.Y < 0 || point.Y >= view.ViewportHeight) return null;
            if (_source?.Settings.Markers == true)
            {
                foreach (var visit in _route.Visits)
                {
                    var p = view.ToScreen(new MapPoint(visit.X, visit.Y));
                    if (Math.Pow(point.X - p.X, 2) + Math.Pow(point.Y - p.Y, 2) <= 144) return null;
                }
            }
            foreach (var fork in _forks)
            {
                for (int i = 1; i < fork.Points.Length; i++)
                {
                    var a = view.ToScreen(new MapPoint(fork.Points[i - 1][0], fork.Points[i - 1][1]));
                    var b = view.ToScreen(new MapPoint(fork.Points[i][0], fork.Points[i][1]));
                    double dx = b.X - a.X, dy = b.Y - a.Y, x = point.X - a.X, y = point.Y - a.Y;
                    double t = Math.Clamp((x * dx + y * dy) / Math.Max(.000001, dx * dx + dy * dy), 0, 1);
                    if (Math.Pow(x - t * dx, 2) + Math.Pow(y - t * dy, 2) <= 49) return fork;
                }
            }
            return null;
        }

        private void ObserveForks()
        {
            // Observe routed events without stealing the map's drag capture or marker selection.
            _host.Map.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
            {
                var p = e.GetCurrentPoint(_cover);
                _press = p.Properties.IsLeftButtonPressed && HitFork(p.Position) is { } path
                    ? (p.PointerId, p.Position, path) : null;
            }), true);
            _host.Map.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, e) =>
            {
                var p = e.GetCurrentPoint(_cover);
                if (_press is { } start && (start.Id != p.PointerId || Math.Abs(start.At.X - p.Position.X) > 3 ||
                    Math.Abs(start.At.Y - p.Position.Y) > 3)) _press = null;
                HighlightFork(p.IsInContact ? null : HitFork(p.Position)?.Stop);
            }), true);
            _host.Map.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) =>
            {
                var p = e.GetCurrentPoint(_cover);
                var pressed = _press;
                _press = null;
                if (pressed is { } start && start.Id == p.PointerId && HitFork(p.Position) == start.Path &&
                    Math.Abs(start.At.X - p.Position.X) <= 3 && Math.Abs(start.At.Y - p.Position.Y) <= 3)
                    SwitchFork(start.Path.Target);
            }), true);
            _host.Map.PointerExited += (_, _) => HighlightFork(null);
            _host.Map.PointerCanceled += (_, _) => _press = null;
        }

        private Button? GuideFor(OregonTrailVisit visit)
        {
            if (_trailBook is null || _edition?.Id != "win95") return null;
            string title = visit.StopId switch
            {
                1 => "Kansas River", 2 => "Big Blue River", 9 => "Green River", 12 => "Snake River",
                14 => "Grande Ronde", 16 => "Dalles, The", 17 => "Willamette Valley",
                _ => visit.Label.Trim()
            };
            int index = Array.FindIndex(_trailBook.Pages, p => p.Title == title);
            if (index < 0) return null;
            var button = new Button { Content = "Open guidebook" };
            AutomationProperties.SetAutomationId(button, "Oregon.Maps.Guide");
            ToolTipService.SetToolTip(button, $"Open {title} in the OTWIN32 guidebook");
            button.Click += (_, _) =>
            {
                Stop();
                _gallery._pendingTrailPage = index;
                _gallery._shell.Navigation.SelectedItem = _gallery.DataItem;
            };
            return button;
        }
    }
}
