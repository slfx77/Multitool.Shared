using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Validated immutable movement policy in explicit document coordinates and units.</summary>
/// <remarks>
///     Defaults reproduce Bethesda's classic-unit movement policy. They are not a game-unit
///     detector: callers must supply the correct scale or explicit dimensioned values. Every dimensioned
///     value is scaled once at construction, so replacing options cannot compound wheel adjustments.
/// </remarks>
public sealed class CameraMotionOptions
{
    /// <summary>Normalizes world up and validates scaled motion, collision and numerical bounds.</summary>
    /// <param name="worldUp">Finite nonzero direction of increasing height.</param>
    /// <param name="unitScale">Positive conversion from the supplied dimensioned values to document units.</param>
    /// <param name="flySpeed">Initial flight speed before unit scaling.</param>
    /// <param name="walkSpeed">Initial walking speed before unit scaling.</param>
    /// <param name="minimumSpeed">Positive wheel-adjustment speed floor for both modes.</param>
    /// <param name="maximumFlySpeed">Inclusive flight speed ceiling.</param>
    /// <param name="maximumWalkSpeed">Inclusive walking speed ceiling.</param>
    /// <param name="boostMultiplier">Positive faster-movement modifier.</param>
    /// <param name="slowMultiplier">Positive slower-movement modifier.</param>
    /// <param name="scrollFactor">Speed ratio for one positive wheel notch, greater than one.</param>
    /// <param name="eyeHeight">Positive eye height above supported ground.</param>
    /// <param name="jumpSpeed">Positive jump launch speed.</param>
    /// <param name="gravity">Positive downward acceleration.</param>
    /// <param name="ceilingHeadroom">Nonnegative eye-to-ceiling clearance.</param>
    /// <param name="stepSmoothingRate">Positive exponential grounded-height approach rate per second.</param>
    /// <param name="fallThreshold">Downward step exceeding this positive gap begins a gravity fall.</param>
    /// <param name="stepRiseThreshold">Nonnegative rise that triggers a ceiling query.</param>
    /// <param name="stepSettleTolerance">Positive remaining gap that snaps to the exact step target.</param>
    /// <param name="maximumFallDrop">Positive groundless drop below the last safe floor that triggers recovery.</param>
    /// <param name="maximumGroundlessFallSteps">Positive bounded number of descending groundless samples.</param>
    /// <param name="maximumDeltaSeconds">Maximum integrated time per sample; excess stalled time is discarded.</param>
    /// <param name="pitchPoleMargin">Angular margin from either world-up pole, strictly between zero and pi/2.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value, scaled value, speed range or world-up direction is invalid.</exception>
    public CameraMotionOptions(Vector3 worldUp, float unitScale = 1, float flySpeed = 4096,
        float walkSpeed = 100, float minimumSpeed = 16, float maximumFlySpeed = 200000,
        float maximumWalkSpeed = 2048, float boostMultiplier = 4, float slowMultiplier = 0.25f,
        float scrollFactor = 1.2f, float eyeHeight = 112, float jumpSpeed = 700, float gravity = 1500,
        float ceilingHeadroom = 8, float stepSmoothingRate = 12, float fallThreshold = 48,
        float stepRiseThreshold = 1, float stepSettleTolerance = 0.05f, float maximumFallDrop = 8192,
        int maximumGroundlessFallSteps = 90, float maximumDeltaSeconds = 0.1f, float pitchPoleMargin = 0.01f)
    {
        WorldUp = CameraMath.Unit(worldUp.X, worldUp.Y, worldUp.Z, nameof(worldUp));
        UnitScale = Positive(unitScale, nameof(unitScale));
        FlySpeed = Scaled(flySpeed, nameof(flySpeed));
        WalkSpeed = Scaled(walkSpeed, nameof(walkSpeed));
        MinimumSpeed = Scaled(minimumSpeed, nameof(minimumSpeed));
        MaximumFlySpeed = Scaled(maximumFlySpeed, nameof(maximumFlySpeed));
        MaximumWalkSpeed = Scaled(maximumWalkSpeed, nameof(maximumWalkSpeed));
        if (MinimumSpeed > FlySpeed || FlySpeed > MaximumFlySpeed)
        {
            throw new ArgumentOutOfRangeException(nameof(flySpeed));
        }

        if (MinimumSpeed > WalkSpeed || WalkSpeed > MaximumWalkSpeed)
        {
            throw new ArgumentOutOfRangeException(nameof(walkSpeed));
        }

        BoostMultiplier = Positive(boostMultiplier, nameof(boostMultiplier));
        SlowMultiplier = Positive(slowMultiplier, nameof(slowMultiplier));
        if (!float.IsFinite(scrollFactor) || scrollFactor <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(scrollFactor));
        }

