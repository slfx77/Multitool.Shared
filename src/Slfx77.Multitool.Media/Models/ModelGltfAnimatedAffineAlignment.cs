// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Chooses equivalent proper signed-axis permutations to avoid artificial SVD axis-order jumps.</summary>
internal static class ModelGltfAnimatedAffineAlignment
{
    private static readonly int[][] Permutations = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];

    /// <summary>Aligns derived factors to a preceding key; every changed stored factor is certified again by the caller.</summary>
    internal static (SceneTrs Child, SceneTrs Parent) Align(SceneTrs child, SceneTrs parent,
        ModelGltfAnimatedAffineEndpoint previous)
    {
        var best = (Child: child, Parent: parent);
        var score = Score(child, parent, previous);
        var left = Matrix4x4.CreateFromQuaternion(child.Rotation);
        var right = Matrix4x4.CreateFromQuaternion(parent.Rotation);
        ReadOnlySpan<float> scales = [parent.Scale.X, parent.Scale.Y, parent.Scale.Z];
        foreach (var permutation in Permutations)
        {
            var parity = Parity(permutation);
            for (var x = -1; x <= 1; x += 2)
            {
                for (var y = -1; y <= 1; y += 2)
                {
                    // P is proper. A=(U P)(P^T D P)(P^T V) retains the complete signed affine map.
                    var z = parity * x * y;
                    ReadOnlySpan<int> signs = [x, y, z];
                    var a = Matrix4x4.Identity;
                    var b = Matrix4x4.Identity;
                    for (var row = 0; row < 3; row++)
                    {
                        for (var column = 0; column < 3; column++)
                        {
                            a[row, column] = left[row, permutation[column]] * signs[column];
                            b[row, column] = right[permutation[row], column] * signs[row];
                        }
                    }

                    var candidateChild = child with { Rotation = Unit(Quaternion.CreateFromRotationMatrix(a)) };
                    var candidateParent = parent with
                    {
                        Rotation = Unit(Quaternion.CreateFromRotationMatrix(b)),
                        Scale = new Vector3(scales[permutation[0]], scales[permutation[1]], scales[permutation[2]])
                    };
                    var candidateScore = Score(candidateChild, candidateParent, previous);
                    if (!(candidateScore < score))
                    {
                        continue;
                    }

                    best = (candidateChild, candidateParent);
                    score = candidateScore;
                }
            }
        }

        return best;
    }

    /// <summary>Scores complete child and parent quaternion motion with the same outward arc proof used by admission.</summary>
    private static double Score(SceneTrs child, SceneTrs parent, ModelGltfAnimatedAffineEndpoint previous)
    {
        return ModelGltfAnimatedAffineCertificate.Angle(previous.Child.Rotation, child.Rotation) +
               ModelGltfAnimatedAffineCertificate.Angle(previous.Parent.Rotation, parent.Rotation);
    }

    /// <summary>Returns the determinant sign of one three-axis permutation.</summary>
    private static int Parity(int[] permutation)
    {
        var inversions = 0;
        for (var first = 0; first < 3; first++)
        {
            for (var second = first + 1; second < 3; second++)
            {
                if (permutation[first] > permutation[second])
                {
                    inversions++;
                }
            }
        }

        return (inversions & 1) == 0 ? 1 : -1;
    }

    /// <summary>Normalizes only derived output quaternions, whose rounding is included by endpoint certification.</summary>
    private static Quaternion Unit(Quaternion value)
    {
        double x = value.X, y = value.Y, z = value.Z, w = value.W;
        var norm = Math.Sqrt(x * x + y * y + z * z + w * w);
        return new Quaternion((float)(x / norm), (float)(y / norm), (float)(z / norm), (float)(w / norm));
    }
}
