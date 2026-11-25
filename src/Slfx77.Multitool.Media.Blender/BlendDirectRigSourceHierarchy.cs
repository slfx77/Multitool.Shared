// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns the static source-object forest that can accompany an independently evaluated direct armature.</summary>
internal static class BlendDirectRigSourceHierarchy
{
    /// <summary>Refuses ambiguous parents and helpers below animated joints rather than inventing a static bone attachment.</summary>
    /// <remarks>
    ///     The identity split nodes of a Granny 1 rig are not such helpers: they are folded into the child bone
    ///     (<see cref="BlendDirectRigTransparentNodes" />). Every other nonjoint node below a joint refuses.
    /// </remarks>
    internal static bool TryParents(ModelDocument source, IReadOnlySet<int> joints, out int[] parents,
        CancellationToken token)
    {
        return TryParents(source, joints, out parents, out _, out _, token);
    }

    /// <summary>Builds the source parents and names the folded split nodes, or states why the forest is refused.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="joints">Every skin joint of the source.</param>
    /// <param name="parents">The parent of every node, -1 for a root; empty when the node domain is refused.</param>
    /// <param name="folded">
    ///     For each node, whether it is an identity split node folded between Granny 1 joints; empty on refusal.
    /// </param>
    /// <param name="refusal">Null on success, otherwise why the forest cannot accompany a direct armature.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>Whether the forest is unambiguous and every nonjoint node below a joint folds.</returns>
    internal static bool TryParents(ModelDocument source, IReadOnlySet<int> joints, out int[] parents,
        out bool[] folded, out string? refusal, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(joints);
        token.ThrowIfCancellationRequested();
        parents = [];
        folded = [];
        if (source.Nodes.Count is < 1 or > 65536)
        {
            refusal = "The direct route needs 1 through 65,536 source nodes.";
            return false;
        }

        parents = Enumerable.Repeat(-1, source.Nodes.Count).ToArray();
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in source.Nodes[index].Children)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)child >= (uint)parents.Length || parents[child] >= 0)
                {
                    refusal = "A source node names an absent child or a child another node already holds.";
                    return false;
                }

                parents[child] = index;
            }
        }

        var pending = new Queue<int>();
        for (var index = 0; index < parents.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (parents[index] < 0)
            {
                pending.Enqueue(index);
            }
        }

        // Breadth-first from the roots, so every node follows its parent; a node on a cycle is never reached.
        var order = new List<int>(parents.Length);
        while (pending.TryDequeue(out var index))
        {
            token.ThrowIfCancellationRequested();
            order.Add(index);
            foreach (var child in source.Nodes[index].Children)
            {
                pending.Enqueue(child);
            }
        }

        if (order.Count != source.Nodes.Count)
        {
            refusal = "The source node parents contain a cycle.";
            return false;
        }

        var marks = BlendDirectRigTransparentNodes.Find(source, joints, parents, order, out refusal, token);
        if (marks is null)
        {
            return false;
        }

        folded = marks;
        return true;
    }
}
