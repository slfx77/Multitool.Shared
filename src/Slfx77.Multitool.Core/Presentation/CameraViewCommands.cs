using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Applies native viewer presets without owning input, a source or a playback clock.</summary>
/// <remarks>
///     Commands preserve explicit navigation limits and reject unrepresentable results. Costs
///     are constant; framing checks the eight supplied bound corners through the existing framing policy.
/// </remarks>
public static class CameraViewCommands
{
    /// <summary>Switches projection while retaining projected scale at the current pivot plane.</summary>
    /// <param name="state">The immutable camera to replace.</param>
    /// <param name="projection">The supported target projection.</param>
    /// <param name="perspectiveFieldOfViewRadians">Explicit vertical field of view when returning to perspective.</param>
    /// <returns>A new camera, or the same instance when its projection already matches.</returns>
    /// <exception cref="ArgumentException">The projection, field of view or resulting camera violates its limits.</exception>
    /// <exception cref="ArithmeticException">The scale or eye cannot be represented in Float32.</exception>
    /// <remarks>
    ///     Perspective-to-orthographic retains the eye; the reverse moves it to preserve scale
    ///     at the requested field of view. Clipping distances and pivot remain unchanged.
    /// </remarks>
    public static CameraNavigationState SetProjection(CameraNavigationState state, CameraProjection projection,
        float perspectiveFieldOfViewRadians)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (projection is not (CameraProjection.Perspective or CameraProjection.Orthographic))
        {
            throw new ArgumentOutOfRangeException(nameof(projection));
        }

        _ = CameraLens.Perspective(perspectiveFieldOfViewRadians, state.Lens.Near, state.Lens.Far);
        var perspective = projection == CameraProjection.Perspective;
        if (state.Lens.IsPerspective == perspective)
        {
            return state;
        }

        if (!perspective)
        {
            var height = CameraMath.Scalar(2 * state.Distance * Math.Tan(state.Lens.VerticalExtent / 2d));
            var lens = CameraLens.Orthographic(height, state.Lens.Near, state.Lens.Far);
            return new CameraNavigationState(state.Pose.Position, state.Pivot, state.Pose.Up, lens, state.Limits);
        }

