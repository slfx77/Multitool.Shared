// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies final static geometry against one authoritative raw Granny 2 rest publication.</summary>
/// <remarks>Original node, palette, vertex and slot identities remain distinct from compact output mesh identities.
/// Work uses the existing hierarchy/vertex/influence ceilings, one bounded pose workspace and one palette/cache at a
/// time. No animation, tangent, morph, source matrix reconstruction or lighting/pixel equivalence is inferred.</remarks>
internal static class ModelGltfGranny2StaticEvidence
{
    /// <summary>Measures all retained draw placements after ordinary geometry preparation and before graph publication.</summary>
    /// <param name="plan">The unchanged raw source and its same-index ordinary destination candidate.</param>
    /// <param name="derived">The actual prepared geometry, addressed through the plan's original-to-output mesh map.</param>
    /// <param name="token">Cancels graph scans, source sampling, each vertex and final evidence publication.</param>
    /// <returns>Completed position, normal-angle and separately disclosed raw-normal amplitude rows.</returns>
    /// <exception cref="NotSupportedException">A correspondence, resource ceiling or fixed numerical allowance cannot be proved.</exception>
    internal static IReadOnlyList<ModelFidelityRow> Measure(ModelGlbPlan plan, ModelDocument derived, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(derived);
        token.ThrowIfCancellationRequested();
        var source = plan.Document;
        var candidate = plan.Granny2StaticDestination ??
            throw new NotSupportedException("Static Granny 2 evidence requires its ordinary destination candidate.");
        if (source.Animations.Count != 0 || candidate.Animations.Count != 0 || derived.Animations.Count != 0)
            throw new NotSupportedException("Static Granny 2 evidence cannot certify an animated document.");
        if (source.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes || candidate.Nodes.Count != source.Nodes.Count)
            throw new NotSupportedException("Static Granny 2 evidence requires at most 65,536 unchanged original node identities.");
        var selected = Selected(plan, token);
        var parents = Parents(plan, candidate, selected, token);
        var drawn = Preflight(plan, derived, selected, token);
        var output = ModelGltfHierarchyLocals.Output(plan.Coordinates, token);
        var evaluator = new ScenePoseEvaluator(source, token);
        ScenePoseWorkspace pose;
        try
        {
            // This exact source owner publishes all node worlds and skin palettes, even outside its selected scene.
            pose = evaluator.CreateWorkspace(source.DefaultSceneIndex, ScenePoseEvaluator.DefaultMaxBufferBytes, token);
        }
        catch (InvalidOperationException failure)
        {
            throw new NotSupportedException("Static Granny 2 source pose preparation exceeds the existing 512 MiB numeric workspace budget.", failure);
        }
        evaluator.EvaluateRest(pose, token);
        var nodes = new SceneHierarchyDestinationNode[source.Nodes.Count];
        for (var index = 0; index < nodes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var local = ModelGltfHierarchyLocals.Rest(candidate.Nodes[index], plan.AffineNodes.GetValueOrDefault(index),
                parents[index], token);
            nodes[index] = new SceneHierarchyDestinationNode(parents[index], local.DestinationFactors);
        }
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(pose.WorldMatrices.ToArray(), nodes, output, token);
        var measurement = new Measurement(plan, derived, pose, hierarchy, output);
        foreach (var node in drawn)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[node].SkinIndex is null) measurement.VisitNode(node, null, [], null, token);
        }
        foreach (var group in drawn.Where(node => source.Nodes[node].SkinIndex is not null)
                     .GroupBy(node => source.Nodes[node].SkinIndex!.Value))
        {
            token.ThrowIfCancellationRequested();
            var skin = derived.Skins[derived.Nodes[group.First()].SkinIndex!.Value];
            var joints = new SceneHierarchyNodeError[skin.JointNodeIndices.Count];
            for (var joint = 0; joint < joints.Length; joint++)
            {
                token.ThrowIfCancellationRequested();
                var node = skin.JointNodeIndices[joint];
                if (!selected.Contains(node))
                    throw new NotSupportedException("A drawn static Granny 2 skin joint is outside the retained hierarchy.");
                joints[joint] = hierarchy[node];
            }
            IReadOnlyList<Matrix4x4> binds = skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count == 0
                ? Enumerable.Repeat(Matrix4x4.Identity, joints.Length).ToArray() : skin.InverseBindMatrices;
            var stored = pose.GetSkinMatrices(group.Key).ToArray();
            var palette = SceneSkinPositionCertificate.PrepareStoredPalettes(joints, binds, stored, output, token);
            var cache = new ModelGltfSkinInfluenceCache(palette);
            foreach (var node in group) measurement.VisitNode(node, palette, stored, cache, token);
        }
        token.ThrowIfCancellationRequested();
        return measurement.Rows();
    }

    /// <summary>Collects the exact layer-selected forest while retaining source node identities.</summary>
    private static HashSet<int> Selected(ModelGlbPlan plan, CancellationToken token)
    {
        if (plan.Layers.Nodes.Count != plan.Document.Nodes.Count)
            throw new NotSupportedException("Static Granny 2 layer decisions do not match the source node domain.");
        var result = new HashSet<int>();
        var pending = new Stack<int>();
        foreach (var scene in plan.Layers.Scenes)
            foreach (var root in scene.RootNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                if (result.Add(root)) pending.Push(root);
            }
        while (pending.TryPop(out var node))
        {
            token.ThrowIfCancellationRequested();
            if ((uint)node >= (uint)plan.Document.Nodes.Count)
                throw new NotSupportedException("A retained static Granny 2 node is outside the source domain.");
            foreach (var child in plan.Layers.Nodes[node].Children)
                if (result.Add(child)) pending.Push(child);
        }
        return result;
    }

    /// <summary>Checks that source, candidate and retained selected edges describe the same original parent relationships.</summary>
    private static int?[] Parents(ModelGlbPlan plan, ModelDocument candidate, HashSet<int> selected, CancellationToken token)
    {
        var parents = new int?[plan.Document.Nodes.Count];
        var retained = new int?[parents.Length];
        for (var node = 0; node < parents.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            var source = plan.Document.Nodes[node];
            var destination = candidate.Nodes[node];
            if (!source.Children.SequenceEqual(destination.Children) || source.SkinIndex != destination.SkinIndex)
                throw new NotSupportedException("Static Granny 2 candidate changed original hierarchy or skin identities.");
            foreach (var child in source.Children) parents[child] = node;
            if (!selected.Contains(node)) continue;
            if (source.Billboard is not null || source.Presentation is not null)
                throw new NotSupportedException("Static Granny 2 presentation requires separate camera-dependent evidence.");
            foreach (var child in plan.Layers.Nodes[node].Children) retained[child] = node;
        }
        foreach (var node in selected)
            if (parents[node] != retained[node])
                throw new NotSupportedException("Static Granny 2 selected hierarchy reparenting has no certificate.");
        return parents;
    }

    /// <summary>Checks draw correspondence and existing complete-work ceilings before pose and palette allocation.</summary>
    private static int[] Preflight(ModelGlbPlan plan, ModelDocument derived, HashSet<int> selected, CancellationToken token)
    {
        var source = plan.Document;
        var candidate = plan.Granny2StaticDestination!;
        if (plan.Draw.NodeMeshIndices.Count != source.Nodes.Count || derived.Nodes.Count < source.Nodes.Count ||
            candidate.Skins.Count != source.Skins.Count)
            throw new NotSupportedException("Static Granny 2 output domains do not retain original node and skin identities.");
        var drawn = selected.Where(node => plan.Draw.NodeMeshIndices[node] is not null).Order().ToArray();
        var skins = new HashSet<int>();
        var writtenSkins = new Dictionary<int, int>();
        long vertices = 0, influences = 0, joints = 0;
        foreach (var node in drawn)
        {
            token.ThrowIfCancellationRequested();
            var original = source.Nodes[node];
            if (original.MeshIndex is not { } mesh || plan.Draw.MeshMap[mesh] != plan.Draw.NodeMeshIndices[node] ||
                derived.Nodes[node].MeshIndex is not { } preparedMesh ||
                original.SkinIndex.HasValue != derived.Nodes[node].SkinIndex.HasValue)
                throw new NotSupportedException("Static Granny 2 drawn placement no longer matches the prepared geometry.");
            // Reflected-face preparation may append an index-reversed mesh variant for this exact placement.
            var prepared = derived.Meshes[preparedMesh];
            if (prepared.Primitives.Count != plan.Draw.KeptPrimitiveIndices[mesh].Count)
                throw new NotSupportedException("Static Granny 2 primitive ordinals changed during geometry preparation.");
            foreach (var index in plan.Draw.KeptPrimitiveIndices[mesh])
            {
                token.ThrowIfCancellationRequested();
                var primitive = source.Meshes[mesh].Primitives[index];
                if (primitive.MorphTargets.Count != 0 || primitive.Tangents is not null || primitive.NormalMode != SceneNormalMode.Vertex)
                    throw new NotSupportedException("Static Granny 2 evidence requires authored vertex normals without morphs or tangents.");
                vertices += primitive.Vertices.Count;
                if (vertices > ModelGltfHierarchyProof.MaximumVertexVisits)
                    throw new NotSupportedException("Static Granny 2 geometry scanning exceeds 33,554,432 vertex visits.");
                if (original.SkinIndex is not null)
                {
                    var skin = primitive.SkinInfluences ?? throw new NotSupportedException("A drawn skin has no original influence stream.");
                    if (skin.InfluencesPerVertex > SceneSkinPositionCertificate.MaximumInfluences)
                        throw new NotSupportedException("Static Granny 2 skin evidence exceeds 65,536 influences per vertex.");
                    influences += skin.Weights.Count;
                }
                else if (primitive.SkinInfluences is not null)
                    throw new NotSupportedException("A drawn influence stream has no source skin binding.");
            }
            if (original.SkinIndex is not { } skinIndex) continue;
            var writtenSkinIndex = derived.Nodes[node].SkinIndex!.Value;
            if (writtenSkins.TryGetValue(skinIndex, out var previous) && previous != writtenSkinIndex)
                throw new NotSupportedException("One original static Granny 2 skin maps to differing prepared palettes.");
            writtenSkins[skinIndex] = writtenSkinIndex;
            if (!skins.Add(skinIndex)) continue;
            var sourceSkin = source.Skins[skinIndex];
            var targetSkin = candidate.Skins[skinIndex];
            if (!sourceSkin.JointNodeIndices.SequenceEqual(targetSkin.JointNodeIndices))
                throw new NotSupportedException("Static Granny 2 candidate changed its original joint palette order.");
            RequireWrittenSkin(sourceSkin, derived.Skins[writtenSkinIndex], token);
            joints += sourceSkin.JointNodeIndices.Count;
        }
        new ModelGltfHierarchyWorkBudget(source.Nodes.Count, joints, influences, vertices).Charge();
        return drawn;
    }

    /// <summary>Checks compacted destination skin identity while admitting explicit identity binds for joint-local sources.</summary>
    private static void RequireWrittenSkin(SceneSkin source, SceneSkin written, CancellationToken token)
    {
        if (!source.JointNodeIndices.SequenceEqual(written.JointNodeIndices) ||
            written.InverseBindMatrices.Count != source.JointNodeIndices.Count)
            throw new NotSupportedException("Static Granny 2 output changed the joint palette or inverse-bind cardinality.");
        for (var joint = 0; joint < source.JointNodeIndices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var expected = source.BindMode == SceneSkinBindMode.JointLocalIdentity && source.InverseBindMatrices.Count == 0
                ? Matrix4x4.Identity : source.InverseBindMatrices[joint];
            if (expected != written.InverseBindMatrices[joint])
                throw new NotSupportedException("Static Granny 2 output changed an authored inverse bind.");
        }
    }

    /// <summary>Owns only completed maxima and borrowed immutable evidence for one bounded static measurement.</summary>
    private sealed class Measurement(ModelGlbPlan plan, ModelDocument derived, ScenePoseWorkspace pose,
        IReadOnlyList<SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output)
    {
        private double _position;
        private double _normal;
        private double _length;

        /// <summary>Visits every kept primitive in one original placement with its single shared palette phase.</summary>
        internal void VisitNode(int node, SceneSkinPositionPalette? palette, Matrix4x4[] stored,
            ModelGltfSkinInfluenceCache? cache, CancellationToken token)
        {
            var mesh = plan.Document.Nodes[node].MeshIndex!.Value;
            var prepared = derived.Meshes[derived.Nodes[node].MeshIndex!.Value];
            for (var ordinal = 0; ordinal < prepared.Primitives.Count; ordinal++)
            {
                token.ThrowIfCancellationRequested();
                var source = plan.Document.Meshes[mesh].Primitives[plan.Draw.KeptPrimitiveIndices[mesh][ordinal]];
                VisitPrimitive(node, source, prepared.Primitives[ordinal], palette, stored, cache, token);
            }
        }

        /// <summary>Checks actual prepared positions, normals and ordered slots before certifying each complete vertex.</summary>
        private void VisitPrimitive(int node, ScenePrimitive source, ScenePrimitive written, SceneSkinPositionPalette? palette,
            Matrix4x4[] stored, ModelGltfSkinInfluenceCache? cache, CancellationToken token)
        {
            if (source.Vertices.Count != written.Vertices.Count || written.MorphTargets.Count != 0 || written.Tangents is not null ||
                written.NormalMode != SceneNormalMode.Vertex)
                throw new NotSupportedException("Static Granny 2 final geometry changed its vertex or direction domain.");
            var skin = source.SkinInfluences;
            var target = written.SkinInfluences;
            var stride = skin?.InfluencesPerVertex ?? 0;
            if ((skin is null) != (target is null) || target is not null &&
                (target.InfluencesPerVertex != stride || target.Weights.Count != skin!.Weights.Count ||
                 target.JointIndices.Count != skin.JointIndices.Count || target.Granny2FourWeightBytes is not null))
                throw new NotSupportedException("Static Granny 2 final geometry changed its influence slots.");
            var indices = new int[stride];
            var originalWeights = new float[stride];
            var writtenWeights = new float[stride];
            var raw = skin?.Granny2FourWeightBytes;
            var bytes = new byte[4];
            var positive = new HashSet<int>();
            for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
            {
                token.ThrowIfCancellationRequested();
                var original = source.Vertices[vertex];
                var prepared = written.Vertices[vertex];
                if (!SameVector(original.Position, prepared.Position) || original.Normal == Vector3.Zero || prepared.Normal == Vector3.Zero)
                    throw new NotSupportedException("Static Granny 2 evidence requires unchanged positions and existing nonzero authored/written normals.");
                if (skin is null)
                {
                    var point = Vector3.Transform(original.Position, pose.WorldMatrices.Span[node]);
                    var proof = SceneHierarchyPositionCertificate.Enclose(hierarchy[node], original.Position, output, token);
                    _position = Math.Max(_position, StoredPointDifference(point, proof, output));
                    RequireWrittenNormal(original.Normal, prepared.Normal);
                    _normal = Math.Max(_normal, ModelGltfHierarchyDirections.Enclose(hierarchy[node], source, vertex, output, token));
                }
                else
                {
                    positive.Clear();
                    for (var slot = 0; slot < stride; slot++)
                    {
                        if ((slot & 1023) == 0) token.ThrowIfCancellationRequested();
                        var offset = vertex * stride + slot;
                        indices[slot] = skin.JointIndices[offset];
                        originalWeights[slot] = skin.Weights[offset];
                        writtenWeights[slot] = target!.Weights[offset];
                        if (indices[slot] != target.JointIndices[offset] ||
                            originalWeights[slot] > 0 && (!(writtenWeights[slot] > 0) || !positive.Add(indices[slot])))
                            throw new NotSupportedException("Static Granny 2 output changed a joint slot or lost/merged a positive contribution.");
                    }
                    if (raw is not null)
                    {
                        if (stride != 4) throw new NotSupportedException("Raw Granny 2 source evidence requires exactly four ordered slots.");
                        for (var slot = 0; slot < 4; slot++) bytes[slot] = raw[vertex * 4 + slot];
                        var proof = SceneSkinPositionCertificate.EncloseGranny2Stored(palette!, indices, bytes, writtenWeights, original.Position, token);
                        _position = Math.Max(_position, proof.MaximumEuclideanDisplacement);
                        var actual = SceneGranny2SkinMath.TransformDirection(original.Normal, indices, bytes, stored, token);
                        // Both spans intentionally describe the destination-only reference. The actual raw source
                        // normal is independent evidence; decoded raw weight amplitude is not a target map error.
                        var map = cache!.GetOrPrepare(indices, writtenWeights, writtenWeights, token).LinearMap;
                        var normal = SceneDirectionTransportCertificate.EncloseStoredNormal(actual, map.Reference,
                            map.DestinationErrors, prepared.Normal, output, cancellationToken: token);
                        _normal = Math.Max(_normal, normal.MaximumErrorDegrees);
                        _length = Math.Max(_length, (normal.SourceDocumentLength - Bound.Exact(1)).Magnitude());
                    }
                    else
                    {
                        var influences = cache!.GetOrPrepare(indices, originalWeights, writtenWeights, token);
                        var proof = SceneSkinPositionCertificate.Enclose(influences, original.Position, token);
                        _position = Math.Max(_position, proof.MaximumEuclideanDisplacement);
                        RequireWrittenNormal(original.Normal, prepared.Normal);
                        _normal = Math.Max(_normal, ModelGltfHierarchyDirections.Enclose(proof.LinearMap, source, vertex, output, token));
                    }
                }
                Require(_position, .0005 * plan.Options.Scale, "output-position displacement");
                Require(_normal, ModelGltfHierarchyDirections.MaximumDegrees, "normal direction (degrees)");
                if (!double.IsFinite(_length)) throw new NotSupportedException("Static Granny 2 source normal length has no finite bound.");
            }
        }

        /// <summary>Publishes three independent completed rows without claiming that bounded angles preserve raw lighting amplitude.</summary>
        internal IReadOnlyList<ModelFidelityRow> Rows()
        {
            var target = new SceneElementRef(SceneElementKind.Document);
            return Array.AsReadOnly(new[]
            {
                new ModelFidelityRow(target, "transform/granny2-static-position", ModelFidelityOutcome.Approximated,
                    "granny2.static-position", "Every retained static placement uses the actual published source rest worlds/palettes and final written positions/weights. Raw four-byte skinning retains its qualified paired Float32 source arithmetic; ordinary skinning retains its ordered binary64 source arithmetic. Destination hierarchy, inverse binds and point arithmetic use the declared binary32 profile, including fused subsets and FTZ/DAZ. No animation, morph or arbitrary engine claim is made.",
                    new ModelFidelityBounds("complete static output-position displacement", "output-coordinate units", .0005 * plan.Options.Scale, _position)),
                new ModelFidelityRow(target, "transform/granny2-static-normal", ModelFidelityOutcome.Approximated,
                    "granny2.static-normal", $"Every retained authored normal is compared with its actual prepared local normal. Raw skin source normals are completed forward Float32 stores before ideal output conversion. Destination normals use {SceneDirectionTransportCertificate.DestinationRuntimeProfile}; singular, ill-conditioned and undefined destination directions are refused. No tangent, arbitrary inverse/rsqrt, lighting or pixel equivalence is claimed.",
                    new ModelFidelityBounds("complete static normal direction", "degrees", ModelGltfHierarchyDirections.MaximumDegrees, _normal)),
                new ModelFidelityRow(target, "transform/granny2-static-normal-length",
                    _length > 0 ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Converted,
                    "granny2.static-normal-length", "Ordinary destination normal evaluation normalizes direction. The bound separately records the largest original raw forward document-space normal length-to-unit change, including outward enclosure slack; ideal output conversion does not rewrite that source amplitude. Raw amplitude has no equivalent standard runtime carrier, and this row establishes no lighting or pixel equivalence.",
                    new ModelFidelityBounds("raw source document-space normal length versus unit length", "length", 0, _length))
            });
        }
    }

    /// <summary>Compares an actual completed rigid source point with destination-only reference/error evidence.</summary>
    private static double StoredPointDifference(Vector3 source, SceneHierarchyPositionError destination, SceneHierarchyOutputTransform output)
    {
        if (!float.IsFinite(source.X) || !float.IsFinite(source.Y) || !float.IsFinite(source.Z))
            throw new NotSupportedException("Static Granny 2 rigid source point is not finite.");
        Span<double> errors = stackalloc double[3];
        double maximum = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var actual = output.IdealSourceTransform.Components[12 + axis];
            for (var component = 0; component < 3; component++)
                actual += Bound.Exact(source[component]) * output.IdealSourceTransform.Components[component * 4 + axis];
            var difference = (actual - destination.ReferencePosition[axis]).Magnitude();
            errors[axis] = (Bound.Exact(difference) + Bound.Exact(destination.DestinationErrors[axis])).High;
            maximum = Math.Max(maximum, errors[axis]);
        }
        if (!double.IsFinite(maximum)) throw new NotSupportedException("Static Granny 2 rigid displacement is not finite.");
        if (!(maximum > 0)) return 0;
        var sum = Bound.Exact(0);
        foreach (var error in errors) sum += (Bound.Exact(error) / Bound.Exact(maximum)).Square();
        return (sum.Sqrt() * Bound.Exact(maximum)).High;
    }

    /// <summary>Requires the exact normal storage profile used by the existing ordinary direction certificate.</summary>
    private static void RequireWrittenNormal(Vector3 original, Vector3 written)
    {
        if (!SameVector(ModelGltfDirectionStorage.Normal(original), written))
            throw new NotSupportedException("An ordinary final normal differs from its certified written normalization.");
    }

    /// <summary>Checks unchanged Float32 vector storage without introducing an equality tolerance or losing signed zero.</summary>
    private static bool SameVector(Vector3 first, Vector3 last) =>
        BitConverter.SingleToInt32Bits(first.X) == BitConverter.SingleToInt32Bits(last.X) &&
        BitConverter.SingleToInt32Bits(first.Y) == BitConverter.SingleToInt32Bits(last.Y) &&
        BitConverter.SingleToInt32Bits(first.Z) == BitConverter.SingleToInt32Bits(last.Z);

    /// <summary>Rejects nonfinite or excessive complete maxima without weakening the writer's fixed allowances.</summary>
    private static void Require(double error, double limit, string domain)
    {
        if (!double.IsFinite(error) || error > limit)
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Static Granny 2 {domain} exceeds its complete allowance: {error:R} > {limit:R}."));
    }
}
