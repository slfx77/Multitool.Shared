using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Native panel, frame scheduling and surface ownership with an explicitly supplied renderer.</summary>
/// <remarks>
///     Input and scene policy remain with the adapter. Unloaded releases only the panel surface;
///     application WindowLifetime owners call Dispose before final native window destruction.
/// </remarks>
public sealed class NativeViewport : ContentControl, IDisposable
{
    private readonly NativeViewportFrameTimer _frameTimer;
    private readonly PresentationActivity _presentation;
    private bool _disposed;
    private bool _failed;
    private bool _invalidated;
    private long _lastTimestamp;
    private bool _refreshQueued;
    private bool _refreshing;
    private bool _renderLoopAttached;
    private INativeViewportRenderer? _renderer;
    private bool _reportedActive;
    private bool _requestedActive = true;

    /// <summary>Creates the actual native SwapChainPanel without acquiring a device.</summary>
    public NativeViewport()
        : this(new NativeViewportFrameStatistics())
    {
    }

    /// <summary>Creates the actual native SwapChainPanel, recording its frames into caller-owned statistics.</summary>
    /// <param name="frameStatistics">
    ///     Statistics kept across the viewports that successively replace one another in a host; only one of them may
    ///     present at a time.
    /// </param>
    /// <exception cref="ArgumentNullException">The statistics are null.</exception>
    public NativeViewport(NativeViewportFrameStatistics frameStatistics)
    {
        ArgumentNullException.ThrowIfNull(frameStatistics);
        _frameTimer = new NativeViewportFrameTimer(frameStatistics);
        Panel = new SwapChainPanel { IsTabStop = false };
        IsTabStop = true;
        AutomationProperties.SetAutomationId(this, "NativeViewport.Input");
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = Panel;
        _presentation = new PresentationActivity(this, UpdatePresentationActivity, UpdatePresentationActivity);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        Panel.SizeChanged += OnPanelSizeChanged;
        Panel.CompositionScaleChanged += OnPanelCompositionScaleChanged;
    }

    /// <summary>Gets the actual panel for an adapter's native binding and input handlers.</summary>
    public SwapChainPanel Panel { get; }

    /// <summary>Gets the ownership session as a borrowed reference, including pending retirement.</summary>
    public NativeViewportSession? Session { get; private set; }

    /// <summary>Gets whether this control is mounted.</summary>
    public bool IsMounted { get; private set; }

    /// <summary>Gets requested activity combined with mounting and current ancestor visibility.</summary>
    public bool IsPresentationActive => !_disposed && IsMounted && _requestedActive && _presentation.IsActive;

    /// <summary>Gets whether the current scene/surface has actually presented.</summary>
    public bool HasPresentedFrame => Session?.HasPresentedFrame == true;

    /// <summary>Gets the always-on timing of the frames this viewport presents.</summary>
    /// <remarks>Read it, or record input into it, from any thread; only this viewport's UI thread records frames.</remarks>
    public NativeViewportFrameStatistics FrameStatistics => _frameTimer.Statistics;

    /// <summary>Detaches native callbacks, then drains the renderer/surface/device ownership graph.</summary>
    /// <remarks>If retirement is uncertain Session remains reachable and a later Dispose retries it.</remarks>
    public void Dispose()
    {
        VerifyAccess();
        if (!_disposed)
        {
            _disposed = true;
            IsMounted = false;
            _reportedActive = false;
            DetachRenderLoop();
            _presentation.Dispose();
            Loaded -= OnLoaded;
            Unloaded -= OnUnloaded;
            Panel.SizeChanged -= OnPanelSizeChanged;
            Panel.CompositionScaleChanged -= OnPanelCompositionScaleChanged;
            if (_renderer is not null)
            {
                _renderer.StateChanged -= OnRendererStateChanged;
            }

            _renderer = null;
        }

        Session?.Dispose();
    }

