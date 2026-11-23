using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Restores exact authored matrices that standard glTF cannot express through the pinned graph library.</summary>
internal static class GlbNativeNodeReader
{
    /// <summary>Applies native rest matrices while preserving components required by transform channels or per-clip bases.</summary>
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
        var policies = new Dictionary<int, SceneWorldComposition>();
        if (GlbNativeMetadata.TryRead(context.Root, "multitoolNodeMatrices", context, out var protocol))
        {
            RequireFields(protocol, "version", "nodes");
            var version = protocol.GetProperty("version").GetInt32();
            var entries = protocol.GetProperty("nodes");
            if (entries.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("Native node matrices require an array.");
            }

            context.Budget.Add(checked(entries.GetArrayLength() * (version == 1 ? 128L : 256L)));
            foreach (var entry in entries.EnumerateArray())
            {
                context.Check();
                RequireFields(entry, "node", "matrix", version == 2 ? "worldComposition" : null);
                var index = entry.GetProperty("node").GetInt32();
                if ((uint)index >= (uint)nodes.Count || overrides.ContainsKey(index) || policies.ContainsKey(index))
                {
                    throw new InvalidDataException("Native rest matrix has an invalid or duplicate node identity.");
                }

                var hasMatrix = entry.TryGetProperty("matrix", out var matrix);
                var hasPolicy = entry.TryGetProperty("worldComposition", out var policy);
                if (!hasMatrix && (version == 1 || !hasPolicy))
                {
                    throw new InvalidDataException(
                        "A native node entry requires a matrix or an explicit version-two world-composition policy.");
                }

                if (hasMatrix)
                {
                    var original = context.Root.GetProperty("nodes")[index];
                    if (original.TryGetProperty("matrix", out _) || original.TryGetProperty("translation", out _) ||
                        original.TryGetProperty("rotation", out _) || original.TryGetProperty("scale", out _))
                    {
                        throw new InvalidDataException(
                            "A native rest matrix conflicts with an authored standard node transform.");
                    }

                    overrides.Add(index, Matrix(matrix));
                }

                if (hasPolicy)
                {
                    policies.Add(index, WorldComposition(policy));
                }
            }
        }

        HashSet<int>? componentTargets = null;
        if (animations.Any(static animation => animation.MatrixTracks.Count != 0))
        {
            componentTargets = new HashSet<int>();
            foreach (var animation in animations)
            {
                foreach (var nodeIndex in animation.TransformTracks.Select(static track => track.NodeIndex)
                             .Concat(animation.TransformBases.Select(static basis => basis.NodeIndex)))
                {
                    context.Check();
                    if (componentTargets.Contains(nodeIndex))
                    {
                        continue;
                    }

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
                {
                    throw new InvalidDataException("Native matrix animation targets an absent node.");
                }

                if (overrides.ContainsKey(nodeIndex))
                {
                    continue;
                }

                var original = context.Root.GetProperty("nodes")[nodeIndex];
                // Component channels and per-clip bases include the format's identity defaults when explicit default
                // fields were omitted by serialization. Retain those already-read components; never decompose
                // a raw/native matrix to manufacture them merely because another clip contains a matrix track.
                if (nodes[nodeIndex].LocalTrs is not null &&
                    (componentTargets?.Contains(nodeIndex) == true || original.TryGetProperty("translation", out _) ||
                     original.TryGetProperty("rotation", out _) || original.TryGetProperty("scale", out _)))
                {
                    continue;
                }

                context.Budget.Add(128);
                overrides.Add(nodeIndex, nodes[nodeIndex].LocalTransform);
            }
        }

        if (overrides.Count == 0 && policies.Count == 0)
        {
            return nodes;
        }

        context.Budget.Add(checked(nodes.Count * 8L));
        var result = nodes.ToArray();
        foreach (var (index, transform) in overrides)
        {
            context.Check();
            result[index] = Copy(nodes[index], transform,
                policies.GetValueOrDefault(index, nodes[index].WorldComposition), context);
        }

        foreach (var (index, policy) in policies)
        {
            context.Check();
            if (overrides.ContainsKey(index))
            {
                continue;
            }

            result[index] = Copy(nodes[index], null, policy, context);
        }

        return result;
    }

