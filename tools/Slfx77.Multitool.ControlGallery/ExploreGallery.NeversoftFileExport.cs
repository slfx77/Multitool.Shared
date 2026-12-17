// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class NeversoftFilesPane
    {
        private readonly CheckBox _convertTextures = new() { Content = "Convert textures to PNG" };
        private readonly CheckBox _keepBmp = new() { Content = "Keep BMP originals", IsChecked = true };
        private readonly CheckBox _convertImages = new() { Content = "Convert RLE bitmaps to PNG" };
        private readonly CheckBox _convertSounds = new() { Content = "Convert sounds to WAV" };
        private readonly TextBlock _summary = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _scopeNote = Label("Checking a texture selects the entire PSX file. Use Save PNG in Preview for one texture.", "ExploreMetadataStyle");
        private readonly CancellationTokenSource _lifetime = new();
        private Task _saving = Task.CompletedTask;
        private PsxSurfaces? _renderSource;

        private FrameworkElement ExtractionPanel()
        {
            _expand.Click += (_, _) => Sync();
            _convertTextures.Click += (_, _) => SyncOptions();
            _convertSounds.Click += (_, _) => Sync();
            _rate.Header = "Extraction rate";
            AutomationProperties.SetAutomationId(_extract, "Nmt.Files.Extract");
            return Scroll(Column(_summary, _expand, _convertTextures, _keepBmp, _scopeNote, _convertImages, _convertSounds, _rate, _bankMembers,
                ToolBar(_extract, Command("Select none", () => Mark(_checked.ToArray(), false)), Command("Cancel", () => _job?.Cancel())), _feedback));
        }

        private CdEntry[] SelectedFiles()
        {
            var expand = _expand.IsChecked == true;
            var rows = new List<CdEntry>();
            foreach (var tile in _checked)
            {
                if (expand && tile.Reference.Kind == "Archive")
                    rows.AddRange(_all.Where(t => t.Reference.Parent == tile.Reference.Path).Select(t => t.Reference));
                else rows.Add(tile.Reference);
            }
            return rows.DistinctBy(r => r.Path).ToArray();
        }

        private void SyncOptions()
        {
            static Visibility Show(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;
            _summary.Text = _checked.Count == 0 ? "Check files to choose extraction settings." : $"{_checked.Count} selected";
            _expand.Visibility = Show(_checked.Any(t => t.Reference.Kind == "Archive"));
            var files = SelectedFiles();
            var textures = files.Any(row => row.Textures is { Length: > 0 });
            var bmp = files.Any(row => row.Kind == "Texture");
            _convertTextures.Visibility = Show(textures || bmp);
            _keepBmp.Visibility = Show(bmp && _convertTextures.IsChecked == true);
            _scopeNote.Visibility = Show(textures);
            _convertImages.Visibility = Show(files.Any(row => row.Kind == "Image"));
            var audio = files.Any(row => row.Sounds is { Length: > 0 });
            _convertSounds.Visibility = Show(audio);
            _rate.Visibility = Show(audio && _convertSounds.IsChecked == true);
            RefreshBanks(files);
        }

        private async Task ExportAsync()
        {
            using var job = _job = new CancellationTokenSource();
            Sync();
            try
            {
                var rows = SelectedFiles().Select(WithWidth).ToArray();
                string scope = _root;
                bool textures = _convertTextures.IsChecked == true, bmp = textures && _keepBmp.IsChecked != true;
                bool images = _convertImages.IsChecked == true, sounds = _convertSounds.IsChecked == true;
                int rate = Rates[Math.Max(0, _rate.SelectedIndex)];
                var selectedSounds = rows.Where(r => r.Sounds is { Length: > 0 })
                    .ToDictionary(r => r.Path, r => IncludedSounds(r).ToArray());
                var directory = await _gallery._picker.PickFolderAsync();
                if (directory is null) return;
                int saved = 0, skipped = 0;
                var token = job.Token;
                async Task Write(string name, ReadOnlyMemory<byte> bytes)
                {
                    token.ThrowIfCancellationRequested();
                    if (await SaveOriginalAsync(directory, name, bytes, false, token)) saved++;
                    else skipped++;
                    _feedback.Text = $"{saved} extracted · {skipped} skipped";
                }

                foreach (var row in rows)
                {
                    token.ThrowIfCancellationRequested();
                    string path = row.Path[(scope.Length + 1)..].Replace(".pre/", "/", StringComparison.Ordinal);
                    string stem = Path.ChangeExtension(path, null);
                    if (textures && row.Textures is { Length: > 0 } parts)
                    {
                        foreach (var part in parts)
                            await Write(stem + "_" + part.Id + ".png", await Task.Run(() =>
                                PngExporter.Encode(DecodeTexture(_data.AsSpan(row.Offset, row.Size), part, token), token), token));
                    }
                    else if ((bmp && row.Kind == "Texture") || (images && row.Kind == "Image"))
                        await Write(stem + ".png", await Task.Run(() => PngExporter.Encode(Decode(row, token), token), token));
                    else if (sounds && selectedSounds.TryGetValue(row.Path, out var bank))
                    {
                        foreach (var part in bank)
                            await Write(stem + "/" + part.Name, DecodeSound(row, part, rate, out _));
                    }
                    else await Write(path, _data.AsMemory(row.Offset, row.Size));
                }
            }
            catch (OperationCanceledException) when (job.IsCancellationRequested) { _feedback.Text = "Canceled"; }
            catch (Exception e) { _feedback.Text = e.Message; }
            finally { _job = null; Sync(); }
        }

        private void SaveBytes(string file, ReadOnlyMemory<byte> bytes) =>
            Save(file, (stream, token) => stream.WriteAsync(bytes, token).AsTask());

        private void Save(string file, Func<Stream, CancellationToken, Task> write)
        {
            if (!_closed && _saving.IsCompleted) _saving = SaveAsync(file, write, _focus, _lifetime.Token);
        }

        private async Task SaveAsync(string file, Func<Stream, CancellationToken, Task> write, CdTile? tile, CancellationToken token)
        {
            try
            {
                var ext = Path.GetExtension(file);
                var path = await _gallery._picker.PickSaveFileAsync(file, ext, [ext], token);
                if (path == null) return;
                await StagedStreamExport.WriteGeneratedAsync(path, write, overwrite: true, cancellationToken: token);
                if (!_closed && _focus == tile) _info.Text = "Saved " + Path.GetFileName(path);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { if (!_closed && _focus == tile) _info.Text = e.Message; }
        }

        private FrameworkElement FourViewsPanel()
        {
            var size = new NumberBox { Header = "Side length (px)", Minimum = 64, Maximum = 4096, SmallChange = 64,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, Value = 512 };
            var save = Command("Save four views", () =>
            {
                if (_renderSource is not { } source || _focus == null) return;
                int side = double.IsFinite(size.Value) ? (int)Math.Clamp(size.Value, 64, 4096) : 512;
                var name = Path.GetFileNameWithoutExtension(_focus.DisplayName);
                var animation = _surfaces.Freeze(source);
                var time = _scene.View.Snapshot.PresentationTimeSeconds;
                bool wire = _scene.RenderControls.Wireframe;
                Save(name + "-views.zip", async (stream, token) =>
                {
                    using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
                    await using var capture = new NativeSceneCapture();
                    var doc = source.Document;
                    foreach (var angle in new[] { 45, 135, 225, 315 })
                    {
                        token.ThrowIfCancellationRequested();
                        float radians = angle * MathF.PI / 180;
                        var eye = Vector3.Normalize(new Vector3(MathF.Cos(radians), MathF.Sqrt(.5f), MathF.Sin(radians)));
                        var appearance = new NativeSceneAppearance(new CameraPose(eye * 4, -eye, Vector3.UnitY),
                            CameraLens.Perspective(MathF.PI / 3, .001f, 10000f), new Vector3(.025f),
                            Vector3.Normalize(new Vector3(-1, 2, 1)), 1f, new Vector3(.45f), wire);
                        var request = new NativeSceneCaptureRequest(side, side, appearance)
                        {
                            AnimationLayers = source.Timeline == null ? null : [],
                            TimeSeconds = time, FrameFromRestPose = true,
                            FrameCamera = (bounds, aspect) => bounds is { } b
                                ? CameraFraming.Perspective(b, eye, Vector3.UnitY, MathF.PI / 3, aspect, minimumRadius: .01)
                                : new CameraFrame(appearance.Camera, appearance.Lens, aspect)
                        };
                        var image = await capture.CaptureAsync(_ => Task.FromResult(new NativeSceneInput(doc, doc.DefaultSceneIndex)
                            { SurfaceAnimation = animation }), request, token);
                        using var entry = archive.CreateEntry($"{name}-{angle:D3}.png", CompressionLevel.NoCompression).Open();
                        await entry.WriteAsync(PngExporter.Encode(image, token), token);
                    }
                });
            });
            AutomationProperties.SetAutomationId(save, "Nmt.Files.FourViews");
            return Column(size, save);
        }
    }
}
