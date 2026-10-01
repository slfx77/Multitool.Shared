// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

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
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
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
        var indices = selected.Order().ToArray();
        var compact = new Dictionary<int, int>(indices.Length);
        for (var index = 0; index < indices.Length; index++) compact.Add(indices[index], index);
        var nodes = ModelGltfWrittenHierarchyBounds.Enclose(derived, indices, null, 0, 0, output, token);
        var worlds = new Matrix4x4[indices.Length];
        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = indices[index];
            int? expectedParent = parents[original] is { } parent ? compact[parent] : null;
            if (nodes[index].ParentIndex != expectedParent)
                throw new NotSupportedException("The written helper hierarchy changed an original selected parent identity.");
            worlds[index] = pose.WorldMatrices.Span[original];
        }
        var completed = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(worlds, nodes, output, token);
        var hierarchy = new Dictionary<int, SceneHierarchyNodeError>(indices.Length);
        for (var index = 0; index < indices.Length; index++) hierarchy.Add(indices[index], completed[index]);
        var measurement = new ModelGltfGranny2StaticMeasurement(plan, derived, pose, hierarchy, output);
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
            foreach (var child in plan.Layers.Nodes[node].Children.Where(result.Add)) pending.Push(child);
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

}