    /// <summary>Copies one changed node without decomposing a matrix or dropping explicitly authored components.</summary>
    /// <param name="node">The admitted source node.</param>
    /// <param name="matrix">An explicit raw matrix override, or null for a policy-only declaration.</param>
    /// <param name="policy">The qualified composition arithmetic.</param>
    /// <param name="context">Aggregate ownership accounting and cancellation.</param>
    /// <returns>An immutable node retaining all unrelated presentation and source fields.</returns>
    private static SceneNode Copy(SceneNode node, Matrix4x4? matrix, SceneWorldComposition policy,
        GlbImportContext context)
    {
        context.Check();
        if (node.RigidSkinBinding is not null && (matrix is not null || policy != node.WorldComposition))
        {
            throw new InvalidDataException(
                "A native matrix override cannot replace an explicit rigid palette binding.");
        }

        context.Budget.Add(checked(192L + node.Children.Count * 4L + (node.MorphWeights?.Count ?? 0) * 4L));
        if (node.Granny2Transform is { } granny2)
        {
            if (matrix is not null || policy != node.WorldComposition)
            {
                throw new NotSupportedException(
                    "A native matrix or legacy world policy cannot replace typed Granny 2 rest arithmetic.");
            }

            return new SceneNode(node.Name, granny2, node.Children, node.MeshIndex, node.ExtrasJson,
                node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = policy,
                RigidSkinBinding = node.RigidSkinBinding
            };
        }

        return matrix is null && node.LocalTrs is { } components
            ? new SceneNode(node.Name, components, node.Children, node.MeshIndex, node.ExtrasJson,
                node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = policy,
                RigidSkinBinding = node.RigidSkinBinding
            }
            : new SceneNode(node.Name, matrix ?? node.LocalTransform, node.Children, node.MeshIndex, node.ExtrasJson,
                node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = policy,
                RigidSkinBinding = node.RigidSkinBinding
            };
    }

    /// <summary>Admits only exact named native arithmetic policies; numeric enum coercion is not supported.</summary>
    /// <param name="value">The explicit version-two policy value.</param>
    /// <returns>The supported immutable node policy.</returns>
    /// <exception cref="InvalidDataException">The declaration is not a string.</exception>
    /// <exception cref="NotSupportedException">The named policy is unknown.</exception>
    private static SceneWorldComposition WorldComposition(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException("Native node world composition must be an exact policy name.");
        }

        return value.GetString() switch
        {
            "STANDARD" => SceneWorldComposition.Standard,
            "GRANNY1_PC53" => SceneWorldComposition.Granny1Pc53,
            _ => throw new NotSupportedException("The native node world-composition policy is unsupported.")
        };
    }

    /// <summary>Declines unknown rest-matrix semantics instead of interpreting a partial declaration.</summary>
    /// <param name="owner">The required protocol object.</param>
    /// <param name="first">The first admitted field.</param>
    /// <param name="second">The second admitted field.</param>
    /// <param name="third">An optional version-two field.</param>
    private static void RequireFields(JsonElement owner, string first, string second, string? third = null)
    {
        if (owner.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Native node metadata requires an object.");
        }

        foreach (var name in owner.EnumerateObject().Select(static member => member.Name))
        {
            if (name == first || name == second || name == third)
            {
                continue;
            }

            throw new NotSupportedException($"Native GLB rest-matrix field '{name}' is not supported.");
        }
    }

    /// <summary>Copies all sixteen finite source components without decomposing shear or singular scale.</summary>
    /// <param name="array">Exactly sixteen row-vector affine matrix components.</param>
    /// <returns>The exact full matrix; final scene validation checks its affine domain.</returns>
    private static Matrix4x4 Matrix(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != 16)
        {
            throw new InvalidDataException("A native rest matrix requires sixteen components.");
        }

        Span<float> values = stackalloc float[16];
        for (var index = 0; index < values.Length; index++)
        {
            if (!array[index].TryGetSingle(out var value) || !float.IsFinite(value))
            {
                throw new InvalidDataException("A native rest matrix requires finite numeric components.");
            }

            values[index] = value;
        }

        return new Matrix4x4(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7],
            values[8], values[9], values[10], values[11], values[12], values[13], values[14], values[15]);
    }
}
