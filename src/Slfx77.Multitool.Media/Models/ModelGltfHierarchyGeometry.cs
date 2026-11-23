// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects selected geometry to hierarchy evidence without changing positions, slots or source ownership.</summary>
/// <remarks>
///     Rigid boxes are scanned once. Each skin palette is prepared once per phase; all vertex influences
///     are then evaluated using bounded reusable scratch arrays and the writer's actual weight conversion. Exact
///     ordered influence preparation is shared through a bounded cache scoped to that palette and phase.
/// </remarks>
internal sealed class ModelGltfHierarchyGeometry
{
    internal const long MaximumInfluencePhaseVisits = 64L * 1024 * 1024;
    private readonly IReadOnlyDictionary<int, int> _compact;
    private readonly ModelGltfDrawPlan _draw;
    private readonly int[] _indices;
    private readonly bool[] _litNodes;
    private readonly (Vector3 Minimum, Vector3 Maximum)[] _rigidBounds;
    private readonly IGrouping<int, int>[] _skinNodes;
    private readonly ModelDocument _source;
    private readonly (long Joints, long Influences, long Directions) _work;

    /// <summary>Retains source references and bounded selection evidence, with no derived vertex copies.</summary>
    private ModelGltfHierarchyGeometry(ModelDocument source, ModelGltfDrawPlan draw, int[] indices,
        IReadOnlyDictionary<int, int> compact, (Vector3 Minimum, Vector3 Maximum)[] rigidBounds,
        IGrouping<int, int>[] skinNodes, bool[] litNodes, (long Joints, long Influences, long Directions) work)
    {
        _source = source;
        _draw = draw;
        _indices = indices;
        _compact = compact;
        _rigidBounds = rigidBounds;
        _skinNodes = skinNodes;
        _litNodes = litNodes;
        _work = work;
    }

    /// <summary>Whether a selected original node draws skinned geometry rather than applying its own world transform.</summary>
    internal bool HasSkin(int compactNode)
    {
        return _draw.NodeMeshIndices[_indices[compactNode]] is not null &&
               _source.Nodes[_indices[compactNode]].SkinIndex is not null;
    }

    /// <summary>Whether a selected node has authored directions participating in lit material transport.</summary>
    internal bool IsLit(int compactNode)
    {
        return _litNodes[compactNode];
    }

    /// <summary>Creates a fresh bounded counter including every subsequent failed or admitted window attempt.</summary>
    internal ModelGltfHierarchyWorkBudget CreateWorkBudget()
    {
        return new ModelGltfHierarchyWorkBudget(_indices.Length, _work.Joints, _work.Influences, _work.Directions);
    }

