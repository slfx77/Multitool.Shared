// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Shares the exact ordered position arithmetic between source pose and camera-presented joint deformation.</summary>
internal static class ScenePositionDeformation
{
    /// <summary>Adds ordered relative target deltas to the original vertex before any skin or world transformation.</summary>
    /// <param name="primitive">Immutable source primitive.</param>
    /// <param name="vertex">Exact source vertex index.</param>
    /// <param name="weights">This node instance's complete target weights.</param>
    /// <param name="cancellationToken">Cancellation checked during large target domains.</param>
    /// <returns>The finite morphed local position.</returns>
    /// <exception cref="ArithmeticException">The morphed position is not finite.</exception>
    internal static Vector3 Morph(ScenePrimitive primitive, int vertex, ReadOnlySpan<float> weights,
        CancellationToken cancellationToken)
    {
        var source = primitive.Vertices[vertex].Position;
        double x = source.X, y = source.Y, z = source.Z;
        for (var target = 0; target < weights.Length; target++)
        {
            if ((target & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var delta = primitive.MorphTargets[target].PositionDeltas[vertex];
            x += (double)weights[target] * delta.X;
            y += (double)weights[target] * delta.Y;
            z += (double)weights[target] * delta.Z;
        }

        var result = new Vector3((float)x, (float)y, (float)z);
        if (!SceneValidation.IsFinite(result))
        {
            throw new ArithmeticException("Morph deformation produced a non-finite position.");
        }

        return result;
    }

    /// <summary>Accumulates every linear influence without normalizing weights or applying the mesh node transform again.</summary>
    /// <param name="position">Morphed position in the source primitive's domain.</param>
    /// <param name="influences">Unmodified source slots and weights.</param>
    /// <param name="vertex">Exact source vertex index.</param>
    /// <param name="palette">Inverse-bind times joint-world matrices for this instance's skin.</param>
    /// <param name="cancellationToken">Cancellation checked during the complete influence vector.</param>
    /// <returns>The weighted world position; the caller checks finite representability.</returns>
    internal static Vector3 Skin(Vector3 position, SceneSkinInfluences influences, int vertex,
        ReadOnlySpan<Matrix4x4> palette, CancellationToken cancellationToken)
    {
        if (influences.Granny2FourWeightBytes is { } raw)
        {
            Span<int> joints = stackalloc int[4];
            Span<byte> weights = stackalloc byte[4];
            var start = vertex * 4;
            for (var slot = 0; slot < 4; slot++)
            {
                joints[slot] = influences.JointIndices[start + slot];
                weights[slot] = raw[start + slot];
            }

            return SceneGranny2SkinMath.TransformPosition(position, joints, weights, palette, cancellationToken);
        }

        double x = 0, y = 0, z = 0;
        var offset = vertex * influences.InfluencesPerVertex;
        for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
        {
            if ((slot & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var weight = influences.Weights[offset + slot];
            if (weight == 0)
            {
                continue;
            }

            var matrix = palette[influences.JointIndices[offset + slot]];
            x += weight * ((double)position.X * matrix.M11 + (double)position.Y * matrix.M21 +
                           (double)position.Z * matrix.M31 + matrix.M41);
            y += weight * ((double)position.X * matrix.M12 + (double)position.Y * matrix.M22 +
                           (double)position.Z * matrix.M32 + matrix.M42);
            z += weight * ((double)position.X * matrix.M13 + (double)position.Y * matrix.M23 +
                           (double)position.Z * matrix.M33 + matrix.M43);
        }

        return new Vector3((float)x, (float)y, (float)z);
    }
}
