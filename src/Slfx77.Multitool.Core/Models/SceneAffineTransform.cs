using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Inverts known affine transforms without a rounded homogeneous column.</summary>
public static class SceneAffineTransform
{
    /// <summary>Checks the finite affine domain without treating small projective terms as zero.</summary>
    /// <param name="matrix">The authored or computed row-vector transform.</param>
    /// <returns>Whether every component is finite and the homogeneous column is exactly zero, zero, zero, one.</returns>
    public static bool IsFiniteAffine(Matrix4x4 matrix)
    {
        return SceneValidation.IsFiniteAffine(matrix);
    }

    /// <summary>Inverts the actual linear map and translation, constructing the mathematically exact affine column.</summary>
    /// <param name="matrix">A finite exactly affine source matrix, including scale, shear and reflection.</param>
    /// <param name="inverse">The complete finite inverse on success; otherwise the default matrix.</param>
    /// <returns>False for non-affine, singular, non-finite or Float32-unrepresentable inverses.</returns>
    /// <remarks>
    ///     Double cofactors avoid Float32 determinant overflow and underflow for finite Float32 inputs.
    ///     No determinant tolerance, projective canonicalization or matrix decomposition is applied.
    /// </remarks>
    public static bool TryInvert(Matrix4x4 matrix, out Matrix4x4 inverse)
    {
        inverse = default;
        if (!IsFiniteAffine(matrix))
        {
            return false;
        }

        double a = matrix.M11, b = matrix.M12, c = matrix.M13;
        double d = matrix.M21, e = matrix.M22, f = matrix.M23;
        double g = matrix.M31, h = matrix.M32, i = matrix.M33;
        var c11 = e * i - f * h;
        var c12 = c * h - b * i;
        var c13 = b * f - c * e;
        var c21 = f * g - d * i;
        var c22 = a * i - c * g;
        var c23 = c * d - a * f;
        var c31 = d * h - e * g;
        var c32 = b * g - a * h;
        var c33 = a * e - b * d;
        var determinant = a * c11 + b * c21 + c * c31;
        if (determinant == 0)
        {
            return false;
        }

        var reciprocal = 1 / determinant;
        var r11 = c11 * reciprocal;
        var r12 = c12 * reciprocal;
        var r13 = c13 * reciprocal;
        var r21 = c21 * reciprocal;
        var r22 = c22 * reciprocal;
        var r23 = c23 * reciprocal;
        var r31 = c31 * reciprocal;
        var r32 = c32 * reciprocal;
        var r33 = c33 * reciprocal;
        var x = -(matrix.M41 * r11 + matrix.M42 * r21 + matrix.M43 * r31);
        var y = -(matrix.M41 * r12 + matrix.M42 * r22 + matrix.M43 * r32);
        var z = -(matrix.M41 * r13 + matrix.M42 * r23 + matrix.M43 * r33);
        var result = new Matrix4x4(
            (float)r11, (float)r12, (float)r13, 0,
            (float)r21, (float)r22, (float)r23, 0,
            (float)r31, (float)r32, (float)r33, 0,
            (float)x, (float)y, (float)z, 1);
        if (!IsFiniteAffine(result))
        {
            return false;
        }

        inverse = result;
        return true;
    }
}
