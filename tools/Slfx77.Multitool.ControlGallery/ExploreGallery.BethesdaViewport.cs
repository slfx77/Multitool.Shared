// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Images;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class BethesdaMapSample
    {
        private sealed partial class Atlas
        {
            private readonly CanvasControl _canvas = new() { IsTabStop = true };
            private readonly CanvasTextFormat _font = new() { FontSize = 11 };
            private readonly List<(double X, double Y, WorldPoint Point)> _hits = [];
            private readonly Slider _brightness = new() { Header = "Image brightness", Minimum = 25, Maximum = 100, Value = 100 };
            private readonly Slider _opacity = new() { Header = "Overlay opacity", Minimum = 10, Maximum = 100, Value = 100 };
            private readonly ComboBox _backing = Options("Map.Backing", "Image background", ["Charcoal", "Black", "Slate"]);
            private CanvasBitmap? _raster, _symbols;
            private byte[] _references = [];
            private Point? _drag;
            private double _zoom = 1, _scale = 1, _centerX, _centerY;
            private Task _saving = Task.CompletedTask;
            private Button? _cellExport;
            private bool _moved;

            private void SetupViewport()
            {
                AutomationProperties.SetName(_canvas, "World map");
                AutomationProperties.SetAutomationId(_canvas, "Map.Viewport");
                BindNavigation();
                _surface.Children.Add(_canvas);
                _canvas.CreateResources += (_, _) => ReleaseBitmaps();
                _canvas.Draw += (_, args) =>
                {
                    if (_closed || _area == null) return;
                    Draw(args.DrawingSession);
                    if (_cursor.HasValue) UpdateHover();
                };
                _canvas.PointerExited += (_, _) =>
                {
                    _cursor = null;
                    UpdateHover();
                };
                _canvas.PointerWheelChanged += (_, e) =>
                {
                    var p = e.GetCurrentPoint(_canvas);
                    Zoom(p.Properties.MouseWheelDelta > 0 ? ZoomStep : 1 / ZoomStep, p.Position);
                    e.Handled = true;
                };
                _canvas.PointerPressed += (_, e) =>
                {
                    var p = e.GetCurrentPoint(_canvas);
                    if (!p.Properties.IsLeftButtonPressed || _area == null) return;
                    _canvas.Focus(FocusState.Pointer);
                    _drag = p.Position;
                    _moved = false;
                    _canvas.CapturePointer(e.Pointer);
                };
                _canvas.PointerMoved += (_, e) =>
                {
                    if (_area == null) return;
                    var p = e.GetCurrentPoint(_canvas).Position;
                    _cursor = p;
                    if (_drag is { } last)
                    {
                        var dx = p.X - last.X;
                        var dy = p.Y - last.Y;
                        if (!_moved && dx * dx + dy * dy < 9) return;
                        _drag = p;
                        _moved = true;
                        _centerX -= dx / _scale;
                        _centerY += dy / _scale;
                        Invalidate();
                    }
                    UpdateHover();
                };
                _canvas.PointerCaptureLost += (_, _) => _drag = null;
                _canvas.PointerReleased += (_, e) =>
                {
                    if (_drag == null) return;
                    _drag = null;
                    _canvas.ReleasePointerCapture(e.Pointer);
                    if (_moved) return;
                    var pos = e.GetCurrentPoint(_canvas).Position;
                    if (Hit(pos) is { } point)
                        Inspect(_cell?.Interior == true ? _cell : CellAt(point.X, point.Y), point, false);
                    else if (_cell?.Interior != true && _coordinates.TryGetValue(GridAt(pos), out var cell))
                        Inspect(cell, null, false);
                    else DeselectPoint();
                };
                _brightness.ValueChanged += (_, _) => Invalidate();
                _opacity.ValueChanged += (_, _) => Invalidate();
                _backing.SelectionChanged += (_, _) => Invalidate();
            }

            private (int X, int Y) GridAt(Point point) =>
                ((int)Math.Floor(_centerX + (point.X - _canvas.ActualWidth / 2) / _scale),
                 (int)Math.Floor(_centerY - (point.Y - _canvas.ActualHeight / 2) / _scale));

            private void Fit()
            {
                if (_area == null) return;
                var rect = _area.Land ?? _area.Extent;
                _zoom = 1;
                _centerX = _cell?.Interior == true ? _room.X : rect.X0 + rect.Width / 2d;
                _centerY = _cell?.Interior == true ? _room.Y : rect.Y0 + rect.Height / 2d;
                Invalidate();
            }

            private void Zoom(double factor, Point? anchor = null)
            {
                var next = Math.Clamp(_zoom * factor, .2, 128);
                if (anchor is { } p)
                {
                    double delta = (1 - _zoom / next) / _scale;
                    _centerX += (p.X - _canvas.ActualWidth / 2) * delta;
                    _centerY -= (p.Y - _canvas.ActualHeight / 2) * delta;
                }
                _scale *= next / _zoom;
                _zoom = next;
                Invalidate();
            }

            private void Invalidate()
            {
                if (_closed) return;
                _zoomText.Text = $"{_zoom * 100:0}%";
                if (_active && _surface.Visibility == Visibility.Visible) _canvas.Invalidate();
            }

            private void Draw(CanvasDrawingSession drawing, bool exporting = false)
            {
                if (_area == null) return;
                double width = _canvas.ActualWidth, height = _canvas.ActualHeight;
                if (width <= 0 || height <= 0) return;
                var rect = _area.Land ?? _area.Extent;
                _scale = _cell?.Interior == true
                    ? Math.Min(Math.Max(1, width - 64) / _room.Width, Math.Max(1, height - 64) / _room.Height) * _zoom
                    : Math.Min(width / rect.Width, height / rect.Height) * _zoom;
                if (!exporting) _host._refreshGuide?.Invoke();
                var background = _backing.SelectedIndex switch
                {
                    1 => Color.FromArgb(255, 0, 0, 0),
                    2 => Color.FromArgb(255, 48, 65, 81),
                    _ => Color.FromArgb(255, 25, 27, 32)
                };
                drawing.Clear(background);
                _hits.Clear();
                _visibleReferences.Clear();
                float X(double x) => (float)(width / 2 + (x - _centerX) * _scale);
                float Y(double y) => (float)(height / 2 - (y - _centerY) * _scale);
                static Color Ink(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);
                byte alpha = (byte)Math.Round(255 * _opacity.Value / 100);
                var selected = Ink(alpha, 105, 216, 255);
                var text = Ink(255, 255, 255, 255);
                if (_cell?.Interior == true)
                {
                    foreach (var obj in _objects) ObjectPoint(obj, X(obj.X / 4096d), Y(obj.Y / 4096d));
                    if (_hits.Count == 0)
                        drawing.DrawText(_objects.Length == 0 ? "No sampled references in this interior." :
                            "No objects in view. Fit the map or check visibility and filters.", 18, 18, text, _font);
                    else DrawRoomLabels(drawing, width, height);
                    return;
                }
                if (_pixels != null)
                {
                    _raster ??= CanvasBitmap.CreateFromBytes(drawing.Device, _pixels, rect.Width * 8, rect.Height * 8,
                        DirectXPixelFormat.R8G8B8A8UIntNormalized);
                    drawing.DrawImage(_raster, new Rect(X(rect.X0), Y(rect.Y1 + 1), rect.Width * _scale, rect.Height * _scale),
                        _raster.Bounds, (float)_brightness.Value / 100, CanvasImageInterpolation.Linear);
                }
                if (_grid.IsChecked == true)
                {
                    var line = Ink(43, 168, 181, 197);
                    float step = (float)Math.Max(4, _scale);
                    for (float x = X(rect.X0) % step; x < width; x += step) drawing.DrawLine(x, 0, x, (float)height, line);
                    for (float y = Y(rect.Y0) % step; y < height; y += step) drawing.DrawLine(0, y, (float)width, y, line);
                }
                if (_models.IsChecked == true && _zoom >= 2)
                {
                    var visible = _inks.Select(p => _host._hidden.Contains(p.Key) ? (Color?)null : p.Value.Color).ToArray();
                    bool disabled = _disabled.IsChecked == true;
                    var data = _references.AsSpan();
                    bool selectedRef = uint.TryParse(_point?.Id, System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture, out var selectedId);
                    for (int i = 0; i < data.Length; i += 18)
                    {
                        if ((!disabled && data[i + 17] != 0) || visible[data[i + 16]] is not { } color) continue;
                        int px = BinaryPrimitives.ReadInt32LittleEndian(data[i..]), py = BinaryPrimitives.ReadInt32LittleEndian(data[(i + 4)..]);
                        var x = X(px / 4096d);
                        var y = Y(py / 4096d);
                        if (x < 0 || x >= width || y < 0 || y >= height) continue;
                        color.A = alpha;
                        drawing.FillRectangle(x - 1, y - 1, 2.5f, 2.5f, color);
                        _visibleReferences.Add((x, y, i));
                        if (selectedRef && BinaryPrimitives.ReadUInt32LittleEndian(data[(i + 12)..]) == selectedId)
                            drawing.DrawCircle(x, y, 6, selected, 2);
                    }
                }
                if (_showMarks.IsChecked == true && _area.Marks.Length > 0)
                {
                    if (_symbols == null)
                    {
                        using var stream = File.OpenRead(Path.Combine(_folder, "markers.png"));
                        var icons = ImageThumbnailDecoder.Decode(stream, 4096 * 4096, 4096, CancellationToken.None);
                        var bytes = icons.Pixels.ToArray();
                        for (int i = 0; i < bytes.Length; i += 4)
                        {
                            bytes[i] = (byte)(bytes[i] * 244 / 255);
                            bytes[i + 1] = (byte)(bytes[i + 1] * 190 / 255);
                            bytes[i + 2] = (byte)(bytes[i + 2] * 96 / 255);
                        }
                        _symbols = CanvasBitmap.CreateFromBytes(drawing.Device, bytes, icons.Width, icons.Height, DirectXPixelFormat.R8G8B8A8UIntNormalized);
                    }
                    foreach (var mark in _area.Marks)
                    {
                        var x = X(mark.X / 4096d);
                        var y = Y(mark.Y / 4096d);
                        if (x < -8 || x > width + 8 || y < -8 || y > height + 8) continue;
                        bool active = _point == mark;
                        float side = active ? 17 : 13;
                        var box = new Rect(x - side / 2, y - side / 2, side, side);
                        drawing.FillRectangle(box, Ink(alpha, 61, 42, 17));
                        double n = _symbols.Size.Height;
                        if (mark.Symbol >= 0 && (mark.Symbol + 1) * n <= _symbols.Size.Width)
                            drawing.DrawImage(_symbols, box, new Rect(n * mark.Symbol, 0, n, n), alpha / 255f, CanvasImageInterpolation.Linear);
                        if (active) drawing.DrawRectangle(box, selected, 2);
                        if (active || _names.IsChecked == true)
                        {
                            drawing.FillRectangle(x + 7, y - 10, mark.Name.Length * 6 + 6, 16, Ink(230, 23, 25, 27));
                            drawing.DrawText(mark.Name, x + 10, y - 10, text, _font);
                        }
                        _hits.Add((x, y, mark));
                    }
                }
                if (_cell is { X: int cx, Y: int cy })
                {
                    drawing.DrawRectangle(new Rect(X(cx), Y(cy + 1), _scale, _scale), selected, 2);
                    if (_zoom >= 4)
                        foreach (var obj in _objects) ObjectPoint(obj, X(obj.X / 4096d), Y(obj.Y / 4096d));
                }

                void ObjectPoint(WorldPoint obj, float x, float y)
                {
                    if (x < -4 || x > width + 4 || y < -4 || y > height + 4) return;
                    if (_models.IsChecked != true || _host._hidden.Contains(obj.Category) || (obj.Disabled && _disabled.IsChecked != true)) return;
                    var color = _inks.TryGetValue(obj.Category, out var category) ? category.Color : text;
                    color.A = alpha;
                    drawing.FillCircle(x, y, 4, color);
                    if (_point?.Id == obj.Id) drawing.DrawCircle(x, y, 6, selected, 2);
                    _hits.Add((x, y, obj));
                }
            }

            // Reserve the dots first. Labels that cannot fit remain available on hover and in Inspection.
            private void DrawRoomLabels(CanvasDrawingSession drawing, double width, double height)
            {
                var occupied = _hits.Select(h => new Rect(h.X - 6, h.Y - 6, 12, 12)).ToList();
                foreach (var (x, y, point) in _hits.OrderByDescending(h => h.Point == _point))
                {
                    using var label = new CanvasTextLayout(drawing.Device, point.Name, _font, 4096, 20);
                    double w = Math.Ceiling(label.LayoutBounds.Width) + 8;
                    foreach (double top in new[] { y - 9, y - 19, y + 1 })
                    {
                        if (top < 2 || top + 18 > height - 2) continue;
                        double left = x + 8;
                        bool Fits() => left >= 2 && left + w <= width - 2 && !occupied.Any(r =>
                            left < r.Right && left + w > r.Left && top < r.Bottom && top + 18 > r.Top);
                        if (!Fits()) { left = x - 8 - w; if (!Fits()) continue; }
                        occupied.Add(new Rect(left, top, w, 18));
                        drawing.DrawTextLayout(label, (float)left + 4, (float)top + 2,
                            point == _point ? Color.FromArgb(255, 105, 216, 255) : Color.FromArgb(255, 228, 232, 237));
                        break;
                    }
                }
            }

            private void RefreshCellExport()
            {
                if (_cellExport == null) return;
                bool available = _cell is { X: int x, Y: int y } && _input is { Land: var grid } &&
                    _cell.World == _input.Id && x >= grid.X0 && x <= grid.X1 && y >= grid.Y0 && y <= grid.Y1;
                _cellExport.IsEnabled = available;
                ToolTipService.SetToolTip(_cellExport, available ? "Terrain for " + _cell!.GridText : "Select an exterior cell in the landscape.");
            }

            private StackPanel ViewOutput(WorldArea area)
            {
                var message = Label("", "ExploreMetadataStyle");
                var save = new Button { Content = "Save PNG" };
                var mesh = new Button { Content = "Save terrain GLB", IsEnabled = _input != null };
                var selected = _cellExport = new Button { Content = "Save cell GLB", IsEnabled = false };
                AutomationProperties.SetAutomationId(selected, "Map.SaveCell");
                selected.Click += (_, _) =>
                {
                    if (_saving.IsCompleted && _cell is { Interior: false } target) _saving = SaveAsync(false, target);
                };
                save.Click += (_, _) =>
                {
                    if (_surface.Visibility != Visibility.Visible || _canvas.ActualWidth < 1)
                    {
                        message.Text = "Switch to 2D Map for the current view. Use the 3D viewer to save a render.";
                        return;
                    }
                    if (_saving.IsCompleted) _saving = SaveAsync(true);
                };
                mesh.Click += (_, _) => { if (_saving.IsCompleted) _saving = SaveAsync(false); };
                async Task SaveAsync(bool png, WorldCell? cell = null)
                {
                    save.IsEnabled = mesh.IsEnabled = selected.IsEnabled = false;
                    try
                    {
                        var token = _life.Token;
                        var input = _input;
                        var pixels = _pixels;
                        var ext = png ? ".png" : ".glb";
                        var name = cell == null ? area.Editor : $"{area.Editor}_{cell.X}_{cell.Y}";
                        var path = await _app._picker.PickSaveFileAsync(name + ext, png ? "Map image" : "Sampled terrain", [ext], token);
                        if (path == null || _area != area || _closed) return;
                        if (png && (_canvas.ActualWidth < 1 || _canvas.ActualHeight < 1)) return;
                        await StagedStreamExport.WriteGeneratedAsync(path, async (stream, cancel) =>
                        {
                            if (!png)
                            {
                                if (pixels == null || input == null) throw new InvalidOperationException("Wait for the terrain to load.");
                                var bytes = await Task.Run(() => BuildTerrain(area, input, pixels, cancel, cell), cancel);
                                await stream.WriteAsync(bytes, cancel);
                                return;
                            }
                            using var target = new CanvasRenderTarget(_canvas, (float)_canvas.ActualWidth, (float)_canvas.ActualHeight, 96);
                            using (var ds = target.CreateDrawingSession()) Draw(ds, true);
                            using var memory = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                            await target.SaveAsync(memory, CanvasBitmapFileFormat.Png);
                            memory.Seek(0);
                            using var read = memory.AsStreamForRead();
                            await read.CopyToAsync(stream, cancel);
                        }, overwrite: true, cancellationToken: token);
                        message.Text = "Saved " + Path.GetFileName(path);
                    }
                    catch (OperationCanceledException) when (_closed) { }
                    catch (Exception ex) { message.Text = ex.Message; }
                    finally { save.IsEnabled = true; mesh.IsEnabled = _input != null; RefreshCellExport(); }
                }
                return Column(Label("Current 2D view includes visible overlays. GLB uses sampled landscape elevations.", "ExploreMetadataStyle"),
                    ToolBar(save, mesh, selected), message);
            }

            private void ReleaseBitmaps()
            {
                _symbols?.Dispose();
                _symbols = null;
                _raster?.Dispose();
                _raster = null;
            }

            private void ReleaseViewport()
            {
                ReleaseBitmaps();
                StopPan();
                _canvas.RemoveFromVisualTree();
                _font.Dispose();
            }
        }
    }
}
