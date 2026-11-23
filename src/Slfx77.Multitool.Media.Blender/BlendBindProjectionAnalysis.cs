// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Measures an explicit near-rigid bind projection against every default-pose vertex using the selected skin.</summary>
/// <remarks>
///     Unsupported domains and exceeded work budgets return null, leaving the existing bind policy authoritative.
///     No animation, billboard, normal or arbitrary deformation bound is inferred from this static position measurement.
///     The lanes measured are the lanes the package writes (<see cref="BlendSkinLaneLowering" />), so the projection is
///     judged
///     on the weights Blender deforms with: an admitted signed lane, written as zero with its vertex's positive lanes
///     rescaled,
///     is measured as written, and its own displacement from the source lanes is the skin/laneLowering row's. A vertex the
///     lowering does not admit keeps its source lanes here as in the package, and a negative lane still rejects the
///     projection.
/// </remarks>
internal static class BlendBindProjectionAnalysis
{
    private const int MaximumEntries = 65536;
    private const long MaximumVertices = 2L * 1024 * 1024;
    private const long MaximumInfluences = 32L * 1024 * 1024;
    private const double GramTolerance = 1e-5;

    /// <summary>
    ///     Projects sufficiently near-rigid positive-determinant binds and admits only a measured output-space
    ///     approximation.
    /// </summary>
    /// <param name="document">The immutable source document; no geometry or source transforms are changed.</param>
    /// <param name="skinIndex">The skin palette to project, including every mesh node that uses it.</param>
    /// <param name="outputScale">The finite positive conversion scale passed to the packed Blender root.</param>
    /// <param name="token">Cancels hierarchy, matrix and vertex traversal, including pre-canceled calls.</param>
    /// <returns>Owned projected rests and exact joint worlds, or null for unsupported, unmeasured or over-budget inputs.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the analysis.</exception>
    internal static BlendBindProjection? TryCreate(ModelDocument document, int skinIndex, double outputScale,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        token.ThrowIfCancellationRequested();
        return TryCreate(document, skinIndex, outputScale, BlendSkinLaneLowering.Create(document, token), token);
    }

    /// <summary>Projects near-rigid binds, measuring the lanes of an already computed lowering.</summary>
    /// <param name="document">The immutable source document; no geometry or source transforms are changed.</param>
    /// <param name="skinIndex">The skin palette to project, including every mesh node that uses it.</param>
    /// <param name="outputScale">The finite positive conversion scale passed to the packed Blender root.</param>
    /// <param name="lanes">
    ///     The document's lane lowering (<see cref="BlendSkinLaneLowering.Create" />), whose written lanes are
    ///     measured.
    /// </param>
    /// <param name="token">Cancels hierarchy, matrix and vertex traversal, including pre-canceled calls.</param>
    /// <returns>Owned projected rests and exact joint worlds, or null for unsupported, unmeasured or over-budget inputs.</returns>
    /// <exception cref="ArgumentNullException">The document or the lowering is null.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled the analysis.</exception>
    internal static BlendBindProjection? TryCreate(ModelDocument document, int skinIndex, double outputScale,
        BlendSkinLaneLowering lanes, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(lanes);
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(outputScale) || outputScale <= 0 || (uint)skinIndex >= (uint)document.Skins.Count ||
            document.Nodes.Count > MaximumEntries)
        {
            return null;
        }

        var skin = document.Skins[skinIndex];
        var count = skin.JointNodeIndices.Count;
        if (skin.BindMode != SceneSkinBindMode.InverseBind || count is < 1 or > MaximumEntries ||
            skin.InverseBindMatrices.Count != count)
        {
            return null;
        }

        var nonExact = false;
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            if (!NearRigid(Matrix(skin.InverseBindMatrices[joint]), out var exact))
            {
                return null;
            }

