namespace Slfx77.Multitool.Core.Presentation;

/// <summary>One completely validated motion result; failures leave both input states unchanged.</summary>
public sealed class CameraMotionResult
{
    /// <summary>Retains the complete camera and physics result after all queries and cancellation checks succeed.</summary>
    /// <param name="camera">The resulting sole pose, pivot and lens state.</param>
    /// <param name="motion">The corresponding immutable transient physics state.</param>
    internal CameraMotionResult(CameraNavigationState camera, CameraMotionState motion)
    {
        Camera = camera;
        Motion = motion;
    }

    /// <summary>The resulting camera state for the existing native owner to commit.</summary>
    public CameraNavigationState Camera { get; }

    /// <summary>The transient state to supply to the next motion sample.</summary>
    public CameraMotionState Motion { get; }
}
