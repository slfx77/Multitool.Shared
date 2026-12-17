// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2015, Google Inc. All rights reserved.
// Compatibility adaptation; source and license are retained in NOTICE.VectorMath.md.

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Admits an authored matrix only when both the graph library and the pinned glTF validator accept it.</summary>
/// <remarks>
///     Khronos glTF-Validator 2.0.0-dev.3.10 (bcd52cc4, lib/src/utils.dart, isTrsDecomposable) requires a strictly
///     smaller than 5e-5 difference between the source and recomposed infinity norms. Its vector_math 2.1.4
///     dependency uses double arithmetic with float32 matrix, quaternion and scale storage. This is a representation
///     admission check, not a geometric error bound: translation can dominate both norms. SharpGLTF's independent
///     admission and the existing affine position measurements therefore remain required. No source value is changed.
/// </remarks>
internal static class ModelGltfMatrixAdmission
{
    private const double ValidatorNormTolerance = 0.00005;

    /// <summary>Checks the original matrix without snapping components or substituting a decomposed transform.</summary>
    /// <param name="matrix">The row-vector matrix whose row-major coefficients become glTF column-major storage.</param>
    /// <returns>Whether the matrix may be emitted directly as an ordinary glTF node matrix.</returns>
    internal static bool IsValid(Matrix4x4 matrix)
    {
        return SceneAffineTransform.IsFiniteAffine(matrix) &&
               Matrix4x4Factory.IsValid(matrix, Matrix4x4Factory.MatrixCheck.LocalTransform) &&
               HasValidatorTrsReconstruction(matrix);
    }

    /// <summary>Measures the validator's norm rule, retaining its float32 storage boundaries and reflection convention.</summary>
    private static bool HasValidatorTrsReconstruction(Matrix4x4 matrix)
    {
        Span<double> linear = stackalloc double[9]
        {
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23,
            matrix.M31, matrix.M32, matrix.M33
        };
        var translationNorm = Math.Abs((double)matrix.M41) + Math.Abs((double)matrix.M42) +
                              Math.Abs((double)matrix.M43) + 1;
        var sourceNorm = InfinityNorm(linear, translationNorm);
        var determinant = linear[6] * (linear[1] * linear[5] - linear[2] * linear[4]) -
                          linear[7] * (linear[0] * linear[5] - linear[2] * linear[3]) +
                          linear[8] * (linear[0] * linear[4] - linear[1] * linear[3]);
        if (!double.IsFinite(determinant) || determinant == 0)
        {
            return false;
        }

        Span<double> scale = stackalloc double[3];
        for (var row = 0; row < 3; row++)
        {
            var offset = row * 3;
            var length = Math.Sqrt(linear[offset] * linear[offset] + linear[offset + 1] * linear[offset + 1] +
                                   linear[offset + 2] * linear[offset + 2]);
            if (row == 0 && determinant < 0)
            {
                length = -length;
            }

            var reciprocal = 1 / length;
            for (var column = 0; column < 3; column++)
            {
                linear[offset + column] = (float)(linear[offset + column] * reciprocal);
            }

            scale[row] = (float)length;
        }

        Span<double> quaternion = stackalloc double[4];
        RotationQuaternion(linear, quaternion);
        var x = quaternion[0];
        var y = quaternion[1];
        var z = quaternion[2];
        var w = quaternion[3];
        var twiceX = x + x;
        var twiceY = y + y;
        var twiceZ = z + z;
        linear[0] = 1 - (y * twiceY + z * twiceZ);
        linear[1] = x * twiceY + w * twiceZ;
        linear[2] = x * twiceZ - w * twiceY;
        linear[3] = x * twiceY - w * twiceZ;
        linear[4] = 1 - (x * twiceX + z * twiceZ);
        linear[5] = y * twiceZ + w * twiceX;
        linear[6] = x * twiceZ + w * twiceY;
        linear[7] = y * twiceZ - w * twiceX;
        linear[8] = 1 - (x * twiceX + y * twiceY);
        for (var index = 0; index < linear.Length; index++)
        {
            // The rotation matrix is stored before the separately stored scale is applied.
            linear[index] = (float)((double)(float)linear[index] * scale[index / 3]);
            if (!double.IsFinite(linear[index]))
            {
                return false;
            }
        }

        return Math.Abs(InfinityNorm(linear, translationNorm) - sourceNorm) < ValidatorNormTolerance;
    }

    /// <summary>Extracts the unnormalized quaternion with the validator's trace and largest-diagonal choices.</summary>
    private static void RotationQuaternion(ReadOnlySpan<double> rotation, Span<double> quaternion)
    {
        var trace = rotation[0] + rotation[4] + rotation[8];
        if (trace > 0)
        {
            var root = Math.Sqrt(trace + 1);
            var reciprocal = 0.5 / root;
            quaternion[0] = (float)((rotation[5] - rotation[7]) * reciprocal);
            quaternion[1] = (float)((rotation[6] - rotation[2]) * reciprocal);
            quaternion[2] = (float)((rotation[1] - rotation[3]) * reciprocal);
            quaternion[3] = (float)(root * 0.5);
            return;
        }

        var largest = rotation[0] < rotation[4] ? 1 : 0;
        if (rotation[largest * 4] < rotation[8])
        {
            largest = 2;
        }

        var next = (largest + 1) % 3;
        var last = (largest + 2) % 3;
        var diagonalRoot = Math.Sqrt(rotation[largest * 4] - rotation[next * 4] - rotation[last * 4] + 1);
        var factor = 0.5 / diagonalRoot;
        quaternion[largest] = (float)(diagonalRoot * 0.5);
        quaternion[next] = (float)((rotation[largest * 3 + next] + rotation[next * 3 + largest]) * factor);
        quaternion[last] = (float)((rotation[largest * 3 + last] + rotation[last * 3 + largest]) * factor);
        quaternion[3] = (float)((rotation[next * 3 + last] - rotation[last * 3 + next]) * factor);
    }

    /// <summary>Computes the largest absolute sum of one glTF storage column, including the translation column.</summary>
    private static double InfinityNorm(ReadOnlySpan<double> linear, double translationNorm)
    {
        var norm = translationNorm;
        for (var row = 0; row < 3; row++)
        {
            var offset = row * 3;
            norm = Math.Max(norm, Math.Abs(linear[offset]) + Math.Abs(linear[offset + 1]) +
                                  Math.Abs(linear[offset + 2]));
        }

        return norm;
    }
}
