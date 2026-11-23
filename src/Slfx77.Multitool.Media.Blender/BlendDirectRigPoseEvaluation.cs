// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Numerically composes stored Blender location/WXYZ/scale properties into a row-vector pose basis.</summary>
internal static class BlendDirectRigPoseEvaluation
{
    /// <summary>Normalizes quaternion components at evaluation, retaining signed scale and native zero-length behavior.</summary>
    /// <remarks>
    /// Blender 5.1.1 normalizes pose quaternions with Float32 length arithmetic; a zero length selects
    /// the X-axis half-turn. Matrix construction here is an independent numeric model, not a bound
    /// on Blender's matrix products, inversion, compiler contraction or subnormal handling.
    /// </remarks>
    internal static Matrix4x4 Compose(ReadOnlySpan<float> pose)
    {
        float w = pose[3], x = pose[4], y = pose[5], z = pose[6];
        var length = MathF.Sqrt(w * w + x * x + y * y + z * z);
        if (length == 0)
        {
            w = y = z = 0;
            x = 1;
        }
        else
        {
            var inverse = 1f / length;
            w *= inverse;
            x *= inverse;
            y *= inverse;
            z *= inverse;
        }
        double xx = (double)x * x, yy = (double)y * y, zz = (double)z * z;
        double xy = (double)x * y, xz = (double)x * z, yz = (double)y * z;
        double wx = (double)w * x, wy = (double)w * y, wz = (double)w * z;
        return new Matrix4x4(
            (float)(1 - 2 * (yy + zz)) * pose[7], (float)(2 * (xy + wz)) * pose[7], (float)(2 * (xz - wy)) * pose[7], 0,
            (float)(2 * (xy - wz)) * pose[8], (float)(1 - 2 * (xx + zz)) * pose[8], (float)(2 * (yz + wx)) * pose[8], 0,
            (float)(2 * (xz + wy)) * pose[9], (float)(2 * (yz - wx)) * pose[9], (float)(1 - 2 * (xx + yy)) * pose[9], 0,
            pose[0], pose[1], pose[2], 1);
    }
}
