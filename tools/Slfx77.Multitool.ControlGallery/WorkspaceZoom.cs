// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Zooms and moves the still picture that a sample shows for a drawn map.</summary>
internal sealed partial class WorkspaceZoom : UserControl
{
    private const double Step = 1.2, Least = .2, Most = 40;
    private readonly CompositeTransform _transform = new();
    private readonly ZoomBar? _bar;
    private readonly double _fit;
    private MapViewportState? _view;
    private Point? _held;

    /// <summary>Takes the picture and, when the map has one, the bar with its scale. The scale the bar shows now is the fitted one.</summary>
    internal WorkspaceZoom(UIElement picture, ZoomBar? bar = null)
    {
        (_bar, _fit) = (bar, bar?.Zoom ?? 1);
        var clip = new RectangleGeometry();
        var frame = new Grid
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Clip = clip,
            Children = { new Grid { RenderTransform = _transform, Children = { picture } } }
        };
        frame.SizeChanged += (_, size) =>
        {
            (double width, double height) = (size.NewSize.Width, size.NewSize.Height);
            clip.Rect = new Rect(0, 0, width, height);
            if (width <= 0 || height <= 0) return;
            _view = _view is { } view
                ? new MapViewportState(new MapPoint(view.Center.X * width / view.ViewportWidth, view.Center.Y * height / view.ViewportHeight), view.Scale, width, height)
                : Whole(width, height);
            Show();
        };
        frame.PointerWheelChanged += (_, wheel) =>
        {
            var point = wheel.GetCurrentPoint(frame);
            Zoom(Math.Pow(Step, point.Properties.MouseWheelDelta / 120d), point.Position);
            wheel.Handled = true;
        };
        frame.PointerPressed += (_, pressed) => _held = frame.CapturePointer(pressed.Pointer) ? pressed.GetCurrentPoint(frame).Position : null;
        frame.PointerMoved += (_, moved) =>
        {
            if (_held is not { } from || _view is null) return;
            var to = moved.GetCurrentPoint(frame).Position;
            _view = _view.Pan(to.X - from.X, to.Y - from.Y);
            _held = to;
            Show();
        };
        frame.PointerReleased += (_, released) => frame.ReleasePointerCapture(released.Pointer);
        frame.PointerCaptureLost += (_, _) => _held = null;
        if (bar is not null) bar.Requested += (_, command) => Apply(command);
        (HorizontalContentAlignment, VerticalContentAlignment, IsTabStop) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch, false);
        Content = frame;
    }

    /// <summary>Carries out a zoom command around the middle.</summary>
    internal void Apply(MapZoom command)
    {
        if (_view is not { } view) return;
        if (command == MapZoom.Fit)
        {
            _view = Whole(view.ViewportWidth, view.ViewportHeight);
            Show();
            return;
        }

        Zoom(command switch { MapZoom.In => Step, MapZoom.Out => 1 / Step, _ => 1 / _fit / view.Scale }, new Point(view.ViewportWidth / 2, view.ViewportHeight / 2));
    }

    /// <summary>A button that carries out a command, for a map whose bar shows no scale.</summary>
    internal Button Command(Button button, MapZoom command)
    {
        button.Click += (_, _) => Apply(command);
        return button;
    }

    private static MapViewportState Whole(double width, double height) => new(new MapPoint(width / 2, height / 2), 1, width, height);

    private void Zoom(double factor, Point at)
    {
        if (_view is not { } view) return;
        _view = view.ZoomAt(new MapPoint(at.X, at.Y), Math.Clamp(view.Scale * factor, Least, Most) / view.Scale);
        Show();
    }

    private void Show()
    {
        var origin = _view!.ToScreen(new MapPoint(0, 0));
        (_transform.ScaleX, _transform.ScaleY, _transform.TranslateX, _transform.TranslateY) = (_view.Scale, _view.Scale, origin.X, origin.Y);
        if (_bar is not null) _bar.Zoom = _fit * _view.Scale;
    }
}
