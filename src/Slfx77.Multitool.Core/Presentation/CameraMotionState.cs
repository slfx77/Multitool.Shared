using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Immutable transient physics and independent mode speeds; the current camera pose remains external.</summary>
public sealed record CameraMotionState
{
    /// <summary>Creates a clean physics state using already validated policy and mode.</summary>
    /// <param name="options">Immutable coordinate and movement policy.</param>
    /// <param name="mode">An admitted navigation mode.</param>
    internal CameraMotionState(CameraMotionOptions options, CameraMotionMode mode)
    {
        Options = options;
        Mode = mode;
        FlySpeed = options.FlySpeed;
        WalkSpeed = options.WalkSpeed;
    }

    /// <summary>The validated coordinate and movement policy.</summary>
    public CameraMotionOptions Options { get; }

    /// <summary>The active navigation mode.</summary>
    public CameraMotionMode Mode { get; }

    /// <summary>The current flight speed, unaffected by walk wheel adjustments.</summary>
    public float FlySpeed { get; internal init; }

    /// <summary>The current walking speed, unaffected by flight wheel adjustments.</summary>
    public float WalkSpeed { get; internal init; }

    /// <summary>Whether walk motion is currently integrating gravity.</summary>
    public bool IsAirborne { get; internal init; }

    /// <summary>Signed world-up velocity during a jump or fall.</summary>
    public float VerticalVelocity { get; internal init; }

    /// <summary>Whether void recovery requires releasing jump before another launch.</summary>
    public bool JumpBlockedUntilRelease { get; internal init; }

    /// <summary>
    ///     The walk collision provider's own state for this walker, threaded through each walk sample by
    ///     <see cref="CameraMotion" />; null before the first walk sample with an
    ///     <see cref="ICameraWalkerCollisionProvider" />, after a walk sample with a provider that does not
    ///     implement it, and in every newly created or mode-changed state.
    /// </summary>
    public CameraWalkerState? Walker { get; internal init; }

    /// <summary>Whether the current walk mode has seated its initial eye height.</summary>
    internal bool HeightSettled { get; init; }

    /// <summary>The last exact eye position above a confirmed floor, never an invented ground plane.</summary>
    internal Vector3? LastGroundedPosition { get; init; }

    /// <summary>The explicitly armed jump's safe launch pose.</summary>
    internal Vector3? JumpAnchor { get; init; }

    /// <summary>The bounded count of consecutive descending samples without a known floor.</summary>
    internal int GroundlessFallSteps { get; init; }
}