    /// <summary>Checks selected geometry, palette ancestry and total work before any per-phase palette allocation.</summary>
    /// <param name="source">The structurally validated source.</param>
    /// <param name="draw">Actual retained primitive identities.</param>
    /// <param name="indices">The selected original nodes in compact proof order.</param>
    /// <param name="compact">Original-to-proof identities, including every required joint ancestor.</param>
    /// <param name="phaseCount">Rest plus every original clip.</param>
    /// <param name="token">Cancellation at each bounded scan.</param>
    /// <returns>A source-bound geometry proof plan; deformation without a complete certificate is refused.</returns>
    internal static ModelGltfHierarchyGeometry Prepare(ModelDocument source, ModelGltfDrawPlan draw, int[] indices,
        IReadOnlyDictionary<int, int> compact, long phaseCount, CancellationToken token)
    {
        var bounds = new (Vector3 Minimum, Vector3 Maximum)[indices.Length];
        var lit = new bool[indices.Length];
        long vertices = 0, influences = 0, joints = 0, directions = 0;
        var skinNodes = Enumerable.Range(0, indices.Length)
            .Where(index => draw.NodeMeshIndices[indices[index]] is not null &&
                            source.Nodes[indices[index]].SkinIndex is not null)
            .GroupBy(index => source.Nodes[indices[index]].SkinIndex!.Value).ToArray();
        foreach (var group in skinNodes)
        {
            token.ThrowIfCancellationRequested();
            var skin = source.Skins[group.Key];
            joints += skin.JointNodeIndices.Count;
            if (joints * phaseCount > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
            {
                throw new NotSupportedException("GLB skin certification exceeds 1,048,576 joint-phase visits.");
            }

            foreach (var joint in skin.JointNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                if (!compact.ContainsKey(joint))
                {
                    throw new NotSupportedException(
                        "A drawn skin joint is outside the retained hierarchy; no joint or ancestor is omitted from certification.");
                }
            }
        }

        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[indices[index]];
            if (draw.NodeMeshIndices[indices[index]] is null || node.MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitiveIndex in draw.KeptPrimitiveIndices[mesh])
            {
                var primitive = source.Meshes[mesh].Primitives[primitiveIndex];
                if (primitive.MorphTargets.Count != 0)
                {
                    throw new NotSupportedException(
                        "Native GLB hierarchy morph deformation requires complete morphed position and direction bounds.");
                }

                if (ModelGltfHierarchyDirections.IsLit(source, primitive))
                {
                    ModelGltfHierarchyDirections.Validate(primitive);
                    lit[index] = true;
                    directions += primitive.Vertices.Count;
                    if (directions * phaseCount > MaximumInfluencePhaseVisits)
                    {
                        throw new NotSupportedException(
                            "GLB direction certification exceeds 67,108,864 vertex-phase visits.");
                    }
                }

                vertices += primitive.Vertices.Count;
                if (vertices > ModelGltfHierarchyProof.MaximumVertexVisits)
                {
                    throw new NotSupportedException(
                        "GLB hierarchy geometry scanning exceeds 33,554,432 vertex visits.");
                }

                if (node.SkinIndex is not null)
                {
                    var skin = primitive.SkinInfluences ??
                               throw new NotSupportedException(
                                   "A drawn skinned primitive has no complete influence stream.");
                    if (skin.InfluencesPerVertex > SceneSkinPositionCertificate.MaximumInfluences)
                    {
                        throw new NotSupportedException("GLB skin certification exceeds 65,536 influences per vertex.");
                    }

                    influences += skin.Weights.Count;
                    if (influences * phaseCount > MaximumInfluencePhaseVisits)
                    {
                        throw new NotSupportedException(
                            "GLB skin certification exceeds 67,108,864 influence-phase visits.");
                    }
                }
                else
                {
                    if (primitive.SkinInfluences is not null)
                    {
                        throw new NotSupportedException("A drawn influence stream has no bound source skin.");
                    }

                    foreach (var position in primitive.Vertices.Select(static vertex => vertex.Position))
                    {
                        token.ThrowIfCancellationRequested();
                        bounds[index].Minimum = Vector3.Min(bounds[index].Minimum, position);
                        bounds[index].Maximum = Vector3.Max(bounds[index].Maximum, position);
                    }
                }
            }
        }

        return new ModelGltfHierarchyGeometry(source, draw, indices, compact, bounds, skinNodes, lit,
            (joints, influences, directions));
    }

    /// <summary>Accumulates rigid point and all-influence skin bounds for one complete rest or animation phase.</summary>
    /// <param name="hierarchy">The matching compact hierarchy evidence.</param>
    /// <param name="output">Its exact output context.</param>
    /// <param name="rigidErrors">Per-node maxima, including node origins.</param>
    /// <param name="skinErrors">Per-skinned-node vertex maxima.</param>
    /// <param name="directionErrors">Per-node normal/tangent/bitangent angular maxima.</param>
    /// <param name="token">Cancels every vertex and palette.</param>
    internal void Accumulate(IReadOnlyList<SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output,
        double[] rigidErrors, double[] skinErrors, double[] directionErrors, CancellationToken token)
    {
        AccumulateChecked(hierarchy, output, rigidErrors, skinErrors, directionErrors, null, token);
    }

    /// <summary>Stops a rejected proof attempt at its first excessive bound; successful attempts still visit all geometry.</summary>
    /// <param name="hierarchy">Matching compact hierarchy evidence.</param>
    /// <param name="output">Its exact output context.</param>
    /// <param name="rigidErrors">Per-node rigid maxima.</param>
    /// <param name="skinErrors">Per-node skin maxima.</param>
    /// <param name="directionErrors">Per-node angular maxima.</param>
    /// <param name="token">Cancellation during traversal.</param>
    /// <param name="validateNode">Optional admission check after each completed bound; may reject the entire scratch attempt.</param>
    /// <remarks>
    ///     A rejected attempt must be discarded, never merged as completed evidence. The caller still charges
    ///     its full original work budget before traversal and performs final admission after a successful return.
    /// </remarks>
    internal void AccumulateChecked(IReadOnlyList<SceneHierarchyNodeError> hierarchy,
        SceneHierarchyOutputTransform output,
        double[] rigidErrors, double[] skinErrors, double[] directionErrors, Action<int>? validateNode,
        CancellationToken token)
    {
        for (var index = 0; index < _indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            rigidErrors[index] = Math.Max(rigidErrors[index], SceneHierarchyPositionCertificate.EncloseBox(
                    hierarchy[index], _rigidBounds[index].Minimum, _rigidBounds[index].Maximum, output, token)
                .MaximumEuclideanDisplacement);
            validateNode?.Invoke(index);
            if (IsLit(index) && !HasSkin(index))
            {
                AccumulateRigidDirections(index, hierarchy[index], output, directionErrors, validateNode, token);
            }
        }

        foreach (var group in _skinNodes)
        {
            token.ThrowIfCancellationRequested();
            var skin = _source.Skins[group.Key];
            var joints = new SceneHierarchyNodeError[skin.JointNodeIndices.Count];
            for (var joint = 0; joint < joints.Length; joint++)
            {
                token.ThrowIfCancellationRequested();
                joints[joint] = hierarchy[_compact[skin.JointNodeIndices[joint]]];
            }

            var binds = skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count == 0
                ? Enumerable.Repeat(Matrix4x4.Identity, joints.Length).ToArray()
                : skin.InverseBindMatrices;
            var palette = SceneSkinPositionCertificate.Prepare(joints, binds, output, token);
            var influences = new ModelGltfSkinInfluenceCache(palette);
            foreach (var index in group)
            {
                AccumulateSkin(index, influences, output, skinErrors, directionErrors, validateNode, token);
            }
        }
    }

