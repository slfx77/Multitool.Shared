using System.Text.Json.Nodes;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Mathematics;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Exercises native host presentation with actual D3D12 colors and a moving rectangle, without game rendering policy.</summary>
/// <param name="host">Stable host identity.</param>
/// <param name="color">Host-specific background rendered on the GPU.</param>
/// <param name="trace">Borrowed native evidence writer.</param>
internal sealed class NativeViewportProbeRenderer(string host, Color4 color, NativeViewportProbeTrace trace) : INativeViewportRenderer
{
    private NativeViewportProbeGraphics.Lease? _graphics;
    private bool _disposed;

    /// <summary>Gets readiness from the actual attached native lease.</summary>
    public NativeViewportRenderState State => _disposed ? NativeViewportRenderState.Empty
        : _graphics is null ? NativeViewportRenderState.Preparing : NativeViewportRenderState.Ready;
    /// <summary>Requests continuous real native frames so the other host's independent progress is observable.</summary>
    public bool RequiresContinuousFrames => !_disposed;
    /// <summary>Reports actual attachment or retirement transitions.</summary>
    public event EventHandler? StateChanged;
    /// <summary>Gets the number of completed native Present calls from this exact renderer.</summary>
    internal long PresentedFrames { get; private set; }

    /// <summary>Attaches the actual counted native lease once.</summary>
    /// <param name="graphics">Borrowed device owner whose lifetime encloses this renderer.</param>
    public void Initialize(INativeViewportGraphicsLease graphics)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_graphics is not null) throw new InvalidOperationException("Native fixture renderer is already initialized.");
        _graphics = graphics as NativeViewportProbeGraphics.Lease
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
        if (_graphics is null || surface is not NativeViewportProbeSurface native)
            throw new InvalidOperationException("The native fixture has no matching surface and device.");
        _graphics.Device.Present(native, color, PresentedFrames);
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
