// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Measures static position changes from helper-node factoring without allocating duplicate posed geometry.</summary>
/// <remarks>
///     World matrices compose actual Float32 local coefficients in double precision. The result covers original
///     node origins and scene-reachable mesh instances at default morph weights, including all skin influences. It does
///     not
///     establish animated, normal, tangent, raster, or GPU arithmetic equivalence.
/// </remarks>
internal static class ModelGltfAffineMeasurement
{
    private const int MaximumNodes = 65_536;
    private const long MaximumVertices = 2L * 1024 * 1024;
    private const long MaximumDeformationWork = 32L * 1024 * 1024;

    /// <summary>Compares two static hierarchies retaining original indices and the same prepared geometry and skin objects.</summary>
    /// <param name="before">The prepared graph before static affine factoring and coordinate-parent conversion.</param>
    /// <param name="after">The same graph with original node indices retained and optional appended transform helpers.</param>
    /// <param name="outputFactor">Positive unit and requested output scaling applied exactly once to measured distances.</param>
    /// <param name="token">Cancels graph traversal and bounded vertex, morph, and influence work.</param>
    /// <returns>The maximum static Euclidean position error in output arithmetic units.</returns>
    /// <exception cref="ArgumentNullException">An input document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The output factor is not positive and finite.</exception>
    /// <exception cref="InvalidDataException">Correspondence, affine values, arithmetic, or bounded work requirements fail.</exception>
    /// <exception cref="NotSupportedException">
    ///     A drawn primitive retains unsupported absolute morphs or nonprepared skin
    ///     semantics.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested; no partial measurement is returned.</exception>
    internal static double Measure(ModelDocument before, ModelDocument after, double outputFactor,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (!double.IsFinite(outputFactor) || outputFactor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(outputFactor));
        }

        token.ThrowIfCancellationRequested();
        if (before.Nodes.Count > after.Nodes.Count || before.Meshes.Count != after.Meshes.Count ||
            before.Skins.Count != after.Skins.Count || before.Scenes.Count != after.Scenes.Count)
        {
            throw new InvalidDataException("Affine measurement requires retained source indices and resource domains.");
        }

