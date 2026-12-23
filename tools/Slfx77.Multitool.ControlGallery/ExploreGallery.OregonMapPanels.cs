// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text.Json;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Worlds;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class OregonMapPane
    {
        private int _settingsRevision;
        public FrameworkElement? GetInspectionContent(WorldViewerSelectionEventArgs selection)
        {
            var visit = _route?.Visits.FirstOrDefault(v => v.MarkerId == selection.ElementId);
            if (visit is null) return null;
            var card = Column(Label(visit.Label.Trim(), "BodyStrongTextBlockStyle"), Label($"{visit.Miles:N0} miles"),
                Label($"Map position   {visit.X}, {visit.Y}"));
            if (GuideFor(visit) is { } guide) card.Children.Add(guide);
            return card;
        }

        public FrameworkElement? GetPanel(WorldViewerPanelSlot slot, WorldViewerMode mode, WorldEntry? entry)
        {
            if (entry is null || _source is null) return null;
            if (slot == WorldViewerPanelSlot.Export) return ExportPanel();
            if (slot != WorldViewerPanelSlot.Settings) return null;
            var settings = _source.Settings;
            var markers = new CheckBox { Content = "Landmarks", IsChecked = settings.Markers };
            var names = Options("Oregon.Maps.Names", "Landmark names", ["Auto", "On", "Off"]);
            names.SelectedItem = settings.Names;
            var colors = Options("Oregon.Maps.Colors", "Color scheme", ["Original", "Grayscale", "High contrast"]);
            colors.SelectedItem = settings.Colors;
            var brightness = new Slider { Minimum = 25, Maximum = 100, StepFrequency = 5, Value = settings.Brightness };
            AutomationProperties.SetName(brightness, "Image brightness");
            void Apply() => _ = ChangeDisplayAsync(new OregonTrailReviewSource.Display(markers.IsChecked == true,
                (string)names.SelectedItem, (int)brightness.Value, (string)colors.SelectedItem));
            markers.Click += (_, _) => Apply();
            names.SelectionChanged += (_, _) => Apply();
            colors.SelectionChanged += (_, _) => Apply();
            brightness.ValueChanged += (_, _) => Apply();
            var panel = Column(markers, Label("Landmark names"), names, Label("Color scheme"), colors, Label("Image brightness"), brightness);
            if (_scope?.Editions.FirstOrDefault(ed => ed.Id == entry.Id)?.Routes.Any(r => r.Visits.Length > 0) == true)
            {
                var other = new CheckBox { Content = "Other routes", IsChecked = _otherRoutes };
                AutomationProperties.SetAutomationId(other, "Oregon.Maps.OtherRoutes");
                other.Click += (_, _) => { _otherRoutes = other.IsChecked == true; ResetForks(); };
                panel.Children.Insert(0, other);
            }
            return panel;
        }

        private async Task ChangeDisplayAsync(OregonTrailReviewSource.Display settings)
        {
            if (_source is not { } source || _edition is not { } ed) return;
            var revision = ++_settingsRevision;
            try
            {
                await Task.Delay(150);
                if (_disposed || revision != _settingsRevision || _source != source || _edition != ed || settings == source.Settings) return;
                var view = _host.Map.ViewState;
                var visible = _host.Map.VisibleLayers;
                var route = _route?.Id ?? "route-none";
                var miles = _distance.Value;
                var detail = _mode.SelectedIndex;
                var selected = _host.SelectedElementId;
                var landmark = (_landmark.SelectedItem as OregonTrailStop)?.Id;
                var crossing = (_crossing.SelectedItem as OregonTrailStop)?.Id;
                source.Settings = settings;
                await _host.RefreshCurrentEntryAsync();
                if (_disposed || revision != _settingsRevision || _source != source || _edition != ed) return;
                if (ed.HasHideRoute) _host.Map.SetLayerVisibility(route, true);
                _host.Map.SetLayerVisibility("original", visible.Contains("original"));
                _host.Map.SetLayerVisibility("review-grid", visible.Contains("review-grid"));
                if (view is not null) _host.Map.TrySetView(view.Center, view.Scale);
                _distance.Value = miles;
                if (settings.Markers && selected is { } id) _host.SelectElement(id);
                if (landmark is not null) _landmark.SelectedItem = ed.Stops.FirstOrDefault(s => s.Id == landmark);
                if (crossing is not null) _crossing.SelectedItem = ed.Stops.FirstOrDefault(s => s.Id == crossing);
                _mode.SelectedIndex = detail;
            }
            catch (OperationCanceledException) when (_disposed || revision != _settingsRevision || _source != source) { }
            catch (Exception e) { if (!_disposed && _source == source) ShowMessage(e.Message); }
        }

        private StackPanel ExportPanel()
        {
            var scale = Options("Oregon.Maps.ExportScale", "Export resolution", ["1×", "2×", "4×"]);
            scale.SelectedIndex = 1;
            var png = new Button { Content = "Save PNG" };
            var json = new Button { Content = "Save visible stops" };
            var status = Label("");
            png.Click += async (_, _) => await SaveAsync(true);
            json.Click += async (_, _) => await SaveAsync(false);
            return Column(Label("Map image", "BodyStrongTextBlockStyle"), scale, png, json, status);

            async Task SaveAsync(bool image)
            {
                if (_source is not { } source || _edition is not { } ed) return;
                var route = _route;
                var settings = source.Settings;
                bool alternatives = _otherRoutes;
                var layers = _host.Map.VisibleLayers;
                var miles = (int)_distance.Value;
                var selection = _host.SelectedElementId;
                int multiplier = 1 << scale.SelectedIndex;
                var visits = settings.Markers ? route?.Visits ?? [] : [];
                png.IsEnabled = json.IsEnabled = false;
                try
                {
                    var name = image ? "oregon-trail-map.png" : "oregon-trail-stops.json";
                    var destination = await _gallery._picker.PickSaveFileAsync(name, image ? "PNG image" : "JSON", [image ? ".png" : ".json"]);
                    if (destination is null || _disposed || _source != source) return;
                    await StagedStreamExport.WriteGeneratedAsync(destination, async (stream, token) =>
                    {
                        if (!image) { await JsonSerializer.SerializeAsync(stream, visits, JsonSerializerOptions.Web, token); return; }
                        using var target = RenderMap(source, ed, settings, route, visits, layers, miles, selection, multiplier, alternatives, token);
                        using var memory = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                        await target.SaveAsync(memory, CanvasBitmapFileFormat.Png);
                        memory.Seek(0);
                        using var input = memory.AsStreamForRead();
                        await input.CopyToAsync(stream, token);
                    }, overwrite: true);
                    status.Text = "Saved " + System.IO.Path.GetFileName(destination);
                }
                catch (Exception e) { status.Text = string.IsNullOrEmpty(e.Message) ? $"Export failed (0x{e.HResult:X8})." : e.Message; }
                finally { png.IsEnabled = json.IsEnabled = true; }
            }
        }

        private static CanvasRenderTarget RenderMap(OregonTrailReviewSource source, OregonTrailEdition ed,
            OregonTrailReviewSource.Display settings, OregonTrailRoute? route, OregonTrailVisit[] visits, IReadOnlySet<string> layers,
            int miles, ulong? selected, int scale, bool alternatives, CancellationToken token)
        {
            var device = CanvasDevice.GetSharedDevice();
            var target = new CanvasRenderTarget(device, ed.Width * scale, ed.Height * scale, 96);
            try
            {
                using var draw = target.CreateDrawingSession();
                var white = Microsoft.UI.Colors.White; var black = Microsoft.UI.Colors.Black;
                draw.Clear(Color.FromArgb(255, 28, 28, 28));
                if (layers.Contains("original") && source.Image(ed, 0x3B60, "trail_map", token) is { } original)
                {
                    var pic = OregonTrailReviewSource.Adjust(original, settings);
                    using var bmp = CanvasBitmap.CreateFromBytes(device, pic.Pixels.ToArray(), pic.Width, pic.Height, DirectXPixelFormat.R8G8B8A8UIntNormalized);
                    draw.DrawImage(bmp, new Rect(0, 0, ed.Width * scale, ed.Height * scale), new Rect(0, 0, pic.Width, pic.Height), 1, CanvasImageInterpolation.NearestNeighbor);
                }
                if (layers.Contains("review-grid"))
                {
                    var gray = Color.FromArgb(85, 255, 255, 255);
                    for (int x = 0; x < ed.Width; x += 16) draw.DrawLine(x * scale, 0, x * scale, ed.Height * scale, gray);
                    for (int y = 0; y < ed.Height; y += 16) draw.DrawLine(0, y * scale, ed.Width * scale, y * scale, gray);
                }
                if (route is null) return target;
                if (alternatives)
                {
                    foreach (var fork in ForkPaths(ed, route))
                    {
                        float distance = 0;
                        for (int i = 1; i < fork.Points.Length; i++)
                        {
                            var a = P(fork.Points[i - 1]);
                            var b = P(fork.Points[i]);
                            float length = Vector2.Distance(a, b);
                            if (length == 0) continue;
                            draw.DrawLine(a, b, black, 5f);
                            for (float pos = -(distance % 8); pos < length; pos += 8)
                            {
                                if (pos + 5 <= 0) continue;
                                draw.DrawLine(Vector2.Lerp(a, b, Math.Max(0, pos) / length),
                                    Vector2.Lerp(a, b, Math.Min(length, pos + 5) / length), Color.FromArgb(255, 119, 222, 255), 2f);
                            }
                            distance += length;
                        }
                    }
                }
                foreach (var (color, width) in new[] { (black, 5f), (white, 2f) })
                    for (int i = 1; i < route.Points.Length; i++) draw.DrawLine(P(route.Points[i - 1]), P(route.Points[i]), color, width);
                for (int i = 1; i < route.Points.Length && i <= miles / ed.MilesPerPoint; i++)
                {
                    draw.DrawLine(P(route.Points[i - 1]), P(route.Points[i]), Microsoft.UI.Colors.Red, 3f);
                }
                foreach (var visit in visits)
                {
                    var pos = new Vector2(visit.X * scale, visit.Y * scale);
                    draw.FillCircle(pos, 4, selected == visit.MarkerId ? Microsoft.UI.Colors.DeepSkyBlue : white);
                    draw.DrawCircle(pos, 4, black);
                    if (settings.Names == "On" || settings.Names == "Auto" && scale > ed.MarkerLabelMinimumScale)
                        draw.DrawText(visit.Label, pos + new Vector2(6, -7), white);
                }
                var dot = P(route.Points[Math.Min(route.Points.Length - 1, miles / ed.MilesPerPoint)]);
                draw.FillCircle(dot, 6, white); draw.DrawCircle(dot, 6, black, 3);
                return target;
                Vector2 P(int[] p) => new(p[0] * scale, p[1] * scale);
            }
            catch { target.Dispose(); throw; }
        }
    }
}