    /// <summary>Exposes the actual focusable input control beneath its containing scene or renderer group.</summary>
    /// <returns>A native peer that focuses this viewport without synthesizing keys or changing window activation.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NativeViewportAutomationPeer(this);
    }

    /// <summary>Raised after current native readiness or presentation proof may have changed.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised after a completed renderer callback, for application animation/status reporting.</summary>
    public event EventHandler? FrameCompleted;

    /// <summary>Raised on the owning UI thread after each presented frame has been recorded in FrameStatistics.</summary>
    /// <remarks>
    ///     Raised inside the composition callback after FrameCompleted and StateChanged; keep observers short.
    ///     Observer failures are contained and never fail the native frame.
    /// </remarks>
    public event EventHandler<NativeViewportFrameTiming>? FrameTimed;

    /// <summary>Raised when hidden/unmounted presentation stops, for pending input/capture cancellation.</summary>
    public event EventHandler? PresentationSuspended;

    /// <summary>Raised before requested surface retirement, including resize/unmount.</summary>
    public event EventHandler? SurfaceRetiring;

    /// <summary>Raised for current lifecycle failures; retirement proof remains explicit in Session.</summary>
    public event EventHandler<NativeViewportFailureEventArgs>? Failed;

    /// <summary>Transfers one backend into this host; the factory receives the actual panel through its adapter.</summary>
    /// <param name="graphicsProvider">Borrowed device owner/provider bound to Panel.</param>
    /// <param name="renderer">Exclusively owned backend adapter.</param>
    /// <param name="report">Optional application diagnostic sink.</param>
    public void Configure(INativeViewportGraphicsProvider graphicsProvider, INativeViewportRenderer renderer,
        Action<string, Exception>? report = null)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Session is not null)
        {
            throw new InvalidOperationException("The native viewport is already configured.");
        }

        Session = new NativeViewportSession(graphicsProvider, renderer, VerifyAccess, report);
        _renderer = renderer;
        renderer.StateChanged += OnRendererStateChanged;
        Refresh();
    }

    /// <summary>Invalidates proof before the adapter publishes a replacement scene.</summary>
    public void ResetPresentation()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        Session?.ResetPresentation();
        _invalidated = true;
    }

    /// <summary>Publishes containing-pane activity separately from visual mounting and final disposal.</summary>
    /// <param name="active">Whether the owning pane is currently active.</param>
    public void SetPresentationActive(bool active)
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _requestedActive = active;
        UpdatePresentationActivity();
    }

    /// <summary>Requests a native frame, waking a settled static scene.</summary>
    public void Invalidate()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _invalidated = true;
        Refresh();
    }

    /// <summary>Re-reads current adapter readiness and updates surface/scheduling ownership.</summary>
    public void Refresh()
    {
        VerifyAccess();
        var session = Session;
        if (_disposed || !IsMounted || session is null || _failed)
        {
            return;
        }

        if (_refreshing || session.IsOperating)
        {
            QueueRefresh(session);
            return;
        }

        _refreshing = true;
        try
        {
            session.EnsureInitialized();
            if (_disposed)
            {
                return;
            }

            var state = session.State;
            if (state is NativeViewportRenderState.Empty or NativeViewportRenderState.Faulted)
            {
                DetachRenderLoop();
                ReleaseSurface();
            }
            else if (state == NativeViewportRenderState.Ready && IsPresentationActive)
            {
                EnsureSurface();
                if (session.Surface is not null && (_invalidated || session.RequiresContinuousFrames))
                {
                    AttachRenderLoop();
                }
            }
            else
            {
                DetachRenderLoop();
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            ReportFailure("initialize or update native viewport", exception);
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>Ensures a current surface for an explicit capture request.</summary>
    /// <returns>Whether a current allocated surface is available.</returns>
    public bool EnsureSurface()
    {
        VerifyAccess();
        var session = Session;
        if (_failed || session is null || !IsPresentationActive)
        {
            return false;
        }

        var width = PixelSize(Panel.ActualWidth, Panel.CompositionScaleX);
        var height = PixelSize(Panel.ActualHeight, Panel.CompositionScaleY);
        if (width == 0 || height == 0)
        {
            return false;
        }

        var oldSurface = session.Surface;
        if (oldSurface is not null && (oldSurface.PixelWidth != width || oldSurface.PixelHeight != height))
        {
            SurfaceRetiring?.Invoke(this, EventArgs.Empty);
        }

        session.EnsureSurface(width, height);
        return session.Surface is not null;
    }

    /// <summary>Stops scheduling and releases panel resources while retaining the backend/device lease.</summary>
    public void ReleaseSurface()
    {
        VerifyAccess();
        DetachRenderLoop();
        if (Session is null)
        {
            return;
        }

        SurfaceRetiring?.Invoke(this, EventArgs.Empty);
        Session.ReleaseSurface();
    }

    /// <summary>Tests visible ancestry before native drawing or capture.</summary>
    /// <returns>True when every visual UIElement ancestor is visible.</returns>
    public bool IsEffectivelyVisible()
    {
        DependencyObject? current = this;
        while (current is not null)
        {
            if (current is UIElement element && element.Visibility != Visibility.Visible)
            {
                return false;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return true;
    }

    /// <summary>Mounts the existing owner without replacing its device or renderer.</summary>
    /// <param name="sender">The mounted viewport.</param>
    /// <param name="args">Native loaded notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        IsMounted = !_disposed;
        UpdatePresentationActivity();
    }

    /// <summary>Unmounts the surface while retaining the reusable native backend.</summary>
    /// <param name="sender">The unmounted viewport.</param>
    /// <param name="args">Native unloaded notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        IsMounted = false;
        if (_disposed)
        {
            return;
        }

        UpdatePresentationActivity();
        try
        {
            ReleaseSurface();
        }
        catch (Exception exception)
        {
            ReportFailure("unmount native surface", exception);
        }
    }

    /// <summary>Responds to allocated layout changes.</summary>
    /// <param name="sender">Actual presentation panel.</param>
    /// <param name="args">New allocated layout bounds.</param>
    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs args)
    {
        Invalidate();
    }

    /// <summary>Responds to the native panel's composition scaling.</summary>
    /// <param name="sender">Actual panel whose DPI scale changed.</param>
    /// <param name="args">Native composition-scale notification.</param>
    private void OnPanelCompositionScaleChanged(SwapChainPanel sender, object args)
    {
        Invalidate();
    }

    /// <summary>Suspends one effective departure or requests a fresh visible frame without restarting the adapter's clock.</summary>
    /// <remarks>
    ///     The shared attachment coalesces visibility changes and tracks loaded ancestry. Explicit inactivity
    ///     remains authoritative when an ancestor expands; renderers retain their own stopped animation state.
    /// </remarks>
    private void UpdatePresentationActivity()
    {
        if (_disposed)
        {
            return;
        }

        var active = IsPresentationActive;
        var wasActive = _reportedActive;
        _reportedActive = active;
        if (!active)
        {
            DetachRenderLoop();
            if (wasActive)
            {
                PresentationSuspended?.Invoke(this, EventArgs.Empty);
            }
        }
        else if (!wasActive)
        {
            Invalidate();
        }
    }

    /// <summary>Rejects stale backend identities and marshals notifications onto the owning thread.</summary>
    /// <param name="sender">Exact subscribed renderer.</param>
    /// <param name="args">Backend state notification.</param>
    private void OnRendererStateChanged(object? sender, EventArgs args)
    {
        var session = Session;
        if (_disposed || session is null || !ReferenceEquals(sender, _renderer))
        {
            return;
        }

        var generation = session.Generation;
        if (!DispatcherQueue.HasThreadAccess)
        {
            _ = DispatcherQueue.TryEnqueue(() =>
            {
                if (!_disposed && ReferenceEquals(session, Session) && generation == session.Generation)
                {
                    Invalidate();
                }
            });
        }
        else
        {
            Invalidate();
        }
    }

    /// <summary>Coalesces a refresh postponed by current native callbacks.</summary>
    /// <param name="session">Exact owner requesting a later refresh.</param>
    private void QueueRefresh(NativeViewportSession session)
    {
        if (_refreshQueued)
        {
            return;
        }

        _refreshQueued = true;
        if (!DispatcherQueue.TryEnqueue(() =>
            {
                _refreshQueued = false;
                if (!_disposed && ReferenceEquals(session, Session))
                {
                    Refresh();
                }
            }))
        {
            _refreshQueued = false;
        }
    }

    /// <summary>Subscribes only while actual rendering is needed.</summary>
    private void AttachRenderLoop()
    {
        if (_renderLoopAttached)
        {
            return;
        }

        _lastTimestamp = Stopwatch.GetTimestamp();
        _frameTimer.Request(_lastTimestamp);
        CompositionTarget.Rendering += OnRendering;
        _renderLoopAttached = true;
    }

    /// <summary>Removes the shared composition callback.</summary>
    private void DetachRenderLoop()
    {
        if (!_renderLoopAttached)
        {
            return;
        }

        CompositionTarget.Rendering -= OnRendering;
        _renderLoopAttached = false;
    }

    /// <summary>Renders the current scene once, retaining static-scene idle behavior.</summary>
    /// <param name="sender">Native composition callback source.</param>
    /// <param name="args">Current composition tick.</param>
    private void OnRendering(object? sender, object args)
    {
        var session = Session;
        if (!IsPresentationActive)
        {
            // A hidden viewport demands no frame, so the next frame's interval starts from this tick, not the hiding.
            _frameTimer.Request(Stopwatch.GetTimestamp());

            // A visibility-only departure settles through the shared attachment. Keep the subscription
            // until then so a reentrant hide/show cannot strand a still-active scene without a wake-up.
            if (_disposed || !IsMounted || !_requestedActive || !_reportedActive)
            {
                DetachRenderLoop();
            }

            return;
        }

        if (session is null || _failed)
        {
            DetachRenderLoop();
            return;
        }

        try
        {
            if (session.State != NativeViewportRenderState.Ready || session.Surface is null ||
                (!_invalidated && !session.RequiresContinuousFrames))
            {
                DetachRenderLoop();
                return;
            }

            var reasons = NativeViewportFrameTimer.Reasons(_invalidated, session.RequiresContinuousFrames);
            _invalidated = false;
            var now = Stopwatch.GetTimestamp();
            var delta = (float)Stopwatch.GetElapsedTime(_lastTimestamp, now).TotalSeconds;
            _lastTimestamp = now;
            _frameTimer.Begin(now);
            var presented = session.Render(now, delta);
            // Renderer diagnostics are copied before observers run, since they may record another device frame.
            var frame = presented
                ? _frameTimer.Presented(session.Generation, reasons, now, Stopwatch.GetTimestamp(), _renderer)
                : default;
            if (_disposed)
            {
                return;
            }

            FrameCompleted?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
            if (presented)
            {
                NativeViewportFrameTimer.Raise(this, FrameTimed,
                    _frameTimer.Complete(in frame, Stopwatch.GetTimestamp()));
            }

            if (!_invalidated &&
                (session.State != NativeViewportRenderState.Ready || !session.RequiresContinuousFrames))
            {
                DetachRenderLoop();
            }
        }
        catch (Exception exception)
        {
            ReportFailure("render native frame", exception);
        }
    }

    /// <summary>Stops native work on failure without treating a failed GPU wait as release permission.</summary>
    /// <param name="operation">Operation that failed.</param>
    /// <param name="exception">Observed backend/native error.</param>
    private void ReportFailure(string operation, Exception exception)
    {
        _failed = true;
        DetachRenderLoop();
        try
        {
            Session?.ReleaseSurface();
        }
        catch (Exception cleanup)
        {
            exception = new AggregateException(exception, cleanup);
        }

        Failed?.Invoke(this, new NativeViewportFailureEventArgs(operation, exception));
    }

    /// <summary>Converts finite nonzero allocated layout into bounded native pixel dimensions.</summary>
    /// <param name="layout">Actual allocated layout size.</param>
    /// <param name="scale">Native composition scale.</param>
    /// <returns>Positive rounded pixel size, or zero when layout cannot host a surface.</returns>
    private static uint PixelSize(double layout, double scale)
    {
        var pixels = Math.Round(layout * scale);
        return layout > 0 && scale > 0 && double.IsFinite(pixels) && pixels >= 0 && pixels <= uint.MaxValue
            ? (uint)Math.Max(1, pixels)
            : 0;
    }

    /// <summary>Rejects native operations from a non-owning thread.</summary>
    private void VerifyAccess()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("NativeViewport requires its owning WinUI thread.");
        }
    }
}
