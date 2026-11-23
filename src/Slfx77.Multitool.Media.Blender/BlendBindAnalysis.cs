// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Establishes whether inverse binds are rigid and, when not, the rest-pose residual of the helper decomposition.</summary>
/// <remarks>
///     A Blender bone rest pose is a rotation and translation, so a bind with scale or shear is split into
///     the rigid part on the bone and an axis-aligned scale on a helper empty. The residual is measured on the
///     document's own skinned vertices: at rest each vertex must return to itself through inverse bind and bind
///     pose, and the decomposition's failure to do so is the position error, computed in double from the typed
///     matrices. It is a rest-pose measurement, not a bound on posed error. The weights are the lanes the package writes
///     (<see cref="BlendSkinLaneLowering" />), the document's own except where a skin/laneLowering row reports a change.
/// </remarks>
internal static class BlendBindAnalysis
{
    /// <summary>Only an exactly orthonormal stored linear part is admitted without an affine remainder.</summary>
    public const double RigidTolerance = 0;

    /// <summary>Analyzes one inverse-bind skin against every mesh instance that uses it.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="skinIndex">The skin to analyze.</param>
    /// <param name="cancellationToken">Cancels vertex traversal.</param>
    /// <returns>The rigid, singular and residual findings.</returns>
    public static BlendBindAnalysisResult Analyze(ModelDocument document, int skinIndex,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Analyze(document, skinIndex, BlendSkinLaneLowering.Create(document, cancellationToken),
            cancellationToken);
    }

    /// <summary>Analyzes one inverse-bind skin, weighting the residual with the lanes of an already computed lowering.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="skinIndex">The skin to analyze.</param>
    /// <param name="lanes">The document's lane lowering (<see cref="BlendSkinLaneLowering.Create" />).</param>
    /// <param name="cancellationToken">Cancels vertex traversal.</param>
    /// <returns>The rigid, singular and residual findings.</returns>
    internal static BlendBindAnalysisResult Analyze(ModelDocument document, int skinIndex, BlendSkinLaneLowering lanes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(lanes);
        var skin = document.Skins[skinIndex];
        var count = skin.InverseBindMatrices.Count;
        var rigid = true;
        var differences = new double[count][];
        var inverseBinds = new double[count][];
        for (var joint = 0; joint < count; joint++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var inverseBind = skin.InverseBindMatrices[joint];
            inverseBinds[joint] = Affine(inverseBind);
            if (IsRigid(inverseBind))
            {
                differences[joint] = new double[12];
                continue;
            }

            rigid = false;
            if (!SceneAffineTransform.TryInvert(inverseBind, out var bindPose))
            {
                return new BlendBindAnalysisResult(true, false, 0);
            }

            differences[joint] = DecompositionDifference(bindPose);
        }

        if (rigid)
        {
            return new BlendBindAnalysisResult(false, true, 0);
        }

        double residual = 0;
        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.SkinIndex != skinIndex || node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var primitives = document.Meshes[meshIndex].Primitives;
            for (var primitiveIndex = 0; primitiveIndex < primitives.Count; primitiveIndex++)
            {
                var primitive = primitives[primitiveIndex];
                if ((lanes.Emitted(meshIndex, primitiveIndex) ?? primitive.SkinInfluences) is not
                    { } influences)
                {
                    continue;
                }

                residual = Math.Max(residual,
                    PrimitiveResidual(primitive, influences, inverseBinds, differences, cancellationToken));
            }
        }

