// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.ControlGallery.Worlds;
using Windows.Graphics.Imaging;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record WorldExportInput(string Id, string Editor, ReviewGrid World, ReviewGrid Land,
        (double X, double Y)[] Marks, byte[][] Layers)
    {
        public static async Task<WorldExportInput> ReadAsync(string directory, WorldArea area)
        {
            var id = area.Id;
            var land = area.Land!.Value;
            var layers = new List<byte[]>();
            foreach (string layer in new[] { "land", "vertex", "regions", "textures", "nav" })
            {
                using var input = File.OpenRead(Path.Combine(directory, id + "-" + layer + ".png"));
                using var stream = input.AsRandomAccessStream();
                var decoder = await BitmapDecoder.CreateAsync(stream);
                if (decoder.PixelWidth != land.Width * 8 || decoder.PixelHeight != land.Height * 8)
                { throw new InvalidDataException("Map layer and cell bounds disagree."); }
                var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight,
                    new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
                layers.Add(pixels.DetachPixelData());
            }
            return new(id, area.Editor, area.Extent, land,
                area.Marks.Select(m => (m.X / 4096d, m.Y / 4096d)).ToArray(), layers.ToArray());
        }

        public ReviewMapPixels Paint(int layer, bool water, bool nav, bool markers, bool grid, TerrainStyle? style = null,
            CancellationToken token = default)
        {
            style ??= new TerrainStyle();
            double angle = (style.Hour / 24 - .25) * Math.Tau;
            double east = Math.Cos(angle), north = Math.Sin(angle);
            double light = style.Lighting ? .72 + .28 * Math.Max(0, Math.Sin(angle)) : 1;
            int tint = style.Palette switch { 1 => 0x1AFF80, 2 => 0xFFFFFF, 3 => 0x64B4FF, 4 => 0xF27346, _ => 0xFFB642 };
            var land = Layers[0];
            var rgb = new byte[land.Length / 4 * 3];
            for (int i = 0, j = 0; i < land.Length; i += 4, j += 3)
            {
                if (land[i + 2] == 0) { rgb[j] = 25; rgb[j + 1] = 27; rgb[j + 2] = 32; continue; }
                if ((i & 16383) == 0) token.ThrowIfCancellationRequested();
                var n = land[i];
                double slope = Math.Clamp(.88 + ((n - land[Math.Min(land.Length - 4, i + 4)]) * east +
                    (land[Math.Max(0, i - Land.Width * 32)] - n) * north) * .045, .45, 1.3);
                double shade = light * ((layer == 3 ? style.Hill : style.Lighting) ? slope : 1);
                for (int c = 0; c < 3; c++)
                {
                    double channel = layer switch
                    {
                        0 when style.Palette == 5 => c == 0 ? Math.Min(255, n * 1.55) :
                            c == 1 ? 65 + 145 * Math.Sin(n * Math.PI / 255) : Math.Max(30, 165 - n),
                        0 => n * ((tint >> (16 - c * 8)) & 255) / 255d,
                        3 when style.Vertex => Layers[3][i + c] * Layers[1][i + c] / 255d,
                        4 => 167 * slope,
                        _ => Layers[layer][i + c]
                    };
                    channel = Math.Clamp(Math.Round(channel * shade), 0, 255);
                    if (water && land[i + 1] > 0) { channel = c == 0 ? 41 : c == 1 ? 66 : 87; }
                    if (nav)
                    {
                        double k = Layers[4][i] / 400d;
                        channel = channel * (1 - k) + (c == 0 ? 0 : c == 1 ? 210 : 143) * k;
                    }
                    rgb[j + c] = (byte)Math.Clamp(Math.Round(channel), 0, 255);
                }
            }
            return new(Land, rgb, markers ? Marks : [], grid);
        }
    }

    private StackPanel WorldExport(WorldExportInput source, StackPanel currentView)
    {
        var layer = Options("Map.Export.Layer", "Layer", ReviewMapPlan.Names);
        var bounds = Options("Map.Export.Bounds", "Extent", ["All exterior cells", "Landscape bounds"]);
        var edge = new NumberBox
        {
            Minimum = 32,
            Maximum = 131072,
            Value = 4096,
            SmallChange = 64,
            LargeChange = 512,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
        };
        AutomationProperties.SetName(edge, "Long edge in pixels");
        var tiled = new CheckBox { Content = "Tiled PNGs and manifest" };
        var limit = Options("Map.Export.Tile", "Tile limit in pixels", ["2048", "4096", "8192", "16384"]);
        var scales = new Grid { ColumnSpacing = 4 };
        var water = new CheckBox { Content = "Water", IsChecked = true };
        var markers = new CheckBox { Content = "Map markers", IsChecked = true };
        var grid = new CheckBox { Content = "Cell grid", IsChecked = true };
        var nav = new CheckBox { Content = "Nav mesh" };
        var live = new CheckBox { Content = "Live preview", IsChecked = true };
        var preview = new Image { MaxHeight = 228, Visibility = Visibility.Collapsed };
        var dimensions = Label("Reading worldspace…", "ExploreMetadataStyle");
        var size = Label("", "BodyStrongTextBlockStyle");
        var suffix = Label("", "ExploreMetadataStyle");
        var status = Label("", "ExploreMetadataStyle");
        var input = Column(Label("Map image PNG", "BodyStrongTextBlockStyle"), bounds, dimensions, layer,
            scales, Label("Long edge (px)"), edge, new Expander
            {
                Header = "Include",
                Content = Column(markers, nav, water, grid),
                HorizontalAlignment = HorizontalAlignment.Stretch
            }, tiled, limit, size, suffix, live, preview);
        var run = new Button
        {
            Content = "Export…",
            Style = StyleFor("AccentButtonStyle"),
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var cancel = new Button { Content = "Cancel", Visibility = Visibility.Collapsed };
        var body = Column(input, run, cancel, status, new Expander
        {
            Header = "Current view and terrain",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = currentView
        });
        int revision = 0;
        CancellationTokenSource? active = null;
        ReviewMapPlan Plan() => new(bounds.SelectedIndex == 0 ? source.World : source.Land, layer.SelectedIndex,
            (int)Math.Round(edge.Value), tiled.IsChecked == true, 2048 << limit.SelectedIndex);

        Task<ReviewMapPixels> PaintAsync(ReviewMapPlan plan)
        {
            bool wet = water.IsChecked == true, navigation = nav.IsChecked == true,
                points = markers.IsChecked == true, lines = grid.IsChecked == true;
            return Task.Run(() => source.Paint(plan.Layer, wet, navigation, points, lines));
        }

        async void Update()
        {
            int seq = ++revision;
            limit.Visibility = tiled.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            run.IsEnabled = active is null && double.IsFinite(edge.Value);
            preview.Visibility = Visibility.Collapsed;
            if (!run.IsEnabled) { size.Text = suffix.Text = ""; return; }
            var plan = Plan();
            dimensions.Text = $"{plan.Grid.Width} × {plan.Grid.Height} cells · {plan.Native} px/cell at 1×";
            size.Text = $"{plan.Width:N0} × {plan.Height:N0} px · {plan.Density} px/cell";
            suffix.Text = (plan.Tiled ? $"{plan.Columns} × {plan.Rows} tiles in a ZIP" : "One PNG") +
                (plan.Density < plan.Requested ? " · Limited by image size" : "") + "\nReview terrain sampled at 8 px/cell" +
                (plan.Grid == source.World ? "\nUse Landscape bounds to exclude cells beyond the terrain." : "");
            if (live.IsChecked != true) { return; }
            try
            {
                await Task.Delay(110);
                if (seq != revision) { return; }
                var pixels = await PaintAsync(plan);
                var png = pixels.Preview(plan);
                if (seq != revision) { return; }
                using var bytes = new MemoryStream(png);
                using var stream = bytes.AsRandomAccessStream();
                var image = new BitmapImage();
                await image.SetSourceAsync(stream);
                if (seq != revision) { return; }
                preview.Source = image;
                preview.Visibility = Visibility.Visible;
            }
            catch (Exception ex) { if (seq == revision) { status.Text = ex.Message; } }
        }

        foreach (double k in new[] { .25, .5, 1, 2, 4 })
        {
            var button = Command($"{k}×", () => edge.Value = Plan().Preset(k));
            button.MinWidth = 0; button.Padding = new Thickness(2); button.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(button, scales.ColumnDefinitions.Count);
            scales.ColumnDefinitions.Add(new ColumnDefinition());
            scales.Children.Add(button);
        }
        foreach (var check in new[] { markers, nav, grid, water, tiled, live }) { check.Click += (_, _) => Update(); }
        foreach (var combo in new[] { layer, bounds, limit }) { combo.SelectionChanged += (_, _) => Update(); }
        edge.ValueChanged += (_, _) => Update();
        cancel.Click += (_, _) => active?.Cancel();
        run.Click += async (_, _) =>
        {
            if (active != null) { return; }
            var plan = Plan();
            using var job = active = new CancellationTokenSource();
            var token = job.Token;
            Control[] controls = [bounds, layer, edge, water, markers, grid, nav, tiled, limit, live, run, .. scales.Children.OfType<Button>()];
            foreach (var control in controls) { control.IsEnabled = false; }
            cancel.Visibility = Visibility.Visible;
            try
            {
                string ext = plan.Tiled ? ".zip" : ".png";
                var target = await _picker.PickSaveFileAsync(source.Editor + "_map" + ext, plan.Tiled ? "Map tiles" : "PNG image", [ext]);
                if (string.IsNullOrEmpty(target)) { return; }
                var pixels = await PaintAsync(plan);
                var progress = new Progress<int>(n =>
                {
                    if (active == job) { status.Text = $"Writing {n} of {plan.Columns * plan.Rows}…"; }
                });
                status.Text = "Rendering…";
                await Task.Run(() => plan.SaveAsync(target, pixels.Image, progress, token), token);
                status.Text = "Saved " + Path.GetFileName(target);
            }
            catch (OperationCanceledException) { status.Text = "Canceled. No output saved."; }
            catch (Exception ex) { status.Text = ex.Message; }
            finally
            {
                active = null;
                cancel.Visibility = Visibility.Collapsed;
                foreach (var control in controls) { control.IsEnabled = true; }
                Update();
            }
        };
        body.Loaded += (_, _) => Update();
        body.Unloaded += (_, _) => { revision++; active?.Cancel(); };
        return body;
    }
}
