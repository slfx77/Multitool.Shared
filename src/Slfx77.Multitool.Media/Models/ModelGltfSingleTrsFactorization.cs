// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Offers one stored TRS candidate without treating decomposition as a source or interval proof.</summary>
internal static class ModelGltfSingleTrsFactorization
{
    /// <summary>Builds a finite normalized candidate whose complete reconstruction must be certified by its caller.</summary>
    /// <param name="matrix">The unchanged stored candidate matrix at one output instant.</param>
    /// <param name="factor">The derived TRS, or default when decomposition is unavailable.</param>
    /// <returns>Whether one finite candidate exists; this does not authorize discarding a shear residual.</returns>
    /// <remarks>
    ///     Uses fixed-size arithmetic and no retained buffers. Signed scales and rank deficiencies remain
    ///     candidates only. The original outward endpoint and whole-chord certificates decide whether this factor
    ///     is usable; otherwise conversion retains its two-factor SVD path.
    /// </remarks>
    internal static bool TryFactor(Matrix4x4 matrix, out SceneTrs factor)
    {
        factor = default;
        if (!SceneAffineTransform.IsFiniteAffine(matrix) ||
            !Matrix4x4.Decompose(matrix, out var scale, out var rotation, out var translation) ||
            !Finite(scale) || !Finite(translation))
        {
            return false;
        }

        double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (!(length > 0) || !double.IsFinite(length))
        {
            return false;
        }

        var normalized = new Quaternion((float)(x / length), (float)(y / length), (float)(z / length),
            (float)(w / length));
        var candidate = new SceneTrs(translation, normalized, scale);
        if (!SceneAffineTransform.IsFiniteAffine(candidate.ToMatrix()))
        {
            return false;
        }

        factor = candidate;
        return true;
    }

    /// <summary>Checks every stored vector component before constructing an optional candidate.</summary>
    private static bool Finite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
