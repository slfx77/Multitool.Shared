// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Validates the source and written geometry addressed by each rest or animation measurement.</summary>
internal static class ModelGltfGranny2GeometrySelection
{
    /// <summary>Collects the exact layer-selected forest while retaining source node identities.</summary>
    internal static HashSet<int> Selected(ModelGlbPlan plan, CancellationToken token)
    {
        if (plan.Layers.Nodes.Count != plan.Document.Nodes.Count)
        {
            throw new NotSupportedException("Static Granny 2 layer decisions do not match the source node domain.");
        }

        var result = new HashSet<int>();
        var pending = new Stack<int>();
        foreach (var scene in plan.Layers.Scenes)
        foreach (var root in scene.RootNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            if (result.Add(root))
            {
                pending.Push(root);
            }
        }

        while (pending.TryPop(out var node))
        {
            token.ThrowIfCancellationRequested();
            if ((uint)node >= (uint)plan.Document.Nodes.Count)
            {
                throw new NotSupportedException("A retained static Granny 2 node is outside the source domain.");
            }

            foreach (var child in plan.Layers.Nodes[node].Children.Where(result.Add))
            {
                pending.Push(child);
            }
        }

        return result;
    }

    /// <summary>Checks that source, candidate and retained selected edges describe the same original parent relationships.</summary>
    internal static int?[] Parents(ModelGlbPlan plan, ModelDocument candidate, HashSet<int> selected,
        CancellationToken token)
    {
        var parents = new int?[plan.Document.Nodes.Count];
        var retained = new int?[parents.Length];
        for (var node = 0; node < parents.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            var source = plan.Document.Nodes[node];
            var destination = candidate.Nodes[node];
            if (!source.Children.SequenceEqual(destination.Children) || source.SkinIndex != destination.SkinIndex)
            {
                throw new NotSupportedException(
                    "Static Granny 2 candidate changed original hierarchy or skin identities.");
            }

            foreach (var child in source.Children)
            {
                parents[child] = node;
            }

            if (!selected.Contains(node))
            {
                continue;
            }

            if (source.Billboard is not null || source.Presentation is not null)
            {
                throw new NotSupportedException(
                    "Static Granny 2 presentation requires separate camera-dependent evidence.");
            }

            foreach (var child in plan.Layers.Nodes[node].Children)
            {
                retained[child] = node;
            }
        }

        foreach (var node in selected)
        {
            if (parents[node] != retained[node])
            {
                throw new NotSupportedException("Static Granny 2 selected hierarchy reparenting has no certificate.");
            }
        }

        return parents;
    }

    /// <summary>Checks draw correspondence and existing complete-work ceilings before pose and palette allocation.</summary>
    internal static void Preflight(ModelGlbPlan plan, ModelDocument derived, HashSet<int> selected,
        CancellationToken token,
        out ModelGltfHierarchyWorkBudget budget)
    {
        var source = plan.Document;
        var candidate = plan.Granny2StaticDestination!;
        if (plan.Draw.NodeMeshIndices.Count != source.Nodes.Count || derived.Nodes.Count < source.Nodes.Count ||
            candidate.Skins.Count != source.Skins.Count)
        {
            throw new NotSupportedException(
                "Static Granny 2 output domains do not retain original node and skin identities.");
        }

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
            {
                throw new NotSupportedException(
                    "Static Granny 2 drawn placement no longer matches the prepared geometry.");
            }

            // Reflected-face preparation may append an index-reversed mesh variant for this exact placement.
            var prepared = derived.Meshes[preparedMesh];
            if (prepared.Primitives.Count != plan.Draw.KeptPrimitiveIndices[mesh].Count)
            {
                throw new NotSupportedException(
                    "Static Granny 2 primitive ordinals changed during geometry preparation.");
            }

            foreach (var index in plan.Draw.KeptPrimitiveIndices[mesh])
            {
                token.ThrowIfCancellationRequested();
                var primitive = source.Meshes[mesh].Primitives[index];
                if (primitive.MorphTargets.Count != 0 || primitive.Tangents is not null ||
                    primitive.NormalMode != SceneNormalMode.Vertex)
                {
                    throw new NotSupportedException(
                        "Static Granny 2 evidence requires authored vertex normals without morphs or tangents.");
                }

                vertices += primitive.Vertices.Count;
                if (vertices > ModelGltfHierarchyProof.MaximumVertexVisits)
                {
                    throw new NotSupportedException(
                        "Static Granny 2 geometry scanning exceeds 33,554,432 vertex visits.");
                }

                if (original.SkinIndex is not null)
                {
                    var skin = primitive.SkinInfluences ??
                               throw new NotSupportedException("A drawn skin has no original influence stream.");
                    if (skin.InfluencesPerVertex > SceneSkinPositionCertificate.MaximumInfluences)
                    {
                        throw new NotSupportedException(
                            "Static Granny 2 skin evidence exceeds 65,536 influences per vertex.");
                    }

                    influences += skin.Weights.Count;
                }
                else if (primitive.SkinInfluences is not null)
                {
                    throw new NotSupportedException("A drawn influence stream has no source skin binding.");
                }
            }

            if (original.SkinIndex is not { } skinIndex)
            {
                continue;
            }

            var writtenSkinIndex = derived.Nodes[node].SkinIndex!.Value;
            if (writtenSkins.TryGetValue(skinIndex, out var previous) && previous != writtenSkinIndex)
            {
                throw new NotSupportedException(
                    "One original static Granny 2 skin maps to differing prepared palettes.");
            }

            writtenSkins[skinIndex] = writtenSkinIndex;
            if (!skins.Add(skinIndex))
            {
                continue;
            }

            var sourceSkin = source.Skins[skinIndex];
            var targetSkin = candidate.Skins[skinIndex];
            if (!sourceSkin.JointNodeIndices.SequenceEqual(targetSkin.JointNodeIndices))
            {
                throw new NotSupportedException("Static Granny 2 candidate changed its original joint palette order.");
            }

            RequireWrittenSkin(sourceSkin, derived.Skins[writtenSkinIndex], token);
            joints += sourceSkin.JointNodeIndices.Count;
        }

        budget = new ModelGltfHierarchyWorkBudget(source.Nodes.Count, joints, influences, vertices);
        budget.RequireNext();
    }

    /// <summary>Checks compacted destination skin identity while admitting explicit identity binds for joint-local sources.</summary>
    private static void RequireWrittenSkin(SceneSkin source, SceneSkin written, CancellationToken token)
    {
        if (!source.JointNodeIndices.SequenceEqual(written.JointNodeIndices) ||
            written.InverseBindMatrices.Count != source.JointNodeIndices.Count)
        {
            throw new NotSupportedException(
                "Static Granny 2 output changed the joint palette or inverse-bind cardinality.");
        }

        for (var joint = 0; joint < source.JointNodeIndices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var expected = source.BindMode == SceneSkinBindMode.JointLocalIdentity &&
                           source.InverseBindMatrices.Count == 0
                ? Matrix4x4.Identity
                : source.InverseBindMatrices[joint];
            if (expected != written.InverseBindMatrices[joint])
            {
                throw new NotSupportedException("Static Granny 2 output changed an authored inverse bind.");
            }
        }
    }
}
