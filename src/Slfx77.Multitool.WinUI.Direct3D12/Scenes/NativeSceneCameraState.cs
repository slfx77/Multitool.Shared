using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>An immutable camera and movement mode captured before an adapter cancels source recomposition.</summary>
/// <remarks>No source, input keys, velocity, collision provider or native resource is retained.</remarks>
public sealed class NativeSceneCameraState
{
    /// <summary>Retains a valid immutable navigation state and rejects unknown movement modes.</summary>
    /// <param name="camera">The exact pose, pivot, lens and limits, including valid named pole views.</param>
    /// <param name="mode">Orbit, fly or walk; the replacement source must separately admit its collision requirements.</param>
    /// <exception cref="ArgumentNullException">The camera is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The movement mode is undefined.</exception>
    public NativeSceneCameraState(CameraNavigationState camera, CameraMotionMode mode)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (mode is not (CameraMotionMode.Orbit or CameraMotionMode.Fly or CameraMotionMode.Walk))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        Camera = camera;
        Mode = mode;
    }

    /// <summary>The exact existing immutable camera state; no pole, projection or pivot is reconstructed.</summary>
    public CameraNavigationState Camera { get; }

    /// <summary>The captured navigation mode, with transient input and physics intentionally excluded.</summary>
    public CameraMotionMode Mode { get; }
}
