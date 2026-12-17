using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Determines the exact determinant sign of a finite Float32 rigid linear transform.</summary>
/// <remarks>
///     A fast Double error filter handles separated signs. Cancellation uses exact dyadic
///     integer arithmetic; a rounded zero is never assumed to be an authored singular transform.
/// </remarks>
internal static class SceneRigidOrientation
{
    /// <summary>Sixteen Double unit roundoffs, conservatively enclosing product and summation rounding.</summary>
    private const double ErrorFactor = 16d / 9007199254740992d;

    /// <summary>
    ///     Returns a provable orientation sign without decomposition, numeric scale thresholds or float determinant
    ///     underflow.
    /// </summary>
    /// <param name="matrix">An already validated finite affine node-to-world transform.</param>
    /// <returns>Negative one for reflection, zero for exact singularity, or positive one otherwise.</returns>
    /// <remarks>
    ///     Each Float32 pair product is exact in Double; the third multiplication and five
    ///     signed additions are bounded by the conservative error filter. All Float32 triple products
    ///     and their six-term absolute sum fit the normal Double exponent range. The exact fallback
    ///     operates on at most 834-bit integers, independent of source scene size.
    /// </remarks>
    internal static int GetSign(Matrix4x4 matrix)
    {
        var a = (double)matrix.M11 * matrix.M22 * matrix.M33;
        var b = (double)matrix.M12 * matrix.M23 * matrix.M31;
        var c = (double)matrix.M13 * matrix.M21 * matrix.M32;
        var d = (double)matrix.M13 * matrix.M22 * matrix.M31;
        var e = (double)matrix.M12 * matrix.M21 * matrix.M33;
        var f = (double)matrix.M11 * matrix.M23 * matrix.M32;
        var determinant = a + b + c - d - e - f;
        var magnitude = Math.Abs(a) + Math.Abs(b) + Math.Abs(c) + Math.Abs(d) + Math.Abs(e) + Math.Abs(f);
        if (magnitude == 0)
        {
            return 0;
        }

        if (Math.Abs(determinant) > magnitude * ErrorFactor)
        {
            return Math.Sign(determinant);
        }

        var m11 = ScaledInteger(matrix.M11);
        var m12 = ScaledInteger(matrix.M12);
        var m13 = ScaledInteger(matrix.M13);
        var m21 = ScaledInteger(matrix.M21);
        var m22 = ScaledInteger(matrix.M22);
        var m23 = ScaledInteger(matrix.M23);
        var m31 = ScaledInteger(matrix.M31);
        var m32 = ScaledInteger(matrix.M32);
        var m33 = ScaledInteger(matrix.M33);
        return (m11 * (m22 * m33 - m23 * m32) - m12 * (m21 * m33 - m23 * m31) +
                m13 * (m21 * m32 - m22 * m31)).Sign;
    }

    /// <summary>Converts one finite binary32 coefficient to its exact signed value multiplied by two to the power 149.</summary>
    /// <param name="value">A validated finite Float32 coefficient, including signed zero and subnormals.</param>
    /// <returns>An exact integer with at most 277 magnitude bits; no floating arithmetic is used.</returns>
    private static BigInteger ScaledInteger(float value)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        var exponent = (int)((bits >> 23) & 255);
        var significand = bits & 0x7FFFFF;
        if (exponent != 0)
        {
            significand |= 0x800000;
        }

        var integer = new BigInteger(significand) << Math.Max(0, exponent - 1);
        return (bits & 0x80000000) != 0 ? -integer : integer;
    }
}
