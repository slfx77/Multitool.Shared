using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>One immutable camera basis, projection and clipped ray mapping shared by rendering and inspection.</summary>
/// <remarks>
///     Matrices multiply row vectors in a right-handed view, with Direct3D depth zero at the
///     near plane and one at the far plane. Screen coordinates have their origin at the top left.
///     This is a finite Float32 rendering profile rejecting subnormal matrix coefficients; it does not provide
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
            throw new ArgumentOutOfRangeException(nameof(aspectRatio));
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
        Projection = lens.IsPerspective
            ? Matrix4x4.CreatePerspectiveFieldOfView(lens.VerticalExtent, aspectRatio, lens.Near, lens.Far)
            : Matrix4x4.CreateOrthographic(CameraMath.Scalar((double)lens.VerticalExtent * aspectRatio),
                lens.VerticalExtent, lens.Near, lens.Far);
        CameraMath.RequireShaderMatrix(Projection);
        if (Projection.M11 == 0 || Projection.M22 == 0 || Projection.M33 == 0 ||
            (lens.IsPerspective && Projection.M43 == 0))
            throw new ArithmeticException("The camera projection loses a required scale in Float32.");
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

    /// <summary>Gets the row-vector product View * Projection used for drawing.</summary>
    public Matrix4x4 ViewProjection { get; }

    /// <summary>Builds a clipped ray through a normalized viewport location using this frame's actual projection scales.</summary>
    /// <param name="position">Finite coordinates in [0,1], measured right and down from the top-left viewport edge.</param>
    /// <returns>A ray whose distance interval intersects the frame's near and far clipping planes.</returns>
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
            throw new ArgumentOutOfRangeException(nameof(position));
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
                throw new ArithmeticException("The perspective ray cannot intersect the forward clipping planes.");
            return new CameraRay(Pose.Position, direction, Lens.Near / cosine, Lens.Far / cosine);
        }

        var origin = new Vector3(CameraMath.Scalar(Pose.Position.X + right.X * x + up.X * y),
            CameraMath.Scalar(Pose.Position.Y + right.Y * x + up.Y * y),
            CameraMath.Scalar(Pose.Position.Z + right.Z * x + up.Z * y));
        return new CameraRay(origin, forward, Lens.Near, Lens.Far);
    }

    /// <summary>Recovers a document-space point from a normalized viewport location and its rendered Direct3D depth.</summary>
    /// <param name="position">Finite coordinates in [0,1], measured right and down from the top-left viewport edge.</param>
    /// <param name="depth">Finite sampled depth in [0,1], with zero at the near plane and one at the far plane.</param>
    /// <returns>The finite world-space point represented by this frame's ray and actual Float32 projection.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The location or depth is outside its normalized range or non-finite.</exception>
    /// <exception cref="ArithmeticException">
    ///     The retained projection cannot recover a finite forward position or the point
    ///     exceeds Float32.
    /// </exception>
    /// <remarks>
    ///     Pixel-center mapping is explicit, as for <see cref="CreateRay" />. Depth is solved from the
    ///     actual projection coefficients rather than an inverse matrix or the original lens distances. A far
    ///     endpoint lost to Float32 projection rounding fails explicitly; no synthetic clipping-plane point is
    ///     returned. Raster depth does not establish a continuous CPU ray-triangle intersection or remove depth bias.
    /// </remarks>
    public Vector3 Unproject(Vector2 position, float depth)
    {
        if (!float.IsFinite(depth) || depth < 0 || depth > 1)
            throw new ArgumentOutOfRangeException(nameof(depth));
        var ray = CreateRay(position);
        var forwardDistance = Lens.IsPerspective
            ? Projection.M43 / ((double)depth + Projection.M33)
            : (Projection.M43 - (double)depth) / Projection.M33;
        var cosine = CameraMath.Dot(ray.Direction, Pose.Forward);
        if (!double.IsFinite(forwardDistance) || forwardDistance <= 0 || !double.IsFinite(cosine) || cosine <= 0)
            throw new ArithmeticException("The sampled depth cannot be recovered as a finite forward camera position.");
        var distance = forwardDistance / cosine;
        return new Vector3(CameraMath.Scalar(ray.Origin.X + ray.Direction.X * distance),
            CameraMath.Scalar(ray.Origin.Y + ray.Direction.Y * distance),
            CameraMath.Scalar(ray.Origin.Z + ray.Direction.Z * distance));
    }
}
