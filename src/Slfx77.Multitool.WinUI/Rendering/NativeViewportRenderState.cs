namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Backend content readiness, independent of successful native presentation.</summary>
public enum NativeViewportRenderState
{
    /// <summary>No scene is selected; release the panel surface.</summary>
    Empty,

    /// <summary>Preparation is pending; retain a previous surface without rendering.</summary>
    Preparing,

    /// <summary>Actual scene rendering can run; the first successful Present is still required.</summary>
    Ready,

    /// <summary>The backend failed; retire the presentation surface.</summary>
    Faulted
}