        return new BlendBindAnalysisResult(false, false, residual);
    }

    /// <summary>Measures the largest rest-pose displacement over a primitive's vertices.</summary>
    private static double PrimitiveResidual(ScenePrimitive primitive, SceneSkinInfluences influences,
        double[][] inverseBinds, double[][] differences, CancellationToken cancellationToken)
    {
        double maximum = 0;
        var stride = influences.InfluencesPerVertex;
        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            if ((vertex & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var position = primitive.Vertices[vertex].Position;
            double dx = 0, dy = 0, dz = 0;
            for (var lane = 0; lane < stride; lane++)
            {
                var offset = vertex * stride + lane;
                double weight = influences.Weights[offset];
                var joint = influences.JointIndices[offset];
                if (weight == 0 || joint >= inverseBinds.Length)
                {
                    continue;
                }

                var difference = differences[joint];
                var local = Transform(position.X, position.Y, position.Z, inverseBinds[joint]);
                var moved = Transform(local[0], local[1], local[2], difference, false);
                dx += weight * moved[0];
                dy += weight * moved[1];
                dz += weight * moved[2];
            }

            maximum = Math.Max(maximum, Math.Sqrt(dx * dx + dy * dy + dz * dz));
        }

        return maximum;
    }

    /// <summary>Whether the linear part is orthonormal within tolerance with a positive determinant.</summary>
    private static bool IsRigid(Matrix4x4 matrix)
    {
        var m = Affine(matrix);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var gram = m[row * 3] * m[column * 3] + m[row * 3 + 1] * m[column * 3 + 1] +
                           m[row * 3 + 2] * m[column * 3 + 2];
                if (Math.Abs(gram - (row == column ? 1 : 0)) > RigidTolerance)
                {
                    return false;
                }
            }
        }

        return Determinant(m) > 0;
    }

    /// <summary>Computes the rigid-plus-axis-scale reconstruction of a bind pose minus the exact bind pose, linear part only.</summary>
    /// <param name="bindPose">The exact bind pose (the inverted inverse bind), row-vector convention.</param>
    /// <returns>Twelve doubles: the linear difference rows, then a zero translation difference.</returns>
    private static double[] DecompositionDifference(Matrix4x4 bindPose)
    {
        var m = Affine(bindPose);
        var rows = new[]
        {
            new[] { m[0], m[1], m[2] },
            new[] { m[3], m[4], m[5] },
            new[] { m[6], m[7], m[8] }
        };
        var u1 = Normalize(rows[0]);
        var projection = Dot(rows[1], u1);
        var u2 = Normalize([
            rows[1][0] - projection * u1[0], rows[1][1] - projection * u1[1], rows[1][2] - projection * u1[2]
        ]);
        var u3 = Cross(u1, u2);
        if (Determinant(m) < 0)
        {
            u3 = [-u3[0], -u3[1], -u3[2]];
        }

        var axes = new[] { u1, u2, u3 };
        var difference = new double[12];
        for (var row = 0; row < 3; row++)
        {
            var scale = Dot(rows[row], axes[row]);
            for (var column = 0; column < 3; column++)
            {
                difference[row * 3 + column] = scale * axes[row][column] - rows[row][column];
            }
        }

        return difference;
    }

    /// <summary>Copies the affine rows of a row-vector matrix into twelve doubles: nine linear, three translation.</summary>
    private static double[] Affine(Matrix4x4 matrix)
    {
        return
        [
            matrix.M11, matrix.M12, matrix.M13,
            matrix.M21, matrix.M22, matrix.M23,
            matrix.M31, matrix.M32, matrix.M33,
            matrix.M41, matrix.M42, matrix.M43
        ];
    }

    /// <summary>Applies a twelve-double affine map to a point in the row-vector convention.</summary>
    private static double[] Transform(double x, double y, double z, double[] m, bool translate = true)
    {
        return
        [
            x * m[0] + y * m[3] + z * m[6] + (translate ? m[9] : 0),
            x * m[1] + y * m[4] + z * m[7] + (translate ? m[10] : 0),
            x * m[2] + y * m[5] + z * m[8] + (translate ? m[11] : 0)
        ];
    }

    /// <summary>The determinant of the linear part.</summary>
    private static double Determinant(double[] m)
    {
        return m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) +
               m[2] * (m[3] * m[7] - m[4] * m[6]);
    }

    /// <summary>The dot product of two three-vectors.</summary>
    private static double Dot(double[] a, double[] b)
    {
        return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    }

    /// <summary>The cross product of two three-vectors.</summary>
    private static double[] Cross(double[] a, double[] b)
    {
        return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
    }

    /// <summary>Normalizes a nonzero three-vector; a zero vector is returned unchanged.</summary>
    private static double[] Normalize(double[] v)
    {
        var length = Math.Sqrt(Dot(v, v));
        return length == 0 ? v : [v[0] / length, v[1] / length, v[2] / length];
    }
}
