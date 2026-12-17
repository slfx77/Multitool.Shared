// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class BethesdaMapSample
    {
        // Sample values mirror Bethesda's ViewerDetailPresetTable, DetailCard and PlacedLightDetail.
        // The live settings store and the viewer's rendering decisions belong to Bethesda Multitool.
        private sealed record Preset(string Name, string Description, string Draw, string Lod, bool Merged, string Ground);
        private sealed record Lights(bool Enabled, int Distance, int Limit, int MaxDistance, int MaxLimit, int Step);
        private sealed record Profile(int CellSize, int GameDistance, int ViewLimit, int DefaultLod, Lights Lights,
            string[] DrawModes, string[] LodModes, string[] GroundModes, Preset[] Presets);

        private bool _guideVisible;
        private Action? _refreshGuide;

        private static Slider DistanceSlider(string label, int min, int max, int step = 1)
        {
            var slider = new Slider { Minimum = min, Maximum = max, StepFrequency = step, SmallChange = step, MinWidth = 0 };
            AutomationProperties.SetName(slider, label);
            return slider;
        }

        private static Expander Group(string title, StackPanel content, bool open = false) => new()
        {
            Header = title,
            Content = content,
            IsExpanded = open,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };

        private StackPanel Performance(Grid map, FrameworkElement? terrain, CheckBox refs, Func<Task<string?>> pickPlan, Func<double>? pixelsPerCell = null)
        {
            var data = Read<Profile>("NewVegasPerformance");
            int max = Math.Min(200, data.ViewLimit / data.CellSize);
            double gameCells = (double)data.GameDistance / data.CellSize;
            var current = data.Presets[0];
            var presets = new RadioButtons
            {
                MaxColumns = 1,
                ItemsSource = data.Presets.Select(p => p.Name).ToArray(),
                SelectedIndex = 0
            };
            AutomationProperties.SetName(presets, "Rendering preset");
            var summary = Label("", "ExploreMetadataStyle");
            var change = Label("", "ExploreMetadataStyle");
            var restore = new Button { Content = "Use preset values" };
            var draw = Options("Map.DrawDistance", "Draw distance", data.DrawModes);
            var lod = Options("Map.LodDistance", "LOD distance", data.LodModes);
            var ground = Options("Map.Ground", "Ground detail", data.GroundModes);
            var merged = new CheckBox { Content = "Merged models", MinWidth = 0 };
            var drawSlider = DistanceSlider("Draw distance in cells", 1, max);
            var lodSlider = DistanceSlider("LOD distance in cells", 1, max);
            var drawAmount = Label("", "ExploreMetadataStyle");
            var lodAmount = Label("", "ExploreMetadataStyle");
            var extent = Label("", "BodyStrongTextBlockStyle");
            var guide = new CheckBox { Content = "Show distance rings", IsChecked = true, MinWidth = 0 };
            var lights = new CheckBox { Content = "Placed lights", IsChecked = data.Lights.Enabled };
            var lightDistance = DistanceSlider("Light draw distance in cells", 1, data.Lights.MaxDistance);
            var lightLimit = DistanceSlider("Maximum placed lights", 0, data.Lights.MaxLimit, data.Lights.Step);
            lightDistance.Value = data.Lights.Distance;
            lightLimit.Value = data.Lights.Limit;
            var lightRadius = Label("", "ExploreMetadataStyle");
            var limit = Label("", "ExploreMetadataStyle");
            var save = new Button { Content = "Save render plan" };
            var status = Label("", "ExploreMetadataStyle");
            bool syncing = false;
            double DrawCells() => draw.SelectedIndex == 2 ? drawSlider.Value : gameCells;
            double? LodCells() => lod.SelectedIndex switch { 1 => lodSlider.Value, 2 => null, _ => data.DefaultLod };
            double Full() => Math.Min(DrawCells(), LodCells() ?? DrawCells());
            static string Cells(double value) => value == 1 ? "1 cell" : $"{value:0.##} cells";

            if (terrain is not null)
            {
                // A sibling of the scroll viewer keeps the scale guide out of saved map images.
                var overlay = new Canvas { IsHitTestVisible = false };
                map.Children.Add(overlay);
                Ellipse Ring(Color color, bool dashed)
                {
                    var shape = new Ellipse { Stroke = new SolidColorBrush(color), StrokeThickness = 2 };
                    if (dashed)
                    {
                        shape.StrokeDashArray = new DoubleCollection { 4, 3 };
                    }
                    overlay.Children.Add(shape);
                    return shape;
                }
                var outer = Ring(Color.FromArgb(255, 255, 255, 255), true);
                var inner = Ring(Color.FromArgb(255, 95, 213, 255), false);
                void Guide()
                {
                    overlay.Visibility = _guideVisible && guide.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                    if (overlay.Visibility != Visibility.Visible)
                    {
                        return;
                    }
                    double width = overlay.ActualWidth, height = overlay.ActualHeight;
                    overlay.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, width, height) };
                    void Size(Ellipse ring, double radius)
                    {
                        double px = radius * (pixelsPerCell?.Invoke() ?? terrain.ActualWidth / 128);
                        ring.Width = ring.Height = px * 2;
                        Canvas.SetLeft(ring, width / 2 - px);
                        Canvas.SetTop(ring, height / 2 - px);
                    }
                    Size(inner, Full());
                    Size(outer, DrawCells());
                    outer.Visibility = Full() < DrawCells() ? Visibility.Visible : Visibility.Collapsed;
                }
                _refreshGuide = Guide;
                overlay.SizeChanged += (_, _) => Guide();
                terrain.SizeChanged += (_, _) => Guide();
                guide.Click += (_, _) => Guide();
            }
            else
            {
                guide.Visibility = Visibility.Collapsed;
            }

            void Update()
            {
                if (syncing)
                {
                    return;
                }
                int changed = (draw.SelectedItem as string != current.Draw ? 1 : 0) +
                    (lod.SelectedItem as string != current.Lod ? 1 : 0) +
                    (merged.IsChecked != current.Merged ? 1 : 0) +
                    (ground.SelectedItem as string != current.Ground ? 1 : 0);
                change.Text = $"{changed} {(changed == 1 ? "row" : "rows")} changed from {current.Name}.";
                change.Visibility = restore.Visibility = changed == 0 ? Visibility.Collapsed : Visibility.Visible;
                summary.Text = current.Description;
                drawAmount.Text = draw.SelectedIndex == 2 ? Cells(DrawCells()) :
                    $"{data.GameDistance:N0} units (about {Math.Round(gameCells)} cells)";
                lodAmount.Text = LodCells() is { } cells ? Cells(cells) : "Full models to the draw distance";
                extent.Text = $"Full models · {Cells(Full())}";
                if (Full() < DrawCells())
                {
                    extent.Text += "\nDistant models beyond this range are not drawn.";
                }
                lightRadius.Text = Cells(lightDistance.Value);
                limit.Text = lightLimit.Value == 0 ? "All lights" : $"{lightLimit.Value:N0} lights";
                status.Text = "";
                _refreshGuide?.Invoke();
            }

            void SyncDistances()
            {
                if (draw.SelectedIndex != 2)
                {
                    drawSlider.Value = Math.Round(gameCells);
                }
                if (lod.SelectedIndex != 1)
                {
                    lodSlider.Value = data.DefaultLod;
                }
            }
            void Apply(Preset value)
            {
                syncing = true;
                current = value;
                draw.SelectedItem = value.Draw;
                lod.SelectedItem = value.Lod;
                merged.IsChecked = value.Merged;
                ground.SelectedItem = value.Ground;
                SyncDistances();
                syncing = false;
                Update();
            }

            void DistanceChanged(object sender, SelectionChangedEventArgs args)
            {
                if (syncing)
                {
                    return;
                }
                syncing = true;
                SyncDistances();
                syncing = false;
                Update();
            }
            void Custom(ComboBox box, int index)
            {
                if (syncing)
                {
                    return;
                }
                if (box.SelectedIndex == index)
                {
                    Update();
                }
                else
                {
                    box.SelectedIndex = index;
                }
            }
            Apply(current);
            presets.SelectionChanged += (_, _) =>
            {
                if (presets.SelectedIndex >= 0 && data.Presets[presets.SelectedIndex] != current)
                {
                    Apply(data.Presets[presets.SelectedIndex]);
                }
            };
            restore.Click += (_, _) => Apply(current);
            draw.SelectionChanged += DistanceChanged;
            lod.SelectionChanged += DistanceChanged;
            drawSlider.ValueChanged += (_, _) => Custom(draw, 2);
            lodSlider.ValueChanged += (_, _) => Custom(lod, 1);
            ground.SelectionChanged += (_, _) => Update();
            merged.Click += (_, _) => Update();
            lights.Click += (_, _) => Update();
            lightDistance.ValueChanged += (_, _) => Update();
            lightLimit.ValueChanged += (_, _) => Update();
            save.Click += async (_, _) =>
            {
                save.IsEnabled = false;
                try
                {
                    var payload = JsonSerializer.Serialize(new
                    {
                        worldspace = "WastelandNV",
                        view = "2D Map",
                        settings = new
                        {
                            preset = current.Name,
                            drawMode = draw.SelectedItem as string,
                            drawDistance = DrawCells(),
                            lodMode = lod.SelectedItem as string,
                            lod = LodCells(),
                            fullDetailCells = Full(),
                            merged = merged.IsChecked == true,
                            ground = ground.SelectedItem as string,
                            placedLights = lights.IsChecked == true,
                            lightDistance = lightDistance.Value,
                            lightLimit = lightLimit.Value
                        }
                    });
                    if (await pickPlan() is not { } path)
                    {
                        return;
                    }
                    await File.WriteAllTextAsync(path, payload);
                    status.Text = "Saved " + System.IO.Path.GetFileName(path);
                }
                catch (Exception error) { status.Text = error.Message; }
                finally { save.IsEnabled = true; }
            };

            var view = Column(Label("Draw distance"), draw, drawSlider, drawAmount, Label("LOD distance"),
                lod, lodSlider, lodAmount, extent, guide);
            if (terrain is not null)
            {
                view.Children.Add(Label("Blue shows full models. The dashed ring shows any extra requested distance.", "ExploreMetadataStyle"));
            }
            return Column(Group("Preset", Column(presets, summary, change, restore), true),
                Group("View distance", view, true),
                Group("Placed lighting", Column(lights, Label("Light draw distance"), lightDistance, lightRadius,
                    Label("Maximum placed lights"), lightLimit, limit)),
                Group("Other games", Column(merged, Label("Fallout 4", "ExploreMetadataStyle"),
                    Label("Ground detail · Fallout 76"), ground)), refs,
                Label("Preview values affect this sample only. The map uses saved artwork.", "ExploreMetadataStyle"),
                save, status);
        }
    }
}