            nonExact |= !exact;
        }

        if (!nonExact || !AdmitGeometry(document, skinIndex, token))
        {
            return null;
        }

        var allowed = BlendFidelityBounds.PositionMaximumMeters * outputScale;
        var root = BlenderPackageRootManifest.FromDocument(document, outputScale).Matrix
            .Select(static value => (double)value).ToArray();
        if (!double.IsFinite(allowed) || allowed <= 0 || !FiniteAffine(root))
        {
            return null;
        }

        var worlds = NodeWorlds(document, token);
        if (worlds is null)
        {
            return null;
        }

        var rests = new IReadOnlyList<float>[count];
        var jointWorlds = new IReadOnlyList<double>[count];
        var sourceMaps = new double[count][];
        var targetMaps = new double[count][];
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var nodeIndex = skin.JointNodeIndices[joint];
            if ((uint)nodeIndex >= (uint)worlds.Length)
            {
                return null;
            }

            var inverseBind = Matrix(skin.InverseBindMatrices[joint]);
            if (Invert(inverseBind) is not { } bind)
            {
                return null;
            }

            var rest = Project(bind);
            if (rest is null || Invert(rest.Select(static value => (double)value).ToArray()) is not
                    { } projectedInverse)
            {
                return null;
            }

            rests[joint] = rest;
            jointWorlds[joint] = worlds[nodeIndex];
            sourceMaps[joint] = Multiply(inverseBind, worlds[nodeIndex]);
            targetMaps[joint] = Multiply(projectedInverse, worlds[nodeIndex]);
            if (!FiniteAffine(sourceMaps[joint]) || !FiniteAffine(targetMaps[joint]))
            {
                return null;
            }
        }

        var sums = new double[count];
        var touched = new int[count];
        double maximum = 0;
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.SkinIndex != skinIndex || node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var primitives = document.Meshes[meshIndex].Primitives;
            for (var primitiveIndex = 0; primitiveIndex < primitives.Count; primitiveIndex++)
            {
                var primitive = primitives[primitiveIndex];
                var influences = lanes.Emitted(meshIndex, primitiveIndex) ?? primitive.SkinInfluences!;
                for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
                {
                    if ((vertex & 255) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    var error = VertexError(primitive.Vertices[vertex].Position, vertex, influences,
                        sourceMaps, targetMaps, root, sums, touched, token);
                    if (!double.IsFinite(error) || error > allowed)
                    {
                        return null;
                    }

                    maximum = Math.Max(maximum, error);
                }
            }
        }

        token.ThrowIfCancellationRequested();
        var result = new BlendBindProjection(rests, jointWorlds, maximum, allowed);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>
    ///     Bounds repeated mesh instances and rejects geometry whose Blender vertex correspondence is not established
    ///     here.
    /// </summary>
    private static bool AdmitGeometry(ModelDocument document, int skinIndex, CancellationToken token)
    {
        long vertices = 0, influences = 0, primitives = 0;
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.Presentation is not null || node.Billboard is not null)
            {
                return false;
            }

            if (node.SkinIndex != skinIndex)
            {
                continue;
            }

            if (node.MeshIndex is not { } meshIndex || (uint)meshIndex >= (uint)document.Meshes.Count ||
                node.MorphWeights is { Count: > 0 })
            {
                return false;
            }

            var mesh = document.Meshes[meshIndex];
            if (mesh.MorphWeights is { Count: > 0 })
            {
                return false;
            }

            foreach (var primitive in mesh.Primitives)
            {
                token.ThrowIfCancellationRequested();
                if (++primitives > MaximumEntries || primitive.PointIndices is not null ||
                    primitive.MorphTargets.Count != 0 ||
                    primitive.SkinInfluences is not { } skin ||
                    skin.InfluencesPerVertex is < 1 or > MaximumEntries)
                {
                    return false;
                }

                var lanes = (long)primitive.Vertices.Count * skin.InfluencesPerVertex;
                if (lanes != skin.JointIndices.Count || lanes != skin.Weights.Count)
                {
                    return false;
                }

                vertices += primitive.Vertices.Count;
                influences += lanes;
                if (vertices > MaximumVertices || influences > MaximumInfluences)
                {
                    return false;
                }
            }
        }

        return vertices > 0;
    }

    /// <summary>
    ///     Composes all typed local matrices in double using an iterative forest traversal; cycles and shared parents
    ///     reject admission.
    /// </summary>
    private static double[][]? NodeWorlds(ModelDocument document, CancellationToken token)
    {
        var count = document.Nodes.Count;
        var parents = new int[count];
        Array.Fill(parents, -1);
        for (var parent = 0; parent < count; parent++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[parent].Children)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)child >= (uint)count || parents[child] != -1)
                {
                    return null;
                }

                parents[child] = parent;
            }
        }

        var order = new Queue<int>();
        for (var node = 0; node < count; node++)
        {
            if (parents[node] == -1)
            {
                order.Enqueue(node);
            }
        }

        var worlds = new double[count][];
        var visited = 0;
        while (order.TryDequeue(out var node))
        {
            token.ThrowIfCancellationRequested();
            var local = Matrix(document.Nodes[node].LocalTransform);
            if (!FiniteAffine(local))
            {
                return null;
            }

            var world = parents[node] == -1 ? local : Multiply(local, worlds[parents[node]]);
            if (!FiniteAffine(world))
            {
                return null;
            }

            worlds[node] = world;
            visited++;
            foreach (var child in document.Nodes[node].Children)
            {
                order.Enqueue(child);
            }
        }

        return visited == count ? worlds : null;
    }

    /// <summary>
    ///     Measures the written lane weights, applied as stored, against Blender's merged float32 groups of the same
    ///     lanes and its normalized armature weighting.
    /// </summary>
    private static double VertexError(Vector3 position, int vertex, SceneSkinInfluences influences,
        double[][] sourceMaps, double[][] targetMaps, double[] root, double[] sums, int[] touched,
        CancellationToken token)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            return double.NaN;
        }

        var used = 0;
        var source = (X: 0d, Y: 0d, Z: 0d);
        var target = source;
        var start = vertex * influences.InfluencesPerVertex;
        for (var lane = 0; lane < influences.InfluencesPerVertex; lane++)
        {
            if ((lane & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var joint = influences.JointIndices[start + lane];
            double weight = influences.Weights[start + lane];
            if ((uint)joint >= (uint)sums.Length || !double.IsFinite(weight) || weight < 0)
            {
                return double.NaN;
            }

            if (weight == 0)
            {
                continue;
            }

            if (sums[joint] == 0)
            {
                touched[used++] = joint;
            }

            sums[joint] += weight;
            var moved = Transform((position.X, position.Y, position.Z), sourceMaps[joint]);
            source.X += weight * moved.X;
            source.Y += weight * moved.Y;
            source.Z += weight * moved.Z;
        }

        if (used == 0)
        {
            return double.NaN;
        }

        Array.Sort(touched, 0, used);
        double total = 0;
        for (var index = 0; index < used; index++)
        {
            var joint = touched[index];
            if (sums[joint] > 1 || !double.IsFinite(sums[joint]))
            {
                return double.NaN;
            }

            sums[joint] = (float)sums[joint];
            total += sums[joint];
        }

        if (total <= 0 || !double.IsFinite(total))
        {
            return double.NaN;
        }

        for (var index = 0; index < used; index++)
        {
            var joint = touched[index];
            var moved = Transform((position.X, position.Y, position.Z), targetMaps[joint]);
            var weight = sums[joint] / total;
            target.X += weight * moved.X;
            target.Y += weight * moved.Y;
            target.Z += weight * moved.Z;
            sums[joint] = 0;
        }

        source = Transform(source, root);
        target = Transform(target, root);
        var dx = source.X - target.X;
        var dy = source.Y - target.Y;
        var dz = source.Z - target.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>Checks the complete inverse-bind affine domain and its positive near-orthonormal linear Gram matrix.</summary>
    private static bool NearRigid(double[] matrix, out bool exact)
    {
        exact = true;
        if (!FiniteAffine(matrix) || Determinant(matrix) <= 0)
        {
            return false;
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var deviation = Math.Abs(Dot(matrix, row * 4, matrix, column * 4) - (row == column ? 1 : 0));
                if (deviation > GramTolerance)
                {
                    return false;
                }

                if (deviation != 0)
                {
                    exact = false;
                }
            }
        }

        return true;
    }

    /// <summary>Uses Gram-Schmidt on double bind rows, retains translation, and explicitly rounds the rigid rest to float32.</summary>
    private static float[]? Project(double[] bind)
    {
        var rigid = (double[])bind.Clone();
        if (!NormalizeRow(rigid, 0))
        {
            return null;
        }

        var projection = Dot(rigid, 4, rigid, 0);
        for (var component = 0; component < 3; component++)
        {
            rigid[4 + component] -= projection * rigid[component];
        }

        if (!NormalizeRow(rigid, 4))
        {
            return null;
        }

        rigid[8] = rigid[1] * rigid[6] - rigid[2] * rigid[5];
        rigid[9] = rigid[2] * rigid[4] - rigid[0] * rigid[6];
        rigid[10] = rigid[0] * rigid[5] - rigid[1] * rigid[4];
        var result = rigid.Select(static value => (float)value).ToArray();
        return result.All(float.IsFinite) ? result : null;
    }

    /// <summary>Normalizes one finite nonzero three-component row in place.</summary>
    private static bool NormalizeRow(double[] matrix, int offset)
    {
        var length = Math.Sqrt(Dot(matrix, offset, matrix, offset));
        if (!double.IsFinite(length) || length <= 0)
        {
            return false;
        }

        for (var component = 0; component < 3; component++)
        {
            matrix[offset + component] /= length;
        }

        return true;
    }

    /// <summary>Inverts a finite affine row-vector matrix entirely in double without float32 matrix inversion.</summary>
    private static double[]? Invert(double[] m)
    {
        var determinant = Determinant(m);
        if (!double.IsFinite(determinant) || determinant == 0)
        {
            return null;
        }

        var result = new double[16];
        result[0] = (m[5] * m[10] - m[6] * m[9]) / determinant;
        result[1] = (m[2] * m[9] - m[1] * m[10]) / determinant;
        result[2] = (m[1] * m[6] - m[2] * m[5]) / determinant;
        result[4] = (m[6] * m[8] - m[4] * m[10]) / determinant;
        result[5] = (m[0] * m[10] - m[2] * m[8]) / determinant;
        result[6] = (m[2] * m[4] - m[0] * m[6]) / determinant;
        result[8] = (m[4] * m[9] - m[5] * m[8]) / determinant;
        result[9] = (m[1] * m[8] - m[0] * m[9]) / determinant;
        result[10] = (m[0] * m[5] - m[1] * m[4]) / determinant;
        result[15] = 1;
        for (var column = 0; column < 3; column++)
        {
            result[12 + column] = -(m[12] * result[column] + m[13] * result[4 + column] + m[14] * result[8 + column]);
        }

        return FiniteAffine(result) ? result : null;
    }

    /// <summary>Multiplies finite row-vector matrices in double without decomposing scale or shear.</summary>
    private static double[] Multiply(double[] left, double[] right)
    {
        var result = new double[16];
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        for (var inner = 0; inner < 4; inner++)
        {
            result[row * 4 + column] += left[row * 4 + inner] * right[inner * 4 + column];
        }

        return result;
    }

    /// <summary>Copies exact stored float32 components to double row-major matrix elements.</summary>
    private static double[] Matrix(Matrix4x4 m)
    {
        return
        [
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24,
            m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44
        ];
    }

    /// <summary>Requires finite affine components, preserving the exact homogeneous domain.</summary>
    private static bool FiniteAffine(double[] m)
    {
        return m.All(double.IsFinite) && m[3] == 0 && m[7] == 0 && m[11] == 0 && m[15] == 1;
    }

    /// <summary>Computes the determinant of the linear three-by-three block.</summary>
    private static double Determinant(double[] m)
    {
        return m[0] * (m[5] * m[10] - m[6] * m[9]) - m[1] * (m[4] * m[10] - m[6] * m[8]) +
               m[2] * (m[4] * m[9] - m[5] * m[8]);
    }

    /// <summary>Computes the dot product of two three-component rows at explicit offsets.</summary>
    private static double Dot(double[] a, int ai, double[] b, int bi)
    {
        return a[ai] * b[bi] + a[ai + 1] * b[bi + 1] + a[ai + 2] * b[bi + 2];
    }

    /// <summary>Transforms one point with the complete affine row-vector map.</summary>
    private static (double X, double Y, double Z) Transform((double X, double Y, double Z) p, double[] m)
    {
        return (p.X * m[0] + p.Y * m[4] + p.Z * m[8] + m[12],
            p.X * m[1] + p.Y * m[5] + p.Z * m[9] + m[13],
            p.X * m[2] + p.Y * m[6] + p.Z * m[10] + m[14]);
    }
}
