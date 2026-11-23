using System.Numerics;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Double-precision arithmetic for one complete row-vector linear map, with no rendering dependency.</summary>
internal static class SceneNormalTransform
{
    /// <summary>Copies the rigid Float32 upper-left matrix into an original-order Double linear map.</summary>
    /// <param name="matrix">The exact already-composed pose world matrix.</param>
    /// <param name="map">Nine row-major components supplied by the evaluator.</param>
    internal static void SetRigid(in Matrix4x4 matrix, Span<double> map)
    {
        map[0] = matrix.M11;
        map[1] = matrix.M12;
        map[2] = matrix.M13;
        map[3] = matrix.M21;
        map[4] = matrix.M22;
        map[5] = matrix.M23;
        map[6] = matrix.M31;
        map[7] = matrix.M32;
        map[8] = matrix.M33;
    }

    /// <summary>Accumulates one authored slot without pruning, renormalizing or separately inverting its joint.</summary>
    /// <param name="matrix">The same Float32 inverse-bind times world palette product used by pose.</param>
    /// <param name="weight">The unchanged authored slot weight, promoted to Double.</param>
    /// <param name="map">The complete vertex map being accumulated in source slot order.</param>
    internal static void Accumulate(in Matrix4x4 matrix, double weight, Span<double> map)
    {
        map[0] += weight * matrix.M11;
        map[1] += weight * matrix.M12;
        map[2] += weight * matrix.M13;
        map[3] += weight * matrix.M21;
        map[4] += weight * matrix.M22;
        map[5] += weight * matrix.M23;
        map[6] += weight * matrix.M31;
        map[7] += weight * matrix.M32;
        map[8] += weight * matrix.M33;
    }

    /// <summary>Transforms the morphed authored tangent and signed local cross product through the complete forward map.</summary>
    /// <param name="map">The exact rigid or all-slot weighted row-vector linear map.</param>
    /// <param name="normal">Unnormalized local morphed normal.</param>
    /// <param name="tangent">Unnormalized local morphed tangent direction.</param>
    /// <param name="handedness">Unchanged authored positive or negative one.</param>
    /// <param name="worldTangent">Raw forward-transformed tangent, or zero when either basis result is nonfinite.</param>
    /// <param name="worldBitangent">Raw forward-transformed cross(normal,tangent) times handedness, with the same fallback.</param>
    /// <remarks>
    ///     Finite zero or parallel vectors remain for the renderer's existing guarded basis policy.
    ///     No normalization, Gram-Schmidt, top-four reduction or geometric-normal diagnostic is introduced.
    /// </remarks>
    internal static void TransformBasis(ReadOnlySpan<double> map, Vector3 normal, Vector3 tangent, float handedness,
        out Vector3 worldTangent, out Vector3 worldBitangent)
    {
        var bx = ((double)normal.Y * tangent.Z - (double)normal.Z * tangent.Y) * handedness;
        var by = ((double)normal.Z * tangent.X - (double)normal.X * tangent.Z) * handedness;
        var bz = ((double)normal.X * tangent.Y - (double)normal.Y * tangent.X) * handedness;
        worldTangent = Forward(map, tangent.X, tangent.Y, tangent.Z);
        worldBitangent = Forward(map, bx, by, bz);
        if (!Finite(worldTangent) || !Finite(worldBitangent))
        {
            worldTangent = Vector3.Zero;
            worldBitangent = Vector3.Zero;
        }
    }

    /// <summary>Applies one complete forward linear map using double intermediates and Float32 output.</summary>
    /// <param name="map">Nine row-major linear components.</param>
    /// <param name="x">Local direction X.</param>
    /// <param name="y">Local direction Y.</param>
    /// <param name="z">Local direction Z.</param>
    /// <returns>The unnormalized world direction, possibly nonfinite before the caller's paired fallback.</returns>
    private static Vector3 Forward(ReadOnlySpan<double> map, double x, double y, double z)
    {
        return new Vector3(
            (float)(x * map[0] + y * map[3] + z * map[6]),
            (float)(x * map[1] + y * map[4] + z * map[7]),
            (float)(x * map[2] + y * map[5] + z * map[8]));
    }

