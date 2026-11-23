using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Maps;
using VirtualKey = Windows.System.VirtualKey;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Native map pointer and keyboard gestures with drag suppression and a timer active only while panning.</summary>
/// <remarks>
///     Wheel zoom, panning buttons, the drag threshold, zoom keys and keyboard pan speed follow the current
///     <see cref="MapViewOptions" />; <see cref="MapViewOptions.Default" /> reproduces the original gestures exactly.
/// </remarks>
internal sealed class MapInputController : IDisposable
{
    private readonly Action _fit;
    private readonly Action<MapPoint?, bool> _hover;
    private readonly Action<MapPoint> _inspect;
    private readonly HashSet<VirtualKey> _keys = [];
    private readonly Action<double, double> _pan;
    private readonly Control _surface;
    private readonly DispatcherQueueTimer _timer;
    private readonly Action<MapPoint, double> _zoom;
    private bool _dragged;
    private MapPoint _last;
    private long _lastTick;
    private bool _leftButton;
    private MapViewOptions _options = MapViewOptions.Default;
    private bool _panning;
    private uint? _pointer;
    private MapPoint _press;

    /// <summary>Subscribes to one mounted surface; callbacks run on its UI thread.</summary>
    /// <param name="surface">The mounted canvas.</param>
    /// <param name="pan">Moves the content by a screen displacement.</param>
    /// <param name="zoom">Zooms by a factor around a screen point.</param>
    /// <param name="inspect">Inspects at a clicked screen point.</param>
    /// <param name="hover">
    ///     Reports the pointer position and whether a drag is panning, or null when the pointer left the surface.
    /// </param>
    /// <param name="fit">Fits the document.</param>
    internal MapInputController(Control surface, Action<double, double> pan, Action<MapPoint, double> zoom,
        Action<MapPoint> inspect, Action<MapPoint?, bool> hover, Action fit)
    {
        _surface = surface;
        _pan = pan;
        _zoom = zoom;
        _inspect = inspect;
        _hover = hover;
        _fit = fit;
        _timer = surface.DispatcherQueue.CreateTimer();
        _timer.Interval = _options.KeyboardPanInterval;
        _timer.Tick += Tick;
        surface.PointerPressed += Pressed;
        surface.PointerMoved += Moved;
        surface.PointerReleased += Released;
        surface.PointerCanceled += Canceled;
        surface.PointerCaptureLost += Canceled;
        surface.PointerExited += Exited;
        surface.PointerWheelChanged += Wheel;
        surface.KeyDown += KeyDown;
        surface.KeyUp += KeyUp;
        surface.LostFocus += LostFocus;
    }

    /// <summary>Gets or sets the gesture policy; a change applies to the next gesture and timer tick.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    internal MapViewOptions Options
    {
        get => _options;
        set
        {
            _options = value ?? throw new ArgumentNullException(nameof(value));
            _timer.Interval = value.KeyboardPanInterval;
        }
    }

    /// <summary>Detaches all native event callbacks and stops the keyboard timer.</summary>
    public void Dispose()
    {
        Reset();
        _timer.Tick -= Tick;
        _surface.PointerPressed -= Pressed;
        _surface.PointerMoved -= Moved;
        _surface.PointerReleased -= Released;
        _surface.PointerCanceled -= Canceled;
        _surface.PointerCaptureLost -= Canceled;
        _surface.PointerExited -= Exited;
        _surface.PointerWheelChanged -= Wheel;
        _surface.KeyDown -= KeyDown;
        _surface.KeyUp -= KeyUp;
        _surface.LostFocus -= LostFocus;
    }

    /// <summary>
    ///     Captures a primary press or a press of a panning button; selection is deferred until a click is
    ///     distinguished from dragging.
    /// </summary>
    private void Pressed(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(_surface);
        var button = PressedButton(point.Properties);
        var pans = button != MapPanButtons.None && (_options.PanButtons & button) == button;
        if (_pointer is not null || (button != MapPanButtons.Left && !pans))
        {
            return;
        }

        _surface.Focus(FocusState.Pointer);
        if (!_surface.CapturePointer(args.Pointer))
        {
            return;
        }

        _pointer = args.Pointer.PointerId;
        _press = _last = new MapPoint(point.Position.X, point.Position.Y);
        _dragged = false;
        _panning = pans;
        _leftButton = button == MapPanButtons.Left;
        args.Handled = true;
    }

    /// <summary>Names the button of a press, preferring the primary button when several are down.</summary>
    /// <param name="properties">The press's pointer properties.</param>
    /// <returns>The single pressed button, or none for pen barrels and other inputs.</returns>
    private static MapPanButtons PressedButton(PointerPointProperties properties)
    {
        if (properties.IsLeftButtonPressed)
        {
            return MapPanButtons.Left;
        }

        if (properties.IsMiddleButtonPressed)
        {
            return MapPanButtons.Middle;
        }

        return properties.IsRightButtonPressed ? MapPanButtons.Right : MapPanButtons.None;
    }

