// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Compares exact rest positions with the positions a writer produces when written locals replace some nodes'
///     exact locals; no posed geometry buffer is allocated.
/// </summary>
/// <remarks>
///     Worlds compose the actual Float32 local coefficients in binary64 for row vectors, W[n] = L[n] * W[parent]. The
///     comparison covers every scene-reachable node origin and every scene-reachable mesh instance at its default morph
///     weights: rigid positions p * W[node], inverse-bind skins sum(w * (p * IB[j] * W[joint])) and joint-local identity
///     skins sum(w * (p * W[joint])), with weights as stored. Sources whose rest arithmetic is not this standard
///     composition, and work beyond the precedent bounds of ModelGltfAffineMeasurement, return a limitation instead of
///     a partial number.
/// </remarks>
internal static class SceneLinearRestPositions
{
    /// <summary>The largest node count measured.</summary>
    internal const int MaximumNodes = 65_536;

    /// <summary>The largest number of measured mesh-instance vertices.</summary>
    internal const long MaximumVertices = 2L * 1024 * 1024;

    /// <summary>The largest deformation work: one plus the morph targets and influences of every measured vertex.</summary>
    internal const long MaximumDeformationWork = 32L * 1024 * 1024;

    /// <summary>The limitation for documents beyond the node, vertex or work bound.</summary>
    internal const string BoundsLimitation =
        "Linear-rest positions exceed the 65,536-node, 2,097,152-vertex or 33,554,432-work measurement bound.";

    /// <summary>The limitation for a reachable Granny 2 frame, whose world arithmetic is native.</summary>
    internal const string Granny2Limitation = "Linear-rest positions are not measured for Granny 2 frames.";

    /// <summary>The limitation for a reachable rigid palette binding, whose world comes from a skin palette.</summary>
    internal const string RigidLimitation = "Linear-rest positions are not measured for rigid palette bindings.";

    /// <summary>The limitation for reachable native world-composition arithmetic.</summary>
    internal const string CompositionLimitation =
        "Linear-rest positions are not measured for non-standard world composition.";

    /// <summary>The limitation for a reachable mesh whose morph targets store absolute positions.</summary>
    internal const string AbsoluteMorphLimitation =
        "Linear-rest positions are not measured for absolute morph targets.";

    /// <summary>The limitation for rest arithmetic that leaves binary64, so no finite displacement exists.</summary>
    internal const string NonFiniteLimitation =
        "Linear-rest positions are not measured because rest world arithmetic is not finite.";

    /// <summary>The refusal for an invalid hierarchy.</summary>
    private const string ForestMessage = "Linear-rest measurement requires a validated single-parent forest.";

    /// <summary>The refusal for an invalid mesh, skin, influence or morph domain.</summary>
    private const string DomainMessage = "Linear-rest measurement requires validated mesh, skin and morph domains.";

