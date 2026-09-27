// SPDX-License-Identifier: 0BSD
using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Measures how far the influence lanes a writer stores move skinned vertices from the positions the document's
/// own lanes give, over an explicit list of poses.</summary>
/// <remarks>
/// <para>A writer that cannot store a document's lanes exactly (a signed lane that neither a Blender vertex group nor a glTF
/// weight can hold, or one set of lanes chosen for several welded copies of a source point) states the effect as a
/// distance. The joint poses come from <see cref="ScenePoseEvaluator"/>, the same channel sampling every other pose
/// consumer uses. The evaluator validates with the legacy interpretation (<see cref="SceneValidation.ValidatePose"/>:
/// nonnegative weights summing to one within 1e-4, one meter per unit, the Y-up basis, no source roles, billboards,
/// point domains or layer sets), which a signed or quantized source lane, and most reader documents, are not. So it runs
/// on a pose proxy: the same scenes, node hierarchy, local transforms (TRS where authored), morph defaults, skins and
/// clips, with node roles, billboards and presentation, units, basis, layer sets and (without property tracks)
/// materials left out, a joint-local skin given its identity inverse binds explicitly, and every primitive replaced by
/// three vertices at the origin that keep the mesh's morph target count and carry one lane (joint 0, weight 1) when the
/// original carries influences. Nothing the proxy changes enters a joint world matrix or a node's morph weights: those
/// depend only on the hierarchy, the local transforms and the clips. Distances are in the document's own units.</para>
/// <para>For every skinned node that places a measured primitive, the palette is the evaluator's own composition,
/// <c>skin.InverseBindMatrices[j] * WorldMatrices[joint node]</c> (System.Numerics row-vector order, Float32), and the
/// morphed vertex is formed as the evaluator forms it (relative targets accumulated in binary64 with the node's sampled
/// weights, then rounded to Float32). Both positions are accumulated in binary64 from that palette: the document position
/// applies the document's lanes exactly as stored (signed lanes included, no division), as
/// <see cref="ScenePoseEvaluator"/> skins; the stored position applies the replacement lanes and, when the destination
/// does, divides by their binary64 sum. The distance is the Euclidean norm of the difference, in source units.</para>
/// <para>The measurement is sampled: it establishes the largest distance at the given poses, not between them. Nothing is
/// measured, and each result says why, when the pose proxy is rejected (for example absolute morph positions, which the
/// evaluator does not take), a pose cannot be evaluated, or the work exceeds the caller's
/// budget. A contract violation by the caller (an index outside the document, a replacement whose lanes do not cover the
/// primitive, a divided replacement vertex whose lanes do not sum to a positive value) throws instead.</para>
/// </remarks>
public static class SceneSkinLaneDisplacement
{
    /// <summary>Measures every replacement at every pose.</summary>
    /// <param name="document">The structurally validated source whose own lanes are the reference.</param>
    /// <param name="replacements">The stored lanes to measure, one entry per primitive.</param>
    /// <param name="poses">The poses, each the rest pose or one clip at one input time.</param>
    /// <param name="maximumWork">The largest number of lane evaluations the caller admits (see <see cref="Work"/>).</param>
    /// <param name="cancellationToken">Cancels pose evaluation and the vertex traversal.</param>
    /// <returns>One evidence record per replacement, in order; each carries the same failure when nothing was measured.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is negative, or an index or pose time is outside its domain.</exception>
    /// <exception cref="ArgumentException">A replacement does not match its primitive's influence domain.</exception>
    /// <exception cref="OperationCanceledException">The measurement was canceled.</exception>
    public static IReadOnlyList<SceneSkinLaneEvidence> Measure(ModelDocument document,
        IReadOnlyList<SceneSkinLaneReplacement> replacements, IReadOnlyList<SceneSkinPoseSample> poses,
        long maximumWork, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(replacements);
        ArgumentNullException.ThrowIfNull(poses);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumWork);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var replacement in replacements) Require(document, replacement, cancellationToken);
        foreach (var pose in poses)
        {
            if (pose.ClipIndex is { } clip && (uint)clip >= (uint)document.Animations.Count)
                throw new ArgumentOutOfRangeException(nameof(poses), "A pose names a clip outside the document.");
            if (pose.ClipIndex is not null && (!float.IsFinite(pose.Seconds) || pose.Seconds < 0))
                throw new ArgumentOutOfRangeException(nameof(poses), "A clip pose requires a finite nonnegative input time.");
        }
        if (replacements.Count == 0) return [];
        if (poses.Count == 0) return Failed(replacements.Count, "No pose was given to measure.");
        var work = Work(document, replacements, poses.Count);
        if (work > maximumWork)
            return Failed(replacements.Count, FormattableString.Invariant(
                $"The measurement needs about {work} lane evaluations over {poses.Count} poses, above its budget of {maximumWork}."));
        var distances = new double[replacements.Count];
        var extents = new double[replacements.Count];
        try
        {
            var evaluator = new ScenePoseEvaluator(PoseProxy(document, cancellationToken), cancellationToken);
            var workspace = evaluator.CreateWorkspace(document.DefaultSceneIndex, cancellationToken);
            var palettes = new Matrix4x4[]?[document.Skins.Count];
            var current = new bool[document.Skins.Count];
            evaluator.EvaluateRest(workspace, cancellationToken);
            Array.Clear(current);
            for (var index = 0; index < replacements.Count; index++)
                extents[index] = RestExtent(document, replacements[index], workspace, palettes, current, cancellationToken);
            foreach (var pose in poses)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (pose.ClipIndex is { } clip) evaluator.EvaluateClip(workspace, clip, pose.Seconds, cancellationToken);
                else evaluator.EvaluateRest(workspace, cancellationToken);
                Array.Clear(current);
                for (var index = 0; index < replacements.Count; index++)
                    distances[index] = Math.Max(distances[index],
                        Distance(document, replacements[index], workspace, palettes, current, cancellationToken));
            }
        }
        catch (InvalidDataException error)
        {
            return Failed(replacements.Count, "The pose evaluator rejects the document's pose data: " + error.Message);
        }
        catch (NotSupportedException error)
        {
            return Failed(replacements.Count, "The pose evaluator does not support the document's pose data: " + error.Message);
        }
        catch (ArithmeticException error)
        {
            return Failed(replacements.Count, "A pose could not be evaluated: " + error.Message);
        }
        catch (InvalidOperationException error)
        {
            return Failed(replacements.Count, "The pose workspace could not be allocated: " + error.Message);
        }
        var result = new SceneSkinLaneEvidence[replacements.Count];
        for (var index = 0; index < result.Length; index++)
            result[index] = new SceneSkinLaneEvidence(distances[index], extents[index], poses.Count, null);
        return result;
    }

    /// <summary>The lane evaluations one measurement performs: per pose, every node and joint of the proxy evaluation, plus
    /// for every measured vertex of every skinned node that places it both lane sets and the morph targets.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="replacements">The replacements to measure.</param>
    /// <param name="poseCount">The number of poses.</param>
    /// <returns>The work, saturated at <see cref="long.MaxValue"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A replacement names a primitive outside the document, or the pose count is negative.</exception>
    public static long Work(ModelDocument document, IReadOnlyList<SceneSkinLaneReplacement> replacements, int poseCount)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(replacements);
        ArgumentOutOfRangeException.ThrowIfNegative(poseCount);
        try
        {
            long perPose = document.Nodes.Count;
            foreach (var skin in document.Skins) perPose = checked(perPose + skin.JointNodeIndices.Count);
            foreach (var replacement in replacements)
            {
                ArgumentNullException.ThrowIfNull(replacement);
                if ((uint)replacement.MeshIndex >= (uint)document.Meshes.Count ||
                    (uint)replacement.PrimitiveIndex >= (uint)document.Meshes[replacement.MeshIndex].Primitives.Count)
                    throw new ArgumentOutOfRangeException(nameof(replacements), "A replacement names a primitive outside the document.");
                var primitive = document.Meshes[replacement.MeshIndex].Primitives[replacement.PrimitiveIndex];
                long lanes = 2L * replacement.Lanes.InfluencesPerVertex + primitive.MorphTargets.Count + 1;
                long placements = 0;
                foreach (var node in document.Nodes)
                    if (node.MeshIndex == replacement.MeshIndex && node.SkinIndex is not null) placements++;
                perPose = checked(perPose + placements * replacement.Vertices.Count * lanes);
            }
            return checked((poseCount + 1L) * perPose);
        }
        catch (OverflowException)
        {
            return long.MaxValue;
        }
    }

    /// <summary>Checks one replacement against its primitive's influence domain.</summary>
    private static void Require(ModelDocument document, SceneSkinLaneReplacement replacement, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        ArgumentNullException.ThrowIfNull(replacement.Lanes);
        ArgumentNullException.ThrowIfNull(replacement.Vertices);
        if ((uint)replacement.MeshIndex >= (uint)document.Meshes.Count ||
            (uint)replacement.PrimitiveIndex >= (uint)document.Meshes[replacement.MeshIndex].Primitives.Count)
            throw new ArgumentOutOfRangeException(nameof(replacement), "A replacement names a primitive outside the document.");
        var primitive = document.Meshes[replacement.MeshIndex].Primitives[replacement.PrimitiveIndex];
        if (primitive.SkinInfluences is not { } source)
            throw new ArgumentException("A replacement names a primitive without skin influences.", nameof(replacement));
        var lanes = replacement.Lanes;
        var count = primitive.Vertices.Count;
        if (lanes.InfluencesPerVertex <= 0 || (long)lanes.InfluencesPerVertex * count != lanes.Weights.Count ||
            lanes.JointIndices.Count != lanes.Weights.Count ||
            (long)source.InfluencesPerVertex * count != source.Weights.Count)
            throw new ArgumentException("Replacement lanes must cover the primitive's complete vertex domain.", nameof(replacement));
        var seen = new HashSet<int>();
        foreach (var vertex in replacement.Vertices)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)vertex >= (uint)count || !seen.Add(vertex))
                throw new ArgumentException("Replacement vertices must be distinct vertices of the primitive.", nameof(replacement));
            if (!replacement.DividesBySum) continue;
            double sum = 0;
            for (var lane = 0; lane < lanes.InfluencesPerVertex; lane++) sum += lanes.Weights[vertex * lanes.InfluencesPerVertex + lane];
            if (!(sum > 0) || !double.IsFinite(sum))
                throw new ArgumentException("A divided replacement vertex requires lanes with a positive finite sum.", nameof(replacement));
        }
        foreach (var node in document.Nodes)
        {
            if (node.MeshIndex != replacement.MeshIndex || node.SkinIndex is not { } skin) continue;
            var joints = document.Skins[skin].JointNodeIndices.Count;
            foreach (var vertex in replacement.Vertices)
            {
                if (!JointsWithin(source, vertex, joints) || !JointsWithin(lanes, vertex, joints))
                    throw new ArgumentException("A measured lane names a joint outside the placing skin's palette.", nameof(replacement));
            }
        }
    }

    /// <summary>Whether every lane of one vertex names a joint inside a palette of the given size.</summary>
    private static bool JointsWithin(SceneSkinInfluences lanes, int vertex, int joints)
    {
        var offset = vertex * lanes.InfluencesPerVertex;
        for (var lane = 0; lane < lanes.InfluencesPerVertex; lane++)
            if ((uint)lanes.JointIndices[offset + lane] >= (uint)joints) return false;
        return true;
    }

    /// <summary>Builds the pose proxy: the source's pose data with minimal primitives the legacy evaluator accepts.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="token">Cancels the mesh traversal.</param>
    /// <returns>A document whose joint worlds and morph weights equal the source's at every pose.</returns>
    /// <exception cref="InvalidDataException">A primitive declares absolute morph positions, which the evaluator does not take.</exception>
    private static ModelDocument PoseProxy(ModelDocument document, CancellationToken token)
    {
        var properties = document.Animations.Any(static clip => clip.PropertyTracks.Count != 0);
        var vertices = new SceneVertex[3];
        Array.Fill(vertices, new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        var meshes = new List<SceneMesh>(document.Meshes.Count);
        foreach (var mesh in document.Meshes)
        {
            token.ThrowIfCancellationRequested();
            var primitives = new List<ScenePrimitive>(mesh.Primitives.Count);
            foreach (var primitive in mesh.Primitives)
            {
                var targets = new List<SceneMorphTarget>(primitive.MorphTargets.Count);
                foreach (var target in primitive.MorphTargets)
                {
                    if (target.AbsolutePositions is not null)
                        throw new InvalidDataException("A morph target declares absolute positions.");
                    targets.Add(new SceneMorphTarget(target.Name, new Vector3[3]));
                }
                primitives.Add(new ScenePrimitive(primitive.Name, vertices, [0, 1, 2], morphTargets: targets,
                    skinInfluences: primitive.SkinInfluences is null ? null : new SceneSkinInfluences(1, [0, 0, 0], [1f, 1f, 1f])));
            }
            meshes.Add(new SceneMesh(mesh.Name, primitives, morphWeights: mesh.MorphWeights));
        }
        var nodes = new List<SceneNode>(document.Nodes.Count);
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            nodes.Add(node.LocalTrs is { } trs
                ? new SceneNode(node.Name, trs, node.Children, node.MeshIndex, skinIndex: node.SkinIndex, morphWeights: node.MorphWeights)
                : new SceneNode(node.Name, node.LocalTransform, node.Children, node.MeshIndex, skinIndex: node.SkinIndex,
                    morphWeights: node.MorphWeights));
        }
        var skins = new List<SceneSkin>(document.Skins.Count);
        foreach (var skin in document.Skins)
        {
            skins.Add(skin.BindMode == SceneSkinBindMode.JointLocalIdentity
                ? new SceneSkin(skin.Name, skin.JointNodeIndices, Enumerable.Repeat(Matrix4x4.Identity, skin.JointNodeIndices.Count),
                    skin.SkeletonRootNodeIndex)
                : skin);
        }
        return new ModelDocument(document.SourceFormat, document.Name, document.Scenes, nodes, meshes,
            properties ? document.Materials : null, properties ? document.Images : null, properties ? document.Samplers : null,
            document.Animations, document.DefaultSceneIndex, skins: skins);
    }

    /// <summary>The largest distance at the current pose, over the skinned nodes that place the primitive.</summary>
    private static double Distance(ModelDocument document, SceneSkinLaneReplacement replacement, ScenePoseWorkspace workspace,
        Matrix4x4[]?[] palettes, bool[] current, CancellationToken token)
    {
        var primitive = document.Meshes[replacement.MeshIndex].Primitives[replacement.PrimitiveIndex];
        var source = primitive.SkinInfluences!;
        double maximum = 0;
        for (var nodeIndex = 0; nodeIndex < document.Nodes.Count; nodeIndex++)
        {
            var node = document.Nodes[nodeIndex];
            if (node.MeshIndex != replacement.MeshIndex || node.SkinIndex is not { } skin) continue;
            var palette = Palette(document, skin, workspace, palettes, current);
            var weights = workspace.GetMorphWeights(nodeIndex).Span;
            for (var index = 0; index < replacement.Vertices.Count; index++)
            {
                if ((index & 255) == 0) token.ThrowIfCancellationRequested();
                var vertex = replacement.Vertices[index];
                var position = Morph(primitive, vertex, weights);
                var reference = Skin(position, source, vertex, palette, false);
                var stored = Skin(position, replacement.Lanes, vertex, palette, replacement.DividesBySum);
                var x = reference.X - stored.X;
                var y = reference.Y - stored.Y;
                var z = reference.Z - stored.Z;
                maximum = Math.Max(maximum, Math.Sqrt(x * x + y * y + z * z));
            }
        }
        if (!double.IsFinite(maximum)) throw new ArithmeticException("A measured skinned position is not finite.");
        return maximum;
    }

    /// <summary>The largest rest-pose bounding-box diagonal of the primitive skinned with its own lanes.</summary>
    private static double RestExtent(ModelDocument document, SceneSkinLaneReplacement replacement, ScenePoseWorkspace workspace,
        Matrix4x4[]?[] palettes, bool[] current, CancellationToken token)
    {
        var primitive = document.Meshes[replacement.MeshIndex].Primitives[replacement.PrimitiveIndex];
        var source = primitive.SkinInfluences!;
        double extent = 0;
        for (var nodeIndex = 0; nodeIndex < document.Nodes.Count; nodeIndex++)
        {
            var node = document.Nodes[nodeIndex];
            if (node.MeshIndex != replacement.MeshIndex || node.SkinIndex is not { } skin) continue;
            var palette = Palette(document, skin, workspace, palettes, current);
            var weights = workspace.GetMorphWeights(nodeIndex).Span;
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                if ((vertex & 255) == 0) token.ThrowIfCancellationRequested();
                var point = Skin(Morph(primitive, vertex, weights), source, vertex, palette, false);
                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                minZ = Math.Min(minZ, point.Z);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
                maxZ = Math.Max(maxZ, point.Z);
            }
            var x = maxX - minX;
            var y = maxY - minY;
            var z = maxZ - minZ;
            extent = Math.Max(extent, Math.Sqrt(x * x + y * y + z * z));
        }
        if (!double.IsFinite(extent)) throw new ArithmeticException("A skinned rest position is not finite.");
        return extent;
    }

    /// <summary>The evaluator's palette for one skin at the current pose, composed once per pose.</summary>
    private static Matrix4x4[] Palette(ModelDocument document, int skinIndex, ScenePoseWorkspace workspace,
        Matrix4x4[]?[] palettes, bool[] current)
    {
        var skin = document.Skins[skinIndex];
        var palette = palettes[skinIndex] ??= new Matrix4x4[skin.JointNodeIndices.Count];
        if (current[skinIndex]) return palette;
        var worlds = workspace.WorldMatrices.Span;
        for (var joint = 0; joint < palette.Length; joint++)
        {
            var inverseBind = skin.InverseBindMatrices.Count == 0 ? Matrix4x4.Identity : skin.InverseBindMatrices[joint];
            palette[joint] = inverseBind * worlds[skin.JointNodeIndices[joint]];
        }
        current[skinIndex] = true;
        return palette;
    }

    /// <summary>The morphed local position, formed exactly as <see cref="ScenePoseEvaluator"/> forms it.</summary>
    private static Vector3 Morph(ScenePrimitive primitive, int vertex, ReadOnlySpan<float> weights)
    {
        var source = primitive.Vertices[vertex].Position;
        double x = source.X, y = source.Y, z = source.Z;
        for (var target = 0; target < weights.Length; target++)
        {
            var delta = primitive.MorphTargets[target].PositionDeltas[vertex];
            x += (double)weights[target] * delta.X;
            y += (double)weights[target] * delta.Y;
            z += (double)weights[target] * delta.Z;
        }
        return new Vector3((float)x, (float)y, (float)z);
    }

    /// <summary>Accumulates one vertex's linear-blend position in binary64, optionally divided by the lanes' sum.</summary>
    private static (double X, double Y, double Z) Skin(Vector3 position, SceneSkinInfluences lanes, int vertex,
        Matrix4x4[] palette, bool divide)
    {
        double x = 0, y = 0, z = 0, sum = 0;
        var offset = vertex * lanes.InfluencesPerVertex;
        for (var lane = 0; lane < lanes.InfluencesPerVertex; lane++)
        {
            double weight = lanes.Weights[offset + lane];
            if (weight == 0) continue;
            var m = palette[lanes.JointIndices[offset + lane]];
            x += weight * (position.X * (double)m.M11 + position.Y * (double)m.M21 + position.Z * (double)m.M31 + m.M41);
            y += weight * (position.X * (double)m.M12 + position.Y * (double)m.M22 + position.Z * (double)m.M32 + m.M42);
            z += weight * (position.X * (double)m.M13 + position.Y * (double)m.M23 + position.Z * (double)m.M33 + m.M43);
            sum += weight;
        }
        return divide ? (x / sum, y / sum, z / sum) : (x, y, z);
    }

    /// <summary>One failure record per replacement.</summary>
    private static SceneSkinLaneEvidence[] Failed(int count, string reason)
    {
        var result = new SceneSkinLaneEvidence[count];
        Array.Fill(result, new SceneSkinLaneEvidence(null, null, 0, reason));
        return result;
    }
}
