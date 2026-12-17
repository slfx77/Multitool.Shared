using Windows.Foundation;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One press's exact source, pointer, coordinates and sticky drag classification.</summary>
internal sealed class NativeSceneCameraGesture
{
    /// <summary>Registers a gesture before focus or native capture can call back.</summary>
    /// <param name="domain">Exact native/source domain.</param>
    /// <param name="binding">Input binding generation.</param>
    /// <param name="pointerId">Actual pointer identifier.</param>
    /// <param name="button">Initiating mouse mask: left one, right two, middle four.</param>
    /// <param name="pan">Whether this press selected screen-plane pan.</param>
    /// <param name="position">Initial panel-relative position in DIPs.</param>
    /// <param name="cameraCommand">Camera authority before the press.</param>
    internal NativeSceneCameraGesture(NativeSceneCameraInputDomain domain, long binding, uint pointerId,
        int button, bool pan, Point position, long cameraCommand)
    {
        Domain = domain;
        Binding = binding;
        PointerId = pointerId;
        Button = button;
        Pan = pan;
        Press = position;
        Last = position;
        CameraCommand = cameraCommand;
        Dragged = button != 1;
        Width = domain.Panel.ActualWidth;
        Height = domain.Panel.ActualHeight;
        Surface = domain.Session.Surface!;
        PixelWidth = Surface.PixelWidth;
        PixelHeight = Surface.PixelHeight;
        Framing = SceneViewportFraming.Resolve(PixelWidth, PixelHeight,
            domain.Request.Playback!.Appearance.PreferredAspectRatio);
    }

    /// <summary>Gets the exact admitted source/native owner.</summary>
    internal NativeSceneCameraInputDomain Domain { get; }

    /// <summary>Gets the input binding generation.</summary>
    internal long Binding { get; }

    /// <summary>Gets the native pointer identifier.</summary>
    internal uint PointerId { get; }

    /// <summary>Gets the initiating mouse-button mask.</summary>
    internal int Button { get; }

    /// <summary>Gets whether this press selected pan.</summary>
    internal bool Pan { get; }

    /// <summary>Gets the original press point, retained even after movement returns to it.</summary>
    internal Point Press { get; }

    /// <summary>Gets or sets the most recently applied gesture position.</summary>
    internal Point Last { get; set; }

    /// <summary>Gets or sets sticky drag classification; middle/right presses begin as drags and can never click.</summary>
    internal bool Dragged { get; set; }

    /// <summary>Gets the pre-press camera authority for stationary click admission.</summary>
    internal long CameraCommand { get; }

    /// <summary>Gets the actual surface owner at press time; an equal-sized replacement is still a different domain.</summary>
    internal INativeViewportSurface Surface { get; }

    /// <summary>Gets the allocated layout width at press time.</summary>
    internal double Width { get; }

    /// <summary>Gets the allocated layout height at press time.</summary>
    internal double Height { get; }

    /// <summary>Gets the actual surface width at press time.</summary>
    internal uint PixelWidth { get; }

    /// <summary>Gets the actual surface height at press time.</summary>
    internal uint PixelHeight { get; }

    /// <summary>Gets the content rectangle at press time, keeping full-target pixel and derivative-quad coordinates.</summary>
    internal SceneViewportFraming Framing { get; }

    /// <summary>Gets the content height in the same DIPs used by pointer deltas.</summary>
    internal double ContentHeight => Height * Framing.Height / PixelHeight;
}