    /// <summary>Measures the largest rest displacement, its owner and the exact rest extent.</summary>
    /// <param name="document">The validated document.</param>
    /// <param name="writtenLocals">The written local matrix of each replaced node; other nodes keep LocalTransform.</param>
    /// <param name="cancellationToken">Cancels per node, primitive and vertex block.</param>
    /// <returns>
    ///     The largest Euclidean displacement in source units, the node owning its first occurrence (ascending nodes, the
    ///     origin before that node's mesh positions), the diagonal of the exact positions' axis-aligned box, and no
    ///     limitation; or zero, null, zero and the first limitation that applies.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     A child or scene root lies outside the document, a node has two parents or repeats a child, the hierarchy has a
    ///     cycle, or a measured mesh, skin, influence or morph domain is invalid.
    /// </exception>
    /// <exception cref="OperationCanceledException">Measurement was canceled.</exception>
    /// <remarks>
    ///     Limitations, in order: the node, vertex or work bound; a reachable Granny 2 frame; a reachable rigid palette
    ///     binding; reachable non-standard world composition; a reachable mesh with absolute morph positions; and rest
    ///     arithmetic that is not finite. Primitives without triangle indices draw nothing and are not measured.
    /// </remarks>
    internal static (double MaximumDisplacement, int? WorstNode, double RestExtent, string? Limitation) Measure(
        ModelDocument document, IReadOnlyDictionary<int, Matrix4x4> writtenLocals, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(writtenLocals);
        cancellationToken.ThrowIfCancellationRequested();
        if (document.Nodes.Count > MaximumNodes)
        {
            return (0, null, 0, BoundsLimitation);
        }

        var parents = Parents(document, cancellationToken);
        var order = Order(document, parents, cancellationToken);
        var reachable = Reachable(document, order, cancellationToken);
        if (Limitation(document, reachable, cancellationToken) is { } limitation)
        {
            return (0, null, 0, limitation);
        }

        var exact = Worlds(document, order, parents, null, cancellationToken);
        var written = Worlds(document, order, parents, writtenLocals, cancellationToken);
        return Compare(document, reachable, exact, written, cancellationToken);
    }

