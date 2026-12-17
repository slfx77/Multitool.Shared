// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery
{
    internal sealed partial class ExploreGallery
    {
        private sealed partial class BethesdaMapSample
        {
            private sealed partial class Atlas
            {
                private readonly Direct3D12Graphics _graphics = new();
                private readonly NativeScenePreview _scene = new() { AutomationPrefix = "Map.Terrain", Visibility = Visibility.Collapsed };
                private readonly NativeScenePresenter _presenter;
                private Task _painting = Task.CompletedTask, _presenting = Task.CompletedTask;
                private CancellationTokenSource? _paintJob, _sceneJob;
                private byte[]? _pixels, _shown;

                private void ResetTerrain()
                {
                    _paintJob?.Cancel();
                    _sceneJob?.Cancel();
                    _pixels = _shown = null;
                    _raster?.Dispose();
                    _raster = null;
                    _presenting = ClearAsync(_presenting);
                    SetMode();

                    async Task ClearAsync(Task previous)
                    {
                        await previous;
                        if (!_closed) await _presenter.ClearAsync();
                    }
                }

                private void Repaint()
                {
                    _paintJob?.Cancel();
                    if (_input == null || _closed) return;
                    var style = new TerrainStyle(_palette.SelectedIndex, _hour.Value, _lighting.IsOn,
                        _vertex.IsChecked == true, _hill.IsChecked == true);
                    _paintJob = new CancellationTokenSource();
                    _painting = ColorAsync(_painting, _paintJob, _input, style, Math.Max(0, _layer.SelectedIndex),
                        _water.IsChecked == true, _nav.IsChecked == true);
                }

                private async Task ColorAsync(Task previous, CancellationTokenSource job, WorldExportInput input,
                    TerrainStyle style, int layer, bool water, bool nav)
                {
                    var token = job.Token;
                    try
                    {
                        await previous;
                        await Task.Delay(55, token);
                        var bytes = await Task.Run(() =>
                        {
                            var rgb = input.Paint(layer, water, nav, false, false, style, token).Rgb;
                            var rgba = new byte[rgb.Length / 3 * 4];
                            for (int i = 0, j = 0; i < rgb.Length; i += 3, j += 4)
                            {
                                rgba[j] = rgb[i];
                                rgba[j + 1] = rgb[i + 1];
                                rgba[j + 2] = rgb[i + 2];
                                rgba[j + 3] = 255;
                            }
                            return rgba;
                        }, token);
                        token.ThrowIfCancellationRequested();
                        _pixels = bytes;
                        _raster?.Dispose();
                        _raster = null;
                        SetMode();
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                    catch (Exception ex) { if (!token.IsCancellationRequested) _status.Text = ex.Message; }
                    finally
                    {
                        if (_paintJob == job) _paintJob = null;
                        job.Dispose();
                    }
                }

                private void ShowTerrain()
                {
                    if (_area == null || _input == null || _pixels == null || _closed || _shown == _pixels) return;
                    _sceneJob?.Cancel();
                    _shown = _pixels;
                    _sceneJob = new CancellationTokenSource();
                    _presenting = PresentAsync(_presenting, _sceneJob, _area, _input, _pixels);
                }

                private async Task PresentAsync(Task previous, CancellationTokenSource job, WorldArea area,
                    WorldExportInput input, byte[] pixels)
                {
                    var token = job.Token;
                    try
                    {
                        await previous;
                        token.ThrowIfCancellationRequested();
                        _status.Text = "Preparing sampled landscape…";
                        var shown = await _presenter.TryShowAsync(cancel => Task.Run<NativeScenePresentation?>(() =>
                        {
                            var glb = BuildTerrain(area, input, pixels, cancel);
                            var doc = SceneGlbImporter.Read(glb, area.Editor, cancellationToken: cancel);
                            return new NativeScenePresentation(doc, doc, (bounds, aspect) =>
                                FrameReviewModel(bounds, aspect, [-.2f, .9f, .7f]), doc.DefaultSceneIndex);
                        }, cancel), snapshot: null, cancellationToken: token);
                        token.ThrowIfCancellationRequested();
                        _status.Text = shown ? "Sampled terrain · Orbit, zoom or save a render. Use 2D Map for placed references." :
                            "3D unavailable for this landscape. Choose 2D Map to inspect cells.";
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                    catch (Exception ex) { if (!token.IsCancellationRequested) _status.Text = ex.Message; }
                    finally
                    {
                        if (_sceneJob == job) _sceneJob = null;
                        job.Dispose();
                    }
                }

                // The review data samples eight elevations per cell. Keep aspect, omit holes and
                // cap the overview mesh independently of the full-resolution color layer.
                private static byte[] BuildTerrain(WorldArea area, WorldExportInput data, byte[] rgba, CancellationToken token,
                    WorldCell? cell = null)
                {
                    var land = data.Land;
                    var rect = land;
                    if (cell is { X: int cx, Y: int cy })
                    {
                        if (cell.World != area.Id || cx < land.X0 || cx > land.X1 || cy < land.Y0 || cy > land.Y1)
                            throw new InvalidOperationException("Select an exterior cell in the active landscape.");
                        rect = new Worlds.ReviewGrid(cx, cx, cy, cy);
                    }
                    int width = rect.Width * 8, height = rect.Height * 8;
                    int sourceWidth = land.Width * 8, sourceHeight = land.Height * 8;
                    int left = 8 * (rect.X0 - land.X0), top = 8 * (land.Y1 - rect.Y1);
                    int nx = Math.Min(width, 256), ny = Math.Min(height, 256);
                    var heightmap = data.Layers[0];
                    var positions = new List<Vector3>();
                    var uv = new List<Vector2>();
                    (Vector3 P, Vector2 UV, bool Valid) Sample(int x, int y)
                    {
                        var coord = new Vector2((float)x / nx, (float)y / ny);
                        int i = 4 * (Math.Min(sourceHeight - 1, top + y * height / ny) * sourceWidth +
                            Math.Min(sourceWidth - 1, left + x * width / nx));
                        var z = (float)((area.Low + heightmap[i] * (area.High - area.Low) / 255) / 4096);
                        return (new Vector3((coord.X - .5f) * rect.Width, z, (coord.Y - .5f) * rect.Height),
                            coord, heightmap[i + 2] != 0);
                    }
                    void Triangle((Vector3 P, Vector2 UV, bool Valid) a, (Vector3 P, Vector2 UV, bool Valid) b,
                        (Vector3 P, Vector2 UV, bool Valid) c)
                    {
                        if (!a.Valid || !b.Valid || !c.Valid) return;
                        positions.Add(a.P); positions.Add(b.P); positions.Add(c.P);
                        uv.Add(a.UV); uv.Add(b.UV); uv.Add(c.UV);
                    }
                    for (int y = 0; y < ny; y++)
                    {
                        token.ThrowIfCancellationRequested();
                        for (int x = 0; x < nx; x++)
                        {
                            var a = Sample(x, y);
                            var b = Sample(x + 1, y);
                            var c = Sample(x, y + 1);
                            var d = Sample(x + 1, y + 1);
                            Triangle(a, c, b);
                            Triangle(b, c, d);
                        }
                    }
                    if (positions.Count == 0) throw new InvalidDataException("No contiguous landscape samples in this worldspace.");
                    var model = ModelRoot.CreateModel();
                    model.DefaultScene = model.UseScene(0);
                    var mesh = model.CreateMesh(area.Editor);
                    model.DefaultScene.CreateNode(area.Name).Mesh = mesh;
                    var primitive = mesh.CreatePrimitive();
                    var material = model.CreateMaterial(area.Editor);
                    material.InitializeUnlit();
                    material.DoubleSided = true;
                    primitive.Material = material;
                    if (cell != null)
                    {
                        var patch = new byte[width * height * 4];
                        for (int y = 0; y < height; y++)
                            Array.Copy(rgba, 4 * ((top + y) * sourceWidth + left), patch, 4 * y * width, 4 * width);
                        rgba = patch;
                    }
                    var png = PngExporter.Encode(new DecodedImage(width, height, rgba), token);
                    material.FindChannel("BaseColor")!.Value.SetTexture(0, model.UseImage(new MemoryImage(png)),
                        ws: TextureWrapMode.CLAMP_TO_EDGE, wt: TextureWrapMode.CLAMP_TO_EDGE,
                        min: TextureMipMapFilter.NEAREST, mag: TextureInterpolationFilter.NEAREST);
                    void Attribute<T>(string key, List<T> values, DimensionType type) where T : unmanaged
                    {
                        token.ThrowIfCancellationRequested();
                        var view = model.UseBufferView(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(values)).ToArray(),
                            target: BufferMode.ARRAY_BUFFER);
                        var accessor = model.CreateAccessor();
                        accessor.SetVertexData(view, 0, values.Count, new AttributeFormat(type, EncodingType.FLOAT, false));
                        primitive.SetVertexAccessor(key, accessor);
                    }
                    Attribute("POSITION", positions, DimensionType.VEC3);
                    Attribute("TEXCOORD_0", uv, DimensionType.VEC2);
                    return model.WriteGLB().ToArray();
                }
            }
        }
    }
}
