// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private WorldzonePane? _worldzone;

    private sealed class WorldzoneRow : ThumbnailItem<string>
    {
        public override string AutomationKey => "z_sm";
        public override string Caption => "z_sm.pak.ps2";
        public override string Badge => "PS2";
    }

    // In LevelsTab the preview follows focus. Conversion follows the checks, even if filtered.
    // The two captures are original PNGs. Only the application can convert or render a new camera.
    private sealed partial class WorldzonePane : IAsyncDisposable
    {
        public const string Folder = "demo/models/neversoft-worldzone/";
        private const string PathInArchive = "worlds/worldzones/z_sm/z_sm.pak.ps2";
        private const string Prefix = "Maps.Worldzone.";
        private readonly ExploreGallery _gallery;
        private readonly WorldzoneRow _row = new() { DisplayName = "Santa Monica", Reference = Folder + "day.png" };
        private readonly ThumbnailLoader<string> _images;
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _scope = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _output = Label("", "ExploreMetadataStyle");
        private readonly ComboBox _lighting = Options(Prefix + "Lighting", "Preview lighting", ["Day", "Night"]);
        private readonly ComboBox _target = Options(Prefix + "Output", "Export lighting", ["Day", "Night"]);
        private readonly TextBox _scale = new() { Text = "1", Header = "Scale" };
        private readonly CheckBox _glb = new() { Content = "glTF (.glb)", IsChecked = true };
        private readonly CheckBox _blend = new() { Content = "Blender (.blend)" };
        private readonly LevelRenderOptions _options = new(Prefix.TrimEnd('.'));
        private readonly Button _save = new() { Content = "Save reference PNG" };
        private readonly Button _plan = new() { Content = "Save plan as JSON" };
        private readonly CancellationTokenSource _lifetime = new();
        private readonly StackPanel _zone;
        private readonly Task _initialized;
        private Task _writing = Task.CompletedTask;
        private bool _checked, _visible = true, _busy;
        public GalleryBrowserView View { get; } = new();

        public WorldzonePane(ExploreGallery gallery)
        {
            _gallery = gallery;
            _row.BindExportCheck(() => _checked, Mark);
            _images = new ThumbnailLoader<string>(View.DispatcherQueue, 192, 1);
            _images.BeginSession((path, size, token) =>
            {
                using var stream = File.OpenRead(Path.Combine(gallery._artwork!, path));
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(stream, 640 * 400, 640, token), size, token);
            });
            View.Gallery.ThumbnailRequested += (_, item) => { if (item == _row) { _images.Request(_row); } };
            View.Toolbar.SelectionCommandsVisible = true;
            View.Toolbar.SelectAllRequested += (_, _) => { if (_visible) { Mark(true); } };
            View.Toolbar.SelectNoneRequested += (_, _) => Mark(false);
            View.Toolbar.SearchChanged += (_, _) => Filter();
            View.BrowserFooter = _count;
            View.Workspace.PreviewHeader = Label("Santa Monica · 3D", "ExploreSectionHeadingStyle");
            View.Workspace.PreviewContent = Scroll(CreatePreview());

            var panels = new SelectorBar();
            var display = new SelectorBarItem { Text = "Display" };
            var export = new SelectorBarItem { Text = "Export" };
            AutomationProperties.SetAutomationId(export, Prefix + "Export");
            panels.Items.Add(display);
            panels.Items.Add(export);
            View.Workspace.InspectorHeader = panels;
            _lighting.Header = "Preview lighting";
            _target.Header = "Export lighting";
            AutomationProperties.SetAutomationId(_scale, Prefix + "Scale");
            AutomationProperties.SetAutomationId(_plan, Prefix + "Plan");
            AutomationProperties.SetAutomationId(_scope, Prefix + "Scope");
            AutomationProperties.SetAutomationId(_output, Prefix + "Result");
            AutomationProperties.SetAutomationId(_save, Prefix + "Png");
            var copy = Command("Copy capture command", CopyCommand);
            var displayPanel = Column(_lighting, Label("Source", "ExploreSectionHeadingStyle"),
                Label("DATAP.WAD"), Label(PathInArchive, "ExploreMetadataStyle"),
                Label("Visibility", "ExploreSectionHeadingStyle"),
                Label("The full installation uses career flags. The preview uses two saved views.", "ExploreMetadataStyle"),
                Label("Camera", "ExploreSectionHeadingStyle"),
                Label("Fly and Orbit are available in Neversoft Multitool.", "ExploreMetadataStyle"),
                copy, _save, _status);
            _zone = Column(_target, _scale);
            var outputPanel = Column(Label("Convert", "ExploreSectionHeadingStyle"), _zone, _glb, _blend,
                _options.Panel, _scope, _plan, Label("Use the desktop app to convert or render at a new angle.", "ExploreMetadataStyle"), _output);
            var scroll = Scroll(displayPanel);
            View.Workspace.InspectorContent = scroll;
            panels.SelectionChanged += (_, _) => scroll.Content = panels.SelectedItem == export ? outputPanel : displayPanel;
            panels.SelectedItem = display;
            _target.SelectionChanged += (_, _) => Sync();
            _scale.TextChanged += (_, _) => Sync();
            _glb.Click += (_, _) => Sync();
            _blend.Click += (_, _) => Sync();
            _options.Changed += () => Sync();
            _save.Click += (_, _) => _writing = SaveAsync(false);
            _plan.Click += (_, _) => _writing = SaveAsync(true);
            _initialized = View.InitializeAsync(gallery._localization, "Gallery.Levels", "SceneInspection.Details", "Maps.Worldzone");
            Filter();
        }

        private Grid CreatePreview()
        {
            var day = _gallery.Picture(Folder + "day.png", "Santa Monica by day");
            var night = _gallery.Picture(Folder + "night.png", "Santa Monica at night");
            var clip = new RectangleGeometry();
            var image = new Grid { Width = 640, Height = 400, Children = { day, night } };
            var compare = new CheckBox { Content = "Compare day and night" };
            var divider = new Slider { Header = "Day share", Minimum = 0, Maximum = 100, Value = 50, StepFrequency = 1 };
            var caption = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(compare, Prefix + "Compare");
            AutomationProperties.SetName(divider, "Day share");
            AutomationProperties.SetAutomationId(divider, Prefix + "Split");
            AutomationProperties.SetAutomationId(caption, Prefix + "Image");
            var footer = Column(caption, compare, divider);
            var grid = new Grid { RowSpacing = 6 };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(new Border
            {
                Style = StyleFor("ExploreStageStyle"),
                Child = new Viewbox { Child = image, Stretch = Stretch.Uniform }
            });
            Grid.SetRow(footer, 1);
            grid.Children.Add(footer);
            void Update()
            {
                bool both = compare.IsChecked == true;
                bool dark = _lighting.SelectedIndex == 1;
                divider.Visibility = both ? Visibility.Visible : Visibility.Collapsed;
                day.Visibility = both || !dark ? Visibility.Visible : Visibility.Collapsed;
                night.Visibility = both || dark ? Visibility.Visible : Visibility.Collapsed;
                night.Clip = both ? clip : null;
                var width = Math.Min(image.ActualWidth, image.ActualHeight * 1.6);
                clip.Rect = new Rect((image.ActualWidth - width) / 2 + width * divider.Value / 100,
                    0, image.ActualWidth, image.ActualHeight);
                caption.Text = (both ? $"Day {divider.Value:0}% · Night {100 - divider.Value:0}%" :
                    dark ? "Night" : "Day") + " · 640 × 400 · Saved render";
                _save.Content = dark ? "Save night PNG" : "Save day PNG";
                _status.Text = "";
            }
            image.SizeChanged += (_, _) => Update();
            compare.Click += (_, _) => Update();
            divider.ValueChanged += (_, _) => Update();
            _lighting.SelectionChanged += (_, _) => { compare.IsChecked = false; Update(); };
            Update();
            return grid;
        }

        private void CopyCommand()
        {
            var data = new DataPackage();
            var lighting = _lighting.SelectedIndex == 1 ? "night" : "day";
            data.SetText("NeversoftMultitool mesh-render \"DATAP.WAD\" --level z_sm --worldzone-time-of-day " +
                lighting + " --camera-eye=-6000,3300,24500 --camera-target=-11300,-200,17700 --camera-fov=36.61694 --camera-size=640x400 -o previews");
            try
            {
                Clipboard.SetContent(data);
                _status.Text = "Example command copied. Run from the folder containing DATAP.WAD.";
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        private void Filter()
        {
            _visible = ("Santa Monica DATAP.WAD PS2 " + PathInArchive).Contains(View.Toolbar.Query.Trim(), StringComparison.OrdinalIgnoreCase);
            View.Gallery.ItemsView.ItemsSource = _visible ? new[] { _row } : Array.Empty<WorldzoneRow>();
            if (_visible) { View.Gallery.ItemsView.SelectedItem = _row; }
            Sync();
        }

        private void Mark(bool value)
        {
            _checked = value;
            _row.RefreshExportCheck();
            Sync();
        }

        private float Scale => string.IsNullOrWhiteSpace(_scale.Text) ? 1f :
            float.TryParse(_scale.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value) && value > 0 ? value : float.NaN;

        private void Sync(bool resetStatus = true)
        {
            _count.Text = $"{(_visible ? 1 : 0)} visible · {(_checked ? 1 : 0)} checked";
            _zone.Visibility = _checked ? Visibility.Visible : Visibility.Collapsed;
            var warning = !_checked ? "Check Santa Monica to choose export lighting and scale." :
                !float.IsFinite(Scale) ? "Enter a positive, finite scale. Leave blank to use 1." :
                !_options.Valid ? "Enter a whole size from 64 to 4096 pixels." :
                _glb.IsChecked != true && _blend.IsChecked != true ? "Select GLB or Blender." : null;
            _scope.Text = warning ?? (_visible ? "Santa Monica" : "Santa Monica · hidden by search") +
                (_target.SelectedIndex == 1 ? " · Night" : " · Day") + " · ×" + Scale.ToString(CultureInfo.InvariantCulture);
            _plan.IsEnabled = warning is null && !_busy;
            _save.IsEnabled = !_busy;
            if (resetStatus) { _output.Text = ""; }
        }

        private async Task SaveAsync(bool plan)
        {
            if (_busy || (plan && !_plan.IsEnabled)) { return; }
            string light = _lighting.SelectedIndex == 1 ? "night" : "day";
            string name = plan ? "z_sm-plan.json" : $"z_sm-{light}.png";
            var status = plan ? _output : _status;
            var token = _lifetime.Token;
            _busy = true;
            Sync();
            try
            {
                byte[]? data = null;
                if (plan)
                {
                    var render = _options.View;
                    data = JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        source = PathInArchive,
                        lighting = _target.SelectedIndex == 1 ? "night" : "day",
                        scale = Scale,
                        glb = _glb.IsChecked == true,
                        blender = _blend.IsChecked == true,
                        render = new
                        {
                            projection = render.Projection,
                            direction = render.Direction,
                            size = render.Size,
                            azimuth = render.Azimuth,
                            elevation = render.Elevation
                        }
                    });
                }
                var path = await _gallery._picker.PickSaveFileAsync(name, plan ? "JSON plan" : "PNG image",
                    [plan ? ".json" : ".png"], token);
                if (path is null) { return; }
                data ??= await File.ReadAllBytesAsync(Path.Combine(_gallery._artwork!, Folder + light + ".png"), token);
                await StagedStreamExport.WriteGeneratedAsync(path, (output, cancel) =>
                    output.WriteAsync(data, cancel).AsTask(), overwrite: true, cancellationToken: token);
                status.Text = "Saved " + Path.GetFileName(path);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex) { status.Text = ex.Message; }
            finally
            {
                _busy = false;
                Sync(resetStatus: false);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _lifetime.CancelAsync();
            await Task.WhenAll(_initialized, _writing);
            await _images.DisposeAsync();
            await View.DisposeAsync();
            _lifetime.Dispose();
        }
    }
}
