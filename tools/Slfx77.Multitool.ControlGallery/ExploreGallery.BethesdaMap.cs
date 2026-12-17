// SPDX-License-Identifier: 0BSD
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private static ToggleButton MapOverlayButton(string name, string hex, string id, bool enabled, out TextBlock label)
    {
        var caption = new Grid();
        caption.ColumnDefinitions.Add(new ColumnDefinition());
        caption.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        label = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
        caption.Children.Add(label);
        var check = new FontIcon { Glyph = "\uE73E", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(check, 1);
        caption.Children.Add(check);
        var button = new ToggleButton
        {
            Content = caption,
            IsChecked = enabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            MinHeight = 32
        };
        AutomationProperties.SetAutomationId(button, id);
        AutomationProperties.SetName(button, name);
        var color = Convert.ToUInt32(hex[1..], 16);
        var rgb = Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color);
        var tint = new SolidColorBrush(Color.FromArgb(60, rgb.R, rgb.G, rgb.B));
        button.Resources["ToggleButtonBackgroundChecked"] = tint;
        button.Resources["ToggleButtonBackgroundCheckedPointerOver"] = new SolidColorBrush(Color.FromArgb(82, rgb.R, rgb.G, rgb.B));
        button.Resources["ToggleButtonBackgroundCheckedPressed"] = tint;
        var border = new SolidColorBrush(rgb);
        var text = Application.Current.Resources["TextFillColorPrimaryBrush"];
        foreach (string state in new[] { "Checked", "CheckedPointerOver", "CheckedPressed" })
        {
            button.Resources["ToggleButtonBorderBrush" + state] = border;
            button.Resources["ToggleButtonForeground" + state] = text;
        }
        void UpdateCheck() => check.Visibility = button.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        button.Checked += (_, _) => UpdateCheck();
        button.Unchecked += (_, _) => UpdateCheck();
        UpdateCheck();
        return button;
    }

    // Bethesda owns its renderer. This sample exercises the shared rail, map surface and filter presentation.
    private sealed partial class BethesdaMapSample : IAsyncDisposable
    {
        private readonly PanelRail _rail = new() { CornerRadius = new CornerRadius(0) };
        private readonly string[] _titles = ["Settings", "Filters", "Performance", "Inspection", "Export"];
        private readonly PanelRailPage[] _pages;
        private readonly Dictionary<string, string> _colors = Read<Dictionary<string, string>>("WorldCategoryColors");
        private readonly Dictionary<string, Image> _references = [];
        private readonly HashSet<string> _hidden = [];
        private readonly Grid _map = new();
        private readonly Grid _inspector = new();
        private readonly ScrollViewer _scroll = new();
        private readonly TextBlock _title = Label("Settings", "BodyStrongTextBlockStyle");
        private readonly GridSplitter _split = new() { Style = StyleFor("ExploreInspectorSplitterStyle") };
        private GridLength _wide = new(.55, GridUnitType.Star);
        private Grid? _markers;
        private bool _showReferences = true;

        public Grid View { get; } = new();
        public bool HasMap { get; private set; }

        public BethesdaMapSample(LocalizationController localization)
        {
            string[] icons = ["\uE790", "\uE71C", "\uE945", "\uE8B0", "\uEDE1"];
            _pages = _titles.Select((name, i) => new PanelRailPage
            {
                CaptionKey = "Gallery.World." + name, Glyph = icons[i], AutomationId = "Map.Rail." + name
            }).ToArray();
            _rail.Initialize(localization);
            _rail.SetPages(_pages);
            View.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            View.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1) });
            View.ColumnDefinitions.Add(new ColumnDefinition { Width = _wide, MinWidth = 170 });
            View.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PanelRail.DefaultWidth) });
            View.Children.Add(_map);
            AddColumn(_split, 1); AddColumn(_inspector, 2); AddColumn(_rail, 3);
            AutomationProperties.SetName(_split, "Resize world panel");
            _inspector.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _inspector.RowDefinitions.Add(new RowDefinition());
            var head = new Grid { Padding = new Thickness(10, 3, 4, 3) };
            var fold = Command("›", () => _rail.SetCollapsed(true));
            AutomationProperties.SetName(fold, "Collapse world panel");
            fold.HorizontalAlignment = HorizontalAlignment.Right;
            _title.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(_title); head.Children.Add(fold);
            _inspector.Children.Add(head);
            Grid.SetRow(_scroll, 1);
            _scroll.Padding = new Thickness(10);
            _inspector.Children.Add(_scroll);
            _rail.Changed += OnRailChanged;
        }

        private void AddColumn(FrameworkElement child, int index)
        {
            Grid.SetColumn(child, index);
            View.Children.Add(child);
        }

        public void AddReferenceLayers(Grid stage, string directory)
        {
            int index = 0;
            foreach (string name in _colors.Keys)
            {
                string file = System.IO.Path.Combine(directory, "demo", "models", "bethesda-world", $"category-{index++}.png");
                if (!File.Exists(file) || name == "Map Marker") continue;
                var image = new Image { Source = new BitmapImage(new Uri(file)), Stretch = Stretch.Fill, IsHitTestVisible = false };
                _references.Add(name, image);
                stage.Children.Add(image);
            }
        }

        public void Attach(Grid zoom, Grid map, FrameworkElement list, ListView entries, Grid markers,
            StackPanel settings, StackPanel details, StackPanel export, FrameworkElement? terrain, Func<Task<string?>> pickPlan)
        {
            HasMap = true;
            _markers = markers;
            _map.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _map.RowDefinitions.Add(new RowDefinition());
            var bar = new Grid { Padding = new Thickness(6), ColumnSpacing = 6 };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            var locations = new Button { Content = "Locations" };
            AutomationProperties.SetAutomationId(locations, "Map.Locations");
            bar.Children.Add(locations);
            Grid.SetColumn(zoom, 1); bar.Children.Add(zoom);
            _map.Children.Add(bar);
            Grid.SetRow(map, 1); _map.Children.Add(map);
            Grid.SetRow(list, 1); _map.Children.Add(list); list.Visibility = Visibility.Collapsed;
            void CloseList()
            {
                list.Visibility = Visibility.Collapsed;
                map.Visibility = Visibility.Visible;
            }
            locations.Click += (_, _) =>
            {
                if (list.Visibility == Visibility.Visible) CloseList();
                else { list.Visibility = Visibility.Visible; map.Visibility = Visibility.Collapsed; }
                locations.Content = list.Visibility == Visibility.Visible ? "Close" : "Locations";
            };
            entries.IsItemClickEnabled = true;
            entries.ItemClick += (_, _) => { CloseList(); locations.Content = "Locations"; Inspect(); };
            var filters = new StackPanel { Spacing = 4 };
            foreach (var (name, hex) in _colors)
            {
                var button = MapOverlayButton(name, hex, "Map.Filter." + name.Replace(" ", ""), true, out _);
                void Apply()
                {
                    if (button.IsChecked == true) _hidden.Remove(name); else _hidden.Add(name);
                    ApplyVisibility();
                }
                button.Checked += (_, _) => Apply(); button.Unchecked += (_, _) => Apply();
                filters.Children.Add(button);
            }
            var refs = new CheckBox { Content = "Show sampled placed references", IsChecked = _showReferences };
            refs.Click += (_, _) => { _showReferences = refs.IsChecked == true; ApplyVisibility(); };
            _pages[0].Content = settings; _pages[1].Content = filters;
            _pages[2].Content = Performance(map, terrain, refs, pickPlan);
            _pages[3].Content = details; _pages[4].Content = export;
            OnRailChanged(null, EventArgs.Empty);
        }

        private void ApplyVisibility()
        {
            if (_markers is not null) _markers.Visibility = _hidden.Contains("Map Marker") ? Visibility.Collapsed : Visibility.Visible;
            foreach (var (category, image) in _references)
                image.Visibility = _showReferences && !_hidden.Contains(category) ? Visibility.Visible : Visibility.Collapsed;
        }

        public void Inspect() => _rail.Reveal(_pages[3]);

        private void OnRailChanged(object? sender, EventArgs args)
        {
            _guideVisible = !_rail.IsCollapsed && _rail.OpenPage == _pages[2];
            _refreshGuide?.Invoke();
            var col = View.ColumnDefinitions[2];
            if (_rail.IsCollapsed)
            {
                if (col.Width.Value > 0) _wide = col.Width;
                col.MinWidth = 0; col.Width = new GridLength(0);
                View.ColumnDefinitions[1].Width = new GridLength(0);
                _inspector.Visibility = _split.Visibility = Visibility.Collapsed;
                return;
            }
            if (col.Width.Value == 0) { col.MinWidth = 170; col.Width = _wide; }
            View.ColumnDefinitions[1].Width = new GridLength(1);
            _inspector.Visibility = _split.Visibility = Visibility.Visible;
            var page = _rail.OpenPage ?? _pages[0];
            _title.Text = _titles[Array.IndexOf(_pages, page)];
            _scroll.Content = page.Content;
            _scroll.ChangeView(null, 0, null, true);
        }

        public async ValueTask DisposeAsync()
        {
            _rail.Changed -= OnRailChanged;
            if (_atlas is not null) await _atlas.DisposeAsync();
            _rail.Dispose();
        }
    }
}
