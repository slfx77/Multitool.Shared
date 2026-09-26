// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Qualifies the exact bind and weight profile used by native animated Blender armatures.</summary>
internal sealed class BlendAnimationSkinAdmission
{
    private readonly HashSet<int> jointAncestors;
    private readonly string? reason;

    /// <summary>Retains one document scan for reuse across all of its animation clips.</summary>
    private BlendAnimationSkinAdmission(HashSet<int> jointAncestors, string? reason)
    {
        this.jointAncestors = jointAncestors;
        this.reason = reason;
    }

    /// <summary>Scans bindings and complete influence lanes once, without normalizing or pruning source weights.</summary>
    /// <param name="document">The structurally validated scene.</param>
    /// <param name="token">Cancels node, joint and vertex traversal.</param>
    /// <returns>A reusable document qualification, including the first unsupported bind behavior.</returns>
    internal static BlendAnimationSkinAdmission Create(ModelDocument document, CancellationToken token)
    {
        var ancestors = new HashSet<int>();
        if (document.Skins.Count == 0 || document.Animations.Count == 0) return new(ancestors, null);
        var parents = new int[document.Nodes.Count];
        Array.Fill(parents, -1);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[index].Children) parents[child] = index;
        }
        for (var index = 0; index < document.Skins.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var skin = document.Skins[index];
            if (skin.JointNodeIndices.Count > 65_536)
                return new(ancestors, "Animated Blender skins exceed the bounded joint palette domain.");
            if (skin.BindMode == SceneSkinBindMode.InverseBind)
                foreach (var bind in skin.InverseBindMatrices)
                {
                    token.ThrowIfCancellationRequested();
                    if (!BlendBindAnalysis.IsRigid(bind))
                        return new(ancestors, "Animated Blender skins require exact rigid inverse binds; affine helpers and rest-only projections remain unsupported.");
                }
            foreach (var joint in skin.JointNodeIndices)
                for (var node = joint; node >= 0 && ancestors.Add(node); node = parents[node])
                {
                    token.ThrowIfCancellationRequested();
                    var source = document.Nodes[node];
                    if (source.LocalTrs is not { } trs || trs.Scale != Vector3.One ||
                        source.Billboard is not null || source.Presentation is not null)
                        return new(ancestors, "Animated Blender joint ancestry requires authored TRS with unit rest scale and no camera-dependent presentation.");
                }
        }
        var checkedMeshes = new HashSet<int>();
        foreach (var node in document.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.SkinIndex is null || node.MeshIndex is not { } mesh || !checkedMeshes.Add(mesh)) continue;
            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                if (primitive.PointIndices is not null)
                    return new(ancestors, "Animated Blender point welding requires a complete skin-influence correspondence proof.");
                if (primitive.SkinInfluences is not { } influences)
                    return new(ancestors, "Animated Blender skinned primitives require explicit normalized influence lanes.");
                if (influences.InfluencesPerVertex > 65_536 || influences.Weights.Count > 32L * 1024 * 1024)
                    return new(ancestors, "Animated Blender influence streams exceed the bounded numeric domain.");
                var joints = new HashSet<int>();
                for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
                {
                    token.ThrowIfCancellationRequested();
                    joints.Clear();
                    double sum = 0;
                    for (var lane = 0; lane < influences.InfluencesPerVertex; lane++)
                    {
                        if ((lane & 1023) == 0) token.ThrowIfCancellationRequested();
                        var offset = vertex * influences.InfluencesPerVertex + lane;
                        var weight = influences.Weights[offset];
                        if (weight < 0 || weight > 1 || weight > 0 && !joints.Add(influences.JointIndices[offset]))
                            return new(ancestors, "Animated Blender weights cannot require clamping or repeated positive joint contributions.");
                        sum += weight;
                    }
#pragma warning disable S1244 // Exact sum prevents admitting implicit destination weight normalization.
                    if (sum != 1)
                        return new(ancestors, "Animated Blender weights must sum exactly to one; source weights are never silently normalized.");
#pragma warning restore S1244
                }
            }
        }
        return new(ancestors, null);
    }

    /// <summary>Rejects scale channels on joint ancestry until inherited nonrigid pose behavior is qualified.</summary>
    /// <param name="clip">The source clip, including constant and undriven declarations.</param>
    /// <returns>The first unsupported document or pose feature, or null for the exact profile.</returns>
    internal string? Unsupported(SceneAnimation clip)
    {
        if (reason is not null) return reason;
        return clip.TransformTracks.Any(track => track.Property == SceneTransformProperty.Scale &&
            track.State != SceneAnimationChannelState.NotDriven && jointAncestors.Contains(track.NodeIndex))
            ? "Scale animation on Blender joint ancestry requires separate inherited-pose qualification." : null;
    }
}
