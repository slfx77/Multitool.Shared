namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Owned native backend; scene, shader, capture and presentation policies remain in its adapter.</summary>
public interface INativeViewportRenderer : IDisposable
{
    /// <summary>Gets the current content readiness on the UI thread.</summary>
    NativeViewportRenderState State { get; }

    /// <summary>Gets whether another frame is required without explicit invalidation.</summary>
    bool RequiresContinuousFrames { get; }

    /// <summary>Signals a possible state change; consumers must re-read the current owner state.</summary>
    event EventHandler? StateChanged;

    /// <summary>Initializes once using the supplied graphics lease.</summary>
    /// <param name="graphics">Borrowed graphics whose lifetime encloses this backend.</param>
    void Initialize(INativeViewportGraphicsLease graphics);

    /// <summary>Records, submits and presents one real frame using the backend's existing policy.</summary>
    /// <param name="surface">Borrowed, current presentation surface.</param>
    /// <param name="frame">Exact frame identity and clock sample.</param>
    /// <returns>True only after the actual native Present succeeded.</returns>
    bool Render(INativeViewportSurface surface, in NativeViewportFrame frame);
}
