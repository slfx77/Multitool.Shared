using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>One finite motion sample with no GUI key, pointer, timer or accumulation ownership.</summary>
public readonly record struct CameraMotionInput
{
    /// <summary>Validates a movement/look sample; default construction represents no input.</summary>
    /// <param name="movement">Right, world-up and forward axes respectively; a nonzero combined direction is normalized.</param>
    /// <param name="lookRadians">Yaw right and pitch up, already converted from the input device into radians.</param>
    /// <param name="scrollSteps">Normalized wheel notches controlling only the current fly/walk speed.</param>
    /// <param name="boost">Whether to apply the configured faster movement multiplier.</param>
    /// <param name="slow">Whether to apply the configured slower multiplier, independently of boost.</param>
    /// <param name="jump">Held jump state; ordinary landings can hop again, void recovery requires release.</param>
    /// <exception cref="ArgumentOutOfRangeException">A numeric input is non-finite.</exception>
    public CameraMotionInput(Vector3 movement, Vector2 lookRadians, float scrollSteps = 0,
        bool boost = false, bool slow = false, bool jump = false)
    {
        CameraMath.RequireFinite(movement, nameof(movement));
        if (!float.IsFinite(lookRadians.X) || !float.IsFinite(lookRadians.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(lookRadians));
        }

        if (!float.IsFinite(scrollSteps))
        {
            throw new ArgumentOutOfRangeException(nameof(scrollSteps));
        }

        Movement = movement;
        LookRadians = lookRadians;
        ScrollSteps = scrollSteps;
        Boost = boost;
        Slow = slow;
        Jump = jump;
    }

    /// <summary>Right, world-up and forward movement axes.</summary>
    public Vector3 Movement { get; }

    /// <summary>Yaw-right and pitch-up angles in radians.</summary>
    public Vector2 LookRadians { get; }

    /// <summary>Device-normalized speed adjustment notches.</summary>
    public float ScrollSteps { get; }

    /// <summary>Whether the faster movement modifier is held.</summary>
    public bool Boost { get; }

    /// <summary>Whether the slower movement modifier is held.</summary>
    public bool Slow { get; }

    /// <summary>Whether jump is held for this sample.</summary>
    public bool Jump { get; }
}
