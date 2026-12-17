// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private OregonMapPane? _oregonMap;

    private sealed partial class OregonMapPane : IAsyncDisposable, IWorldViewerPanelProvider
    {
        private readonly ExploreGallery _gallery;
        private readonly string _root;
        private readonly OregonTrailCatalog _catalog;
        private readonly OregonTrailImages _art;
        private readonly WorldViewerHost _host = new() { ShowCatalogPane = false, IsInspectorPanelCollapsed = true };
        private readonly ComboBox _editionBox = new(), _routeBox = new();
        private readonly ComboBox _mode = Options("Oregon.Maps.Details", "Map preview", ["Map only", "Travel", "Landmark", "Crossing", "Hunting"]);
        private readonly ComboBox _time = Options("Oregon.Maps.Time", "Time of day", ["Day", "Night"]);
        private readonly ComboBox _weather = Options("Oregon.Maps.Weather", "Weather", ["Clear", "Partly cloudy", "Cloudy", "Rainy", "Very rainy", "Snowy", "Very snowy", "Thunderstorm", "Blizzard", "Hail", "Dust storm", "Fog"]);
        private readonly ComboBox _ford = Options("Oregon.Maps.CrossingMode", "Crossing method", ["Ford", "Caulk and float", "Ferry"]);
        private readonly ComboBox _landmark = new(), _crossing = new();
        private readonly StackPanel _detailBar = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
        private readonly StackPanel _pictures = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        private readonly Slider _distance = new() { IsThumbToolTipEnabled = false, StepFrequency = 1 };
        private readonly Button _previousStop = new() { Content = "Previous stop" };
        private readonly Button _nextStop = new() { Content = "Next stop" };
        private readonly Button _play = new() { Content = "Play" };
        private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(170) };
        private readonly TextBlock _miles = Label(""), _next = Label(""), _message = Label("");
        private readonly Grid _timeline = new() { ColumnSpacing = 6 };
        private readonly Ellipse _progress = new()
        {
            Width = 14,
            Height = 14,
            StrokeThickness = 3,
            Stroke = new SolidColorBrush(Microsoft.UI.Colors.Black),
            Fill = new SolidColorBrush(Microsoft.UI.Colors.White)
        };
        private readonly Canvas _cover = new() { IsHitTestVisible = false };
        private readonly ScrollViewer _pictureStrip;
        private readonly StackPanel _details = new() { Spacing = 6, Padding = new Thickness(8, 4, 8, 6) };
        private OregonTrailScope? _scope;
        private OregonTrailEdition? _edition;
        private OregonTrailRoute? _route;
        private OregonTrailReviewSource? _source;
        private CancellationTokenSource? _picturesOwner;
        private Task _sourceChange = Task.CompletedTask, _pictureChange = Task.CompletedTask;
        private bool _updating, _disposed;
        private int _generation;
        public Grid View { get; } = new();
        public string SourcePath => _scope?.Path ?? "";
        public string Edition => _edition?.Label ?? "";

        public OregonMapPane(ExploreGallery gallery, string root)
        {
            _gallery = gallery;
            _trailBook = gallery.PrivateModel<GuideBook>("oregon-guidebook/index");
            _root = System.IO.Path.GetFullPath(root);
            _catalog = OregonTrailReviewSource.Read<OregonTrailCatalog>(System.IO.Path.Combine(root, "demo/models/oregon-trail/catalog.json"));
            _art = OregonTrailReviewSource.Read<OregonTrailImages>(System.IO.Path.Combine(root, "demo/models/oregon-trail-art/index.json"));
            foreach (var (box, label, id, property) in new[]{
                (_editionBox, "Edition", "Edition", "Label"),
                (_routeBox, "Trail route", "Route", ""), (_landmark, "Landmark", "Stop.Landmark", "Name"),
                (_crossing, "Crossing", "Stop.Crossing", "Name") })
            {
                AutomationProperties.SetName(box, label);
                AutomationProperties.SetAutomationId(box, "Oregon.Maps." + id);
                if (property.Length > 0) box.DisplayMemberPath = property;
                box.MinWidth = 0;
                box.MaxWidth = 280;
            }
            var top = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = {
                _editionBox, _routeBox }
            };
            var bar = new ScrollViewer
            {
                Content = top,
                Padding = new Thickness(8, 4, 8, 4),
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            foreach (var height in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
                View.RowDefinitions.Add(new RowDefinition { Height = height });
            View.Children.Add(bar);
            Grid.SetRow(_host, 1); View.Children.Add(_host);
            Grid.SetRow(_message, 1); _message.Margin = new Thickness(12); View.Children.Add(_message);
            AutomationProperties.SetAutomationId(_message, "Oregon.Maps.Message");
            AutomationProperties.SetAutomationId(_distance, "Oregon.Maps.Distance");
            AutomationProperties.SetName(_distance, "Trail distance");
            AutomationProperties.SetAutomationId(_next, "Oregon.Maps.Next");
            _next.VerticalAlignment = _miles.VerticalAlignment = VerticalAlignment.Center;
            _previousStop.Click += (_, _) => Jump(false);
            _nextStop.Click += (_, _) => Jump(true);
            foreach (var item in new FrameworkElement[] { _play, _previousStop, _distance, _nextStop, _miles })
            {
                Grid.SetColumn(item, _timeline.ColumnDefinitions.Count);
                _timeline.ColumnDefinitions.Add(new ColumnDefinition { Width = item == _distance ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
                _timeline.Children.Add(item);
            }
            InitializeItinerary();
            _details.Children.Add(_timeline);
            foreach (var item in new FrameworkElement[] { _mode, _time, _landmark, _crossing, _ford, _weather, _next }) _detailBar.Children.Add(item);
            _pictureStrip = HorizontalStrip(_pictures);
            _details.Children.Add(HorizontalStrip(_detailBar)); _details.Children.Add(_pictureStrip);
            Grid.SetRow(_details, 2); View.Children.Add(_details);
            _cover.Children.Add(_alternatives);
            ObserveForks();
            _cover.Children.Add(_trailInk);
            _cover.Children.Add(_progress); _host.Map.SetViewportCover(_cover);
            _host.SetPanelProvider(this);
            _editionBox.SelectionChanged += (_, _) => { if (!_updating && _editionBox.SelectedItem is OregonTrailEdition ed) _sourceChange = SelectEditionAsync(ed); };
            _routeBox.SelectionChanged += (_, _) =>
            {
                if (_updating || _edition is null || _routeBox.SelectedIndex < 0) return;
                int i = _routeBox.SelectedIndex;
                _host.Map.SetLayerVisibility(i < _edition.Routes.Length ? _edition.Routes[i].Id : "route-none", true);
            };
            _host.EntryChanged += (_, args) => Enter(_scope?.Editions.FirstOrDefault(ed => ed.Id == args.Entry?.Id));
            _host.Map.DocumentChanged += (_, _) => { _distance.Value = 0; MapChanged(); };
            _host.Map.VisibilityChanged += (_, _) => MapChanged();
            _host.Map.ViewChanged += (_, _) => { DrawForks(); PlaceProgress(); };
            _host.SelectionChanged += (_, e) =>
            {
                var visit = _route?.Visits.FirstOrDefault(v => v.MarkerId == e.ElementId);
                if (_edition?.Stops.FirstOrDefault(s => s.Id == visit?.StopId) is not { } stop) return;
                _updating = true;
                _mode.SelectedIndex = stop.IsCrossing ? 3 : 2;
                (stop.IsCrossing ? _crossing : _landmark).SelectedItem = stop;
                _updating = false;
                DetailChanged();
            };
            foreach (var box in new[] { _mode, _time, _weather, _landmark, _crossing, _ford }) box.SelectionChanged += (_, _) => { if (!_updating) DetailChanged(); };
            _distance.ValueChanged += (_, _) => { PlaceProgress(); if (!_updating && _mode.SelectedIndex == 1) DetailChanged(); };
            _clock.Tick += (_, _) =>
            {
                _distance.Value = Math.Min(_distance.Maximum, _distance.Value + (_edition?.MilesPerPoint ?? 10));
                if (_distance.Value >= _distance.Maximum)
                {
                    Stop();
                }
            };
            _play.Click += (_, _) => { if (_clock.IsEnabled) Stop(); else { if (_distance.Value >= _distance.Maximum) _distance.Value = 0; _clock.Start(); _play.Content = "Pause"; } };
            _sourceChange = OpenAsync(_catalog.Sources.First(s => s.Id == "oregon-folder"));
        }

        private static ScrollViewer HorizontalStrip(UIElement child) => new()
        {
            Content = child,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled
        };

        public void PickSource(FrameworkElement anchor, bool folder)
        {
            var menu = new MenuFlyout();
            foreach (var scope in _catalog.Sources.Where(item => System.IO.Path.HasExtension(item.Path) != folder))
            {
                var choice = new MenuFlyoutItem { Text = scope.Path };
                choice.Click += (_, _) => _sourceChange = OpenAsync(scope);
                menu.Items.Add(choice);
            }
            menu.ShowAt(anchor);
        }

        public void SetActive(bool active) { _host.SetPresentationActive(active); if (!active) Stop(); }
        private void Stop() { _clock.Stop(); _play.Content = "Play"; }

        private async Task OpenAsync(OregonTrailScope scope)
        {
            var revision = ++_generation;
            _scope = scope; Stop(); Enter(null);
            _source = new OregonTrailReviewSource(_root, scope, _art);
            _updating = true; _editionBox.ItemsSource = scope.Editions; _updating = false;
            _editionBox.Visibility = scope.Editions.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
            _host.Visibility = scope.Editions.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            ShowMessage(scope.Editions.Length > 0 ? "" : scope.Error ?? "This source contains no trail map.");
            try
            {
                if (scope.Editions.Length > 0) await _host.SetSourceAsync(_source);
                else await _host.ClearSourceAsync();
            }
            catch (OperationCanceledException) when (revision != _generation || _disposed) { }
            catch (Exception error) { if (revision == _generation && !_disposed) ShowMessage(error.Message); }
        }

        private async Task SelectEditionAsync(OregonTrailEdition edition)
        {
            var revision = _generation;
            try { await _host.SelectEntryAsync(edition.Id); }
            catch (OperationCanceledException) when (revision != _generation || _disposed) { }
            catch (Exception error) { if (revision == _generation && !_disposed) ShowMessage(error.Message); }
        }

        private void ShowMessage(string message)
        {
            _message.Text = message; _message.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Enter(OregonTrailEdition? ed)
        {
            Stop(); _edition = ed; _route = null;
            _updating = true;
            _editionBox.SelectedItem = ed;
            _routeBox.ItemsSource = ed?.Routes.Select(r => r.Name).Concat(ed.HasHideRoute ? ["Hide route"] : []).ToArray();
            _routeBox.Visibility = ed?.Routes.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _details.Visibility = ed is null ? Visibility.Collapsed : Visibility.Visible;
            _mode.SelectedIndex = 0; _distance.Value = 0;
            _distance.SmallChange = ed?.MilesPerPoint ?? 10;
            _updating = false;
            if (_gallery._pathBeforeMap is not null && _gallery._mapSource == "ot") _gallery.ShowMapSource(true);
            MapChanged();
        }

        private void MapChanged()
        {
            if (_disposed) return;
            var route = _edition?.Routes.FirstOrDefault(r => _host.Map.VisibleLayers.Contains(r.Id));
            if (route != _route) Stop();
            _route = route;
            ResetForks();
            _updating = true;
            if (_edition is { } ed)
            {
                _routeBox.SelectedIndex = route is not null ? Array.IndexOf(ed.Routes, route) : ed.HasHideRoute ? ed.Routes.Length : -1;
                var stops = route is null ? ed.Stops : route.Visits.Select(v => ed.Stops.First(s => s.Id == v.StopId)).ToArray();
                Fill(_landmark, stops.Where(s => !s.IsCrossing).ToArray());
                Fill(_crossing, stops.Where(s => s.IsCrossing).ToArray());
            }
            _timeline.Visibility = route is null ? Visibility.Collapsed : Visibility.Visible;
            if (route is not null)
            {
                _distance.Maximum = route.End;
            }
            _previousStop.Visibility = _nextStop.Visibility = route?.Visits.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateItinerary();
            _updating = false;
            PlaceProgress(); DetailChanged();
            static void Fill(ComboBox box, OregonTrailStop[] items)
            {
                var id = (box.SelectedItem as OregonTrailStop)?.Id;
                box.ItemsSource = items;
                box.SelectedItem = items.FirstOrDefault(s => s.Id == id) ?? items.FirstOrDefault();
            }
        }

        private void PlaceProgress()
        {
            _progress.Visibility = _trailInk.Visibility = Visibility.Collapsed;
            if (_edition is not { } ed || _route is not { } r)
            {
                return;
            }
            var miles = (int)_distance.Value;
            _miles.Text = $"{miles:N0} miles";
            _previousStop.IsEnabled = miles > 0;
            _nextStop.IsEnabled = miles < r.End;
            MoveTraveller(miles);
            if (_host.Map.ViewState is not { } view || r.Points.Length == 0)
            {
                return;
            }
            var last = Math.Min(miles / ed.MilesPerPoint, r.Points.Length - 1);
            var path = new PointCollection();
            for (var i = 0; i <= last; ++i)
            {
                var at = view.ToScreen(new MapPoint(r.Points[i][0], r.Points[i][1]));
                path.Add(new Windows.Foundation.Point(at.X, at.Y));
            }
            _trailInk.Points = path;
            _trailInk.Visibility = Visibility.Visible;
            var p = r.Points[last];
            var xy = view.ToScreen(new MapPoint(p[0], p[1]));
            Canvas.SetLeft(_progress, xy.X - 7); Canvas.SetTop(_progress, xy.Y - 7);
            _progress.Visibility = Visibility.Visible;
        }

        private void Jump(bool forward)
        {
            if (_route is not { } r) return;
            var visit = forward ? r.Visits.FirstOrDefault(v => v.Miles > _distance.Value) : r.Visits.LastOrDefault(v => v.Miles < _distance.Value);
            Stop();
            _distance.Value = Math.Clamp(visit?.Miles ?? (forward ? r.End : 0), 0, r.End);
        }

        private void DetailChanged()
        {
            _picturesOwner?.Cancel();
            if (_disposed) return;
            var mode = _mode.SelectedIndex;
            _time.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
            _landmark.Visibility = mode == 2 ? Visibility.Visible : Visibility.Collapsed;
            _crossing.Visibility = _ford.Visibility = mode == 3 ? Visibility.Visible : Visibility.Collapsed;
            _weather.Visibility = mode is 1 or 2 or 3 ? Visibility.Visible : Visibility.Collapsed;
            var miles = (int)_distance.Value;
            var visit = _route?.Visits.FirstOrDefault(v => v.Miles > miles);
            var here = _route?.Visits.FirstOrDefault(v => v.Miles == miles);
            var upcoming = visit is null ? null : $"Next {visit.Label.Trim()} · {visit.Miles - miles} {(visit.Miles - miles == 1 ? "mile" : "miles")}";
            _next.Text = mode == 1 ? string.Join("   /   ", new[] { here?.Label.Trim(), upcoming }.OfType<string>()) : "";
            _pictureStrip.Visibility = mode <= 0 ? Visibility.Collapsed : Visibility.Visible;
            _pictures.Children.Clear();
            if (mode <= 0 || _source is null || _edition is null) return;
            var stop = mode == 1 ? _edition.Stops.FirstOrDefault(s => s.Id == visit?.StopId)
                : (mode == 3 ? _crossing : _landmark).SelectedItem as OregonTrailStop;
            var owner = _picturesOwner = new CancellationTokenSource();
            _pictureChange = LoadArtAsync(_source, _edition, mode, miles, stop, _time.SelectedIndex == 1, Math.Max(0, _weather.SelectedIndex), Math.Max(0, _ford.SelectedIndex), owner);
        }

        private async Task LoadArtAsync(OregonTrailReviewSource source, OregonTrailEdition ed, int mode, int miles, OregonTrailStop? stop, bool night, int weather, int ford, CancellationTokenSource owner)
        {
            try
            {
                var images = await Task.Run(() =>
                {
                    var pictures = new List<DecodedImage>();
                    void Add(int id, string slug) { if (source.Image(ed, id, slug, owner.Token) is { } img) pictures.Add(img); }
                    if (mode == 1 && source.Image(ed, 0x3B2E, "travel_", owner.Token) is { } land &&
                        source.Image(ed, 0x3B2F, "travel_", owner.Token) is { } ground && source.Image(ed, 0x3AFE + miles / 10 % 5, "travel_frame_", owner.Token) is { } wagon)
                    {
                        pictures.Add(OregonTrailReviewSource.Travel(land, ground, wagon, miles, night, weather >= 2));
                        Add(0x3CF1 + weather, "weather_");
                    }
                    if (mode is 1 or 2 or 3 && stop is not null)
                        Add(stop.Illustrations[(weather is 5 or 6 or 8 ? 4 : 0) + (weather == 0 ? 0 : 1)], "location_");
                    if (mode == 3) Add(ford switch { 1 => 0x4E2A, 2 => 0x4E2C, _ => 0x4E2F }, "river_");
                    if (mode == 4) foreach (var (id, slug) in HuntArt) Add(id, slug);
                    return pictures;
                }, owner.Token);
                owner.Token.ThrowIfCancellationRequested();
                foreach (var image in images) _pictures.Children.Add(new Image
                {
                    Source = BitmapHelper.CreateFromRgba(image.Width, image.Height, image.Pixels.Span),
                    MaxWidth = 300,
                    MaxHeight = 112,
                    Stretch = Stretch.Uniform
                });
                if (images.Count == 0) _pictures.Children.Add(Label("This source has no artwork for this preview."));
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception error) { if (!owner.IsCancellationRequested) _pictures.Children.Add(Label(error.Message)); }
            finally { if (ReferenceEquals(owner, _picturesOwner)) _picturesOwner = null; owner.Dispose(); }
        }
        private static readonly (int Id, string Slug)[] HuntArt = [(0x4B00, "hunt_bg_"), (0x07D3, "hunt_target_"), (0x07D5, "hunt_target_"), (0x07D0, "hunt_target_"), (0x07D4, "hunt_target_")];

        public async ValueTask DisposeAsync()
        {
            _disposed = true; _generation++; Stop(); _picturesOwner?.Cancel();
            await _host.DisposeAsync(); await Task.WhenAll(_sourceChange, _pictureChange);
        }
    }
}
