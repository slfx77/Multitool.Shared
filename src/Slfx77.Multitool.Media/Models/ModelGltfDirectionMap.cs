// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     A binary64 three-by-three linear map in the System.Numerics row-vector convention: a direction v maps to v M,
///     the arithmetic of <see cref="Vector3.TransformNormal(Vector3, Matrix4x4)" />.
/// </summary>
/// <remarks>
///     Normal transport needs inverse transposes and products of skin and node matrices. Float32 inverses lose about
///     the condition number times 6e-8 of a direction, which is visible against an angular limit of 0.1 degree on an
///     ill-conditioned joint, so these maps are built from the stored Float32 lanes and combined in binary64.
/// </remarks>
/// <param name="M11">Row 1, column 1.</param>
/// <param name="M12">Row 1, column 2.</param>
/// <param name="M13">Row 1, column 3.</param>
/// <param name="M21">Row 2, column 1.</param>
/// <param name="M22">Row 2, column 2.</param>
/// <param name="M23">Row 2, column 3.</param>
/// <param name="M31">Row 3, column 1.</param>
/// <param name="M32">Row 3, column 2.</param>
/// <param name="M33">Row 3, column 3.</param>
internal readonly record struct ModelGltfDirectionMap(
    double M11, double M12, double M13,
    double M21, double M22, double M23,
    double M31, double M32, double M33)
{
    /// <summary>The identity map.</summary>
    internal static ModelGltfDirectionMap Identity => new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    /// <summary>The map that sends every direction to zero, the start of a weighted sum.</summary>
    internal static ModelGltfDirectionMap Zero => new(0, 0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>Whether every lane is finite.</summary>
    internal bool IsFinite => double.IsFinite(M11) && double.IsFinite(M12) && double.IsFinite(M13) &&
                              double.IsFinite(M21) && double.IsFinite(M22) && double.IsFinite(M23) &&
                              double.IsFinite(M31) && double.IsFinite(M32) && double.IsFinite(M33);

    /// <summary>
    ///     Takes the linear block of a stored affine matrix; translation and the fourth column are ignored.
    /// </summary>
    /// <param name="matrix">A stored row-vector matrix.</param>
    /// <returns>The upper-left three-by-three block, widened to binary64.</returns>
    internal static ModelGltfDirectionMap Upper(Matrix4x4 matrix)
    {
        return new ModelGltfDirectionMap(matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23,
            matrix.M31, matrix.M32, matrix.M33);
    }

    /// <summary>
    ///     Builds I + W from nine row-major generated normal-correction weights, the map that the nine basis targets of
    ///     <see cref="ModelGltfNormalCorrectionBasis" /> apply to a written normal.
    /// </summary>
    /// <param name="weights">Nine weights; lane row * 3 + column adds normal[row] to output column.</param>
    /// <returns>The identity plus the weight matrix.</returns>
    internal static ModelGltfDirectionMap Correction(ReadOnlySpan<double> weights)
    {
        return new ModelGltfDirectionMap(1 + weights[0], weights[1], weights[2], weights[3], 1 + weights[4], weights[5],
            weights[6], weights[7], 1 + weights[8]);
    }

    /// <summary>Composes this map and then another one.</summary>
    /// <param name="right">The map applied after this one.</param>
    /// <returns>The product this * right, which maps v to (v this) right.</returns>
    internal ModelGltfDirectionMap Then(ModelGltfDirectionMap right)
    {
        return new ModelGltfDirectionMap(
            M11 * right.M11 + M12 * right.M21 + M13 * right.M31,
            M11 * right.M12 + M12 * right.M22 + M13 * right.M32,
            M11 * right.M13 + M12 * right.M23 + M13 * right.M33,
            M21 * right.M11 + M22 * right.M21 + M23 * right.M31,
            M21 * right.M12 + M22 * right.M22 + M23 * right.M32,
            M21 * right.M13 + M22 * right.M23 + M23 * right.M33,
            M31 * right.M11 + M32 * right.M21 + M33 * right.M31,
            M31 * right.M12 + M32 * right.M22 + M33 * right.M32,
            M31 * right.M13 + M32 * right.M23 + M33 * right.M33);
    }

    /// <summary>Adds a scaled map lane by lane, the step of a weighted sum of joint maps.</summary>
    /// <param name="other">The map to add.</param>
    /// <param name="scale">Its weight.</param>
    /// <returns>this + scale * other.</returns>
    internal ModelGltfDirectionMap Plus(ModelGltfDirectionMap other, double scale)
    {
        return new ModelGltfDirectionMap(M11 + scale * other.M11, M12 + scale * other.M12, M13 + scale * other.M13,
            M21 + scale * other.M21, M22 + scale * other.M22, M23 + scale * other.M23,
            M31 + scale * other.M31, M32 + scale * other.M32, M33 + scale * other.M33);
    }

    /// <summary>Inverts the map by cofactors.</summary>
    /// <param name="inverse">The inverse, or the zero map when there is none.</param>
    /// <returns>False when the determinant is zero or a lane of the inverse is not finite.</returns>
    internal bool TryInvert(out ModelGltfDirectionMap inverse)
    {
        var c11 = M22 * M33 - M23 * M32;
        var c12 = M23 * M31 - M21 * M33;
        var c13 = M21 * M32 - M22 * M31;
        var determinant = M11 * c11 + M12 * c12 + M13 * c13;
        if (determinant is 0d || !double.IsFinite(determinant))
        {
            inverse = Zero;
            return false;
        }

        var scale = 1 / determinant;
        inverse = new ModelGltfDirectionMap(
            c11 * scale, (M13 * M32 - M12 * M33) * scale, (M12 * M23 - M13 * M22) * scale,
            c12 * scale, (M11 * M33 - M13 * M31) * scale, (M13 * M21 - M11 * M23) * scale,
            c13 * scale, (M12 * M31 - M11 * M32) * scale, (M11 * M22 - M12 * M21) * scale);
        return inverse.IsFinite;
    }

    /// <summary>Inverts and transposes the map, the transport of a normal under this map.</summary>
    /// <param name="result">The inverse transpose, or the zero map when there is none.</param>
    /// <returns>False when the map is singular or its inverse is not finite.</returns>
    internal bool TryInverseTranspose(out ModelGltfDirectionMap result)
    {
        if (!TryInvert(out var inverse))
        {
            result = Zero;
            return false;
        }

        result = new ModelGltfDirectionMap(inverse.M11, inverse.M21, inverse.M31, inverse.M12, inverse.M22, inverse.M32,
            inverse.M13, inverse.M23, inverse.M33);
        return true;
    }

    /// <summary>Maps one direction as a row vector.</summary>
    /// <param name="x">The direction's x lane.</param>
    /// <param name="y">The direction's y lane.</param>
    /// <param name="z">The direction's z lane.</param>
    /// <returns>(x, y, z) times this map.</returns>
    internal (double X, double Y, double Z) Transform(double x, double y, double z)
    {
        return (x * M11 + y * M21 + z * M31, x * M12 + y * M22 + z * M32, x * M13 + y * M23 + z * M33);
    }

    /// <summary>The Frobenius norm of this map minus the identity.</summary>
    /// <returns>
    ///     A bound on |v M - v| / |v| for every nonzero v, so the angle between v and v M is at most the arcsine of
    ///     this value when it is below one.
    /// </returns>
    internal double DistanceFromIdentity()
    {
        var a = M11 - 1;
        var b = M22 - 1;
        var c = M33 - 1;
        return Math.Sqrt(a * a + M12 * M12 + M13 * M13 + M21 * M21 + b * b + M23 * M23 + M31 * M31 + M32 * M32 +
                         c * c);
    }
}
