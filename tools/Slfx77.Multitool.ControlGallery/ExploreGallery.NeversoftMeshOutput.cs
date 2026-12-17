// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace Slfx77.Multitool.ControlGallery;
internal sealed partial class ExploreGallery
{
    private sealed partial class NmtMeshPane
    {
        private readonly FrameworkElement _previewWire, _previewCapture;
        private readonly NumberBox _size = Number(16, 4096, 512, 64), _azimuth = Number(-360, 360, double.NaN, 15), _elevation = Number(-90, 90, 10, 5), _fps = Number(1, 60, 15, 5);
        private readonly CheckBox _five = new()
        {
            Content = "Object review preset (5 views)"
        };
        private bool _oneShot, _hidePoses, _showAll;
        private CheckedMeshArtifact? AnimatedOutput(NmtMeshRow row, string format)
        {
            if (row.Art?.Animation is not { CheckedExports: { } exports } anim)
                return null;
            var bank = BankFor(row);
            if (bank is null || !ExportIndices(bank).Any())
                return null;
            int mask = 0;
            foreach (int index in ExportIndices(bank))
            {
                var key = bank.Bank.Clips[index].MediaId;
                int bit = key is null ? -1 : Array.IndexOf(exports.BitOrder, key);
                if (bit < 0)
                    return null;
                mask |= 1 << bit;
            }

            return exports.Selections.GetValueOrDefault(mask.ToString(System.Globalization.CultureInfo.InvariantCulture))?.GetValueOrDefault(_oneShot ? "oneShot" : "cycle")?.GetValueOrDefault(format);
        }

        private async Task SaveAnimatedAsync(CheckedMeshArtifact artifact, string path, bool replace, CancellationToken token)
        {
            var bytes = await CheckedMeshOutput.ReadAsync(Path.Combine(_root, "neversoft-mesh-art"), artifact, token);
            await StagedStreamExport.WriteGeneratedAsync(path, (stream, cancel) => stream.WriteAsync(bytes, cancel).AsTask(), overwrite: replace, cancellationToken: token);
        }

        private static NumberBox Number(double min, double max, double value, double step) => new()
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            SmallChange = step,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
        };
        private void Panel()
        {
            if (_updating || _closed)
                return;
            _options.Children.Clear();
            var row = Current;
            switch (_modes.SelectedItem is { } selected ? _modes.Items.IndexOf(selected) : -1)
            {
                case 0:
                    AnimationsPanel(row);
                    break;
                case 1:
                    _options.Children.Add(Label("Display settings", "ExploreSectionHeadingStyle"));
                    _options.Children.Add(_previewWire);
                    if (row is not null)
                        _options.Children.Add(Label("No source visibility groups."));
                    break;
                case 3:
                    _options.Children.Add(_previewCapture);
                    _options.Children.Add(Label("Render settings", "ExploreSectionHeadingStyle"));
                    foreach (var(name, box)in new[]
                    {
                        ("Size", _size),
                        ("Azimuth", _azimuth),
                        ("Elevation", _elevation),
                        ("GIF FPS", _fps)
                    }

                    )
                    {
                        box.Header = name;
                        _options.Children.Add(box);
                    }

                    _azimuth.PlaceholderText = "Auto";
                    _options.Children.Add(_five);
                    foreach (var gif in new[]
                    {
                        false,
                        true
                    }

                    )
                    {
                        var button = new Button
                        {
                            Content = gif ? "Render GIF" : "Render PNG",
                            IsEnabled = _job is null && (row is not null || _checked.Count > 1) && (!gif || row?.Art?.Animation is not null || _checked.Count > 1)
                        };
                        button.Click += (_, _) => Start(t => RenderAsync(gif, t));
                        _options.Children.Add(button);
                    }

                    break;
                default:
                    _options.Children.Add(Label("Output format", "ExploreSectionHeadingStyle"));
                    _options.Children.Add(_glb);
                    _options.Children.Add(_blend);
                    _options.Children.Add(_include);
                    _options.Children.Add(_convert);
                    break;
            }

            Sync();
        }

        private void Start(Func<CancellationToken, Task> work)
        {
            if (_job is null)
                _working = RunAsync(work);
        }

        private async Task RunAsync(Func<CancellationToken, Task> work)
        {
            using var owner = _job = new CancellationTokenSource();
            var scope = _scope;
            _errors.Clear();
            _feedback.Text = "";
            _progress.Value = 0;
            _progress.Maximum = Math.Max(1, _checked.Count);
            _cancel.Visibility = _progress.Visibility = Visibility.Visible;
            Panel();
            try
            {
                await work(owner.Token);
            }
            catch (OperationCanceledException)when (owner.IsCancellationRequested)
            {
                if (ReferenceEquals(_scope, scope))
                    _feedback.Text = "Canceled · completed files retained.";
            }
            catch (Exception e)
            {
                if (ReferenceEquals(_scope, scope))
                {
                    _errors.Add(e.Message);
                    _feedback.Text = e.Message;
                }
            }
            finally
            {
                _job = null;
                _cancel.Visibility = _progress.Visibility = Visibility.Collapsed;
                Panel();
            }
        }

