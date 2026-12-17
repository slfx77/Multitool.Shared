// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Layout;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The gallery owns its sample GLBs and framing. Shared owns native rendering, capture and the inspector layout.</summary>
internal sealed class AssetMeshPreview : IAsyncDisposable
{
    private readonly Direct3D12Graphics _graphics = new();
    private readonly NativeSceneView _view = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly string _path;
    private readonly FrameworkElement _poster;
    private readonly Grid _stage = new() { Height = 320 };
    private readonly Canvas _grid = new() { IsHitTestVisible = false };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly TextBlock _caption = new() { Text = "Isometric", FontSize = 12, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) };
    private readonly Button _save = new() { IsEnabled = false };
    private readonly ComboBox _preset = Choices("Isometric", "Front", "Side", "Back", "Top");
    private readonly ComboBox _light = Choices("Studio", "Soft", "Bright");
    private readonly ComboBox _background = Choices("Studio", "Light", "Black");
    private readonly CheckBox _wire = new() { Content = "Wireframe", MinWidth = 0 };
    private readonly CheckBox _floor = new() { Content = "Floor grid", MinWidth = 0 };
    private readonly Vector3 _center;
    private readonly float _extent;
    private readonly float _ground;
    private readonly Task _load;
    private float _yaw;
    private float _pitch;
    private float _zoom = 1;
    private Point? _last;
    private bool _ready;
    private bool _disposed;

    internal AssetMeshPreview(AssetInspectorView panel, string path, FrameworkElement poster)
    {
        _path = path;
        _poster = poster;
        // Centers and maximum extents of the three review documents in their own GLB units.
        (_center, _extent, _ground) = Path.GetFileNameWithoutExtension(path) switch
        {
            "hamradio02" => (new Vector3(0, 8.128f, .773f), 36.94f, 0f),
            "vendingmachine" => (new Vector3(0, 92.417f, 0), 184.84f, 0f),
            _ => (new Vector3(0, -.236f, 0), 135.16f, -67.82f)
        };
        _view.Configure(_graphics);
        _view.StateChanged += OnState;
        _stage.Children.Add(_view);
        _stage.Children.Add(poster);
        _stage.Children.Add(_grid);
        _stage.Children.Add(new Border
        {
            Child = _caption, Margin = new Thickness(8), Padding = new Thickness(6, 2, 6, 2), CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(190, 0, 0, 0)),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false
        });
        var surface = new Border { Style = Style("ExploreAssetStageStyle"), Child = _stage };
        // Size the live viewport from the space inside the frame, keeping the render square.
        _stage.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width > 1 && e.NewSize.Width != e.PreviousSize.Width)
            {
                _stage.Height = e.NewSize.Width;
            }
        };
        _stage.PointerPressed += (_, e) =>
        {
            var p = e.GetCurrentPoint(_stage);
            if (!p.Properties.IsLeftButtonPressed || !_stage.CapturePointer(e.Pointer)) return;
            _last = p.Position;
            e.Handled = true;
        };
        _stage.PointerMoved += (_, e) =>
        {
            if (_last is not { } last) return;
            var next = e.GetCurrentPoint(_stage).Position;
            _yaw -= (float)(next.X - last.X) * .012f;
            _pitch = Math.Clamp(_pitch + (float)(next.Y - last.Y) * .012f, -1.568f, 1.568f);
            _last = next;
            _caption.Text = "Orbit";
            Apply();
        };
        _stage.PointerReleased += (_, e) => { _last = null; _stage.ReleasePointerCapture(e.Pointer); };
        _stage.PointerCaptureLost += (_, _) => _last = null;
        _stage.PointerWheelChanged += (_, e) =>
        {
            _zoom = Math.Clamp(_zoom * MathF.Pow(1.1f, e.GetCurrentPoint(_stage).Properties.MouseWheelDelta / 120f), .4f, 2.4f);
            Apply();
            e.Handled = true;
        };
        panel.Body.Children.Add(surface);
        var commands = new ResponsiveCommandPanel();
        AutomationProperties.SetName(_save, "Save render");
        AutomationProperties.SetAutomationId(_save, "Gallery.Assets.SaveRender");
        _save.Style = Style("AccentButtonStyle");
        _save.Content = IconLabel("\uE74E", "Save render");
        _save.Click += Save;
        var frame = new Button { Content = IconLabel("\uE7A7", "Frame") };
        AutomationProperties.SetName(frame, "Frame");
        frame.Click += (_, _) => Reset();
        commands.Children.Add(_save);
        commands.Children.Add(frame);
        panel.Body.Children.Add(commands);
        panel.Body.Children.Add(_status);
        var camera = new StackPanel { Spacing = 6 };
        camera.Children.Add(AssetInspectorView.Option("View", _preset));
        camera.Children.Add(AssetInspectorView.Option("Lighting", _light));
        camera.Children.Add(AssetInspectorView.Option("Background", _background));
        var switches = new ResponsiveCommandPanel();
        switches.Children.Add(_floor);
        switches.Children.Add(_wire);
        camera.Children.Add(switches);
        panel.AddSection("Camera and rendering", camera, true);
        panel.AddSection("Output", new TextBlock { Text = "PNG · Current viewport resolution", TextWrapping = TextWrapping.Wrap });
        _preset.SelectionChanged += (_, _) => Reset();
        _light.SelectionChanged += (_, _) => Apply();
        _background.SelectionChanged += (_, _) => Apply();
        _wire.Click += (_, _) => Apply();
        _floor.Click += (_, _) => Apply();
        Reset();
        _load = LoadAsync();
    }

    private static Style Style(string key) => (Style)Application.Current.Resources[key];
    private static ComboBox Choices(params string[] values) => new() { ItemsSource = values, SelectedIndex = 0 };
    private static StackPanel IconLabel(string glyph, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 14 });
        row.Children.Add(new TextBlock { Text = text });
        return row;
    }

    private async Task LoadAsync()
    {
        try
        {
            const int mb = 1024 * 1024;
            _ready = await _view.ReplaceAsync(async token =>
            {
                var data = await File.ReadAllBytesAsync(_path, token).ConfigureAwait(false);
                var document = SceneGlbImporter.Read(data, Path.GetFileName(_path), cancellationToken: token);
                return NativeSceneInput.CreateInSourceCoordinates(document, 0);
            }, new NativeScenePreparationOptions(96 * mb, 24 * mb, 192 * mb), Appearance(),
                new NativeSceneLimits(96 * mb, 192 * mb, 32 * mb), _stop.Token);
            if (!_disposed && _ready) Apply();
        }
        catch (Exception ex) when (_disposed || ex is OperationCanceledException) { }
        catch (Exception ex) { Report("Saved preview · " + ex.Message); }
    }

    private void OnState(object? sender, EventArgs args)
    {
        if (_disposed) return;
        var snapshot = _view.Snapshot;
        bool shown = snapshot.State == NativeSceneViewState.Presented;
        _save.IsEnabled = shown;
        if (shown) _poster.Visibility = Visibility.Collapsed;
        if (snapshot.State == NativeSceneViewState.Faulted)
        {
            _poster.Visibility = Visibility.Visible;
            Report("Saved preview · " + snapshot.Failure?.Message);
        }
    }

    private void Report(string message)
    {
        _status.Text = message;
        _status.Visibility = Visibility.Visible;
    }

    private void Reset()
    {
        (_yaw, _pitch) = _preset.SelectedIndex switch
        {
            1 => (0f, .03f), 2 => (MathF.PI / 2, .03f), 3 => (MathF.PI, .03f), 4 => (0f, 1.568f),
            _ => (-MathF.PI / 4, .611f)
        };
        _caption.Text = _preset.SelectedItem as string ?? "Isometric";
        _zoom = 1;
        Apply();
    }

    private NativeSceneAppearance Appearance()
    {
        var eye = new Vector3(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));
        var pose = CameraPose.LookAt(_center + eye * (2.075f * _extent / _zoom), _center, Vector3.UnitY);
        var lens = CameraLens.Perspective(34 * MathF.PI / 180, .01f * _extent, 12 * _extent);
        var background = _background.SelectedIndex switch
        {
            1 => new Vector3(.8f), 2 => Vector3.Zero, _ => new Vector3(.022f, .024f, .026f)
        };
        var light = _light.SelectedIndex switch { 1 => .4f, 2 => 1.2f, _ => .8f };
        return new NativeSceneAppearance(pose, lens, background, new Vector3(-2, 4, 4), light, new Vector3(.65f), _wire.IsChecked == true);
    }

    private void Apply()
    {
        if (!_ready || _disposed) return;
        var appearance = Appearance();
        _view.SetAppearance(appearance);
        _grid.Children.Clear();
        if (_floor.IsChecked != true) return;
        var camera = new CameraFrame(appearance.Camera, appearance.Lens, 1);
        var width = _stage.ActualWidth;
        var height = _stage.ActualHeight;
        _grid.Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) };
        Point Project(float x, float z)
        {
            var p = Vector4.Transform(new Vector4(_center.X + x * _extent, _ground, _center.Z + z * _extent, 1), camera.ViewProjection);
            return new Point((1 + p.X / p.W) * width / 2, (1 - p.Y / p.W) * height / 2);
        }
        void Line(Point a, Point b) => _grid.Children.Add(new Microsoft.UI.Xaml.Shapes.Line
        {
            X1 = a.X, X2 = b.X, Y1 = a.Y, Y2 = b.Y, StrokeThickness = 1,
            Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(90, 175, 195, 204))
        });
        for (int i = -5; i <= 5; i++)
        {
            Line(Project(-.6f, i * .12f), Project(.6f, i * .12f));
            Line(Project(i * .12f, -.6f), Project(i * .12f, .6f));
        }
    }

    // A sprite capture uses a separate camera so rendering cannot move the live viewport.
    internal Func<int, float, float, CancellationToken, Task<byte[]>> CreateSpriteRenderer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var settings = Appearance();
        return (size, azimuth, elevation, token) => RenderPngAsync(settings, size, azimuth, elevation, token);
    }

    private async Task<byte[]> RenderPngAsync(NativeSceneAppearance settings, int size, float azimuth,
        float elevation, CancellationToken token)
    {
        float yaw = azimuth * MathF.PI / 180f;
        float pitch = elevation * MathF.PI / 180f;
        var direction = new Vector3(MathF.Cos(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Sin(yaw) * MathF.Cos(pitch));
        var up = MathF.Abs(direction.Y) > .9999f ? -MathF.Sign(direction.Y) * Vector3.UnitZ : Vector3.UnitY;
        var camera = CameraPose.LookAt(_center + direction * (2.075f * _extent), _center, up);
        var request = new NativeSceneCaptureRequest(size, size, settings.WithCamera(camera, settings.Lens));
        await using var capture = new NativeSceneCapture();
        var frame = await capture.CaptureAsync(async cancel =>
        {
            var bytes = await File.ReadAllBytesAsync(_path, cancel).ConfigureAwait(false);
            var doc = SceneGlbImporter.Read(bytes, Path.GetFileName(_path), cancellationToken: cancel);
            return NativeSceneInput.CreateInSourceCoordinates(doc, 0);
        }, request, token);
        return await Task.Run(() => PngExporter.WritePngToMemory(size, size, frame.Pixels.ToArray()), token);
    }

    private async void Save(object sender, RoutedEventArgs args)
    {
        try
        {
            var frame = _view.CaptureFrame();
            var picker = new FileSavePicker(_stage.XamlRoot.ContentIslandEnvironment.AppWindowId)
            {
                SuggestedFileName = Path.GetFileNameWithoutExtension(_path) + ".png", DefaultFileExtension = ".png"
            };
            picker.FileTypeChoices.Add("PNG image", new[] { ".png" });
            var result = await picker.PickSaveFileAsync();
            if (result is not null)
                PngExporter.WritePng(result.Path, frame.Width, frame.Height, frame.Pixels.ToArray());
        }
        catch (Exception ex) { if (!_disposed) Report(ex.Message); }
    }

    internal void SetActive(bool active)
    {
        if (!_disposed) _view.SetPresentationActive(active);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _view.StateChanged -= OnState;
        await _stop.CancelAsync();
        await _load;
        await _view.DisposeAsync();
        _stop.Dispose();
        _graphics.Dispose();
    }
}
