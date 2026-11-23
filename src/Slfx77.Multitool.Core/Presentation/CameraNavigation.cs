using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Immutable orbit, screen-space pan and lens-specific dolly operations in explicit document coordinates.</summary>
/// <remarks>
///     Every operation has constant cost and creates only fixed-size result objects. Input bindings,
///     wheel gains, angular constraints, named views, game axes and collision rules remain caller policies.
/// </remarks>
public static class CameraNavigation
{
    /// <summary>Moves the pivot and eye together without changing the viewing basis, lens or navigation limits.</summary>
    /// <param name="state">Required immutable source state.</param>
    /// <param name="pivot">Finite destination pivot in the same document coordinates.</param>
    /// <returns>A translated state, or the original state when its pivot is unchanged.</returns>
    /// <exception cref="ArgumentException">
    ///     The destination is invalid or rounded endpoints no longer preserve the viewing
    ///     direction.
    /// </exception>
    /// <exception cref="ArithmeticException">
    ///     Translated coordinates or an eye satisfying the existing distance limits are
    ///     unrepresentable.
    /// </exception>
    /// <remarks>
    ///     Eye-to-pivot displacement is accumulated in double precision and rounded only at the
    ///     destination. The same bounded neighbor admission as pan and dolly handles exact distance limits.
    ///     Forward, right, up, projection extent and clipping planes remain unchanged; no framing or terrain policy is
    ///     applied.
    /// </remarks>
    public static CameraNavigationState Recenter(CameraNavigationState state, Vector3 pivot)
    {
        ArgumentNullException.ThrowIfNull(state);
        CameraMath.RequireFinite(pivot, nameof(pivot));
        if (pivot == state.Pivot)
        {
            return state;
        }

        var eye = RepresentEye(pivot.X + ((double)state.Pose.Position.X - state.Pivot.X),
            pivot.Y + ((double)state.Pose.Position.Y - state.Pivot.Y),
            pivot.Z + ((double)state.Pose.Position.Z - state.Pivot.Z), pivot, state.Limits);
        return new CameraNavigationState(state, eye, pivot);
    }

    /// <summary>Rotates the eye and current up basis around the pivot using an explicit world-space rotation.</summary>
    /// <param name="state">Required valid source state; it remains unchanged on success or failure.</param>
    /// <param name="rotation">Finite nonzero quaternion, normalized with scaled double arithmetic.</param>
    /// <returns>A new target-facing state, or the same state for an identity rotation.</returns>
    /// <exception cref="ArgumentException">An input, rotated basis or actual rounded distance is invalid.</exception>
    /// <exception cref="ArithmeticException">A rotated coordinate cannot be represented in Float32.</exception>
    public static CameraNavigationState Orbit(CameraNavigationState state, Quaternion rotation)
    {
        return OrbitCore(state, rotation, null);
    }

    /// <summary>Rotates around the pivot while deriving roll from a caller-selected fixed world-up hint.</summary>
    /// <param name="state">Required valid source state.</param>
    /// <param name="rotation">Finite nonzero world-space quaternion; its scale is immaterial.</param>
    /// <param name="upHint">Finite nonzero world-space roll reference, nonparallel to the resulting view.</param>
    /// <returns>A new target-facing state, or the same state for identity rotation after validating the hint.</returns>
    /// <exception cref="ArgumentException">An input, pole orientation or actual rounded distance is invalid.</exception>
    /// <exception cref="ArithmeticException">A rotated coordinate cannot be represented in Float32.</exception>
    /// <remarks>
    ///     No pole epsilon, elevation clamp or replacement up axis is inferred. Identity rotation
    ///     does not change existing roll; callers construct an explicit new state to change roll alone.
    /// </remarks>
    public static CameraNavigationState OrbitWithUpHint(CameraNavigationState state, Quaternion rotation,
        Vector3 upHint)
    {
        return OrbitCore(state, rotation, upHint);
    }