    /// <summary>Visits authored directions of each lit rigid occurrence against its own complete world proof.</summary>
    private void AccumulateRigidDirections(int index, SceneHierarchyNodeError hierarchy,
        SceneHierarchyOutputTransform output,
        double[] errors, Action<int>? validateNode, CancellationToken token)
    {
        var mesh = _source.Nodes[_indices[index]].MeshIndex!.Value;
        foreach (var primitiveIndex in _draw.KeptPrimitiveIndices[mesh])
        {
            var primitive = _source.Meshes[mesh].Primitives[primitiveIndex];
            if (!ModelGltfHierarchyDirections.IsLit(_source, primitive))
            {
                continue;
            }

            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                token.ThrowIfCancellationRequested();
                errors[index] = Math.Max(errors[index],
                    ModelGltfHierarchyDirections.Enclose(hierarchy, primitive, vertex, output, token));
                validateNode?.Invoke(index);
            }
        }
    }

    /// <summary>Certifies every stored point using all original and actual written lanes, never the mesh world a second time.</summary>
    private void AccumulateSkin(int index, ModelGltfSkinInfluenceCache influences, SceneHierarchyOutputTransform output,
        double[] errors, double[] directionErrors, Action<int>? validateNode, CancellationToken token)
    {
        var mesh = _source.Nodes[_indices[index]].MeshIndex!.Value;
        var positiveJoints = new HashSet<int>();
        foreach (var primitiveIndex in _draw.KeptPrimitiveIndices[mesh])
        {
            token.ThrowIfCancellationRequested();
            var primitive = _source.Meshes[mesh].Primitives[primitiveIndex];
            var lit = ModelGltfHierarchyDirections.IsLit(_source, primitive);
            var skin = primitive.SkinInfluences!;
            var stride = skin.InfluencesPerVertex;
            var joints = new int[stride];
            var original = new float[stride];
            var written = new float[stride];
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                token.ThrowIfCancellationRequested();
                var state = ModelGltfSignedLanes.Classify(skin, vertex, positiveJoints);
                if (!state.Valid)
                {
                    throw new NotSupportedException(
                        "A skin influence vector cannot be written with the existing GLB weight policy.");
                }

                for (var slot = 0; slot < stride; slot++)
                {
                    if ((slot & 1023) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    var offset = vertex * stride + slot;
                    joints[slot] = skin.JointIndices[offset];
                    original[slot] = skin.Weights[offset];
                    written[slot] =
                        ModelGltfSignedLanes.WrittenWeight(original[slot], state.Signed, state.Sum, state.PositiveSum);
                    if (original[slot] > 0 && written[slot] == 0)
                    {
                        throw new NotSupportedException(
                            "A positive skin influence underflows in the actual GLB weight conversion.");
                    }
                }

                var prepared = influences.GetOrPrepare(joints, original, written, token);
                var proof = SceneSkinPositionCertificate.Enclose(prepared, primitive.Vertices[vertex].Position, token);
                errors[index] = Math.Max(errors[index], proof.MaximumEuclideanDisplacement);
                try
                {
                    validateNode?.Invoke(index);
                }
                catch (NotSupportedException failure)
                {
                    ModelGltfSkinPositionFailure.Attach(failure, _source,
                        (index, _indices[index], mesh, primitiveIndex, vertex), joints, original, written, proof);
                    throw;
                }

                if (lit)
                {
                    directionErrors[index] = Math.Max(directionErrors[index],
                        ModelGltfHierarchyDirections.Enclose(proof.LinearMap, primitive, vertex, output, token));
                    validateNode?.Invoke(index);
                }
            }
        }
    }
}
