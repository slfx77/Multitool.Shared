using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Portable BMT-derived flight and walk integration over the existing immutable camera state.</summary>
/// <remarks>
///     No keys, clocks, source ownership or current pose are retained here. Each call has fixed
///     internal work and at most three ground/ceiling queries plus one horizontal query; external query
///     work must itself observe cancellation. A thrown query, invalid result or cancellation publishes
///     neither a new camera nor new physics state. Walking with an <see cref="ICameraWalkerCollisionProvider" />
///     asks its walker members instead of the base ground and horizontal queries, each with the walker's state,
///     the camera's ground-plane facing after the look and the bounded elapsed seconds. The state comes from
///     <see cref="CameraMotionState.Walker" /> when this provider owns it, else from
///     <see cref="ICameraWalkerCollisionProvider.CreateWalkerState" />; each answer's state is handed on, and the
///     sample's last one is published with the camera. See NOTICE.md for retained source terms.
/// </remarks>
public static class CameraMotion
{
    /// <summary>Reports only modes supported by the supplied collision capabilities.</summary>
    /// <param name="mode">Requested navigation mode.</param>
    /// <param name="collision">Optional borrowed provider for the current source and pose.</param>
    /// <returns>True for orbit/flight or walking with actual ground support; false for unknown modes.</returns>
    public static bool CanUseMode(CameraMotionMode mode, ICameraCollisionProvider? collision = null)
    {
        return mode switch
        {
            CameraMotionMode.Orbit or CameraMotionMode.Fly => true,
            CameraMotionMode.Walk => collision?.CanSampleGround == true,
            _ => false
        };
    }

    /// <summary>Creates clean motion state without changing or retaining the caller's camera.</summary>
    /// <param name="options">Validated movement policy in the current source's units.</param>
    /// <param name="mode">Initial admitted mode.</param>
    /// <param name="collision">Provider required only when starting in walk mode.</param>
    /// <returns>Initial independent speed slots and cleared physics.</returns>
    /// <exception cref="ArgumentNullException">Options are null.</exception>
    /// <exception cref="NotSupportedException">The requested mode lacks its required capability.</exception>
    public static CameraMotionState Create(CameraMotionOptions options, CameraMotionMode mode = CameraMotionMode.Orbit,
        ICameraCollisionProvider? collision = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        RequireMode(mode, collision);
        return new CameraMotionState(options, mode);
    }

    /// <summary>Changes mode while retaining wheel-adjusted speeds and clearing world-relative physics.</summary>
    /// <param name="motion">Current immutable motion state.</param>
    /// <param name="mode">Requested mode.</param>
    /// <param name="collision">Current provider required for walking.</param>
    /// <returns>The same state for an unchanged mode, otherwise clean physics with retained speeds.</returns>
    /// <remarks>
    ///     Call Advance with zero elapsed time to seat a newly entered walk camera immediately.
    ///     Create fresh motion state after a source/coordinate replacement or teleport; do not reuse old recovery anchors.
    /// </remarks>
    /// <exception cref="NotSupportedException">The requested mode lacks its required capability.</exception>
    public static CameraMotionState ChangeMode(CameraMotionState motion, CameraMotionMode mode,
        ICameraCollisionProvider? collision = null)
    {
        ArgumentNullException.ThrowIfNull(motion);
        RequireMode(mode, collision);
        return motion.Mode == mode
            ? motion
            : new CameraMotionState(motion.Options, mode)
            {
                FlySpeed = motion.FlySpeed,
                WalkSpeed = motion.WalkSpeed
            };
    }

