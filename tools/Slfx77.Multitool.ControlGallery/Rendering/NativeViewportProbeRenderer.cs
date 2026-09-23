using System.Text.Json.Nodes;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Exercises native host presentation with actual D3D12 colors and a moving rectangle, without game rendering policy.</summary>
/// <param name="host">Stable host identity.</param>
/// <param name="color">Host-specific background rendered on the GPU.</param>
/// <param name="trace">Borrowed native evidence writer.</param>
internal sealed class NativeViewportProbeRenderer(string host, Color4 color, NativeViewportProbeTrace trace) : INativeViewportRenderer
{
    private Direct3D12GraphicsLease? _graphics;
    private bool _disposed;
    private bool _abandonNextFrame;
    private bool _continuousFrames = true;
    private readonly Vortice.RawRect[] _marker = new Vortice.RawRect[1];

    /// <summary>Gets readiness from the actual attached native lease.</summary>
    public NativeViewportRenderState State => _disposed ? NativeViewportRenderState.Empty
        : _graphics is null ? NativeViewportRenderState.Preparing : NativeViewportRenderState.Ready;
    /// <summary>Requests continuous real native frames so the other host's independent progress is observable.</summary>
    public bool RequiresContinuousFrames => !_disposed && _continuousFrames;
    /// <summary>Reports actual attachment or retirement transitions.</summary>
    public event EventHandler? StateChanged;
    /// <summary>Gets the number of completed native Present calls from this exact renderer.</summary>
    internal long PresentedFrames { get; private set; }

    /// <summary>Models an adapter-owned animation clock stopping on suspension without retiring its scene.</summary>
    /// <param name="enabled">True requests continuous frames; false retains a static scene until explicitly resumed.</param>
    internal void SetContinuousFrames(bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_continuousFrames == enabled) return;
        _continuousFrames = enabled;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Gets the exact deliberate exception thrown after recording and before native submission.</summary>
    internal InvalidOperationException? AbandonedFrameFailure { get; private set; }

    /// <summary>Arms one separate lifecycle probe failure after a future real BeginFrame and recorded draw.</summary>
    /// <remarks>Ordinary presentation and device-removal modes never call this method.</remarks>
    internal void AbandonNextFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_graphics is null || PresentedFrames < 3 || _abandonNextFrame || AbandonedFrameFailure is not null)
            throw new InvalidOperationException("A deliberate abandonment requires one already-presented, not-yet-abandoned renderer.");
        _graphics.Device.VerifyAccess();
        _abandonNextFrame = true;
    }

    /// <summary>Attaches the actual counted native lease once.</summary>
    /// <param name="graphics">Borrowed device owner whose lifetime encloses this renderer.</param>
    public void Initialize(INativeViewportGraphicsLease graphics)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_graphics is not null) throw new InvalidOperationException("Native fixture renderer is already initialized.");
        _graphics = graphics as Direct3D12GraphicsLease
            ?? throw new ArgumentException("The renderer requires the actual native fixture provider.", nameof(graphics));
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Returns success only after an actual submission and successful native Present.</summary>
    /// <param name="surface">Exact current native panel surface.</param>
    /// <param name="frame">Generation captured by the shared owner before this call.</param>
    /// <returns>True after native Present completes successfully.</returns>
    public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_graphics is null || surface is not Direct3D12Surface native)
            throw new InvalidOperationException("The native fixture has no matching surface and device.");
        var commands = _graphics.Device.BeginFrame(native);
        var (_, target) = native.CurrentTarget();
        commands.ClearRenderTargetView(target, color);
        var width = checked((int)native.PixelWidth);
        var height = checked((int)native.PixelHeight);
        var markerWidth = Math.Max(1, width / 5);
        var left = (int)(PresentedFrames % Math.Max(1, width - markerWidth));
        _marker[0] = new Vortice.RawRect(left, height / 4, left + markerWidth, Math.Max(height / 4 + 1, height / 2));
        commands.ClearRenderTargetView(target, new Color4(1f, 0.85f, 0.2f, 1f), 1, _marker);
        if (_abandonNextFrame)
        {
            _abandonNextFrame = false;
            AbandonedFrameFailure = new InvalidOperationException("The lifecycle probe deliberately abandoned its recorded native frame before submission.");
            trace.Write("frame-abandoned", new JsonObject
            {
                ["host"] = host, ["device"] = _graphics.Device.Identity, ["surface"] = native.Identity,
                ["frames"] = PresentedFrames, ["generation"] = frame.Generation
            });
            throw AbandonedFrameFailure;
        }
        _graphics.Device.Present(native);
        PresentedFrames++;
        if (PresentedFrames <= 3 || PresentedFrames % 30 == 0)
            trace.Write("present", new JsonObject
            {
                ["host"] = host, ["frame"] = PresentedFrames, ["generation"] = frame.Generation,
                ["device"] = _graphics.Device.Identity, ["surface"] = native.Identity,
                ["width"] = native.PixelWidth, ["height"] = native.PixelHeight
            });
        return true;
    }

    /// <summary>Retires only this host renderer, preserving the shared device for the other host.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _graphics = null;
        trace.Write("renderer-disposed", new JsonObject { ["host"] = host, ["frames"] = PresentedFrames });
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