        var distance = state.Lens.VerticalExtent / (2 * Math.Tan(perspectiveFieldOfViewRadians / 2d));
        var eye = Eye(state.Pivot, -state.Pose.Forward, distance);
        return new CameraNavigationState(eye, state.Pivot, state.Pose.Up,
            CameraLens.Perspective(perspectiveFieldOfViewRadians, state.Lens.Near, state.Lens.Far), state.Limits);
    }

    /// <summary>Points a named camera at the current pivot using explicit document axes.</summary>
    /// <param name="state">The immutable camera to replace.</param>
    /// <param name="view">The supported named orientation.</param>
    /// <param name="worldUp">Finite nonzero document up direction.</param>
    /// <param name="frontDirection">Nonparallel reference projected onto the plane perpendicular to up.</param>
    /// <returns>A target-facing camera with exact pole views and the same navigation limits.</returns>
    /// <exception cref="ArgumentException">Axes are invalid or a resulting camera violates its limits.</exception>
    /// <exception cref="ArithmeticException">The new eye or projection cannot be represented.</exception>
    /// <remarks>
    ///     Front/right are positive front/cross(up,front). Top uses negative front for screen up;
    ///     Bottom uses positive front. Isometric and trimetric also choose orthographic projection while
    ///     retaining pivot-plane scale. The trimetric 30-degree azimuth/elevation follows Bethesda's
    ///     TrimetricViewProjBuilder; game-specific units, framing and capture constants are not imported.
    /// </remarks>
    public static CameraNavigationState SetView(CameraNavigationState state, CameraNamedView view,
        Vector3 worldUp, Vector3 frontDirection)
    {
        ArgumentNullException.ThrowIfNull(state);
        var basis = new CameraPose(Vector3.Zero, worldUp, frontDirection);
        var up = basis.Forward;
        var front = basis.Up;
        var right = basis.Right;
        Vector3 direction;
        var upHint = up;
        switch (view)
        {
            case CameraNamedView.Front: direction = front; break;
            case CameraNamedView.Back: direction = -front; break;
            case CameraNamedView.Left: direction = -right; break;
            case CameraNamedView.Right: direction = right; break;
            case CameraNamedView.Top:
                direction = up;
                upHint = -front;
                break;
            case CameraNamedView.Bottom:
                direction = -up;
                upHint = front;
                break;
            case CameraNamedView.Isometric: direction = front + right + up; break;
            case CameraNamedView.Trimetric:
                direction = front * .75f + right * (MathF.Sqrt(3) / 4) + up * .5f;
                break;
            default: throw new ArgumentOutOfRangeException(nameof(view));
        }

        direction = CameraMath.Unit(direction.X, direction.Y, direction.Z, nameof(view));
        var source = state;
        if (state.Lens.IsPerspective && view is CameraNamedView.Isometric or CameraNamedView.Trimetric)
        {
            source = SetProjection(state, CameraProjection.Orthographic, state.Lens.VerticalExtent);
        }

        return new CameraNavigationState(Eye(source.Pivot, direction, source.Distance), source.Pivot,
            upHint, source.Lens, source.Limits);
    }

    /// <summary>Frames explicit current bounds while retaining orientation, projection and navigation limits.</summary>
    /// <param name="state">The immutable camera whose orientation and limits are retained.</param>
    /// <param name="bounds">Actual bounds supplied by the presentation owner.</param>
    /// <param name="aspectRatio">Actual positive viewport width divided by height.</param>
    /// <param name="minimumRadius">Explicit positive minimum in document units.</param>
    /// <returns>A complete target-facing camera fitting the bounds.</returns>
    /// <exception cref="ArgumentException">Inputs or the fitted distance/height violate the explicit limits.</exception>
    /// <exception cref="ArithmeticException">The finite camera cannot contain the bounds.</exception>
    /// <remarks>
    ///     The clipping interval widens only when needed to include the fitted bounds; the
    ///     existing broad clipping interval is retained when it already contains them.
    /// </remarks>
    public static CameraNavigationState Frame(CameraNavigationState state, Bounds3 bounds,
        float aspectRatio, double minimumRadius)
    {
        ArgumentNullException.ThrowIfNull(state);
        var frame = state.Lens.IsPerspective
            ? CameraFraming.Perspective(bounds, -state.Pose.Forward, state.Pose.Up,
                state.Lens.VerticalExtent, aspectRatio, minimumRadius)
            : CameraFraming.Orthographic(bounds, -state.Pose.Forward, state.Pose.Up,
                aspectRatio, minimumRadius);
        var near = Math.Min(state.Lens.Near, frame.Lens.Near);
        var far = Math.Max(state.Lens.Far, frame.Lens.Far);
        var lens = frame.Lens.IsPerspective
            ? CameraLens.Perspective(frame.Lens.VerticalExtent, near, far)
            : CameraLens.Orthographic(frame.Lens.VerticalExtent, near, far);
        var result = new CameraNavigationState(frame.Pose.Position, bounds.Center, frame.Pose.Up, lens, state.Limits);
        _ = result.CreateFrame(aspectRatio, 1);
        return result;
    }

    /// <summary>Places an eye using double intermediates without silently overflowing document coordinates.</summary>
    /// <param name="pivot">Finite target coordinate.</param>
    /// <param name="direction">Normalized target-to-eye direction.</param>
    /// <param name="distance">Requested finite distance.</param>
    /// <returns>The finite rounded eye.</returns>
    private static Vector3 Eye(Vector3 pivot, Vector3 direction, double distance)
    {
        return new Vector3(
            CameraMath.Scalar(pivot.X + direction.X * distance),
            CameraMath.Scalar(pivot.Y + direction.Y * distance),
            CameraMath.Scalar(pivot.Z + direction.Z * distance));
    }
}
