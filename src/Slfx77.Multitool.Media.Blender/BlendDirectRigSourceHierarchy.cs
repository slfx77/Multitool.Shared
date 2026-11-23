// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns the static source-object forest that can accompany an independently evaluated direct armature.</summary>
internal static class BlendDirectRigSourceHierarchy
{
    /// <summary>Refuses ambiguous parents and helpers below animated joints rather than inventing a static bone attachment.</summary>
    internal static bool TryParents(ModelDocument source, IReadOnlySet<int> joints, out int[] parents,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(joints);
        token.ThrowIfCancellationRequested();
        parents = [];
        if (source.Nodes.Count is < 1 or > 65536)
        {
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
                    return false;
                }
                parents[child] = index;
            }
        }
        var pending = new Queue<int>();
        for (var index = 0; index < parents.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!joints.Contains(index) && parents[index] >= 0 && joints.Contains(parents[index]))
            {
                return false;
            }
            if (parents[index] < 0)
            {
                pending.Enqueue(index);
            }
        }
        var visited = 0;
        while (pending.TryDequeue(out var index))
        {
            token.ThrowIfCancellationRequested();
            visited++;
            foreach (var child in source.Nodes[index].Children)
            {
                pending.Enqueue(child);
            }
        }
        return visited == source.Nodes.Count;
    }
}
