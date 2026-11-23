using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Shares captured-pointer drag-to-pan behavior for an existing native scroll surface.</summary>
/// <remarks>
///     Call on the controls' owning UI thread. The caller decides which presses qualify and forwards its existing
///     press, move, release, cancellation and capture-loss notifications. This helper adds no event subscriptions,
///     focus changes, button/device restrictions, zoom policy or media ownership. Like the original image/video
///     handlers, it accepts subsequent admitted pointers and releases all captures on the supplied surface.
///     Borrowed control references are retained only during a gesture or a failed capture-release attempt.
/// </remarks>
public sealed class ScrollViewerPanGesture : IDisposable
{
    private UIElement? _captureHost;
    private bool _disposed;
    private bool _dragging;
    private bool _releasing;
    private ScrollViewer? _scroller;
    private Point _start;
    private double _startHorizontal;
    private double _startVertical;

    /// <summary>Fences new presses and releases borrowed native capture without disposing either control.</summary>
    /// <remarks>Repeated disposal retries a failed native release; successful disposal retains no control references.</remarks>
    public void Dispose()
    {
        _disposed = true;
        End();
    }

    /// <summary>Starts an already-admitted press without changing focus, zoom or pointer-button policy.</summary>
    /// <param name="captureHost">The borrowed native surface that captures the pointer.</param>
    /// <param name="scroller">The borrowed scroll viewport used for coordinates and offsets.</param>
    /// <param name="args">The original routed press; marked handled after the native capture attempt.</param>
    /// <remarks>
    ///     Native capture refusal preserves the existing handlers' drag/handled behavior. Native exceptions propagate.
    ///     Calls after retirement or during release callbacks are ignored, so reentry cannot restart a retired gesture.
    /// </remarks>
    public void Begin(UIElement captureHost, ScrollViewer scroller, PointerRoutedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(captureHost);
        ArgumentNullException.ThrowIfNull(scroller);
        ArgumentNullException.ThrowIfNull(args);
        if (_disposed || _releasing)
        {
            return;
        }

        if (_captureHost is not null && (!_dragging || !ReferenceEquals(_captureHost, captureHost)))
        {
            End();
            if (_disposed)
            {
                return;
            }
        }

        _captureHost = captureHost;
        _scroller = scroller;
        _dragging = true;
        _start = args.GetCurrentPoint(scroller).Position;
        _startHorizontal = scroller.HorizontalOffset;
        _startVertical = scroller.VerticalOffset;
        captureHost.CapturePointer(args.Pointer);
        args.Handled = true;
    }

    /// <summary>Applies the original pointer delta to the retained scroll offsets without animation.</summary>
    /// <param name="args">The original routed move; marked handled only while a gesture is active.</param>
    /// <remarks>Pointer identity is not newly restricted; callers retain their existing multi-pointer semantics.</remarks>
    public void Move(PointerRoutedEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (!_dragging || _scroller is not { } scroller)
        {
            return;
        }

        var position = args.GetCurrentPoint(scroller).Position;
        scroller.ChangeView(
            _startHorizontal - (position.X - _start.X),
            _startVertical - (position.Y - _start.Y),
            null,
            true);
        args.Handled = true;
    }

    /// <summary>Ends a released, canceled, lost-capture or cleared gesture without changing its scroll position.</summary>
    /// <remarks>
    ///     Movement is fenced and the viewport reference is detached before native release can reenter. A successful
    ///     release detaches the surface too. A failed release propagates and retains only that surface for a later
    ///     End or Dispose retry; no gesture resumes. Recursive release notifications are harmless.
    /// </remarks>
    public void End()
    {
        _dragging = false;
        _scroller = null;
        if (_releasing || _captureHost is not { } captureHost)
        {
            return;
        }

        _releasing = true;
        try
        {
            captureHost.ReleasePointerCaptures();
            _captureHost = null;
        }
        finally
        {
            _releasing = false;
        }
    }
}