        var original = Worlds(before, token);
        var factored = Worlds(after, token);
        var maximum = 0d;
        long vertices = 0, work = 0;
        for (var nodeIndex = 0; nodeIndex < before.Nodes.Count; nodeIndex++)
        {
            token.ThrowIfCancellationRequested();
            var node = before.Nodes[nodeIndex];
            var actual = after.Nodes[nodeIndex];
            work = checked(work + (node.MorphWeights?.Count ?? 0));
            if (work > MaximumDeformationWork)
            {
                throw new InvalidDataException("Affine measurement exceeds its deformation work budget.");
            }

            if (node.MeshIndex != actual.MeshIndex || node.SkinIndex != actual.SkinIndex ||
                !EqualWeights(node.MorphWeights, actual.MorphWeights, token) ||
                original.Reachable[nodeIndex] != factored.Reachable[nodeIndex])
            {
                throw new InvalidDataException(
                    "Affine measurement requires unchanged instance bindings, weights, and visibility.");
            }

            maximum = Math.Max(maximum, Error(Transform((0, 0, 0), original.Values, nodeIndex),
                Transform((0, 0, 0), factored.Values, nodeIndex), outputFactor));
            if (!original.Reachable[nodeIndex] || node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            CheckIndex(meshIndex, before.Meshes.Count);
            var mesh = before.Meshes[meshIndex];
            if (!ReferenceEquals(mesh, after.Meshes[meshIndex]))
            {
                throw new InvalidDataException("Affine measurement requires the same immutable prepared mesh objects.");
            }

            var weights = node.MorphWeights ?? mesh.MorphWeights;
            SceneSkin? skin = null;
            if (node.SkinIndex is { } skinIndex)
            {
                CheckIndex(skinIndex, before.Skins.Count);
                skin = before.Skins[skinIndex];
                if (!ReferenceEquals(skin, after.Skins[skinIndex]))
                {
                    throw new InvalidDataException(
                        "Affine measurement requires unchanged immutable skin palettes and inverse binds.");
                }

                if (skin.BindMode != SceneSkinBindMode.InverseBind)
                {
                    throw new NotSupportedException(
                        "Affine measurement requires prepared inverse-bind skin semantics.");
                }

                if (skin.JointNodeIndices.Count == 0 || skin.JointNodeIndices.Count > MaximumNodes ||
                    skin.InverseBindMatrices.Count != skin.JointNodeIndices.Count)
                {
                    throw new InvalidDataException(
                        "Affine measurement requires a bounded complete inverse-bind palette.");
                }
            }

            foreach (var primitive in mesh.Primitives)
            {
                token.ThrowIfCancellationRequested();
                if (++work > MaximumDeformationWork)
                {
                    throw new InvalidDataException("Affine measurement exceeds its primitive traversal budget.");
                }

                if (primitive.Indices.Count == 0)
                {
                    continue;
                }

                ValidatePrimitive(primitive, weights, skin, ref vertices, ref work, token);
                for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
                {
                    if ((vertex & 1023) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    var position = MorphPosition(primitive, weights, vertex, token);
                    var pair = skin is null
                        ? (Transform(position, original.Values, nodeIndex),
                            Transform(position, factored.Values, nodeIndex))
                        : SkinPositions(position, primitive.SkinInfluences!, skin, vertex, original.Values,
                            factored.Values, token);
                    maximum = Math.Max(maximum, Error(pair.Item1, pair.Item2, outputFactor));
                }
            }
        }

        for (var index = before.Nodes.Count; index < after.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (after.Nodes[index].MeshIndex is not null || after.Nodes[index].SkinIndex is not null)
            {
                throw new InvalidDataException(
                    "Affine helpers cannot introduce additional drawn geometry or skin bindings.");
            }
        }

        token.ThrowIfCancellationRequested();
        return maximum;
    }

    /// <summary>Composes bounded parent-first affine worlds and scene reachability without recursive traversal.</summary>
    /// <param name="document">The static graph, including disconnected nodes whose origins must remain comparable.</param>
    /// <param name="token">Cancels node, edge, and scene-root traversal.</param>
    /// <returns>One twelve-double affine table and one reachability bit per node.</returns>
    private static (double[] Values, bool[] Reachable) Worlds(ModelDocument document, CancellationToken token)
    {
        var count = document.Nodes.Count;
        if (count > MaximumNodes)
        {
            throw new InvalidDataException("Affine measurement exceeds 65,536 nodes.");
        }

        var parents = new int[count];
        Array.Fill(parents, -1);
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            ValidateAffine(document.Nodes[index].LocalTransform);
            foreach (var child in document.Nodes[index].Children)
            {
                token.ThrowIfCancellationRequested();
                CheckIndex(child, count);
                if (parents[child] >= 0)
                {
                    throw new InvalidDataException("Affine measurement requires a single-parent hierarchy.");
                }

                parents[child] = index;
            }
        }

        var reachable = new bool[count];
        foreach (var scene in document.Scenes)
        foreach (var root in scene.RootNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            CheckIndex(root, count);
            if (parents[root] >= 0)
            {
                throw new InvalidDataException("Affine measurement requires topological scene roots.");
            }

            reachable[root] = true;
        }

        var queue = new int[count];
        var tail = 0;
        for (var index = 0; index < count; index++)
        {
            if (parents[index] < 0)
            {
                queue[tail++] = index;
            }
        }

        var values = new double[checked(count * 12)];
        var head = 0;
        while (head < tail)
        {
            token.ThrowIfCancellationRequested();
            var index = queue[head++];
            var node = document.Nodes[index];
            var parent = parents[index];
            for (var row = 0; row < 4; row++)
            {
                var local = Row(node.LocalTransform, row);
                for (var column = 0; column < 3; column++)
                {
                    var value = parent < 0
                        ? Component(local, column)
                        : local.X * values[parent * 12 + column] + local.Y * values[parent * 12 + 3 + column] +
                          local.Z * values[parent * 12 + 6 + column] +
                          (row == 3 ? values[parent * 12 + 9 + column] : 0);
                    if (!double.IsFinite(value))
                    {
                        throw new InvalidDataException("Affine world composition overflowed.");
                    }

                    values[index * 12 + row * 3 + column] = value;
                }
            }

            foreach (var child in node.Children)
            {
                reachable[child] |= reachable[index];
                queue[tail++] = child;
            }
        }

        if (head != count)
        {
            throw new InvalidDataException("Affine measurement cannot traverse cyclic transforms.");
        }

        return (values, reachable);
    }