    /// <summary>Checks a produced basis vector without changing finite zero vectors or lengths.</summary>
    /// <param name="value">Raw forward-transformed direction.</param>
    /// <returns>Whether all components remain finite in the public Float32 output domain.</returns>
    private static bool Finite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }

    /// <summary>
    ///     Applies the inverse transpose of the complete map, preserving reflection sign and scaling before
    ///     normalization.
    /// </summary>
    /// <param name="map">Nine row-major components of the complete rigid or all-slot blended linear map.</param>
    /// <param name="normal">The authored normal plus any explicit normal deltas, unchanged by position-only morphing.</param>
    /// <param name="minimumReciprocalCondition">Maps at or below this explicit infinity-norm threshold are diagnostic.</param>
    /// <param name="result">The normalized Float32 world direction, or zero on a diagnostic result.</param>
    /// <returns>Defined or a concrete map/vector failure; never substitutes an identity or invented direction.</returns>
    internal static SceneNormalStatus Transform(ReadOnlySpan<double> map, Vector3 normal,
        double minimumReciprocalCondition, out Vector3 result)
    {
        result = Vector3.Zero;
        double scale = 0;
        foreach (var value in map)
        {
            if (!double.IsFinite(value))
            {
                return SceneNormalStatus.UndefinedNormalVector;
            }

            scale = Math.Max(scale, Math.Abs(value));
        }

        if (scale == 0)
        {
            return SceneNormalStatus.SingularMap;
        }

        var a = map[0] / scale;
        var b = map[1] / scale;
        var c = map[2] / scale;
        var d = map[3] / scale;
        var e = map[4] / scale;
        var f = map[5] / scale;
        var g = map[6] / scale;
        var h = map[7] / scale;
        var i = map[8] / scale;
        var c11 = e * i - f * h;
        var c12 = f * g - d * i;
        var c13 = d * h - e * g;
        var c21 = c * h - b * i;
        var c22 = a * i - c * g;
        var c23 = b * g - a * h;
        var c31 = b * f - c * e;
        var c32 = c * d - a * f;
        var c33 = a * e - b * d;
        var determinant = a * c11 + b * c12 + c * c13;
        if (determinant == 0)
        {
            return SceneNormalStatus.SingularMap;
        }

        var norm = Math.Max(Math.Abs(a) + Math.Abs(b) + Math.Abs(c),
            Math.Max(Math.Abs(d) + Math.Abs(e) + Math.Abs(f), Math.Abs(g) + Math.Abs(h) + Math.Abs(i)));
        // Adjugate rows are cofactor columns. Its sign is irrelevant only to this condition estimate.
        var adjugateNorm = Math.Max(Math.Abs(c11) + Math.Abs(c21) + Math.Abs(c31),
            Math.Max(Math.Abs(c12) + Math.Abs(c22) + Math.Abs(c32), Math.Abs(c13) + Math.Abs(c23) + Math.Abs(c33)));
        var reciprocalCondition = Math.Abs(determinant) / (norm * adjugateNorm);
        if (!double.IsFinite(reciprocalCondition))
        {
            return SceneNormalStatus.UndefinedNormalVector;
        }

        if (reciprocalCondition <= minimumReciprocalCondition)
        {
            return SceneNormalStatus.IllConditionedMap;
        }

        // For row vectors, inverse-transpose direction is n * cofactor / determinant; do not transpose again.
        var sign = determinant < 0 ? -1 : 1;
        var x = sign * (normal.X * c11 + normal.Y * c21 + normal.Z * c31);
        var y = sign * (normal.X * c12 + normal.Y * c22 + normal.Z * c32);
        var z = sign * (normal.X * c13 + normal.Y * c23 + normal.Z * c33);
        var vectorScale = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        if (!double.IsFinite(vectorScale) || vectorScale == 0)
        {
            return SceneNormalStatus.UndefinedNormalVector;
        }

        x /= vectorScale;
        y /= vectorScale;
        z /= vectorScale;
        var length = Math.Sqrt(x * x + y * y + z * z);
        result = new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
        return SceneNormalStatus.Defined;
    }
}