    /// <summary>Records each node's unique parent, rejecting out-of-range and repeated children.</summary>
    /// <param name="document">The document whose child lists are read.</param>
    /// <param name="cancellationToken">Cancels per node.</param>
    /// <returns>The parent of each node, or -1 for a root.</returns>
    private static int[] Parents(ModelDocument document, CancellationToken cancellationToken)
    {
        var count = document.Nodes.Count;
        var parents = new int[count];
        Array.Fill(parents, -1);
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[index].Children)
            {
                if ((uint)child >= (uint)count || parents[child] >= 0)
                {
                    throw new InvalidDataException(ForestMessage);
                }

                parents[child] = index;
            }
        }

        return parents;
    }

    /// <summary>Orders nodes parents-first from every root, rejecting a cycle.</summary>
    /// <param name="document">The document whose child lists are read.</param>
    /// <param name="parents">The validated unique parents.</param>
    /// <param name="cancellationToken">Cancels per node.</param>
    /// <returns>Every node index, each after its parent.</returns>
    private static int[] Order(ModelDocument document, int[] parents, CancellationToken cancellationToken)
    {
        var order = new int[parents.Length];
        var tail = 0;
        for (var index = 0; index < parents.Length; index++)
        {
            if (parents[index] < 0)
            {
                order[tail++] = index;
            }
        }

        for (var head = 0; head < tail; head++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[order[head]].Children)
            {
                order[tail++] = child;
            }
        }

        if (tail != parents.Length)
        {
            throw new InvalidDataException(ForestMessage);
        }

        return order;
    }

    /// <summary>Marks every node reachable from any scene root.</summary>
    /// <param name="document">The document whose scenes are read.</param>
    /// <param name="order">The parents-first node order.</param>
    /// <param name="cancellationToken">Cancels per scene root and node.</param>
    /// <returns>One reachability flag per node.</returns>
    private static bool[] Reachable(ModelDocument document, int[] order, CancellationToken cancellationToken)
    {
        var reachable = new bool[order.Length];
        foreach (var scene in document.Scenes)
        {
            foreach (var root in scene.RootNodeIndices)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)root >= (uint)reachable.Length)
                {
                    throw new InvalidDataException(ForestMessage);
                }

                reachable[root] = true;
            }
        }

        foreach (var index in order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reachable[index])
            {
                continue;
            }

            foreach (var child in document.Nodes[index].Children)
            {
                reachable[child] = true;
            }
        }

        return reachable;
    }

    /// <summary>Finds the first limitation that applies to the reachable nodes, counting work without vertex math.</summary>
    /// <param name="document">The document.</param>
    /// <param name="reachable">The scene reachability flags.</param>
    /// <param name="cancellationToken">Cancels per node and primitive.</param>
    /// <returns>The first applicable limitation, or null.</returns>
    private static string? Limitation(ModelDocument document, bool[] reachable, CancellationToken cancellationToken)
    {
        long vertices = 0;
        long work = 0;
        var granny2 = false;
        var rigid = false;
        var composition = false;
        var absolute = false;
        for (var index = 0; index < reachable.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reachable[index])
            {
                continue;
            }

            var node = document.Nodes[index];
            granny2 |= node.Granny2Transform is not null;
            rigid |= node.RigidSkinBinding is not null;
            composition |= node.WorldComposition != SceneWorldComposition.Standard;
            if (node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var mesh = Mesh(document, meshIndex);
            foreach (var primitive in mesh.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var target in primitive.MorphTargets)
                {
                    absolute |= target.AbsolutePositions is not null;
                }

                if (primitive.Indices.Count == 0)
                {
                    continue;
                }

                var influences = node.SkinIndex is null ? 0 : primitive.SkinInfluences?.InfluencesPerVertex ?? 0;
                if (!Count(ref vertices, ref work, primitive.Vertices.Count, primitive.MorphTargets.Count, influences))
                {
                    return BoundsLimitation;
                }
            }
        }

        if (granny2)
        {
            return Granny2Limitation;
        }

        if (rigid)
        {
            return RigidLimitation;
        }

        if (composition)
        {
            return CompositionLimitation;
        }

        return absolute ? AbsoluteMorphLimitation : null;
    }

    /// <summary>Adds one primitive instance to the vertex and work counts without overflowing either bound.</summary>
    /// <param name="vertices">The measured vertex count so far.</param>
    /// <param name="work">The deformation work so far.</param>
    /// <param name="count">The primitive's vertex count.</param>
    /// <param name="targets">The primitive's morph target count.</param>
    /// <param name="influences">The influences per vertex of a skinned instance, else zero.</param>
    /// <returns>False when a bound is exceeded.</returns>
    private static bool Count(ref long vertices, ref long work, int count, int targets, int influences)
    {
        if (count > MaximumVertices - vertices)
        {
            return false;
        }

        vertices += count;
        if (count == 0)
        {
            return true;
        }

        var perVertex = 1L + targets + Math.Max(influences, 0);
        if (perVertex > (MaximumDeformationWork - work) / count)
        {
            return false;
        }

        work += count * perVertex;
        return true;
    }

    /// <summary>Composes binary64 affine worlds parents-first from Float32 locals.</summary>
    /// <param name="document">The document whose locals are read.</param>
    /// <param name="order">The parents-first node order.</param>
    /// <param name="parents">The unique parents.</param>
    /// <param name="writtenLocals">Replacement locals, or null for the exact rest.</param>
    /// <param name="cancellationToken">Cancels per node.</param>
    /// <returns>Twelve doubles per node: the 3x3 linear rows, then the translation row.</returns>
    private static double[] Worlds(ModelDocument document, int[] order, int[] parents,
        IReadOnlyDictionary<int, Matrix4x4>? writtenLocals, CancellationToken cancellationToken)
    {
        var values = new double[checked(parents.Length * 12)];
        foreach (var index in order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var local = writtenLocals is not null && writtenLocals.TryGetValue(index, out var replacement)
                ? replacement
                : document.Nodes[index].LocalTransform;
            var parent = parents[index];
            for (var row = 0; row < 4; row++)
            {
                var (x, y, z) = Row(local, row);
                for (var column = 0; column < 3; column++)
                {
                    double value;
                    if (parent < 0)
                    {
                        value = Component(x, y, z, column);
                    }
                    else
                    {
                        var translation = row == 3 ? values[parent * 12 + 9 + column] : 0;
                        value = x * values[parent * 12 + column] + y * values[parent * 12 + 3 + column] +
                                z * values[parent * 12 + 6 + column] + translation;
                    }

                    values[index * 12 + row * 3 + column] = value;
                }
            }
        }

        return values;
    }

    /// <summary>Compares every reachable origin and mesh-instance position, exact against written.</summary>
    /// <param name="document">The document.</param>
    /// <param name="reachable">The scene reachability flags.</param>
    /// <param name="exact">The exact rest worlds.</param>
    /// <param name="written">The worlds with written locals.</param>
    /// <param name="cancellationToken">Cancels per node, primitive and vertex block.</param>
    /// <returns>The measurement, or the nonfinite limitation.</returns>
    private static (double MaximumDisplacement, int? WorstNode, double RestExtent, string? Limitation) Compare(
        ModelDocument document, bool[] reachable, double[] exact, double[] written,
        CancellationToken cancellationToken)
    {
        var maximum = 0d;
        int? worst = null;
        Span<double> box = stackalloc double[6];
        box[..3].Fill(double.PositiveInfinity);
        box[3..].Fill(double.NegativeInfinity);
        for (var index = 0; index < reachable.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!reachable[index])
            {
                continue;
            }

            if (!Accumulate(Transform((0, 0, 0), exact, index), Transform((0, 0, 0), written, index), index,
                    ref maximum, ref worst, box))
            {
                return (0, null, 0, NonFiniteLimitation);
            }

            var node = document.Nodes[index];
            if (node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var mesh = Mesh(document, meshIndex);
            var weights = SceneMorphDefaults.Get(document, index);
            var skin = node.SkinIndex is { } skinIndex ? Skin(document, skinIndex) : null;
            foreach (var primitive in mesh.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (primitive.Indices.Count == 0)
                {
                    continue;
                }

                RequireDomains(primitive, weights, skin, reachable.Length);
                for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
                {
                    if ((vertex & 1023) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    var position = Morphed(primitive, weights, vertex);
                    var pair = skin is null
                        ? (Transform(position, exact, index), Transform(position, written, index))
                        : Skinned(position, primitive.SkinInfluences!, skin, vertex, exact, written);
                    if (!Accumulate(pair.Item1, pair.Item2, index, ref maximum, ref worst, box))
                    {
                        return (0, null, 0, NonFiniteLimitation);
                    }
                }
            }
        }

        if (worst is null)
        {
            return (0, null, 0, null);
        }

        var extent = Length(box[3] - box[0], box[4] - box[1], box[5] - box[2]);
        if (!double.IsFinite(extent))
        {
            return (0, null, 0, NonFiniteLimitation);
        }

        return (maximum, worst, extent, null);
    }

    /// <summary>Adds one exact and written position pair to the running maximum and the exact bounding box.</summary>
    /// <param name="exact">The exact rest position.</param>
    /// <param name="written">The written rest position.</param>
    /// <param name="owner">The node owning the position.</param>
    /// <param name="maximum">The running largest displacement.</param>
    /// <param name="worst">The owner of the first largest displacement, or null before the first position.</param>
    /// <param name="box">The running minimum (0..2) and maximum (3..5) of exact positions.</param>
    /// <returns>False when a position or the displacement is not finite.</returns>
    private static bool Accumulate((double X, double Y, double Z) exact, (double X, double Y, double Z) written,
        int owner, ref double maximum, ref int? worst, Span<double> box)
    {
        if (!double.IsFinite(exact.X) || !double.IsFinite(exact.Y) || !double.IsFinite(exact.Z) ||
            !double.IsFinite(written.X) || !double.IsFinite(written.Y) || !double.IsFinite(written.Z))
        {
            return false;
        }

        var distance = Length(written.X - exact.X, written.Y - exact.Y, written.Z - exact.Z);
        if (!double.IsFinite(distance))
        {
            return false;
        }

        if (worst is null || distance > maximum)
        {
            maximum = distance;
            worst = owner;
        }

        box[0] = Math.Min(box[0], exact.X);
        box[1] = Math.Min(box[1], exact.Y);
        box[2] = Math.Min(box[2], exact.Z);
        box[3] = Math.Max(box[3], exact.X);
        box[4] = Math.Max(box[4], exact.Y);
        box[5] = Math.Max(box[5], exact.Z);
        return true;
    }

    /// <summary>Evaluates a weighted skin position through exact and written joint worlds.</summary>
    /// <param name="position">The default-morphed source position.</param>
    /// <param name="influences">The primitive's vertex-major influences.</param>
    /// <param name="skin">The instance's skin palette.</param>
    /// <param name="vertex">The source vertex.</param>
    /// <param name="exact">The exact rest worlds.</param>
    /// <param name="written">The worlds with written locals.</param>
    /// <returns>The exact and written weighted positions, with weights as stored.</returns>
    private static ((double X, double Y, double Z), (double X, double Y, double Z)) Skinned(
        (double X, double Y, double Z) position, SceneSkinInfluences influences, SceneSkin skin, int vertex,
        double[] exact, double[] written)
    {
        (double X, double Y, double Z) first = (0, 0, 0);
        (double X, double Y, double Z) second = (0, 0, 0);
        var inverseBind = skin.BindMode == SceneSkinBindMode.InverseBind;
        for (var lane = 0; lane < influences.InfluencesPerVertex; lane++)
        {
            var offset = vertex * influences.InfluencesPerVertex + lane;
            var palette = influences.JointIndices[offset];
            var joint = skin.JointNodeIndices[palette];
            var weight = (double)influences.Weights[offset];
            var bound = position;
            if (inverseBind)
            {
                var matrix = skin.InverseBindMatrices[palette];
                bound = (position.X * matrix.M11 + position.Y * matrix.M21 + position.Z * matrix.M31 + matrix.M41,
                    position.X * matrix.M12 + position.Y * matrix.M22 + position.Z * matrix.M32 + matrix.M42,
                    position.X * matrix.M13 + position.Y * matrix.M23 + position.Z * matrix.M33 + matrix.M43);
            }

            var a = Transform(bound, exact, joint);
            var b = Transform(bound, written, joint);
            first.X += a.X * weight;
            first.Y += a.Y * weight;
            first.Z += a.Z * weight;
            second.X += b.X * weight;
            second.Y += b.Y * weight;
            second.Z += b.Z * weight;
        }

        return (first, second);
    }

    /// <summary>Evaluates one source position at the instance's default relative morph weights in binary64.</summary>
    /// <param name="primitive">The primitive, whose targets are relative.</param>
    /// <param name="weights">The default weights, or null for implicit zero weights.</param>
    /// <param name="vertex">The source vertex.</param>
    /// <returns>The base position plus each weighted delta.</returns>
    private static (double X, double Y, double Z) Morphed(ScenePrimitive primitive, IReadOnlyList<float>? weights,
        int vertex)
    {
        var value = primitive.Vertices[vertex].Position;
        (double X, double Y, double Z) result = (value.X, value.Y, value.Z);
        if (weights is null)
        {
            return result;
        }

        for (var index = 0; index < weights.Count; index++)
        {
            var delta = primitive.MorphTargets[index].PositionDeltas[vertex];
            var weight = (double)weights[index];
            result.X += delta.X * weight;
            result.Y += delta.Y * weight;
            result.Z += delta.Z * weight;
        }

        return result;
    }

    /// <summary>Checks one measured primitive's morph, influence and palette domains before vertex work.</summary>
    /// <param name="primitive">The measured primitive.</param>
    /// <param name="weights">The instance's default weights, or null.</param>
    /// <param name="skin">The instance's skin, or null for rigid geometry.</param>
    /// <param name="nodeCount">The document's node count.</param>
    /// <exception cref="InvalidDataException">A domain is invalid.</exception>
    private static void RequireDomains(ScenePrimitive primitive, IReadOnlyList<float>? weights, SceneSkin? skin,
        int nodeCount)
    {
        var count = primitive.Vertices.Count;
        if (weights is not null && weights.Count != primitive.MorphTargets.Count)
        {
            throw new InvalidDataException(DomainMessage);
        }

        foreach (var target in primitive.MorphTargets)
        {
            if (target.PositionDeltas.Count != count)
            {
                throw new InvalidDataException(DomainMessage);
            }
        }

        if (skin is null)
        {
            return;
        }

        if (primitive.SkinInfluences is not { } influences || influences.InfluencesPerVertex <= 0 ||
            (long)influences.InfluencesPerVertex * count != influences.JointIndices.Count ||
            influences.Weights.Count != influences.JointIndices.Count ||
            (skin.BindMode == SceneSkinBindMode.InverseBind &&
             skin.InverseBindMatrices.Count != skin.JointNodeIndices.Count))
        {
            throw new InvalidDataException(DomainMessage);
        }

        foreach (var palette in influences.JointIndices)
        {
            if ((uint)palette >= (uint)skin.JointNodeIndices.Count)
            {
                throw new InvalidDataException(DomainMessage);
            }
        }

        foreach (var joint in skin.JointNodeIndices)
        {
            if ((uint)joint >= (uint)nodeCount)
            {
                throw new InvalidDataException(DomainMessage);
            }
        }
    }

    /// <summary>Returns a node's mesh after checking its index.</summary>
    /// <param name="document">The document.</param>
    /// <param name="index">The mesh index.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="InvalidDataException">The index lies outside the document.</exception>
    private static SceneMesh Mesh(ModelDocument document, int index)
    {
        if ((uint)index >= (uint)document.Meshes.Count)
        {
            throw new InvalidDataException(DomainMessage);
        }

        return document.Meshes[index];
    }

    /// <summary>Returns a node's skin after checking its index.</summary>
    /// <param name="document">The document.</param>
    /// <param name="index">The skin index.</param>
    /// <returns>The skin.</returns>
    /// <exception cref="InvalidDataException">The index lies outside the document.</exception>
    private static SceneSkin Skin(ModelDocument document, int index)
    {
        if ((uint)index >= (uint)document.Skins.Count)
        {
            throw new InvalidDataException(DomainMessage);
        }

        return document.Skins[index];
    }

    /// <summary>Transforms one binary64 position by a node's affine world.</summary>
    /// <param name="point">The position.</param>
    /// <param name="worlds">The twelve-double world table.</param>
    /// <param name="node">The node.</param>
    /// <returns>point * W[node].</returns>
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

    /// <summary>Returns a Euclidean length without overflowing or flushing small components through squaring.</summary>
    /// <param name="x">The first component.</param>
    /// <param name="y">The second component.</param>
    /// <param name="z">The third component.</param>
    /// <returns>The length, or a nonfinite value when a component is not finite.</returns>
    private static double Length(double x, double y, double z)
    {
        var magnitude = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        if (!(magnitude > 0) || !double.IsFinite(magnitude))
        {
            return magnitude;
        }

        x /= magnitude;
        y /= magnitude;
        z /= magnitude;
        return magnitude * Math.Sqrt(x * x + y * y + z * z);
    }

    /// <summary>Reads one row of a matrix's affine coefficients as binary64.</summary>
    /// <param name="matrix">The Float32 local matrix.</param>
    /// <param name="row">A row from zero through three.</param>
    /// <returns>The row's first three coefficients.</returns>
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

    /// <summary>Selects one coefficient of a row.</summary>
    /// <param name="x">The first coefficient.</param>
    /// <param name="y">The second coefficient.</param>
    /// <param name="z">The third coefficient.</param>
    /// <param name="column">A column from zero through two.</param>
    /// <returns>The selected coefficient.</returns>
    private static double Component(double x, double y, double z, int column)
    {
        return column switch
        {
            0 => x,
            1 => y,
            _ => z
        };
    }
}
