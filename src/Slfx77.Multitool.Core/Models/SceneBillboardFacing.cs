using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Resolves the admitted AWE camera-facing convention without rewriting source scale or pivot.</summary>
internal static class SceneBillboardFacing
{
    private const float BasisTolerance = 0.00001f;

    /// <summary>Checks and removes only positive orthogonal axis magnitudes, retaining the authored orientation.</summary>
    /// <param name="world">The sampled effective world transform before this node faces the camera.</param>
    /// <param name="nodeIndex">The exact source identity included in unsupported diagnostics.</param>
    /// <returns>The positive-handed orthonormal orientation within Float32 rounding tolerance.</returns>
    /// <exception cref="NotSupportedException">A billboard has shear, reflection, zero scale or an unrepresentable basis.</exception>
    internal static Matrix4x4 Orientation(Matrix4x4 world, int nodeIndex)
    {
        if (!SceneAffineTransform.IsFiniteAffine(world))
        {
            throw new NotSupportedException($"Billboard node {nodeIndex} requires a finite affine transform.");
        }

        var right = Unit(new Vector3(world.M11, world.M12, world.M13), nodeIndex);
        var up = Unit(new Vector3(world.M21, world.M22, world.M23), nodeIndex);
        var front = Unit(new Vector3(world.M31, world.M32, world.M33), nodeIndex);
        if (MathF.Abs(Vector3.Dot(right, up)) > BasisTolerance ||
            MathF.Abs(Vector3.Dot(right, front)) > BasisTolerance ||
            MathF.Abs(Vector3.Dot(up, front)) > BasisTolerance ||
            Vector3.Dot(Vector3.Cross(right, up), front) < 1 - BasisTolerance)
        {
            throw new NotSupportedException($"Billboard node {nodeIndex} has a sheared or reflected world basis.");
        }

        return Basis(right, up, front);
    }

    /// <summary>Builds the exact target orientation; axial coincident X/Z coordinates retain zero yaw.</summary>
    /// <param name="mode">An admitted non-none billboard policy.</param>
    /// <param name="origin">The current node origin, including inherited presentation.</param>
    /// <param name="camera">The actual camera basis and eye for either projection type.</param>
    /// <returns>A row-vector camera-facing orientation.</returns>
    internal static Matrix4x4 Target(SceneBillboardMode mode, Vector3 origin, CameraFrame camera)
    {
        return mode == SceneBillboardMode.CameraPlane
            ? Basis(camera.Pose.Right, camera.Pose.Up, -camera.Pose.Forward)
            : Matrix4x4.CreateRotationY((float)Math.Atan2(
                (double)camera.Pose.Position.X - origin.X, (double)camera.Pose.Position.Z - origin.Z));
    }

    /// <summary>Verifies that a camera correction preserves metric lengths and handedness.</summary>
    /// <param name="matrix">The combined inherited world correction.</param>
    /// <exception cref="NotSupportedException">A correction is nonfinite, nonaffine or nonrigid.</exception>
    internal static void RequireRigid(Matrix4x4 matrix)
    {
        RequireOrthogonal(matrix);
        if (matrix.GetDeterminant() < 0)
        {
            throw new NotSupportedException("Legacy camera presentation requires a proper rigid world correction.");
        }
    }

    /// <summary>Verifies a metric-preserving camera correction, including an explicitly declared reflection.</summary>
    /// <param name="matrix">The combined inherited world correction.</param>
    /// <exception cref="NotSupportedException">The correction is nonfinite, nonaffine or changes metric lengths.</exception>
    internal static void RequireOrthogonal(Matrix4x4 matrix)
    {
        var x = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        var y = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        var z = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        if (!SceneAffineTransform.IsFiniteAffine(matrix) ||
            MathF.Abs(x.LengthSquared() - 1) > BasisTolerance ||
            MathF.Abs(y.LengthSquared() - 1) > BasisTolerance ||
            MathF.Abs(z.LengthSquared() - 1) > BasisTolerance ||
            MathF.Abs(Vector3.Dot(x, y)) > BasisTolerance ||
            MathF.Abs(Vector3.Dot(x, z)) > BasisTolerance ||
            MathF.Abs(Vector3.Dot(y, z)) > BasisTolerance ||
            MathF.Abs(Vector3.Dot(Vector3.Cross(x, y), z)) < 1 - BasisTolerance)
        {
            throw new NotSupportedException("Camera presentation requires a finite rigid world correction.");
        }
    }

    /// <summary>Normalizes an authored axis using a double length to avoid Float32 overflow.</summary>
    /// <param name="axis">One finite source matrix row.</param>
    /// <param name="nodeIndex">The exact identity used if the axis has no direction.</param>
    /// <returns>The normalized axis without a fabricated zero-scale replacement.</returns>
    private static Vector3 Unit(Vector3 axis, int nodeIndex)
    {
        var length = Math.Sqrt((double)axis.X * axis.X + (double)axis.Y * axis.Y + (double)axis.Z * axis.Z);
        if (!double.IsFinite(length) || length == 0)
        {
            throw new NotSupportedException($"Billboard node {nodeIndex} has a zero or nonfinite axis.");
        }

        return new Vector3((float)(axis.X / length), (float)(axis.Y / length), (float)(axis.Z / length));
    }

    /// <summary>Places orthonormal world axes in a row-vector affine orientation.</summary>
    /// <param name="right">The +X direction.</param>
    /// <param name="up">The +Y direction.</param>
    /// <param name="front">The +Z direction.</param>
    /// <returns>An untranslated affine matrix.</returns>
    private static Matrix4x4 Basis(Vector3 right, Vector3 up, Vector3 front)
    {
        return new Matrix4x4(
            right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0,
            front.X, front.Y, front.Z, 0, 0, 0, 0, 1);
    }
}
