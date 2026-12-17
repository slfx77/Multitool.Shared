// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class CartridgePane
    {
        private sealed partial class TerrainPane
        {
            private readonly LevelRenderOptions _options = new("Maps.GBA");
            private readonly Button _render = new() { Content = "Export render as PNG" };
            private readonly Button _test = new() { Content = "Preview render" };
            private readonly Button _cancel = new() { Content = "Cancel", Visibility = Visibility.Collapsed };
            private readonly Image _sample = new() { MaxHeight = 160, Visibility = Visibility.Collapsed };
            private readonly TextBlock _scope = Label("", "ExploreMetadataStyle");
            private CancellationTokenSource? _job;
            private int _revision;

            private StackPanel RenderPanel()
            {
                AutomationProperties.SetAutomationId(_render, "Maps.GBA.Render");
                AutomationProperties.SetAutomationId(_test, "Maps.GBA.Test");
                AutomationProperties.SetAutomationId(_scope, "Maps.GBA.Scope");
                _options.Changed += ResetRender;
                _test.Click += (_, _) => StartRender(true);
                _render.Click += (_, _) => StartRender(false);
                _cancel.Click += (_, _) => _job?.Cancel();
                return Column(_options.Panel, _test, _sample, _scope, _render, _cancel);
            }

            public void ResetRender()
            {
                _revision++;
                _sample.Visibility = Visibility.Collapsed;
                _sample.Source = null;
                UpdateRender(_owner._writing.IsCompleted);
            }

            public void UpdateRender(bool available)
            {
                UpdateConversion();
                int count = _owner._checked.Count;
                _scope.Text = count > 1
                    ? $"{count} checked levels · ZIP. Only the current level uses its display overrides. Other levels use the default rails."
                    : $"{_owner._selected?.DisplayName} · Current level. Check two or more for a ZIP.";
                _render.Content = count > 1 ? $"Export {count} renders as ZIP" : "Export render as PNG";
                _render.IsEnabled = _test.IsEnabled = available && Showing && _options.Valid && _owner._selected is not null;
            }

            private void StartRender(bool preview)
            {
                if (!_owner._writing.IsCompleted || !Showing || !_options.Valid || _owner._selected is not { } row) return;
                // Match LevelsTab.RenderPngAsync. Freeze the selection and settings before the picker opens.
                CartridgeRow[] rows = !preview && _owner._checked.Count > 1
                    ? _owner._rows.Where(_owner._checked.Contains).ToArray() : [row];
                _owner._writing = RenderAsync(rows, row, preview);
            }

            private async Task RenderAsync(CartridgeRow[] rows, CartridgeRow current, bool preview)
            {
                int revision = _revision;
                var view = _options.View;
                bool walls = _walls.IsChecked == true, tint = _tint.IsChecked == true;
                bool entities = _entities.IsChecked == true, rails = _rails.IsChecked == true;
                using var job = CancellationTokenSource.CreateLinkedTokenSource(_owner._lifetime.Token);
                _job = job;
                var token = job.Token;
                _owner.DisableExportButtons();
                _cancel.Visibility = Visibility.Visible;
                void Status(string message)
                {
                    if (!_owner._lifetime.IsCancellationRequested) _owner._result.Text = message;
                }

                string Name(CartridgeRow row) => row.Level.States[0].Stem + view.Suffix + ".png";
                async Task<byte[]> Draw(CartridgeRow row, CancellationToken cancel)
                {
                    bool selected = row == current;
                    var plan = preview ? view with { Size = Math.Min(view.Size, 480) } : view;
                    var (doc, request) = await Task.Run(() =>
                    {
                        var plane = row.Level.States[0].Art;
                        var model = new AdvanceTerrainModel(row.Level, _owner.Decode(plane, cancel), _owner.Read(plane),
                            selected && walls, selected && entities, !selected || rails, cancel);
                        var bytes = model.BuildGlb(row.Level.Name, selected && tint, cancel);
                        var scene = SceneGlbImporter.Read(bytes, row.Level.States[0].Stem + ".glb", cancellationToken: cancel);
                        return (scene, plan.Frame(scene, cancel));
                    }, cancel);
                    await using var capture = new NativeSceneCapture();
                    var image = await capture.CaptureAsync(_ => Task.FromResult(new NativeSceneInput(doc, doc.DefaultSceneIndex)),
                        request, cancel);
                    return await Task.Run(() => PngExporter.WritePngToMemory(request.Width, request.Height, image.Pixels.ToArray()), cancel);
                }

                try
                {
                    if (preview)
                    {
                        Status("Preparing preview…");
                        using var png = new MemoryStream(await Draw(current, token));
                        using var input = png.AsRandomAccessStream();
                        var bitmap = new BitmapImage();
                        await bitmap.SetSourceAsync(input);
                        token.ThrowIfCancellationRequested();
                        if (revision != _revision)
                        {
                            Status("");
                            return;
                        }
                        _sample.Source = bitmap;
                        _sample.Visibility = Visibility.Visible;
                        AutomationProperties.SetName(_sample, current.DisplayName + " render preview");
                        Status(Name(current) + $" · {view.Size} px long edge");
                        return;
                    }
                    bool batch = rows.Length > 1;
                    var path = await _owner._gallery._picker.PickSaveFileAsync(
                        batch ? $"THPS2{view.Suffix}.zip" : Name(current), batch ? "ZIP archive" : "PNG image",
                        [batch ? ".zip" : ".png"], token);
                    if (path is null) return;
                    Status(batch ? $"Rendering {rows.Length} levels…" : $"Rendering {current.DisplayName}…");
                    await StagedStreamExport.WriteGeneratedAsync(path, async (output, cancel) =>
                    {
                        if (!batch)
                        {
                            await output.WriteAsync(await Draw(current, cancel), cancel);
                            return;
                        }
                        using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
                        foreach (var row in rows)
                        {
                            cancel.ThrowIfCancellationRequested();
                            var png = await Draw(row, cancel);
                            using var stream = archive.CreateEntry(Name(row), CompressionLevel.NoCompression).Open();
                            await stream.WriteAsync(png, cancel);
                        }
                    }, overwrite: true, cancellationToken: token);
                    Status("Saved " + Path.GetFileName(path));
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { Status("Canceled."); }
                catch (Exception ex) { Status(ex.Message); }
                finally
                {
                    _job = null;
                    _cancel.Visibility = Visibility.Collapsed;
                    _owner.RestoreExportButtons();
                }
            }
        }
    }
}