    /// <summary>Translates eye and pivot so geometry on the pivot plane moves by the supplied viewport delta.</summary>
    /// <param name="state">Required valid source state.</param>
    /// <param name="viewportDelta">Finite translation of viewed geometry: positive right and down.</param>
    /// <param name="viewportWidth">Actual positive viewport width in the same units as the delta.</param>
    /// <param name="viewportHeight">Actual positive viewport height in the same units as the delta.</param>
    /// <returns>A new state validated with that viewport, or the same state for a zero delta.</returns>
    /// <exception cref="ArgumentException">An input, translated basis or rounded distance is invalid.</exception>
    /// <exception cref="ArithmeticException">The translation or viewport frame is unrepresentable.</exception>
    /// <remarks>
    ///     Perspective motion uses pivot depth and the actual frame's rounded projection scales;
    ///     orthographic motion is depth-independent. This screen-space operation does not pan along a ground plane.
    /// </remarks>
    public static CameraNavigationState Pan(CameraNavigationState state, Vector2 viewportDelta,
        float viewportWidth, float viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!float.IsFinite(viewportDelta.X) || !float.IsFinite(viewportDelta.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(viewportDelta));
        }

        var frame = state.CreateFrame(viewportWidth, viewportHeight);
        if (viewportDelta == Vector2.Zero)
        {
            return state;
        }