        private static Task CopyAsync(string source, string destination, bool replace, CancellationToken token) => StagedStreamExport.WriteGeneratedAsync(destination, async (output, cancel) =>
        {
            var bytes = await ReadAsync(source, cancel);
            await output.WriteAsync(bytes, cancel);
        }, overwrite: replace, cancellationToken: token);
        private async Task ConvertAsync(CancellationToken token)
        {
            var formats = new List<string>();
            if (_glb.IsChecked == true)
                formats.Add("glb");
            if (_blend.IsChecked == true)
                formats.Add("blend");
            var rows = _rows.Where(r => _checked.Contains(r.Reference)).ToArray();
            var tasks = new List<(NmtMeshRow Row, string Name, string? Path, CheckedMeshArtifact? Animated, int[]? Clips)>();
            foreach (var row in rows)
                foreach (var format in formats)
                {
                    if (_include.Visibility == Visibility.Visible && _include.IsChecked == true)
                    {
                        if (ExportTracks(row, format) is { } tracks)
                            tasks.Add((row, SkaterOutput, null, null, tracks));
                        else if (AnimatedOutput(row, format)is { } output)
                            tasks.Add((row, output.File, null, output, null));
                        else
                            _errors.Add(row.DisplayName + " · No matching " + format + " mesh output.");
                    }
                    else if (row.File.Outputs.TryGetValue(format, out var file) && file.Path is not null)
                        tasks.Add((row, file.Name, Path.Combine(_root, "neversoft-mesh", file.Path), null, null));
                    else
                        _errors.Add(row.DisplayName + " · No " + format + " output.");
                }

            if (tasks.Count == 0)
                return;
            string? folder = null, name = null;
            if (tasks.Count == 1)
            {
                var ext = Path.GetExtension(tasks[0].Name);
                name = await _gallery._picker.PickSaveFileAsync(tasks[0].Name, ext, [ext], token);
                if (name is null)
                    return;
            }
            else
            {
                folder = await _gallery._picker.PickFolderAsync();
                if (folder is null)
                    return;
            }

            int saved = 0;
            _progress.Maximum = tasks.Count;
            foreach (var item in tasks)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var destination = name ?? Path.Combine(folder!, item.Name);
                    if (item.Clips is { } tracks)
                        await SaveSkaterAsync(item.Row, tracks, destination, name is not null, token);
                    else if (item.Animated is { } animation)
                        await SaveAnimatedAsync(animation, destination, name is not null, token);
                    else
                        await CopyAsync(item.Path!, destination, name is not null, token);
                    saved++;
                    item.Row.SetStatus("Done");
                }
                catch (Exception e)when (e is IOException or UnauthorizedAccessException)
                {
                    _errors.Add(item.Name + " · " + e.Message);
                    item.Row.SetStatus("Failed");
                }

