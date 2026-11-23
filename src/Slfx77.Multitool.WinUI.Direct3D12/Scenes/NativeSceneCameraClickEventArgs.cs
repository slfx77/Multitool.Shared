using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One accepted stationary release paired with its actual acknowledged native camera and sample.</summary>
/// <remarks>
///     This observation acquires no source ownership. Internal opaque admission markers retain no
///     view, input, request, pose or native resource. NativeSceneView.TryInspect additionally checks their
///     current authority; copying the public snapshot does not create another accepted click.
/// </remarks>
public sealed class NativeSceneCameraClickEventArgs : EventArgs
{
    /// <summary>Retains a validated in-panel release and one current complete acknowledgement.</summary>
    /// <param name="position">Finite normalized right/down coordinates within the panel.</param>
    /// <param name="snapshot">Actual current presented snapshot, including its camera.</param>
    /// <param name="viewAuthority">Opaque identity of the minting controller.</param>
    /// <param name="inputAuthority">Opaque identity of the original input context.</param>
    /// <param name="inputBinding">Original input binding ordinal.</param>
    /// <param name="cameraCommand">Original camera command authority.</param>
    /// <param name="ordinal">Controller-minted physical click ordinal.</param>
    internal NativeSceneCameraClickEventArgs(Vector2 position, NativeSceneViewSnapshot snapshot,
        object viewAuthority, object inputAuthority, long inputBinding, long cameraCommand, long ordinal)
    {
        Position = position;
        Snapshot = snapshot;
        ViewAuthority = viewAuthority;
        InputAuthority = inputAuthority;
        InputBinding = inputBinding;
        CameraCommand = cameraCommand;
        Ordinal = ordinal;
    }

    /// <summary>
    ///     Gets normalized right/down panel coordinates; contained framing names the admitted device pixel's center,
    ///     while full-surface input remains continuous.
    /// </summary>
    public Vector2 Position { get; }

    /// <summary>Gets the exact acknowledged request/sample/camera packet; generation zero can be valid.</summary>
    public NativeSceneViewSnapshot Snapshot { get; }

    /// <summary>Gets the opaque owning-view authority without retaining its controller.</summary>
    internal object ViewAuthority { get; }

    /// <summary>Gets the opaque input context without retaining its input owner.</summary>
    internal object InputAuthority { get; }

    /// <summary>Gets the input binding required for delayed use of this packet.</summary>
    internal long InputBinding { get; }

    /// <summary>Gets the original command epoch, independent of native presentation generation.</summary>
    internal long CameraCommand { get; }

    /// <summary>Gets the single controller-minted click ordinal.</summary>
    internal long Ordinal { get; }
}
