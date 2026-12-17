// SPDX-License-Identifier: 0BSD
using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Xaml.Media;
using System.IO.Compression;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ModelBlock(int Index, string Type, int Offset, int Size);
    private sealed record ModelKey(double Time, string Label);
    private sealed record ModelChannel(string Node, string Channel, double[][] Samples);
    private sealed record ModelSequence(string Name, double Start, double Stop, string Cycle,
        ModelKey[] Keys, ModelChannel[] Targets);
    private sealed record ModelHeader(string Format, int Bytes, string Version, int BsVersion, int UserVersion,
        string[] Types, ModelBlock[] Blocks, ModelSequence[] Sequences);
    private ModelInspector? _modelInspector;

    /// <summary>The GLB and original NIF headers have independent sources. The preview always uses the PC GLB.</summary>
    private sealed class ModelInspector
    {
        private readonly ExploreGallery _gallery;
        private readonly MeshEntry[] _models;
        private readonly SelectorBar _tabs = new();
        private readonly StackPanel _body = Column();
        private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(33) };
        private readonly Stopwatch _elapsed = new();
        private readonly ComboBox _platform = Options("Models.Header", "NIF source", ["PC", "Xbox 360"]);
        private MeshEntry? _selected;
        private CancellationTokenSource? _output;
        private Action<double>? _sample;
        private Button? _play;
        private double _position;
        internal Task Pending { get; private set; } = Task.CompletedTask;
        internal FrameworkElement Root { get; }

        internal ModelInspector(ExploreGallery gallery, MeshEntry[] models)
        {
            _gallery = gallery;
            _models = models;
            foreach (string label in new[] { "Info", "Render", "Animation" })
                _tabs.Items.Add(new SelectorBarItem { Text = label });
            _tabs.SelectedItem = _tabs.Items[0];
            _tabs.SelectionChanged += (_, _) => Refresh();
            _platform.Header = "NIF source";
            _platform.SelectionChanged += (_, _) => Refresh();
            _clock.Tick += (_, _) => _sample?.Invoke(_position + _elapsed.Elapsed.TotalSeconds);
            Root = WithToolbar(_tabs, Scroll(_body));
            Root.Unloaded += (_, _) => Deactivate();
            Select(null);
        }

        internal void Select(MeshEntry? model)
        {
            _selected = model;
            Refresh();
        }

        private void Pause()
        {
            _clock.Stop();
            _elapsed.Reset();
            if (_play is not null) _play.Content = "Play";
        }

        internal void Deactivate()
        {
            Pause();
            _output?.Cancel();
        }

        private void Refresh()
        {
            Deactivate();
            _sample = null;
            _play = null;
            _body.Children.Clear();
            if (_selected is not { } model)
            {
                _body.Children.Add(Label("Select a model to inspect its source and preview."));
                return;
            }
            if (_tabs.SelectedItem == _tabs.Items[1])
            {
                RenderPanel(model);
                return;
            }
            _body.Children.Add(_platform);
            var source = _models.FirstOrDefault(m => m.Platform == (_platform.SelectedItem as string) && m.Path == model.Path);
            if (source?.Info is not { } info)
            {
                _body.Children.Add(Label("No NIF metadata in this catalog."));
                if (_tabs.SelectedItem == _tabs.Items[0]) ExportModel(model);
                return;
            }
            if (source.Platform != "PC")
                _body.Children.Add(Label("Xbox 360 source data · The viewport shows the PC model.", "ExploreMetadataStyle"));
            if (_tabs.SelectedItem == _tabs.Items[2]) Timeline(info);
            else
            {
                _body.Children.Add(Label(source.Path, "ExploreMetadataStyle"));
                _body.Children.Add(Label($"{info.Format} · NIF {info.Version}\n{info.Bytes:N0} bytes · {source.Stored:N0} stored\n" +
                    $"{info.Blocks.Length} blocks · BS {info.BsVersion} · User {info.UserVersion}"));
                ExportModel(model);
                var query = new TextBox { PlaceholderText = "Find a block type" };
                AutomationProperties.SetName(query, "Find a block type");
                var list = Column();
                var count = Label("", "BodyStrongTextBlockStyle");
                void Filter()
                {
                    list.Children.Clear();
                    string term = query.Text.Trim();
                    foreach (string type in info.Types.Where(t => t.Contains(term, StringComparison.OrdinalIgnoreCase)))
                    {
                        var rows = info.Blocks.Where(b => b.Type == type).ToArray();
                        var section = new Expander
                        {
                            Header = Label($"{type} · {rows.Length}"),
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            HorizontalContentAlignment = HorizontalAlignment.Stretch,
                            Content = Label(string.Join("\n", rows.Select(b => $"#{b.Index} · 0x{b.Offset:X} · {b.Size:N0} B")),
                                "ExploreMetadataStyle")
                        };
                        list.Children.Add(section);
                    }
                    count.Text = $"Block types · {list.Children.Count} of {info.Types.Length}";
                }
                _body.Children.Add(count);
                _body.Children.Add(query);
                _body.Children.Add(list);
                query.TextChanged += (_, _) => Filter();
                Filter();
            }
        }

        private void ExportModel(MeshEntry model)
        {
            var name = Path.GetFileNameWithoutExtension(model.Path) + ".glb";
            var status = Label("", "ExploreMetadataStyle");
            _body.Children.Add(_gallery.SaveSample("Export PC GLB", name, status,
                () => File.ReadAllBytes(Path.Combine(_gallery._artwork!, Media + name))));
            _body.Children.Add(status);
        }

        // Display the original controller data independently of the static GLB's material bindings.
        private void Timeline(ModelHeader info)
        {
            if (info.Sequences.Length == 0)
            {
                _body.Children.Add(Label("No embedded sequence or sibling KF in this sample."));
                return;
            }
            var search = new TextBox { PlaceholderText = "Find an animation" };
            AutomationProperties.SetName(search, "Find an animation");
            var list = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, DisplayMemberPath = "Name" };
            AutomationProperties.SetName(list, "Embedded sequences");
            var detail = Column();
            void Show()
            {
                Pause();
                _sample = null;
                detail.Children.Clear();
                if (list.SelectedItem is ModelSequence sequence) AddPlayer(detail, sequence);
                else detail.Children.Add(Label("No matching sequences."));
            }
            void Filter()
            {
                list.ItemsSource = info.Sequences.Where(s => s.Name.Contains(search.Text.Trim(),
                    StringComparison.OrdinalIgnoreCase)).ToArray();
                list.SelectedIndex = list.Items.Count > 0 ? 0 : -1;
                Show();
            }
            _body.Children.Add(Label("Embedded sequences · Material values only. The GLB stays static.", "ExploreMetadataStyle"));
            _body.Children.Add(search);
            _body.Children.Add(list);
            _body.Children.Add(detail);
            list.SelectionChanged += (_, _) => Show();
            search.TextChanged += (_, _) => Filter();
            Filter();
        }

        private void AddPlayer(StackPanel parent, ModelSequence sequence)
        {
            var slider = new Slider { Minimum = sequence.Start, Maximum = sequence.Stop, StepFrequency = .001 };
            AutomationProperties.SetName(slider, "Sequence position");
            var time = Label("");
            var play = _play = new Button { Content = "Play" };
            var loop = ToolCheck("Loop", sequence.Cycle == "Loop");
            var values = new TextBlock[sequence.Targets.Length];
            var colors = new SolidColorBrush?[sequence.Targets.Length];
            bool writing = false;
            parent.Children.Add(slider);
            parent.Children.Add(ToolBar(play, Command("Stop", () => { Pause(); Seek(sequence.Start); }), loop));
            parent.Children.Add(time);
            for (int i = 0; i < values.Length; ++i)
            {
                var track = sequence.Targets[i];
                parent.Children.Add(Label(track.Node, "BodyStrongTextBlockStyle"));
                values[i] = Label("", "ExploreMetadataStyle");
                if (track.Channel == "Emissive")
                {
                    colors[i] = new SolidColorBrush();
                    var sample = new Border { Width = 12, Height = 12, Background = colors[i] };
                    parent.Children.Add(ToolBar(sample, values[i]));
                }
                else
                {
                    parent.Children.Add(values[i]);
                }
            }
            parent.Children.Add(Label("Event markers", "BodyStrongTextBlockStyle"));
            foreach (var key in sequence.Keys)
            {
                var jump = Command($"{key.Time:0.###} s · {key.Label}", () => { Pause(); Seek(key.Time); });
                jump.Content = Label($"{key.Time:0.###} s · {key.Label}", "ExploreMetadataStyle");
                jump.HorizontalAlignment = HorizontalAlignment.Stretch;
                jump.HorizontalContentAlignment = HorizontalAlignment.Left;
                parent.Children.Add(jump);
            }
            void Paint(double value)
            {
                writing = true;
                slider.Value = value;
                writing = false;
                time.Text = $"{value:0.000} / {sequence.Stop:0.000} s";
                for (int i = 0; i < values.Length; ++i)
                {
                    var track = sequence.Targets[i];
                    var components = Sample(track, value);
                    values[i].Text = track.Channel + " · " + string.Join(", ",
                        components.Select(n => n.ToString("0.000", CultureInfo.CurrentCulture)));
                    if (colors[i] is { } brush)
                    {
                        static byte Srgb(double linear) => (byte)Math.Round(255 * Math.Clamp(linear <= .0031308
                            ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - .055, 0, 1));
                        brush.Color = Windows.UI.Color.FromArgb(255, Srgb(components[0]), Srgb(components[1]), Srgb(components[2]));
                    }
                }
            }
            void Seek(double value)
            {
                _position = Math.Clamp(value, sequence.Start, sequence.Stop);
                if (_clock.IsEnabled) _elapsed.Restart();
                Paint(_position);
            }
            _sample = value =>
            {
                if (value >= sequence.Stop)
                {
                    if (loop.IsChecked != true) { Pause(); Seek(sequence.Stop); return; }
                    value = sequence.Start + (value - sequence.Start) % (sequence.Stop - sequence.Start);
                }
                Paint(value);
            };
            play.Click += (_, _) =>
            {
                if (_clock.IsEnabled) { Pause(); _position = slider.Value; return; }
                _position = slider.Value >= sequence.Stop - .0005 ? sequence.Start : slider.Value;
                _elapsed.Restart();
                play.Content = "Pause";
                _clock.Start();
            };
            slider.ValueChanged += (_, _) => { if (!writing) Seek(slider.Value); };
            Seek(sequence.Start);
        }

        private static double[] Sample(ModelChannel track, double seconds)
        {
            var keys = track.Samples;
            int index = Array.FindIndex(keys, k => k[0] >= seconds);
            var b = index < 0 ? keys[^1] : keys[index];
            var a = index <= 0 ? b : keys[index - 1];
            double t = b[0] == a[0] ? 1 : (seconds - a[0]) / (b[0] - a[0]);
            if (track.Channel == "Texture U") return [a[1] + (b[1] - a[1]) * t];
            var values = new double[3];
            for (int i = 0; i < 3; ++i)
            {
                double delta = b[1 + i] - a[1 + i], leave = a[7 + i], enter = b[4 + i];
                values[i] = a[1 + i] + t * (leave + t * (3 * delta - enter - 2 * leave + t * (leave + enter - 2 * delta)));
            }
            return values;
        }

        private void RenderPanel(MeshEntry model)
        {
            var angle = Options("Models.Angle", "Perspective",
                ["Front · Single view", "Isometric · 4 views", "Side · 4 views", "Trimetric · 4 views"]);
            angle.Header = "Perspective";
            var elevation = new Slider { Header = "Elevation", Minimum = -90, Maximum = 90, Value = 0 };
            var size = new NumberBox { Header = "Size in pixels", Minimum = 64, Maximum = 4096, Value = 512, SmallChange = 64 };
            var status = Label("", "ExploreMetadataStyle");
            var run = new Button { Content = "Render PNG", Style = StyleFor("AccentButtonStyle") };
            var cancel = Command("Cancel", () => _output?.Cancel());
            void Busy(bool busy)
            {
                cancel.IsEnabled = busy;
                angle.IsEnabled = size.IsEnabled = run.IsEnabled = !busy;
                elevation.IsEnabled = !busy && angle.SelectedIndex < 2;
            }
            angle.SelectionChanged += (_, _) => Busy(false);
            run.Click += (_, _) =>
            {
                if (_gallery._shownScene is not { } scene || _output is not null) return;
                if (!double.IsFinite(size.Value) || size.Value != Math.Truncate(size.Value) || size.Value is < 64 or > 4096)
                {
                    status.Text = "Choose a size between 64 and 4,096 pixels.";
                    return;
                }
                Pending = SaveAsync(scene);
            };
            async Task SaveAsync(AssetMeshPreview scene)
            {
                using var cts = _output = CancellationTokenSource.CreateLinkedTokenSource(_gallery._toolLifetime.Token);
                var token = cts.Token;
                Busy(true);
                try
                {
                    var render = scene.CreateSpriteRenderer();
                    IProgress<string> progress = new Progress<string>(message =>
                    {
                        if (ReferenceEquals(_output, cts)) status.Text = message;
                    });
                    int pixels = (int)size.Value;
                    int mode = angle.SelectedIndex;
                    float pitch = mode switch { 3 => 25.65891f, 2 => 0, _ => (float)elevation.Value };
                    (string Suffix, float Yaw)[] shots = mode switch
                    {
                        1 => [("_ne", 45), ("_nw", 135), ("_sw", 225), ("_se", 315)],
                        2 => [("_front", 90), ("_back", 270), ("_left", 0), ("_right", 180)],
                        3 => [("_tri_ne", 30), ("_tri_nw", 120), ("_tri_sw", 210), ("_tri_se", 300)],
                        _ => [("", 90)]
                    };
                    var stem = Path.GetFileNameWithoutExtension(model.Path);
                    string suffix = mode == 0 ? ".png" : "-views.zip";
                    var file = await _gallery._picker.PickSaveFileAsync(stem + suffix, mode == 0 ? "PNG image" : "PNG views",
                        [Path.GetExtension(suffix)], token);
                    if (file is null) { status.Text = "Render canceled."; return; }
                    token.ThrowIfCancellationRequested();
                    await StagedStreamExport.WriteGeneratedAsync(file, async (stream, cancelToken) =>
                    {
                        using var archive = mode == 0 ? null : new ZipArchive(stream, ZipArchiveMode.Create, true);
                        for (int i = 0; i < shots.Length; ++i)
                        {
                            cancelToken.ThrowIfCancellationRequested();
                            progress.Report($"Rendering {i + 1} of {shots.Length}");
                            var png = await render(pixels, shots[i].Yaw, pitch, cancelToken);
                            if (archive is null) await stream.WriteAsync(png, cancelToken);
                            else
                            {
                                var entry = archive.CreateEntry(stem + shots[i].Suffix + ".png", CompressionLevel.NoCompression);
                                await using var output = await entry.OpenAsync(cancelToken);
                                await output.WriteAsync(png, cancelToken);
                            }
                        }
                    }, overwrite: true, cancellationToken: token);
                    status.Text = "Saved " + Path.GetFileName(file);
                }
                catch (OperationCanceledException) { status.Text = "Render canceled."; }
                catch (Exception e) { status.Text = e.Message; }
                finally { _output = null; Busy(false); }
            }
            Busy(false);
            _body.Children.Add(Label("Render the PC model with the current lighting and background.", "ExploreMetadataStyle"));
            foreach (var control in new FrameworkElement[] { angle, elevation, size, ToolBar(run, cancel), status })
                _body.Children.Add(control);
        }
    }
}
