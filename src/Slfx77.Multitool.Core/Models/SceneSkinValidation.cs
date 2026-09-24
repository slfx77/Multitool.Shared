using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Validates skin palettes and vertex domains without pruning influences or rebuilding bind poses.</summary>
internal static class SceneSkinValidation
{
    /// <summary>Checks each palette and primitive once, then validates instance and scene bindings.</summary>
    /// <param name="document">A document whose hierarchy and primitive vertex domains are already validated.</param>
    /// <param name="cancellationToken">Cancellation observed throughout palette and vertex traversal.</param>
    internal static void Validate(ModelDocument document, CancellationToken cancellationToken)
    {
        var hierarchy = new SceneHierarchyIndex(document.Nodes, cancellationToken);
        var commonRoots = new int[document.Skins.Count];
        for (var index = 0; index < document.Skins.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            commonRoots[index] = ValidatePalette(document.Skins[index], hierarchy, document.Nodes.Count, cancellationToken);
        }
        var maximumJoints = new int[document.Meshes.Count];
        var fullySkinned = new bool[document.Meshes.Count];
        for (var mesh = 0; mesh < document.Meshes.Count; mesh++)
        {
            fullySkinned[mesh] = true;
            maximumJoints[mesh] = -1;
            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (primitive.SkinInfluences is not { } influences)
                {
                    fullySkinned[mesh] = false;
                    continue;
                }
                maximumJoints[mesh] = Math.Max(maximumJoints[mesh],
                    ValidateInfluences(influences, primitive.Vertices.Count, cancellationToken));
            }
        }
        var rootBindings = new Dictionary<int, HashSet<int>>();
        for (var nodeIndex = 0; nodeIndex < document.Nodes.Count; nodeIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[nodeIndex];
            if (node.SkinIndex is not { } skin) continue;
            RequireIndex(skin, document.Skins.Count, "node skin");
            if (node.MeshIndex is not { } mesh) Fail("A skin instance must reference a mesh.");
            else
            {
                if (!fullySkinned[mesh]) Fail("Every primitive of a skin instance must provide vertex influences.");
                RequireIndex(maximumJoints[mesh], document.Skins[skin].JointNodeIndices.Count, "vertex skin joint");
            }
            var root = hierarchy.Roots[nodeIndex];
            if (!rootBindings.TryGetValue(root, out var used)) rootBindings[root] = used = [];
            used.Add(skin);
        }
        foreach (var scene in document.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roots = new HashSet<int>(scene.RootNodeIndices);
            foreach (var root in roots)
            {
                if (!rootBindings.TryGetValue(root, out var used)) continue;
                foreach (var skin in used)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!roots.Contains(commonRoots[skin])) Fail("A skin instance and its joints must belong to the same scene.");
                }
            }
        }
    }

    /// <summary>Checks exact joint identity, common ancestry and parallel inverse bind matrices.</summary>
    /// <param name="skin">The immutable source palette.</param>
    /// <param name="hierarchy">The validated hierarchy index.</param>
    /// <param name="nodeCount">The node index domain.</param>
    /// <param name="cancellationToken">Cancellation checked for every joint.</param>
    /// <returns>The common topological root containing all joints.</returns>
    private static int ValidatePalette(SceneSkin skin, SceneHierarchyIndex hierarchy, int nodeCount,
        CancellationToken cancellationToken)
    {
        if (skin.JointNodeIndices.Count == 0 || skin.JointNodeIndices.Count != skin.InverseBindMatrices.Count)
            Fail("A skin requires a nonempty joint palette and one inverse bind matrix per joint.");
        if (skin.SkeletonRootNodeIndex is { } skeleton) RequireIndex(skeleton, nodeCount, "skeleton root");
        var identities = new HashSet<int>();
        var commonRoot = -1;
        for (var index = 0; index < skin.JointNodeIndices.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var joint = skin.JointNodeIndices[index];
            RequireIndex(joint, nodeCount, "skin joint node");
            if (!identities.Add(joint)) Fail("A skin cannot repeat a joint node.");
            if (!IsFiniteAffine(skin.InverseBindMatrices[index])) Fail("Inverse bind matrices must be finite and affine.");
            if (commonRoot < 0) commonRoot = hierarchy.Roots[joint];
            else if (commonRoot != hierarchy.Roots[joint]) Fail("A skin's joints must share a common ancestor.");
            if (skin.SkeletonRootNodeIndex is { } root && !hierarchy.Contains(root, joint))
                Fail("The authored skeleton root must contain every joint.");
        }
        return commonRoot;
    }

    /// <summary>Checks owned parallel influences and normalized per-vertex weights without changing source values.</summary>
    /// <param name="influences">The ordered flattened joint and weight buffers.</param>
    /// <param name="vertexCount">The primitive's exact vertex domain.</param>
    /// <param name="cancellationToken">Cancellation observed during vertex and influence work.</param>
    /// <returns>The greatest referenced joint slot, including zero-weight slots.</returns>
    private static int ValidateInfluences(SceneSkinInfluences influences, int vertexCount,
        CancellationToken cancellationToken)
    {
        var stride = influences.InfluencesPerVertex;
        if (stride <= 0 || (long)stride * vertexCount != influences.JointIndices.Count ||
            influences.JointIndices.Count != influences.Weights.Count)
            Fail("Skin buffers must contain one complete influence vector per vertex.");
        var used = new HashSet<int>();
        var maximum = -1;
        for (var vertex = 0; vertex < vertexCount; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            used.Clear();
            double sum = 0;
            for (var influence = 0; influence < stride; influence++)
            {
                if ((influence & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                var offset = vertex * stride + influence;
                var joint = influences.JointIndices[offset];
                var weight = influences.Weights[offset];
                if (joint < 0 || !float.IsFinite(weight) || weight < 0) Fail("Skin influences require nonnegative indices and finite nonnegative weights.");
                if (weight > 0 && !used.Add(joint)) Fail("A vertex cannot contain repeated nonzero weights for one joint.");
                maximum = Math.Max(maximum, joint);
                sum += weight;
            }
            if (Math.Abs(sum - 1) > 0.0001) Fail("Each vertex's skin weights must sum to one within 0.0001 tolerance.");
        }
        return maximum;
    }
}