    /// <summary>Admits a complete relative-morph primitive and bounds work before its vertex expansion.</summary>
    /// <param name="primitive">The already prepared immutable primitive.</param>
    /// <param name="weights">The selected instance or mesh rest weights; null supplies zero weights.</param>
    /// <param name="skin">The bound palette, or null for rigid positions.</param>
    /// <param name="vertices">Accumulated rendered instance vertices.</param>
    /// <param name="work">Accumulated morph and paired skin-influence evaluations.</param>
    /// <param name="token">Cancels target and weight admission.</param>
    private static void ValidatePrimitive(ScenePrimitive primitive, IReadOnlyList<float>? weights, SceneSkin? skin,
        ref long vertices, ref long work, CancellationToken token)
    {
        var count = primitive.Vertices.Count;
        var targets = primitive.MorphTargets.Count;
        var influences = primitive.SkinInfluences;
        if (weights is not null && weights.Count != targets)
        {
            throw new InvalidDataException("Affine measurement requires complete default morph weights.");
        }

        if (skin is not null && influences is null)
        {
            throw new InvalidDataException("Affine measurement requires influences for a bound skin instance.");
        }

        var stride = skin is null ? 0 : influences!.InfluencesPerVertex;
        if (skin is not null)
        {
            var lanes = influences!;
            if (stride <= 0 || (long)count * stride != lanes.Weights.Count ||
                lanes.JointIndices.Count != lanes.Weights.Count)
            {
                throw new InvalidDataException("Affine measurement requires complete influence buffers.");
            }
        }

        vertices = checked(vertices + count);
        if (vertices > MaximumVertices)
        {
            throw new InvalidDataException("Affine measurement exceeds its rendered vertex budget.");
        }

        work = checked(work + targets + (long)count * targets + 2L * count * stride);
        if (work > MaximumDeformationWork)
        {
            throw new InvalidDataException(
                "Affine measurement exceeds its rendered vertex or deformation work budget.");
        }

        for (var index = 0; index < targets; index++)
        {
            token.ThrowIfCancellationRequested();
            var target = primitive.MorphTargets[index];
            if (target.AbsolutePositions is not null)
            {
                throw new NotSupportedException(
                    "Affine measurement requires previously lowered relative morph positions.");
            }

            if (target.PositionDeltas.Count != count || (weights is not null && !float.IsFinite(weights[index])))
            {
                throw new InvalidDataException(
                    "Affine measurement requires finite weights and vertex-parallel morph deltas.");
            }
        }
    }

    /// <summary>Evaluates one default position in double precision while keeping the owned source buffers unchanged.</summary>
    /// <param name="primitive">The primitive with admitted relative targets.</param>
    /// <param name="weights">The chosen rest weights, or implicit zero weights.</param>
    /// <param name="vertex">The exact source vertex index.</param>
    /// <param name="token">Cancels large target lists.</param>
    /// <returns>One morphed source position without a duplicate posed vertex array.</returns>
    private static (double X, double Y, double Z) MorphPosition(ScenePrimitive primitive,
        IReadOnlyList<float>? weights, int vertex, CancellationToken token)
    {
        var value = primitive.Vertices[vertex].Position;
        (double X, double Y, double Z) result = (value.X, value.Y, value.Z);
        if (weights is null)
        {
            return result;
        }

        for (var index = 0; index < weights.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var delta = primitive.MorphTargets[index].PositionDeltas[vertex];
            var weight = (double)weights[index];
            result.X += delta.X * weight;
            result.Y += delta.Y * weight;
            result.Z += delta.Z * weight;
        }

        return result;
    }

