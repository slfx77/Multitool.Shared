using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One adapter-prepared scene, measured bounds and borrowed presentation identity.</summary>
/// <remarks>This value owns no source session, source lease, camera or native resource.</remarks>
public sealed class NativeScenePresentation
{
    /// <summary>Retains the exact normalized scene and explicit initial-camera policy after adapter admission.</summary>
    /// <param name="document">Owned immutable normalized scene data.</param>
    /// <param name="bounds">Bounds measured from this document's selected scene.</param>
    /// <param name="identity">The adapter's borrowed reference identity, echoed without interpretation on failure.</param>
    /// <param name="frameCamera">Initial camera policy using these bounds and the actual measured viewport aspect.</param>
    public NativeScenePresentation(SceneDocument document, Bounds3 bounds, object identity,
        Func<Bounds3, float, CameraNavigationState> frameCamera)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(frameCamera);
        Document = document;
        Bounds = bounds;
        Identity = identity;
        FrameCamera = frameCamera;
    }

    /// <summary>The exact scene consumed by the existing native input factory.</summary>
    public SceneDocument Document { get; }
    /// <summary>The scene bounds in explicit adapter-normalized world units.</summary>
    public Bounds3 Bounds { get; }
    /// <summary>The uninterpreted adapter identity compared by reference, never by display name.</summary>
    public object Identity { get; }
    /// <summary>The borrowed initial framing policy; preserved cameras do not invoke it.</summary>
    public Func<Bounds3, float, CameraNavigationState> FrameCamera { get; }

    /// <summary>Formats a reproducible command using this exact source's captured options and the current render state.</summary>
    /// <remarks>The callback is synchronous and borrows no additional source owner. Null hides command copying.
    /// The presenter revokes it with this presentation; producers must capture immutable source options.</remarks>
    public Func<SceneCaptureState, string>? CreateCaptureCommand { get; init; }

    /// <summary>Enables a derived geometry map in this exact world's explicit ground-plane coordinates.</summary>
    /// <remarks>Null omits map mode. The adapter supplies units, axes and world/cell identity;
    /// Shared projects the adopted scene and retains its actual inspection domain.</remarks>
    public MapCoordinateSpace? MapCoordinates { get; init; }
}
