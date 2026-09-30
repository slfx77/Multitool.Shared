using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Restores exact authored matrices that standard glTF cannot express through the pinned graph library.</summary>
internal static class GlbNativeNodeReader
{
    /// <summary>Applies native rest matrices while preserving declared components used by standard transform channels.</summary>
    /// <param name="context">The admitted original graph and aggregate allocation budget.</param>
    /// <param name="nodes">Standard nodes with their original bindings and typed presentation.</param>
    /// <param name="animations">Restored animation clips whose matrix target indices refer to these nodes.</param>
    /// <returns>The original collection when unchanged, otherwise immutable replacement nodes in the same order.</returns>
    /// <exception cref="InvalidDataException">
    ///     Overrides conflict with standard transforms or contain invalid
    ///     identities/components.
    /// </exception>
    internal static IReadOnlyList<SceneNode> Apply(GlbImportContext context, IReadOnlyList<SceneNode> nodes,
        IReadOnlyList<SceneAnimation> animations)
    {
        var overrides = new Dictionary<int, Matrix4x4>();
        if (GlbNativeMetadata.TryRead(context.Root, "multitoolNodeMatrices", context, out var protocol))
        {
            RequireFields(protocol, "version", "nodes");
            var entries = protocol.GetProperty("nodes");
            if (entries.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("Native node matrices require an array.");
            context.Budget.Add(checked(entries.GetArrayLength() * 128L));
            foreach (var entry in entries.EnumerateArray())
            {
                context.Check();
                RequireFields(entry, "node", "matrix");
                var index = entry.GetProperty("node").GetInt32();
                if ((uint)index >= (uint)nodes.Count || overrides.ContainsKey(index))
                    throw new InvalidDataException("Native rest matrix has an invalid or duplicate node identity.");
                var original = context.Root.GetProperty("nodes")[index];
                if (original.TryGetProperty("matrix", out _) || original.TryGetProperty("translation", out _) ||
                    original.TryGetProperty("rotation", out _) || original.TryGetProperty("scale", out _))
                    throw new InvalidDataException(
                        "A native rest matrix conflicts with an authored standard node transform.");
                overrides.Add(index, Matrix(entry.GetProperty("matrix")));
            }
        }

        HashSet<int>? componentTargets = null;
        if (animations.Any(static animation => animation.MatrixTracks.Count != 0))
        {
            componentTargets = new HashSet<int>();
            foreach (var animation in animations)
            {
                foreach (var nodeIndex in animation.TransformTracks.Select(static track => track.NodeIndex))
                {
                    context.Check();
                    if (componentTargets.Contains(nodeIndex)) continue;
                    context.Budget.Add(64);
                    componentTargets.Add(nodeIndex);
                }
            }
        }

        foreach (var animation in animations)
        {
            foreach (var nodeIndex in animation.MatrixTracks.Select(static track => track.NodeIndex))
            {
                context.Check();
                if ((uint)nodeIndex >= (uint)nodes.Count)
                    throw new InvalidDataException("Native matrix animation targets an absent node.");
                if (overrides.ContainsKey(nodeIndex)) continue;
                var original = context.Root.GetProperty("nodes")[nodeIndex];
                // Standard glTF component channels include the format's identity defaults when explicit default
                // fields were omitted by serialization. Retain those already-read components; never decompose
                // a raw/native matrix to manufacture them merely because another clip contains a matrix track.
                if (nodes[nodeIndex].LocalTrs is not null &&
                    (componentTargets?.Contains(nodeIndex) == true || original.TryGetProperty("translation", out _) ||
                     original.TryGetProperty("rotation", out _) || original.TryGetProperty("scale", out _)))
                    continue;
                context.Budget.Add(128);
                overrides.Add(nodeIndex, nodes[nodeIndex].LocalTransform);
            }
        }

        if (overrides.Count == 0) return nodes;
        context.Budget.Add(checked(nodes.Count * 8L));
        var result = nodes.ToArray();
        foreach (var (index, transform) in overrides)
        {
            context.Check();
            var node = nodes[index];
            context.Budget.Add(checked(192L + node.Children.Count * 4L + (node.MorphWeights?.Count ?? 0) * 4L));
            result[index] = new SceneNode(node.Name, transform, node.Children, node.MeshIndex, node.ExtrasJson,
                node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance
            };
        }

        return result;
    }

    /// <summary>Declines unknown rest-matrix semantics instead of interpreting a partial declaration.</summary>
    private static void RequireFields(JsonElement owner, string first, string second)
    {
        foreach (var name in owner.EnumerateObject().Select(static member => member.Name))
        {
            if (name == first || name == second) continue;
            throw new NotSupportedException($"Native GLB rest-matrix field '{name}' is not supported.");
        }
    }

    /// <summary>Copies all sixteen finite source components without decomposing shear or singular scale.</summary>
    /// <param name="array">Exactly sixteen row-vector affine matrix components.</param>
    /// <returns>The exact full matrix; final scene validation checks its affine domain.</returns>
    private static Matrix4x4 Matrix(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != 16)
            throw new InvalidDataException("A native rest matrix requires sixteen components.");
        Span<float> values = stackalloc float[16];
        for (var index = 0; index < values.Length; index++)
        {
            if (!array[index].TryGetSingle(out var value) || !float.IsFinite(value))
                throw new InvalidDataException("A native rest matrix requires finite numeric components.");
            values[index] = value;
        }

        return new Matrix4x4(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7],
            values[8], values[9], values[10], values[11], values[12], values[13], values[14], values[15]);
    }
}