    /// <summary>Evaluates every original influence as inverse bind followed by joint world, without mesh-world multiplication.</summary>
    /// <param name="position">The prepared default-morphed position.</param>
    /// <param name="influences">The full original vertex-major influence lanes.</param>
    /// <param name="skin">The unchanged palette and inverse binds.</param>
    /// <param name="vertex">The exact source vertex.</param>
    /// <param name="before">The original double affine worlds.</param>
    /// <param name="after">The helper-factored double affine worlds.</param>
    /// <param name="token">Cancels bounded influence traversal.</param>
    /// <returns>Original and factored weighted static positions, without normalization or lane pruning.</returns>
    private static ((double X, double Y, double Z), (double X, double Y, double Z)) SkinPositions(
        (double X, double Y, double Z) position, SceneSkinInfluences influences, SceneSkin skin, int vertex,
        double[] before, double[] after, CancellationToken token)
    {
        (double X, double Y, double Z) first = (0, 0, 0), second = (0, 0, 0);
        for (var lane = 0; lane < influences.InfluencesPerVertex; lane++)
        {
            if ((lane & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var offset = checked(vertex * influences.InfluencesPerVertex + lane);
            var paletteIndex = influences.JointIndices[offset];
            CheckIndex(paletteIndex, skin.JointNodeIndices.Count);
            var joint = skin.JointNodeIndices[paletteIndex];
            CheckIndex(joint, before.Length / 12);
            var weight = (double)influences.Weights[offset];
            if (!double.IsFinite(weight) || weight < 0)
            {
                throw new InvalidDataException("Affine measurement requires finite nonnegative prepared skin weights.");
            }

            var matrix = skin.InverseBindMatrices[paletteIndex];
            ValidateAffine(matrix);
            var bound = (position.X * matrix.M11 + position.Y * matrix.M21 + position.Z * matrix.M31 + matrix.M41,
                position.X * matrix.M12 + position.Y * matrix.M22 + position.Z * matrix.M32 + matrix.M42,
                position.X * matrix.M13 + position.Y * matrix.M23 + position.Z * matrix.M33 + matrix.M43);
            var a = Transform(bound, before, joint);
            var b = Transform(bound, after, joint);
            first.X += a.X * weight;
            first.Y += a.Y * weight;
            first.Z += a.Z * weight;
            second.X += b.X * weight;
            second.Y += b.Y * weight;
            second.Z += b.Z * weight;
        }

        return (first, second);
    }

    /// <summary>Transforms one double position through the exact composed affine world.</summary>
    /// <param name="point">The source point or inverse-bound joint point.</param>
    /// <param name="worlds">The twelve-double node-major world table.</param>
    /// <param name="node">The exact original node index.</param>
    /// <returns>The transformed double position.</returns>
    private static (double X, double Y, double Z) Transform((double X, double Y, double Z) point, double[] worlds,
        int node)
    {
        var offset = node * 12;
        return (
            point.X * worlds[offset] + point.Y * worlds[offset + 3] + point.Z * worlds[offset + 6] + worlds[offset + 9],
            point.X * worlds[offset + 1] + point.Y * worlds[offset + 4] + point.Z * worlds[offset + 7] +
            worlds[offset + 10],
            point.X * worlds[offset + 2] + point.Y * worlds[offset + 5] + point.Z * worlds[offset + 8] +
            worlds[offset + 11]);
    }

    /// <summary>Returns scaled Euclidean error, rejecting nonfinite samples and arithmetic instead of reporting false zero.</summary>
    /// <param name="before">The original static position.</param>
    /// <param name="after">The factored static position.</param>
    /// <param name="factor">The positive output-unit scaling.</param>
    /// <returns>The finite static position distance.</returns>
    private static double Error((double X, double Y, double Z) before, (double X, double Y, double Z) after,
        double factor)
    {
        var x = (after.X - before.X) * factor;
        var y = (after.Y - before.Y) * factor;
        var z = (after.Z - before.Z) * factor;
        var magnitude = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        if (magnitude == 0)
        {
            return 0;
        }

        x /= magnitude;
        y /= magnitude;
        z /= magnitude;
        var distance = magnitude * Math.Sqrt(x * x + y * y + z * z);
        if (!double.IsFinite(distance))
        {
            throw new InvalidDataException(
                "Affine static position measurement overflowed or encountered nonfinite values.");
        }

        return distance;
    }

    /// <summary>
    ///     Compares retained optional node weights without allocating a second pose or treating absence as authored
    ///     zeros.
    /// </summary>
    /// <param name="before">The original node's override.</param>
    /// <param name="after">The corresponding output node's override.</param>
    /// <param name="token">Cancels weight traversal.</param>
    /// <returns>Whether both declarations match exactly.</returns>
    private static bool EqualWeights(IReadOnlyList<float>? before, IReadOnlyList<float>? after, CancellationToken token)
    {
        if (before is null || after is null)
        {
            return before is null && after is null;
        }

        if (before.Count != after.Count)
        {
            return false;
        }

        for (var index = 0; index < before.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (before[index] != after[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks the original Float32 affine coefficients without decomposition or normalization.</summary>
    /// <param name="matrix">The local or inverse-bind matrix being consumed.</param>
    private static void ValidateAffine(Matrix4x4 matrix)
    {
        if (matrix.M14 != 0 || matrix.M24 != 0 || matrix.M34 != 0 || matrix.M44 != 1)
        {
            throw new InvalidDataException("Affine measurement requires exact affine matrix rows.");
        }

        for (var row = 0; row < 4; row++)
        {
            var value = Row(matrix, row);
            if (!double.IsFinite(value.X) || !double.IsFinite(value.Y) || !double.IsFinite(value.Z))
            {
                throw new InvalidDataException("Affine measurement requires finite matrix coefficients.");
            }
        }
    }

    /// <summary>Reads one row's three affine coefficients as doubles without copying a complete local matrix array.</summary>
    /// <param name="matrix">The exact Float32 local or inverse-bind matrix.</param>
    /// <param name="row">An admitted row index from zero through three.</param>
    /// <returns>The unchanged coefficients promoted to double precision.</returns>
    private static (double X, double Y, double Z) Row(Matrix4x4 matrix, int row)
    {
        return row switch
        {
            0 => (matrix.M11, matrix.M12, matrix.M13),
            1 => (matrix.M21, matrix.M22, matrix.M23),
            2 => (matrix.M31, matrix.M32, matrix.M33),
            _ => (matrix.M41, matrix.M42, matrix.M43)
        };
    }

    /// <summary>Reads an admitted affine column from a three-component row.</summary>
    /// <param name="row">The current promoted coefficient row.</param>
    /// <param name="column">The column index from zero through two.</param>
    /// <returns>The requested double coefficient.</returns>
    private static double Component((double X, double Y, double Z) row, int column)
    {
        return column switch
        {
            0 => row.X,
            1 => row.Y,
            _ => row.Z
        };
    }

    /// <summary>Rejects an index outside its retained node, resource, or joint-palette domain.</summary>
    /// <param name="index">The source-supplied index.</param>
    /// <param name="count">The exact domain size.</param>
    private static void CheckIndex(int index, int count)
    {
        if ((uint)index >= (uint)count)
        {
            throw new InvalidDataException("Affine measurement encountered an out-of-domain index.");
        }
    }
}