    /// <summary>Updates coordinates and begins panning only after the drag threshold (three DIPs by default).</summary>
    private void Moved(object sender, PointerRoutedEventArgs args)
    {
        var position = args.GetCurrentPoint(_surface).Position;
        var point = new MapPoint(position.X, position.Y);
        _hover(point, _pointer is not null && _dragged && _panning);
        if (_pointer != args.Pointer.PointerId)
        {
            return;
        }

        if (!_dragged)
        {
            var dx = point.X - _press.X;
            var dy = point.Y - _press.Y;
            var threshold = _options.DragThreshold;
            if (dx * dx + dy * dy < threshold * threshold)
            {
                return;
            }

            _dragged = true;
        }

        if (_panning)
        {
            _pan(point.X - _last.X, point.Y - _last.Y);
        }

        _last = point;
        args.Handled = true;
    }

    /// <summary>Releases capture before dispatching an undragged primary click to the inspection owner.</summary>
    private void Released(object sender, PointerRoutedEventArgs args)
    {
        if (_pointer != args.Pointer.PointerId)
        {
            return;
        }

        var point = args.GetCurrentPoint(_surface).Position;
        var inspect = !_dragged && _leftButton;
        _pointer = null;
        _surface.ReleasePointerCapture(args.Pointer);
        if (inspect)
        {
            _inspect(new MapPoint(point.X, point.Y));
        }

        args.Handled = true;
    }

    /// <summary>Abandons a canceled gesture without inspecting the former press.</summary>
    private void Canceled(object sender, PointerRoutedEventArgs args)
    {
        _pointer = null;
    }

    /// <summary>Ends hover feedback when the pointer leaves the surface without a captured gesture.</summary>
    private void Exited(object sender, PointerRoutedEventArgs args)
    {
        if (_pointer is null)
        {
            _hover(null, false);
        }
    }

    /// <summary>Zooms around the pointer rather than moving the content under it.</summary>
    private void Wheel(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(_surface);
        _zoom(new MapPoint(point.Position.X, point.Position.Y),
            _options.ResolveWheelFactor(point.Properties.MouseWheelDelta));
        args.Handled = true;
    }

    /// <summary>Starts sustained WASD/arrow navigation, or dispatches fit and center zoom shortcuts.</summary>
    private void KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (IsPanKey(args.Key))
        {
            _keys.Add(args.Key);
            if (!_timer.IsRunning)
            {
                _lastTick = Stopwatch.GetTimestamp();
                _timer.Start();
            }

            args.Handled = true;
        }
        else if (args.Key is VirtualKey.R or VirtualKey.Home)
        {
            _fit();
            args.Handled = true;
        }
        else if (args.Key is VirtualKey.Add or VirtualKey.Subtract)
        {
            _zoom(new MapPoint(_surface.ActualWidth / 2, _surface.ActualHeight / 2),
                args.Key == VirtualKey.Add ? _options.ButtonZoomFactor : 1 / _options.ButtonZoomFactor);
            args.Handled = true;
        }
    }

    /// <summary>Ends a released direction and stops the timer when no movement remains.</summary>
    private void KeyUp(object sender, KeyRoutedEventArgs args)
    {
        if (!_keys.Remove(args.Key))
        {
            return;
        }

        if (_keys.Count == 0)
        {
            _timer.Stop();
        }

        args.Handled = true;
    }

    /// <summary>Moves at the keyboard pan speed (360 DIPs per second by default), bounding the step after UI stalls.</summary>
    private void Tick(DispatcherQueueTimer sender, object args)
    {
        var now = Stopwatch.GetTimestamp();
        var seconds = Math.Min(.05, Stopwatch.GetElapsedTime(_lastTick, now).TotalSeconds);
        _lastTick = now;
        var x = (_keys.Contains(VirtualKey.A) || _keys.Contains(VirtualKey.Left) ? 1 : 0)
                - (_keys.Contains(VirtualKey.D) || _keys.Contains(VirtualKey.Right) ? 1 : 0);
        var y = (_keys.Contains(VirtualKey.W) || _keys.Contains(VirtualKey.Up) ? 1 : 0)
                - (_keys.Contains(VirtualKey.S) || _keys.Contains(VirtualKey.Down) ? 1 : 0);
        var magnitude = Math.Sqrt(x * x + y * y);
        var speed = _options.KeyboardPanSpeed;
        if (magnitude > 0)
        {
            _pan(x * seconds * speed / magnitude, y * seconds * speed / magnitude);
        }
    }

    /// <summary>Identifies only keys owned by the map, leaving tab navigation and other commands untouched.</summary>
    private static bool IsPanKey(VirtualKey key)
    {
        return key is VirtualKey.W or VirtualKey.A or VirtualKey.S or VirtualKey.D
            or VirtualKey.Up or VirtualKey.Left or VirtualKey.Down or VirtualKey.Right;
    }

    /// <summary>Releases held movement when keyboard focus leaves the viewport.</summary>
    private void LostFocus(object sender, RoutedEventArgs args)
    {
        Reset();
    }

    /// <summary>Stops motion and releases capture before hiding, replacing, or removing the surface.</summary>
    internal void Reset()
    {
        _keys.Clear();
        _timer.Stop();
        _pointer = null;
        _surface.ReleasePointerCaptures();
    }
}
