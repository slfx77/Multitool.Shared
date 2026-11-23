using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Fits explicit document bounds using the same finite camera matrices as native rendering.</summary>
/// <remarks>
///     No game axis, front direction, movement speed or walk height is inferred. Callers supply
///     the actual viewport aspect and a minimum radius in document units. Framing does not run each frame.
/// </remarks>
public static class CameraFraming
{
    /// <summary>Fits the bounding sphere to the narrower perspective field of view.</summary>
    /// <param name="bounds">Bounds of the complete pose to frame.</param>
    /// <param name="eyeDirection">Nonzero direction from the bounds center toward the eye.</param>
    /// <param name="upHint">Nonparallel camera-up reference.</param>
    /// <param name="fieldOfViewRadians">Full vertical field of view between zero and pi.</param>
    /// <param name="aspectRatio">Actual positive viewport width divided by height.</param>
    /// <param name="minimumRadius">Positive finite radius in document units for point or tiny bounds.</param>
    /// <param name="padding">Finite sphere scale greater than one, reserving space around the geometry.</param>
    /// <returns>A complete frame whose Float32 transform contains all eight bound corners.</returns>
    /// <exception cref="ArgumentException">An input cannot describe the requested view.</exception>
    /// <exception cref="ArithmeticException">The bounds cannot be framed by the finite Float32 camera profile.</exception>
    public static CameraFrame Perspective(Bounds3 bounds, Vector3 eyeDirection, Vector3 upHint,
        float fieldOfViewRadians, float aspectRatio, double minimumRadius, double padding = 1.1)
    {
        var radius = Radius(bounds, aspectRatio, minimumRadius, padding);
        if (!float.IsFinite(fieldOfViewRadians) || fieldOfViewRadians <= 0 || fieldOfViewRadians >= Math.PI)
        {
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewRadians));
        }

        var tangent = Math.Tan(fieldOfViewRadians / 2d) * Math.Min(1d, aspectRatio);
        var halfAngle = Math.Atan(tangent);
        var distance = radius / Math.Sin(halfAngle);
        return Build(bounds, eyeDirection, upHint, aspectRatio, radius, distance, fieldOfViewRadians, true);
    }

    /// <summary>Fits the bounding sphere to the narrower orthographic viewport dimension.</summary>
    /// <param name="bounds">Bounds of the complete pose to frame.</param>
    /// <param name="eyeDirection">Nonzero direction from center toward eye; supplies named or axonometric views.</param>
    /// <param name="upHint">Nonparallel camera-up reference, including for top and bottom views.</param>
    /// <param name="aspectRatio">Actual positive viewport width divided by height.</param>
    /// <param name="minimumRadius">Positive finite minimum in document units.</param>
    /// <param name="padding">Finite sphere scale greater than one.</param>
    /// <returns>A complete frame whose Float32 transform contains all eight bound corners.</returns>
    /// <exception cref="ArgumentException">An input cannot describe the requested view.</exception>
    /// <exception cref="ArithmeticException">The bounds cannot be framed by the finite Float32 camera profile.</exception>
    public static CameraFrame Orthographic(Bounds3 bounds, Vector3 eyeDirection, Vector3 upHint,
        float aspectRatio, double minimumRadius, double padding = 1.1)
    {
        var radius = Radius(bounds, aspectRatio, minimumRadius, padding);
        var height = CameraMath.Scalar(2 * radius / Math.Min(1d, aspectRatio));
        return Build(bounds, eyeDirection, upHint, aspectRatio, radius, 2 * radius, height, false);
    }

    /// <summary>Validates common parameters before any camera arithmetic.</summary>
    /// <param name="bounds">Required immutable bounds.</param>
    /// <param name="aspectRatio">Positive finite viewport aspect.</param>
    /// <param name="minimumRadius">Explicit positive minimum radius.</param>
    /// <param name="padding">Strictly greater than one finite padding.</param>
    /// <returns>A positive finite padded sphere radius.</returns>
    private static double Radius(Bounds3 bounds, float aspectRatio, double minimumRadius, double padding)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio));
        }

        if (!double.IsFinite(minimumRadius) || minimumRadius <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumRadius));
        }

        if (!double.IsFinite(padding) || padding <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(padding));
        }

        var radius = Math.Max(bounds.Radius, minimumRadius) * padding;
        if (!double.IsFinite(radius))
        {
            throw new ArithmeticException("The padded framing radius is not finite.");
        }

        return radius;
    }

    /// <summary>Builds an eye and outward-rounded clipping interval, then verifies the actual matrix.</summary>
    /// <param name="bounds">Source bounds whose corner projections are checked.</param>
    /// <param name="eyeDirection">Center-to-eye direction.</param>
    /// <param name="upHint">Explicit roll reference.</param>
    /// <param name="aspect">Actual viewport aspect.</param>
    /// <param name="radius">Padded bounding sphere radius.</param>
    /// <param name="distance">Desired center-to-eye distance.</param>
    /// <param name="extent">Vertical field of view or orthographic height.</param>
    /// <param name="perspective">Whether to construct a perspective lens.</param>
    /// <returns>A verified finite camera frame.</returns>
    private static CameraFrame Build(Bounds3 bounds, Vector3 eyeDirection, Vector3 upHint, float aspect,
        double radius, double distance, float extent, bool perspective)
    {
        var direction = new CameraPose(Vector3.Zero, eyeDirection, upHint).Forward;
        var center = bounds.Center;
        var eye = new Vector3(CameraMath.Scalar(center.X + direction.X * distance),
            CameraMath.Scalar(center.Y + direction.Y * distance), CameraMath.Scalar(center.Z + direction.Z * distance));
        if (eye == center)
        {
            throw new ArithmeticException("The framing eye cannot be separated from its center in Float32.");
        }

        var pose = CameraPose.LookAt(eye, center, upHint);
        var dx = (double)eye.X - center.X;
        var dy = (double)eye.Y - center.Y;
        var dz = (double)eye.Z - center.Z;
        var actualDistance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var near = (float)(actualDistance - radius);
        if (near > actualDistance - radius)
        {
            near = float.BitDecrement(near);
        }

        var far = (float)(actualDistance + radius);
        if (far < actualDistance + radius)
        {
            far = float.BitIncrement(far);
        }

        if (!float.IsFinite(near) || near <= 0 || !float.IsFinite(far) || far <= near)
        {
            throw new ArithmeticException("The framing clipping interval cannot be represented in Float32.");
        }

        var lens = perspective ? CameraLens.Perspective(extent, near, far) : CameraLens.Orthographic(extent, near, far);
        var frame = new CameraFrame(pose, lens, aspect);
        for (var index = 0; index < 8; index++)
        {
            var corner = new Vector4((index & 1) == 0 ? bounds.Minimum.X : bounds.Maximum.X,
                (index & 2) == 0 ? bounds.Minimum.Y : bounds.Maximum.Y,
                (index & 4) == 0 ? bounds.Minimum.Z : bounds.Maximum.Z, 1);
            var clip = Vector4.Transform(corner, frame.ViewProjection);
            if (!float.IsFinite(clip.X) || !float.IsFinite(clip.Y) || !float.IsFinite(clip.Z) ||
                !float.IsFinite(clip.W) ||
                clip.W <= 0 || Math.Abs(clip.X) > clip.W || Math.Abs(clip.Y) > clip.W || clip.Z < 0 || clip.Z > clip.W)
            {
                throw new ArithmeticException("The finite camera transform cannot contain the requested bounds.");
            }
        }

        return frame;
    }
}
