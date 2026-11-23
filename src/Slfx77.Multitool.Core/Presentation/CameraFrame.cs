using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>One immutable camera basis, projection and clipped ray mapping shared by rendering and inspection.</summary>
/// <remarks>
///     Matrices multiply row vectors in a right-handed view, with Direct3D depth zero at the
///     near plane and one at the far plane. Screen coordinates have their origin at the top left.
///     This is a finite Float32 matrix profile rejecting subnormal coefficients; perspective rays may have
///     an infinite far distance. Authored lenses uniformly scale and crop to the viewport without stretching.
///     This type does not provide
///     floating-origin precision,
///     reversed depth, asymmetric frusta, source ownership or backend collision behavior.
/// </remarks>
public sealed class CameraFrame
{
    /// <summary>Calculates a complete finite view and projection for one allocated viewport aspect.</summary>
    /// <param name="pose">Immutable eye position and orientation in document coordinates.</param>
    /// <param name="lens">Immutable perspective or orthographic clipping specification.</param>
    /// <param name="aspectRatio">Positive finite viewport width divided by height.</param>
    /// <exception cref="ArgumentNullException">The pose or lens is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The aspect ratio is not positive and finite.</exception>
    /// <exception cref="ArithmeticException">
    ///     Matrices contain non-finite/subnormal coefficients or a required projection scale
    ///     becomes zero.
    /// </exception>
    public CameraFrame(CameraPose pose, CameraLens lens, float aspectRatio)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(lens);
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio));
        }

        Pose = pose;
        Lens = lens;
        AspectRatio = aspectRatio;
        var right = pose.Right;
        var up = pose.Up;
        var backward = -pose.Forward;
        View = new Matrix4x4(right.X, up.X, backward.X, 0,
            right.Y, up.Y, backward.Y, 0, right.Z, up.Z, backward.Z, 0,
            CameraMath.Scalar(-CameraMath.Dot(right, pose.Position)),
            CameraMath.Scalar(-CameraMath.Dot(up, pose.Position)),
            CameraMath.Scalar(-CameraMath.Dot(backward, pose.Position)), 1);
        if (lens.IsAuthored)
        {
            Projection = AuthoredProjection(lens, aspectRatio);
        }
        else
        {
            Projection = lens.IsPerspective
                ? Matrix4x4.CreatePerspectiveFieldOfView(lens.VerticalExtent, aspectRatio, lens.Near, lens.Far)
                : Matrix4x4.CreateOrthographic(CameraMath.Scalar((double)lens.VerticalExtent * aspectRatio),
                    lens.VerticalExtent, lens.Near, lens.Far);
        }

        CameraMath.RequireShaderMatrix(Projection);
        if (Projection.M11 == 0 || Projection.M22 == 0 || Projection.M33 == 0 ||
            (lens.IsPerspective && Projection.M43 == 0))
        {
            throw new ArithmeticException("The camera projection loses a required scale in Float32.");
        }

        ViewProjection = View * Projection;
        CameraMath.RequireShaderMatrix(ViewProjection);
    }

    /// <summary>Gets the retained immutable eye and orientation.</summary>
    public CameraPose Pose { get; }

    /// <summary>Gets the retained immutable lens and clipping distances.</summary>
    public CameraLens Lens { get; }

    /// <summary>Gets the width-to-height ratio used to calculate this frame.</summary>
    public float AspectRatio { get; }

    /// <summary>Gets the row-vector world-to-view matrix.</summary>
    public Matrix4x4 View { get; }

    /// <summary>Gets the right-handed view-to-clip matrix with forward depth zero to one.</summary>
    public Matrix4x4 Projection { get; }

    /// <summary>Gets whether the projection reverses XY orientation relative to the ordinary positive-scale lens.</summary>
    /// <remarks>
    ///     Exactly one negative authored orthographic half-extent reverses projected winding. Backends can combine
    ///     this value with their existing geometry, view and viewport orientation policies when choosing culling.
    /// </remarks>
    public bool ProjectionReversesOrientation => Projection.M11 < 0 != Projection.M22 < 0;

    /// <summary>Gets the row-vector product View * Projection used for drawing.</summary>
    public Matrix4x4 ViewProjection { get; }

    /// <summary>Builds a clipped ray through a normalized viewport location using this frame's actual projection scales.</summary>
    /// <param name="position">Finite coordinates in [0,1], measured right and down from the top-left viewport edge.</param>
    /// <returns>A ray intersecting the source clipping planes; an infinite perspective lens has no finite far limit.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The location lies outside the normalized viewport or is non-finite.</exception>
    /// <exception cref="ArithmeticException">A calculated origin or direction is unrepresentable.</exception>
    /// <remarks>
    ///     The caller maps actual panel coordinates to the normalized viewport. Pixel centers use
    ///     (column + 0.5) / width and (row + 0.5) / height; no implicit DPI scale or half-pixel offset is applied.
    /// </remarks>
    public CameraRay CreateRay(Vector2 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            position.X < 0 || position.X > 1 || position.Y < 0 || position.Y > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        var x = (2d * position.X - 1) / Projection.M11;
        var y = (1 - 2d * position.Y) / Projection.M22;
        var forward = Pose.Forward;
        var right = Pose.Right;
        var up = Pose.Up;
        if (Lens.IsPerspective)
        {
            var direction = CameraMath.Unit(forward.X + right.X * x + up.X * y,
                forward.Y + right.Y * x + up.Y * y, forward.Z + right.Z * x + up.Z * y, nameof(position));
            var cosine = CameraMath.Dot(direction, forward);
            if (cosine <= 0 || !double.IsFinite(cosine))
            {
                throw new ArithmeticException("The perspective ray cannot intersect the forward clipping planes.");
            }

            var far = Lens.SourceFar ?? double.PositiveInfinity;
            return new CameraRay(Pose.Position, direction, Lens.SourceNear / cosine, far / cosine);
        }

        var origin = new Vector3(CameraMath.Scalar(Pose.Position.X + right.X * x + up.X * y),
            CameraMath.Scalar(Pose.Position.Y + right.Y * x + up.Y * y),
            CameraMath.Scalar(Pose.Position.Z + right.Z * x + up.Z * y));
        return new CameraRay(origin, forward, Lens.SourceNear, Lens.SourceFar!.Value);
    }

    /// <summary>Recovers a document-space point from a normalized viewport location and its rendered Direct3D depth.</summary>
    /// <param name="position">Finite coordinates in [0,1], measured right and down from the top-left viewport edge.</param>
    /// <param name="depth">Finite sampled depth in [0,1], with zero at the near plane and one at the far plane or infinity.</param>
    /// <returns>The finite world-space point represented by this frame's ray and actual Float32 projection.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The location or depth is outside its normalized range or non-finite.</exception>
    /// <exception cref="ArithmeticException">
    ///     The retained projection cannot recover a finite forward position or the point
    ///     exceeds Float32.
    /// </exception>
    /// <remarks>
    ///     Pixel-center mapping is explicit, as for <see cref="CreateRay" />. Depth is solved from the
    ///     actual projection coefficients rather than an inverse matrix or the original lens distances. A far
    ///     endpoint lost to Float32 projection rounding, or the infinite endpoint of an infinite lens, fails
    ///     explicitly; no synthetic clipping-plane point is
    ///     returned. Raster depth does not establish a continuous CPU ray-triangle intersection or remove depth bias.
    /// </remarks>
    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    [SuppressMessage("Major Code Smell", "S1244",
        Justification = "Zero-depth recovery is permitted only for an exactly zero authored orthographic near plane.")]
    public Vector3 Unproject(Vector2 position, float depth)
    {
        if (!float.IsFinite(depth) || depth < 0 || depth > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(depth));
        }

        var ray = CreateRay(position);
        var forwardDistance = Lens.IsPerspective
            ? Projection.M43 / ((double)depth + Projection.M33)
            : (Projection.M43 - (double)depth) / Projection.M33;
        var cosine = CameraMath.Dot(ray.Direction, Pose.Forward);
        var permitsZero = Lens.IsAuthored && !Lens.IsPerspective && Lens.SourceNear == 0;
        if (!double.IsFinite(forwardDistance) || forwardDistance < 0 || (forwardDistance == 0 && !permitsZero) ||
            !double.IsFinite(cosine) || cosine <= 0)
        {
            throw new ArithmeticException("The sampled depth cannot be recovered as a finite forward camera position.");
        }

        var distance = forwardDistance / cosine;
        return new Vector3(CameraMath.Scalar(ray.Origin.X + ray.Direction.X * distance),
            CameraMath.Scalar(ray.Origin.Y + ray.Direction.Y * distance),
            CameraMath.Scalar(ray.Origin.Z + ray.Direction.Z * distance));
    }

    /// <summary>Builds a Direct3D projection from exact authored values with a centered uniform viewport crop.</summary>
    /// <param name="lens">Validated authored lens whose source values remain in double precision.</param>
    /// <param name="viewportAspect">Positive finite width-to-height ratio of the allocated viewport.</param>
    /// <returns>The finite Float32 projection before the constructor's shader-coefficient validation.</returns>
    /// <exception cref="ArithmeticException">A calculated nonzero coefficient cannot remain finite and nonzero in Float32.</exception>
    /// <remarks>
    ///     Cropping retains the authored horizontal field when the viewport is wider, and the authored vertical
    ///     field when it is narrower. Orthographic signs remain independent of the positive aspect used for fitting.
    ///     Perspective depth uses the exact infinite limit when no far plane was authored; no finite substitute is used.
    /// </remarks>
    private static Matrix4x4 AuthoredProjection(CameraLens lens, double viewportAspect)
    {
        double horizontalScale;
        double verticalScale;
        if (lens.IsPerspective)
        {
            verticalScale = 1 / Math.Tan(lens.AuthoredFieldOfViewRadians!.Value / 2);
            horizontalScale = verticalScale / (lens.AuthoredAspectRatio ?? viewportAspect);
        }
        else
        {
            horizontalScale = 1 / lens.AuthoredHorizontalHalfExtent!.Value;
            verticalScale = 1 / lens.AuthoredVerticalHalfExtent!.Value;
        }

        var authoredAspect = Math.Abs(verticalScale / horizontalScale);
        if (viewportAspect < authoredAspect)
        {
            horizontalScale = Math.CopySign(Math.Abs(verticalScale) / viewportAspect, horizontalScale);
        }
        else
        {
            verticalScale = Math.CopySign(Math.Abs(horizontalScale) * viewportAspect, verticalScale);
        }

        var projection = new Matrix4x4
        {
            M11 = ProjectionCoefficient(horizontalScale),
            M22 = ProjectionCoefficient(verticalScale)
        };
        if (lens.IsPerspective)
        {
            var depthScale = -1d;
            if (lens.SourceFar.HasValue)
            {
                depthScale = lens.SourceFar.Value / (lens.SourceNear - lens.SourceFar.Value);
            }

            projection.M33 = ProjectionCoefficient(depthScale);
            projection.M34 = -1;
            projection.M43 = ProjectionCoefficient(lens.SourceNear * depthScale);
        }
        else
        {
            var depthRange = lens.SourceNear - lens.SourceFar!.Value;
            projection.M33 = ProjectionCoefficient(1 / depthRange);
            projection.M43 = ProjectionCoefficient(lens.SourceNear / depthRange);
            projection.M44 = 1;
        }

        return projection;
    }

    /// <summary>Rounds an authored coefficient without silently overflowing it or erasing a nonzero scale.</summary>
    /// <param name="value">Calculated double-precision matrix coefficient.</param>
    /// <returns>The finite Float32 coefficient with zero versus nonzero preserved.</returns>
    /// <exception cref="ArithmeticException">Float32 cannot retain the coefficient's finite nonzero value.</exception>
    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    [SuppressMessage("Major Code Smell", "S1244",
        Justification = "Exact zero comparisons detect a projection coefficient erased by Float32 rounding.")]
    private static float ProjectionCoefficient(double value)
    {
        var result = CameraMath.Scalar(value);
        if (value != 0 && result == 0)
        {
            throw new ArithmeticException("The authored camera projection loses a nonzero coefficient in Float32.");
        }

        return result;
    }
}