        var forward = state.Pose.Forward;
        var depth = state.Lens.IsPerspective
            ? ((double)state.Pivot.X - state.Pose.Position.X) * forward.X +
              ((double)state.Pivot.Y - state.Pose.Position.Y) * forward.Y +
              ((double)state.Pivot.Z - state.Pose.Position.Z) * forward.Z
            : 1;
        var right = -2d * viewportDelta.X / viewportWidth * depth / frame.Projection.M11;
        var up = 2d * viewportDelta.Y / viewportHeight * depth / frame.Projection.M22;
        var x = state.Pose.Right.X * right + state.Pose.Up.X * up;
        var y = state.Pose.Right.Y * right + state.Pose.Up.Y * up;
        var z = state.Pose.Right.Z * right + state.Pose.Up.Z * up;
        var pivot = Translate(state.Pivot, x, y, z);
        var eye = RepresentEye(state.Pose.Position.X + x, state.Pose.Position.Y + y,
            state.Pose.Position.Z + z, pivot, state.Limits);
        var result = new CameraNavigationState(eye, pivot, state.Pose.Up, state.Lens, state.Limits);
        _ = result.CreateFrame(viewportWidth, viewportHeight);
        return result;
    }

    /// <summary>Scales perspective eye distance or full orthographic height within the explicit inclusive limits.</summary>
    /// <param name="state">Required valid state whose current distance/height already satisfies its limits.</param>
    /// <param name="factor">Positive finite scale; values above one zoom out, below one zoom in.</param>
    /// <returns>A new state, or the same state when the clamped quantity is unchanged.</returns>
    /// <exception cref="ArgumentException">The factor or actual rounded result is invalid.</exception>
    /// <exception cref="ArithmeticException">A resulting eye coordinate is unrepresentable.</exception>
    /// <remarks>
    ///     Near/far clipping and perspective field of view are preserved exactly. Factor multiplication
    ///     may saturate at the caller's bounds. At a rounding boundary, a bounded finite-precision error ranking
    ///     selects an admissible immediate Float32 neighbor without widening the limits; absence means explicit failure.
    ///     The pivot is unchanged. Framed bounds may leave the preserved clipping interval.
    /// </remarks>
    public static CameraNavigationState Dolly(CameraNavigationState state, double factor)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }

        if (factor == 1)
        {
            return state;
        }

        if (!state.Lens.IsPerspective)
        {
            var height = (float)Math.Clamp(state.Lens.VerticalExtent * factor,
                state.Limits.MinimumOrthographicHeight, state.Limits.MaximumOrthographicHeight);
            if (height == state.Lens.VerticalExtent)
            {
                return state;
            }

            var lens = CameraLens.Orthographic(height, state.Lens.Near, state.Lens.Far);
            return new CameraNavigationState(state.Pose.Position, state.Pivot, state.Pose.Up, lens, state.Limits);
        }

        var distance = Math.Clamp(state.Distance * factor, state.Limits.MinimumDistance, state.Limits.MaximumDistance);
        if (distance == state.Distance)
        {
            return state;
        }

        var scale = distance / state.Distance;
        var eye = RepresentEye(state.Pivot.X + ((double)state.Pose.Position.X - state.Pivot.X) * scale,
            state.Pivot.Y + ((double)state.Pose.Position.Y - state.Pivot.Y) * scale,
            state.Pivot.Z + ((double)state.Pose.Position.Z - state.Pivot.Z) * scale, state.Pivot, state.Limits);
        if (eye == state.Pose.Position)
        {
            return state;
        }

        return new CameraNavigationState(eye, state.Pivot, state.Pose.Up, state.Lens, state.Limits);
    }

    /// <summary>Applies a normalized quaternion to both the radial vector and the explicit roll policy.</summary>
    /// <param name="state">Required source state.</param>
    /// <param name="rotation">Nonzero finite quaternion.</param>
    /// <param name="upHint">Fixed world reference, or null to rotate the current up basis.</param>
    /// <returns>A fully constructed immutable result without changing any source object.</returns>
    private static CameraNavigationState OrbitCore(CameraNavigationState state, Quaternion rotation, Vector3? upHint)
    {
        ArgumentNullException.ThrowIfNull(state);
        var unit = Normalize(rotation);
        var eye = state.Pose.Position;
        if (unit.X == 0 && unit.Y == 0 && unit.Z == 0)
        {
            if (upHint.HasValue)
            {
                _ = CameraPose.LookAt(eye, state.Pivot, upHint.Value);
            }

            return state;
        }

        var offset = Rotate((double)eye.X - state.Pivot.X, (double)eye.Y - state.Pivot.Y,
            (double)eye.Z - state.Pivot.Z, unit);
        var moved = RepresentEye(state.Pivot.X + offset.X, state.Pivot.Y + offset.Y,
            state.Pivot.Z + offset.Z, state.Pivot, state.Limits);
        var rotatedUp = Rotate(state.Pose.Up.X, state.Pose.Up.Y, state.Pose.Up.Z, unit);
        var up = upHint ?? CameraMath.Unit(rotatedUp.X, rotatedUp.Y, rotatedUp.Z, nameof(rotation));
        return new CameraNavigationState(moved, state.Pivot, up, state.Lens, state.Limits);
    }

    /// <summary>Normalizes a quaternion without overflow or underflow from its original scale.</summary>
    /// <param name="value">Quaternion whose finite nonzero magnitude represents a rotation.</param>
    /// <returns>Double-precision unit components, retaining the quaternion's original sign.</returns>
    private static (double X, double Y, double Z, double W) Normalize(Quaternion value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) ||
            !float.IsFinite(value.W))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        var scale = Math.Max(Math.Max(Math.Abs((double)value.X), Math.Abs((double)value.Y)),
            Math.Max(Math.Abs((double)value.Z), Math.Abs((double)value.W)));
        if (scale == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        var x = value.X / scale;
        var y = value.Y / scale;
        var z = value.Z / scale;
        var w = value.W / scale;
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        return (x / length, y / length, z / length, w / length);
    }

    /// <summary>Rotates a double-precision vector by a unit quaternion without prematurely rounding a large radial vector.</summary>
    /// <param name="x">First vector component.</param>
    /// <param name="y">Second vector component.</param>
    /// <param name="z">Third vector component.</param>
    /// <param name="q">Normalized quaternion.</param>
    /// <returns>The three rotated components.</returns>
    private static (double X, double Y, double Z) Rotate(double x, double y, double z,
        (double X, double Y, double Z, double W) q)
    {
        var crossX = 2 * (q.Y * z - q.Z * y);
        var crossY = 2 * (q.Z * x - q.X * z);
        var crossZ = 2 * (q.X * y - q.Y * x);
        return (x + q.W * crossX + q.Y * crossZ - q.Z * crossY,
            y + q.W * crossY + q.Z * crossX - q.X * crossZ,
            z + q.W * crossZ + q.X * crossY - q.Y * crossX);
    }

    /// <summary>
    ///     Rounds an ideal eye, selecting only an immediate Float32 neighbor if nearest rounding crosses an exact
    ///     distance bound.
    /// </summary>
    /// <param name="x">Ideal first eye coordinate in double precision.</param>
    /// <param name="y">Ideal second eye coordinate.</param>
    /// <param name="z">Ideal third eye coordinate.</param>
    /// <param name="pivot">Exact retained or translated Float32 pivot.</param>
    /// <param name="limits">Inclusive distance bounds that are never widened.</param>
    /// <returns>
    ///     The nearest rounded point, or an admissible neighbor ranked by computed squared error, then sorted absolute
    ///     component errors.
    /// </returns>
    /// <exception cref="ArithmeticException">The ideal coordinate or its bounded admissible neighborhood is unrepresentable.</exception>
    private static Vector3 RepresentEye(double x, double y, double z, Vector3 pivot, CameraNavigationLimits limits)
    {
        var nearest = new Vector3(CameraMath.Scalar(x), CameraMath.Scalar(y), CameraMath.Scalar(z));
        if (AdmittedDistance(nearest, pivot, limits))
        {
            return nearest;
        }

        Vector3? best = null;
        var bestError = double.PositiveInfinity;
        var bestComponents = (double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        for (var ix = -1; ix <= 1; ix++)
        for (var iy = -1; iy <= 1; iy++)
        for (var iz = -1; iz <= 1; iz++)
        {
            var candidate = new Vector3(Neighbor(nearest.X, ix), Neighbor(nearest.Y, iy), Neighbor(nearest.Z, iz));
            if (!float.IsFinite(candidate.X) || !float.IsFinite(candidate.Y) || !float.IsFinite(candidate.Z) ||
                !AdmittedDistance(candidate, pivot, limits))
            {
                continue;
            }

            var dx = candidate.X - x;
            var dy = candidate.Y - y;
            var dz = candidate.Z - z;
            var error = dx * dx + dy * dy + dz * dz;
            var components = OrderedErrors(dx, dy, dz);
            if (error > bestError || (error == bestError && components.CompareTo(bestComponents) >= 0))
            {
                continue;
            }

            best = candidate;
            bestError = error;
            bestComponents = components;
        }

        return best ??
               throw new ArithmeticException(
                   "No immediate Float32 eye neighbor satisfies the exact navigation distance bounds.");
    }

    /// <summary>Retains each absolute error when a squared sum loses a small coordinate term beside a larger one.</summary>
    /// <param name="x">First signed coordinate error.</param>
    /// <param name="y">Second signed coordinate error.</param>
    /// <param name="z">Third signed coordinate error.</param>
    /// <returns>Errors sorted largest, middle, smallest for deterministic lexicographic comparison of rounded sum ties.</returns>
    private static (double Largest, double Middle, double Smallest) OrderedErrors(double x, double y, double z)
    {
        x = Math.Abs(x);
        y = Math.Abs(y);
        z = Math.Abs(z);
        if (x < y)
        {
            (x, y) = (y, x);
        }

        if (y < z)
        {
            (y, z) = (z, y);
        }

        if (x < y)
        {
            (x, y) = (y, x);
        }

        return (x, y, z);
    }

    /// <summary>Checks the same actual-distance interval used by public state construction, without an epsilon.</summary>
    /// <param name="eye">Candidate finite eye position.</param>
    /// <param name="pivot">Retained finite target.</param>
    /// <param name="limits">Exact caller-supplied interval.</param>
    /// <returns>Whether the actual rounded endpoint distance lies in the inclusive interval.</returns>
    private static bool AdmittedDistance(Vector3 eye, Vector3 pivot, CameraNavigationLimits limits)
    {
        var distance = CameraNavigationState.MeasureDistance(eye, pivot);
        return distance >= limits.MinimumDistance && distance <= limits.MaximumDistance;
    }

    /// <summary>Returns the selected adjacent representable coordinate without any scale-dependent tolerance.</summary>
    /// <param name="value">Nearest rounded coordinate.</param>
    /// <param name="direction">Minus one, zero or one for the lower, original or upper coordinate.</param>
    /// <returns>The requested immediate Float32 neighbor, possibly infinite at an exponent boundary.</returns>
    private static float Neighbor(float value, int direction)
    {
        return direction switch
        {
            -1 => float.BitDecrement(value),
            1 => float.BitIncrement(value),
            _ => value
        };
    }

    /// <summary>Adds an unrounded displacement and rejects coordinates outside the finite Float32 domain.</summary>
    /// <param name="origin">Finite source point.</param>
    /// <param name="x">First displacement component.</param>
    /// <param name="y">Second displacement component.</param>
    /// <param name="z">Third displacement component.</param>
    /// <returns>A finite rounded point.</returns>
    private static Vector3 Translate(Vector3 origin, double x, double y, double z)
    {
        return new Vector3(CameraMath.Scalar(origin.X + x), CameraMath.Scalar(origin.Y + y),
            CameraMath.Scalar(origin.Z + z));
    }
}