    /// <summary>Applies one look/movement sample and, when supported, bounded walk physics.</summary>
    /// <param name="camera">The sole current pose, pivot, lens and navigation limits.</param>
    /// <param name="motion">Prior mode, speeds and transient physics.</param>
    /// <param name="input">Already normalized device-independent input; orbit commands remain on CameraNavigation.</param>
    /// <param name="elapsedSeconds">Finite nonnegative elapsed seconds, clamped to the configured maximum.</param>
    /// <param name="collision">Borrowed current collision provider; never disposed by this helper.</param>
    /// <param name="cancellationToken">Cancellation checked before and after every external query and before publication.</param>
    /// <returns>A complete new camera/physics pair; orbit returns the original pair unchanged.</returns>
    /// <remarks>
    ///     Fly and walk preserve the lens and translate the pivot with the eye. Looking rotates
    ///     the pivot around the eye at its existing distance. Pitch clamps before either pole; an exact
    ///     named-view pole uses the existing right basis to recover a heading on the first look. Zero time
    ///     still permits look, wheel adjustment and initial walk seating, but never launches/integrates a jump.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Elapsed time is negative or non-finite.</exception>
    /// <exception cref="NotSupportedException">Walk ground support is absent.</exception>
    /// <exception cref="InvalidDataException">
    ///     A collision provider returns invalid heights or displacement, or a walker state it does not own.
    /// </exception>
    /// <exception cref="ArithmeticException">Movement exceeds finite coordinate or velocity representation.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    public static CameraMotionResult Advance(CameraNavigationState camera, CameraMotionState motion,
        CameraMotionInput input, float elapsedSeconds, ICameraCollisionProvider? collision = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(motion);
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        }

        RequireMode(motion.Mode, collision);
        if (motion.Mode == CameraMotionMode.Orbit)
        {
            return new CameraMotionResult(camera, motion);
        }

        var options = motion.Options;
        var elapsed = Math.Min(elapsedSeconds, options.MaximumDeltaSeconds);
        motion = ApplyScroll(motion, input.ScrollSteps);
        camera = ApplyLook(camera, input.LookRadians, options);
        var origin = camera.Pose.Position;
        var displacement = Movement(camera, motion, input, elapsed);
        var walker = motion.Mode == CameraMotionMode.Walk ? collision as ICameraWalkerCollisionProvider : null;
        var step = walker is null
            ? default
            : WalkerStep(walker, motion.Walker, GroundForward(camera, options.WorldUp), elapsed);
        if (motion.Mode == CameraMotionMode.Walk && displacement != Vector3.Zero && collision!.CanResolveHorizontal)
        {
            (displacement, step) = Constrain(collision, walker, origin, displacement, options.WorldUp, step,
                cancellationToken);
        }

        var eye = Translate(origin, displacement);
        if (motion.Mode == CameraMotionMode.Walk)
        {
            var support = Support(collision!, walker, eye, options.WorldUp, step, cancellationToken);
            (eye, motion) = Walk(eye, motion, (Held: input.Jump, Admitted: support.JumpAdmitted), elapsed,
                collision!, support.Height, cancellationToken);
            if (!ReferenceEquals(motion.Walker, support.Walker))
            {
                motion = motion with { Walker = support.Walker };
            }
        }

        if (eye != origin)
        {
            var pivot = Translate(camera.Pivot, (double)eye.X - origin.X, (double)eye.Y - origin.Y,
                (double)eye.Z - origin.Z);
            camera = new CameraNavigationState(eye, pivot, camera.Pose.Up, camera.Lens, camera.Limits);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new CameraMotionResult(camera, motion);
    }

    /// <summary>Rejects unavailable modes instead of silently treating walk as unrestricted flight.</summary>
    /// <param name="mode">Requested mode.</param>
    /// <param name="collision">Borrowed provider whose ground capability admits walking.</param>
    private static void RequireMode(CameraMotionMode mode, ICameraCollisionProvider? collision)
    {
        if (!CanUseMode(mode, collision))
        {
            throw new NotSupportedException("The camera mode requires an available ground collision provider.");
        }
    }

    /// <summary>Adjusts only the active mode's speed in a bounded logarithmic domain.</summary>
    /// <param name="motion">Current immutable speed state.</param>
    /// <param name="steps">Finite normalized wheel notches.</param>
    /// <returns>State with the active speed clamped to its explicit world-unit bounds.</returns>
    private static CameraMotionState ApplyScroll(CameraMotionState motion, float steps)
    {
        if (steps == 0)
        {
            return motion;
        }

        var options = motion.Options;
        var walking = motion.Mode == CameraMotionMode.Walk;
        var speed = walking ? motion.WalkSpeed : motion.FlySpeed;
        var maximum = walking ? options.MaximumWalkSpeed : options.MaximumFlySpeed;
        var logarithm = Math.Clamp(Math.Log(speed) + steps * Math.Log(options.ScrollFactor),
            Math.Log(options.MinimumSpeed), Math.Log(maximum));
        var adjusted = Math.Clamp((float)Math.Exp(logarithm), options.MinimumSpeed, maximum);
        return walking ? motion with { WalkSpeed = adjusted } : motion with { FlySpeed = adjusted };
    }

    /// <summary>Applies yaw and clamped elevation around the eye without introducing a second pose.</summary>
    /// <param name="camera">Existing camera, including a possible exact named-view pole.</param>
    /// <param name="look">Yaw right and pitch up in radians.</param>
    /// <param name="options">Normalized world-up and explicit pole margin.</param>
    /// <returns>A target-facing camera retaining eye, distance, lens and limits.</returns>
    private static CameraNavigationState ApplyLook(CameraNavigationState camera, Vector2 look,
        CameraMotionOptions options)
    {
        if (look == Vector2.Zero)
        {
            return camera;
        }

        var up = options.WorldUp;
        var heading = GroundForward(camera, up);
        var right = CameraMath.UnitCross(heading, up, nameof(camera));
        var yaw = Math.IEEERemainder(look.X, Math.Tau);
        var pitchLimit = Math.PI / 2 - options.PitchPoleMargin;
        var pitch = Math.Clamp(Math.Asin(Math.Clamp(CameraMath.Dot(camera.Pose.Forward, up), -1, 1)) + look.Y,
            -pitchLimit, pitchLimit);
        var horizontal = heading * (float)Math.Cos(yaw) + right * (float)Math.Sin(yaw);
        var direction = horizontal * (float)Math.Cos(pitch) + up * (float)Math.Sin(pitch);
        var unit = CameraMath.Unit(direction.X, direction.Y, direction.Z, nameof(look));
        var pivot = Translate(camera.Pose.Position, unit.X * camera.Distance, unit.Y * camera.Distance,
            unit.Z * camera.Distance);
        return new CameraNavigationState(camera.Pose.Position, pivot, up, camera.Lens, camera.Limits);
    }

    /// <summary>Resolves normalized diagonal motion in camera or ground-plane axes.</summary>
    /// <param name="camera">Current pose after any look command.</param>
    /// <param name="motion">Mode, speed and coordinate policy.</param>
    /// <param name="input">Movement axes and independent modifiers.</param>
    /// <param name="elapsed">Already bounded elapsed time.</param>
    /// <returns>A finite world-space displacement, or zero without movement.</returns>
    private static Vector3 Movement(CameraNavigationState camera, CameraMotionState motion, CameraMotionInput input,
        float elapsed)
    {
        if (elapsed == 0 || input.Movement == Vector3.Zero)
        {
            return Vector3.Zero;
        }

        var options = motion.Options;
        var walking = motion.Mode == CameraMotionMode.Walk;
        var forward = walking ? GroundForward(camera, options.WorldUp) : camera.Pose.Forward;
        var right = walking ? CameraMath.UnitCross(forward, options.WorldUp, nameof(camera)) : camera.Pose.Right;
        var vertical = walking ? 0 : input.Movement.Y;
        var x = (double)right.X * input.Movement.X + (double)forward.X * input.Movement.Z +
                (double)options.WorldUp.X * vertical;
        var y = (double)right.Y * input.Movement.X + (double)forward.Y * input.Movement.Z +
                (double)options.WorldUp.Y * vertical;
        var z = (double)right.Z * input.Movement.X + (double)forward.Z * input.Movement.Z +
                (double)options.WorldUp.Z * vertical;
        if (x == 0 && y == 0 && z == 0)
        {
            return Vector3.Zero;
        }

        var direction = CameraMath.Unit(x, y, z, nameof(input));
        var distance = (double)(walking ? motion.WalkSpeed : motion.FlySpeed) * elapsed;
        if (input.Boost)
        {
            distance *= options.BoostMultiplier;
        }

        if (input.Slow)
        {
            distance *= options.SlowMultiplier;
        }

        return new Vector3(CameraMath.Scalar(direction.X * distance), CameraMath.Scalar(direction.Y * distance),
            CameraMath.Scalar(direction.Z * distance));
    }

    /// <summary>Finds a ground-plane heading, preserving the existing right basis when forward is at a pole.</summary>
    /// <param name="camera">Existing valid orthonormal camera basis.</param>
    /// <param name="up">Normalized world-up direction.</param>
    /// <returns>A normalized ground-plane forward direction.</returns>
    private static Vector3 GroundForward(CameraNavigationState camera, Vector3 up)
    {
        var height = CameraMath.Dot(camera.Pose.Forward, up);
        var flat = camera.Pose.Forward - up * (float)height;
        if (flat.LengthSquared() > 0.00000001f)
        {
            return CameraMath.Unit(flat.X, flat.Y, flat.Z, nameof(camera));
        }

        return CameraMath.UnitCross(up, camera.Pose.Right, nameof(camera));
    }

    /// <summary>Validates collision output with a bounded Float32 tolerance and removes only numerical vertical residue.</summary>
    /// <param name="allowed">The provider's finite horizontal response.</param>
    /// <param name="requested">Original displacement whose length bounds the response.</param>
    /// <param name="up">Normalized height axis.</param>
    /// <returns>The admitted horizontal displacement.</returns>
    private static Vector3 ValidateHorizontal(Vector3 allowed, Vector3 requested, Vector3 up)
    {
        if (!float.IsFinite(allowed.X) || !float.IsFinite(allowed.Y) || !float.IsFinite(allowed.Z))
        {
            throw new InvalidDataException("The camera collision provider returned a non-finite displacement.");
        }

        var length = Math.Sqrt(CameraMath.Dot(requested, requested));
        var vertical = CameraMath.Dot(allowed, up);
        if (Math.Abs(vertical) > length * 0.00001 || CameraMath.Dot(allowed, allowed) > length * length * 1.00002)
        {
            throw new InvalidDataException("The camera collision provider enlarged or lifted a horizontal move.");
        }

        return allowed - up * (float)vertical;
    }

    /// <summary>Starts a walker provider's step for one sample from the walker's current state.</summary>
    /// <param name="walker">The provider walking this sample.</param>
    /// <param name="current">The motion's walker state, possibly null or another provider's.</param>
    /// <param name="facing">The camera's unit ground-plane forward after this sample's look.</param>
    /// <param name="elapsed">Bounded elapsed seconds, possibly zero.</param>
    /// <returns>A step with the current state when the provider owns it, else with a fresh state.</returns>
    /// <exception cref="InvalidDataException">The provider created a state it does not own.</exception>
    private static CameraWalkerStep WalkerStep(ICameraWalkerCollisionProvider walker, CameraWalkerState? current,
        Vector3 facing, float elapsed)
    {
        var state = current is not null && ReferenceEquals(current.Provider, walker)
            ? current
            : Owned(walker.CreateWalkerState(), walker);
        return new CameraWalkerStep(state, facing, elapsed);
    }

    /// <summary>Constrains a walk move through a walker provider's walker member, else the base member.</summary>
    /// <param name="collision">Provider that resolves horizontal moves.</param>
    /// <param name="walker">The same provider as a walker provider, or null for one without walker state.</param>
    /// <param name="eye">Finite eye before movement.</param>
    /// <param name="requested">Requested ground-plane displacement.</param>
    /// <param name="up">Normalized height axis.</param>
    /// <param name="step">The walker's step, unused without a walker.</param>
    /// <param name="cancellationToken">Cancellation checked on both sides of the external query.</param>
    /// <returns>The admitted displacement and the step carrying the walker's state to the ground query.</returns>
    private static (Vector3 Displacement, CameraWalkerStep Step) Constrain(ICameraCollisionProvider collision,
        ICameraWalkerCollisionProvider? walker, Vector3 eye, Vector3 requested, Vector3 up, CameraWalkerStep step,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (walker is null)
        {
            var allowed = collision.ResolveHorizontal(eye, requested, up, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return (ValidateHorizontal(allowed, requested, up), step);
        }

        var move = walker.ResolveWalkerHorizontal(eye, requested, up, step, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var state = Owned(move.State, walker);
        return (ValidateHorizontal(move.Displacement, requested, up),
            new CameraWalkerStep(state, step.Facing, step.ElapsedSeconds));
    }

    /// <summary>Samples the walk ground through a walker provider's walker member, else the base member.</summary>
    /// <param name="collision">Provider with ground support.</param>
    /// <param name="walker">The same provider as a walker provider, or null for one without walker state.</param>
    /// <param name="eye">Eye after horizontal movement.</param>
    /// <param name="up">Normalized height axis.</param>
    /// <param name="step">The walker's step after the move, unused without a walker.</param>
    /// <param name="cancellationToken">Cancellation checked on both sides of the external query.</param>
    /// <returns>
    ///     The finite signed floor height or null, whether a held jump may launch (always without a walker), and the
    ///     walker's state after the sample (null without a walker).
    /// </returns>
    private static (float? Height, bool JumpAdmitted, CameraWalkerState? Walker) Support(
        ICameraCollisionProvider collision, ICameraWalkerCollisionProvider? walker, Vector3 eye, Vector3 up,
        CameraWalkerStep step, CancellationToken cancellationToken)
    {
        if (walker is null)
        {
            return (Height(collision, eye, up, false, cancellationToken), true, null);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var answer = walker.SampleWalkerGround(eye, up, step, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return (Finite(answer.Height), answer.JumpAdmitted, Owned(answer.State, walker));
    }

    /// <summary>Refuses a walker state that the provider walking the sample did not create.</summary>
    /// <param name="state">The provider's state, null in a default answer.</param>
    /// <param name="walker">The provider walking the sample.</param>
    /// <returns>The owned state.</returns>
    /// <exception cref="InvalidDataException">The state is missing or another provider's.</exception>
    private static CameraWalkerState Owned(CameraWalkerState? state, ICameraWalkerCollisionProvider walker)
    {
        return state is not null && ReferenceEquals(state.Provider, walker)
            ? state
            : throw new InvalidDataException("The camera collision provider returned a walker state it does not own.");
    }

    /// <summary>Seats or integrates walking with explicit jump anchors and bounded groundless-fall recovery.</summary>
    /// <param name="eye">Position after horizontal movement.</param>
    /// <param name="motion">Current immutable walk physics.</param>
    /// <param name="jump">Held jump input, and whether the provider admits a launch in this sample.</param>
    /// <param name="elapsed">Bounded elapsed seconds, possibly zero for mode entry.</param>
    /// <param name="collision">Provider with ground support.</param>
    /// <param name="ground">This sample's validated signed floor height, or null for unknown ground.</param>
    /// <param name="cancellationToken">Cancellation for every query and the final caller publication.</param>
    /// <returns>The resulting eye and private next physics state.</returns>
    private static (Vector3 Eye, CameraMotionState Motion) Walk(Vector3 eye, CameraMotionState motion,
        (bool Held, bool Admitted) jump, float elapsed, ICameraCollisionProvider collision, float? ground,
        CancellationToken cancellationToken)
    {
        var options = motion.Options;
        if (!jump.Held)
        {
            motion = motion with { JumpBlockedUntilRelease = false };
        }

        if (!motion.HeightSettled && ground is { } initialGround)
        {
            eye = AtHeight(eye, options.WorldUp, (double)initialGround + options.EyeHeight);
            motion = Land(motion, eye);
        }

        if (!motion.IsAirborne && jump.Held && jump.Admitted && elapsed > 0 && !motion.JumpBlockedUntilRelease)
        {
            var anchor = ground is { } currentGround
                ? AtHeight(eye, options.WorldUp, (double)currentGround + options.EyeHeight)
                : motion.LastGroundedPosition;
            if (anchor is not null)
            {
                motion = motion with
                {
                    IsAirborne = true, VerticalVelocity = options.JumpSpeed, JumpAnchor = anchor
                };
            }
        }

        if (!motion.IsAirborne)
        {
            return Grounded(eye, motion, ground, elapsed, collision, cancellationToken);
        }

        if (elapsed == 0)
        {
            return (eye, motion);
        }

        var velocity = CameraMath.Scalar(motion.VerticalVelocity - (double)options.Gravity * elapsed);
        var nextHeight = CameraMath.Dot(eye, options.WorldUp) + velocity * (double)elapsed;
        if (velocity > 0 && collision.CanSampleCeiling)
        {
            var ceiling = Height(collision, eye, options.WorldUp, true, cancellationToken);
            if (ceiling is { } upper && nextHeight > upper - (double)options.CeilingHeadroom)
            {
                nextHeight = upper - (double)options.CeilingHeadroom;
                velocity = 0;
            }
        }

        motion = motion with { VerticalVelocity = velocity };
        if (velocity <= 0)
        {
            if (ground is null)
            {
                if (motion.JumpAnchor is { } jumpAnchor)
                {
                    return (jumpAnchor, Land(motion, jumpAnchor) with { JumpBlockedUntilRelease = true });
                }

                var steps = checked(motion.GroundlessFallSteps + 1);
                var excessiveDrop = motion.LastGroundedPosition is { } floor &&
                                    nextHeight < CameraMath.Dot(floor, options.WorldUp) - options.MaximumFallDrop;
                if (steps >= options.MaximumGroundlessFallSteps || excessiveDrop)
                {
                    if (motion.LastGroundedPosition is { } safe)
                    {
                        return (safe, Land(motion, safe));
                    }

                    return (AtHeight(eye, options.WorldUp, nextHeight), motion with
                    {
                        IsAirborne = false, VerticalVelocity = 0, JumpAnchor = null,
                        GroundlessFallSteps = 0, HeightSettled = true
                    });
                }

                motion = motion with { GroundlessFallSteps = steps };
            }
            else
            {
                motion = motion with { GroundlessFallSteps = 0 };
                var floorHeight = ground.Value + (double)options.EyeHeight;
                if (nextHeight <= floorHeight)
                {
                    eye = AtHeight(eye, options.WorldUp, floorHeight);
                    return (eye, Land(motion, eye));
                }
            }
        }
        else
        {
            motion = motion with { GroundlessFallSteps = 0 };
        }

        return (AtHeight(eye, options.WorldUp, nextHeight), motion);
    }

    /// <summary>Eases small steps, starts natural ledge falls and preserves height over unknown ground.</summary>
    /// <param name="eye">Current finite eye position.</param>
    /// <param name="motion">Grounded state after optional initial seating.</param>
    /// <param name="ground">Known signed floor height, or null for unavailable terrain.</param>
    /// <param name="elapsed">Bounded elapsed seconds.</param>
    /// <param name="collision">Optional ceiling support for actual rises.</param>
    /// <param name="cancellationToken">Cancellation for a ceiling query.</param>
    /// <returns>Smoothed eye and exact safe floor anchor, or an armed natural fall.</returns>
    private static (Vector3 Eye, CameraMotionState Motion) Grounded(Vector3 eye, CameraMotionState motion,
        float? ground, float elapsed, ICameraCollisionProvider collision, CancellationToken cancellationToken)
    {
        if (ground is null || elapsed == 0)
        {
            return (eye, motion);
        }

        var options = motion.Options;
        var height = CameraMath.Dot(eye, options.WorldUp);
        var target = ground.Value + (double)options.EyeHeight;
        if (target < height - options.FallThreshold)
        {
            return (eye, motion with { IsAirborne = true, VerticalVelocity = 0, JumpAnchor = null });
        }

        if (target > height + options.StepRiseThreshold && collision.CanSampleCeiling)
        {
            var ceiling = Height(collision, eye, options.WorldUp, true, cancellationToken);
            if (ceiling is { } upper)
            {
                target = Math.Min(target, upper - (double)options.CeilingHeadroom);
            }
        }

        var next = height + (target - height) * (1 - Math.Exp(-options.StepSmoothingRate * elapsed));
        if (Math.Abs(target - next) < options.StepSettleTolerance)
        {
            next = target;
        }

        return (AtHeight(eye, options.WorldUp, next), motion with
        {
            LastGroundedPosition = AtHeight(eye, options.WorldUp, target), GroundlessFallSteps = 0
        });
    }

    /// <summary>Records a confirmed safe pose and clears only completed jump/fall state.</summary>
    /// <param name="motion">Previous immutable physics.</param>
    /// <param name="eye">Exact confirmed safe eye position.</param>
    /// <returns>Grounded physics retaining speed and any held-jump recovery latch.</returns>
    private static CameraMotionState Land(CameraMotionState motion, Vector3 eye)
    {
        return motion with
        {
            IsAirborne = false, VerticalVelocity = 0, HeightSettled = true,
            LastGroundedPosition = eye, JumpAnchor = null, GroundlessFallSteps = 0
        };
    }

    /// <summary>Executes one cancellable finite collision height query.</summary>
    /// <param name="collision">Borrowed provider with the requested capability.</param>
    /// <param name="eye">Current finite eye position.</param>
    /// <param name="up">Normalized height axis.</param>
    /// <param name="ceiling">Whether to query overhead geometry instead of ground.</param>
    /// <param name="cancellationToken">Cancellation checked on both sides of the external call.</param>
    /// <returns>The finite signed height, or null when geometry is absent or unknown.</returns>
    private static float? Height(ICameraCollisionProvider collision, Vector3 eye, Vector3 up, bool ceiling,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = ceiling
            ? collision.SampleCeiling(eye, up, cancellationToken)
            : collision.SampleGround(eye, up, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return Finite(value);
    }

    /// <summary>Refuses a non-finite provider height.</summary>
    /// <param name="value">A provider's signed height, or null when geometry is absent or unknown.</param>
    /// <returns>The unchanged height.</returns>
    /// <exception cref="InvalidDataException">The height is non-finite.</exception>
    private static float? Finite(float? value)
    {
        if (value is { } height && !float.IsFinite(height))
        {
            throw new InvalidDataException("The camera collision provider returned a non-finite height.");
        }

        return value;
    }

    /// <summary>Changes only signed world-up height and rejects unrepresentable results.</summary>
    /// <param name="eye">Finite source eye.</param>
    /// <param name="up">Normalized height axis.</param>
    /// <param name="height">Desired signed height in document coordinates.</param>
    /// <returns>A finite position on the same horizontal column.</returns>
    private static Vector3 AtHeight(Vector3 eye, Vector3 up, double height)
    {
        var change = height - CameraMath.Dot(eye, up);
        return Translate(eye, up.X * change, up.Y * change, up.Z * change);
    }

    /// <summary>Adds a finite world displacement without Float32 intermediate overflow.</summary>
    /// <param name="origin">Source point.</param>
    /// <param name="displacement">World-space displacement.</param>
    /// <returns>The finite rounded point.</returns>
    private static Vector3 Translate(Vector3 origin, Vector3 displacement)
    {
        return Translate(origin, displacement.X, displacement.Y, displacement.Z);
    }

    /// <summary>Adds double-precision world displacement and rejects unrepresentable coordinates.</summary>
    /// <param name="origin">Source point.</param>
    /// <param name="x">First displacement component.</param>
    /// <param name="y">Second displacement component.</param>
    /// <param name="z">Third displacement component.</param>
    /// <returns>The finite rounded point.</returns>
    private static Vector3 Translate(Vector3 origin, double x, double y, double z)
    {
        return new Vector3(CameraMath.Scalar(origin.X + x), CameraMath.Scalar(origin.Y + y),
            CameraMath.Scalar(origin.Z + z));
    }
}