                _progress.Value++;
                _feedback.Text = $"{saved} output files · {_errors.Count} failed";
            }
        }

        private async Task RenderAsync(bool gif, CancellationToken token)
        {
            var selected = Current;
            var rows = _checked.Count > 1 ? _rows.Where(r => _checked.Contains(r.Reference)).ToArray() : selected is null ? [] : [selected];
            if (rows.Length == 0)
                return;
            int size = (int)_size.Value, fps = (int)_fps.Value;
            float azimuth = double.IsNaN(_azimuth.Value) ? -90 : (float)_azimuth.Value, elevation = (float)_elevation.Value;
            (string Suffix, float Azimuth, float Elevation)[] angles = !gif && _five.IsChecked == true ? [("_front_left", -45, 20), ("_front_right", 45, 20), ("_rear_right", 135, 20), ("_rear_left", -135, 20), ("_top", -45, 75)] : [("", azimuth, elevation)];
            string ext = gif ? ".gif" : ".png";
            string? folder = null, name = null;
            if (rows.Length * angles.Length == 1)
            {
                name = await _gallery._picker.PickSaveFileAsync(Path.GetFileNameWithoutExtension(rows[0].DisplayName) + ext, gif ? "GIF image" : "PNG image", [ext], token);
                if (name is null)
                    return;
            }
            else
            {
                folder = await _gallery._picker.PickFolderAsync();
                if (folder is null)
                    return;
            }

            _progress.Maximum = rows.Length * angles.Length;
            int saved = 0;
            await using var capture = new NativeSceneCapture();
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                int? active = row.Reference == Skater ? BankFor(row)?.Active : null;
                var bytes = await PreviewBytesAsync(row, active, token);
                var surfaces = row.File.Format == "PSX"
                    ? await Task.Run(() => PsxSurfaces.Read(bytes, row.PathLabel, token), token) : null;
                var model = surfaces?.Document ?? SceneGlbImporter.Read(bytes, row.PathLabel, cancellationToken: token);
                var surfaceAnimation = _surfaces.Freeze(surfaces);
                double surfaceTime = surfaces?.Timeline is not null && row == selected
                    ? _preview.View.Snapshot.PresentationTimeSeconds : 0;
                int clip = row == selected && _preview.View.CaptureState().ClipIndex is { } index && index < model.Animations.Count ? index : 0;
                if (gif && (row.Art?.Animation is not { } animation || animation.Clips.Length == 0))
                {
                    _errors.Add(row.DisplayName + " · No animated clip.");
                    continue;
                }

                double duration = gif && model.Animations.Count > 0
                    ? model.Animations[clip].DurationSeconds ?? row.Art!.Animation!.Clips[clip].DurationSeconds
                    : 0;
                int frames = Math.Max(1, (int)Math.Ceiling(duration * fps));
                foreach (var angle in angles)
                {
                    var file = Path.GetFileNameWithoutExtension(row.DisplayName) + angle.Suffix + ext;
                    try
                    {
                        await StagedStreamExport.WriteGeneratedAsync(name ?? Path.Combine(folder!, file), async (stream, cancel) =>
                        {
                            using var random = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                            var encoder = await BitmapEncoder.CreateAsync(gif ? BitmapEncoder.GifEncoderId : BitmapEncoder.PngEncoderId, random);
                            var direction = new Vector3(MathF.Cos(angle.Azimuth * MathF.PI / 180) * MathF.Cos(angle.Elevation * MathF.PI / 180), MathF.Sin(angle.Elevation * MathF.PI / 180), MathF.Sin(angle.Azimuth * MathF.PI / 180) * MathF.Cos(angle.Elevation * MathF.PI / 180));
                            var up = MathF.Abs(direction.Y) > .9999 ? Vector3.UnitZ : Vector3.UnitY;
                            var appearance = new NativeSceneAppearance(new CameraPose(direction * 4, -direction, up), CameraLens.Perspective(MathF.PI / 3, .001f, 10000f), new Vector3(.025f), Vector3.Normalize(new Vector3(-1, 2, 1)), 1f, new Vector3(.45f), _preview.RenderControls.Wireframe);
                            for (int i = 0; i < frames; i++)
                            {
                                cancel.ThrowIfCancellationRequested();
                                var request = new NativeSceneCaptureRequest(size, size, appearance)
                                {
                                    ClipIndex = model.Animations.Count > 0 ? clip : null,
                                    AnimationLayers = surfaces?.Timeline is null ? null : [],
                                    TimeSeconds = surfaceTime + (double)i / fps,
                                    FrameFromRestPose = true,
                                    FrameCamera = (bounds, aspect) => bounds is { } b ? CameraFraming.Perspective(b, direction, up, MathF.PI / 3, aspect, minimumRadius: .01) : new CameraFrame(appearance.Camera, appearance.Lens, aspect)
                                };
                                var image = await capture.CaptureAsync(_ => Task.FromResult(new NativeSceneInput(model, model.DefaultSceneIndex)
                                {
                                    SurfaceAnimation = surfaceAnimation
                                }), request, cancel);
                                encoder.SetPixelData(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight, (uint)size, (uint)size, 96, 96, image.Pixels.ToArray());
                                if (gif)
                                {
                                    var properties = new BitmapPropertySet
                                    {
                                        ["/grctlext/Delay"] = new BitmapTypedValue((ushort)Math.Max(1, Math.Round(100.0 / fps)), PropertyType.UInt16)
                                    };
                                    await encoder.BitmapProperties.SetPropertiesAsync(properties);
                                }

                                if (i + 1 < frames)
                                    await encoder.GoToNextFrameAsync();
                            }

                            await encoder.FlushAsync();
                            random.Seek(0);
                            using var generated = random.AsStreamForRead();
                            await generated.CopyToAsync(stream, cancel);
                        }, overwrite: name is not null, cancellationToken: token);
                        saved++;
                    }
                    catch (Exception e)when (!token.IsCancellationRequested)
                    {
                        _errors.Add(file + " · " + e.Message);
                    }

                    _progress.Value++;
                    _feedback.Text = $"{saved} images · {_errors.Count} skipped";
                }
            }

            _feedback.Text = $"{saved} images · {_errors.Count} skipped";
        }
    }
}