        ScrollFactor = scrollFactor;
        EyeHeight = Scaled(eyeHeight, nameof(eyeHeight));
        JumpSpeed = Scaled(jumpSpeed, nameof(jumpSpeed));
        Gravity = Scaled(gravity, nameof(gravity));
        CeilingHeadroom = Scaled(ceilingHeadroom, nameof(ceilingHeadroom), true);
        StepSmoothingRate = Positive(stepSmoothingRate, nameof(stepSmoothingRate));
        FallThreshold = Scaled(fallThreshold, nameof(fallThreshold));
        StepRiseThreshold = Scaled(stepRiseThreshold, nameof(stepRiseThreshold), true);
        StepSettleTolerance = Scaled(stepSettleTolerance, nameof(stepSettleTolerance));
        MaximumFallDrop = Scaled(maximumFallDrop, nameof(maximumFallDrop));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumGroundlessFallSteps);
        MaximumGroundlessFallSteps = maximumGroundlessFallSteps;
        MaximumDeltaSeconds = Positive(maximumDeltaSeconds, nameof(maximumDeltaSeconds));
        if (!float.IsFinite(pitchPoleMargin) || pitchPoleMargin <= 0 || pitchPoleMargin >= Math.PI / 2)
        {
            throw new ArgumentOutOfRangeException(nameof(pitchPoleMargin));
        }

        PitchPoleMargin = pitchPoleMargin;
    }

    /// <summary>The normalized height axis.</summary>
    public Vector3 WorldUp { get; }

    /// <summary>The explicit unit conversion applied once to dimensioned values.</summary>
    public float UnitScale { get; }

    /// <summary>The initial world-unit flight speed per second.</summary>
    public float FlySpeed { get; }

    /// <summary>The initial world-unit walking speed per second.</summary>
    public float WalkSpeed { get; }

    /// <summary>The inclusive world-unit speed floor.</summary>
    public float MinimumSpeed { get; }

    /// <summary>The inclusive world-unit flight speed ceiling.</summary>
    public float MaximumFlySpeed { get; }

    /// <summary>The inclusive world-unit walking speed ceiling.</summary>
    public float MaximumWalkSpeed { get; }

    /// <summary>The faster movement multiplier.</summary>
    public float BoostMultiplier { get; }

    /// <summary>The slower movement multiplier.</summary>
    public float SlowMultiplier { get; }

    /// <summary>The multiplicative speed ratio per positive wheel notch.</summary>
    public float ScrollFactor { get; }

    /// <summary>Eye height above the sampled ground, in document units.</summary>
    public float EyeHeight { get; }

    /// <summary>Initial upward jump speed in document units per second.</summary>
    public float JumpSpeed { get; }

    /// <summary>Downward acceleration in document units per second squared.</summary>
    public float Gravity { get; }

    /// <summary>Eye clearance below a sampled ceiling.</summary>
    public float CeilingHeadroom { get; }

    /// <summary>Grounded height smoothing rate per second.</summary>
    public float StepSmoothingRate { get; }

    /// <summary>The downward gap that starts a gravity fall.</summary>
    public float FallThreshold { get; }

    /// <summary>The upward gap that starts a ceiling query.</summary>
    public float StepRiseThreshold { get; }

    /// <summary>The gap that settles exactly at a grounded target.</summary>
    public float StepSettleTolerance { get; }

    /// <summary>The maximum groundless drop below a previously confirmed floor.</summary>
    public float MaximumFallDrop { get; }

    /// <summary>The maximum consecutive groundless descending samples.</summary>
    public int MaximumGroundlessFallSteps { get; }

    /// <summary>The maximum integrated seconds per sample, bounding stalled-frame displacement.</summary>
    public float MaximumDeltaSeconds { get; }

    /// <summary>The angle retained between look elevation and either world-up pole.</summary>
    public float PitchPoleMargin { get; }

    /// <summary>Rejects nonpositive or non-finite scalar policy values.</summary>
    /// <param name="value">Unscaled policy value.</param>
    /// <param name="name">Public argument name for validation failures.</param>
    /// <returns>The unchanged validated value.</returns>
    private static float Positive(float value, string name)
    {
        return float.IsFinite(value) && value > 0
            ? value
            : throw new ArgumentOutOfRangeException(name);
    }

    /// <summary>Scales a dimensioned value once without permitting overflow or positive-value underflow.</summary>
    /// <param name="value">Value in caller-selected reference units.</param>
    /// <param name="name">Public argument name for validation failures.</param>
    /// <param name="allowZero">Whether exact zero is supported by the policy.</param>
    /// <returns>The validated value in document units.</returns>
    private float Scaled(float value, string name, bool allowZero = false)
    {
        var scaled = (float)((double)value * UnitScale);
        if (!float.IsFinite(value) || value < 0 || (!allowZero && value == 0) ||
            !float.IsFinite(scaled) || (value > 0 && scaled <= 0))
        {
            throw new ArgumentOutOfRangeException(name);
        }

        return scaled;
    }
}
