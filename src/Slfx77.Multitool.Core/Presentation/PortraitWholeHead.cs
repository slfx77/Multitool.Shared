// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Finds the whole head of a head node: the node, every node below it and every sibling bound at its own place.
/// </summary>
/// <remarks>
///     A jaw, a tongue or a mouth hangs from the head in the hierarchy, and a shell over the head, such as a flame, is a
///     sibling bound where the head is; a portrait holds them all. A sibling bound elsewhere, such as hair hanging from
///     the hips, is not part of the head. Stitched corners are not followed: a head mesh is stitched to its chest, and
///     the torso would join every head. Node visibility is not consulted.
/// </remarks>
internal static class PortraitWholeHead
{
    /// <summary>Reads one parent per document node from the caller's hierarchy or from the document's own.</summary>
    /// <param name="document">The posed document.</param>
    /// <param name="nodeParents">
    ///     One parent node per document node, minus one for a root; or null to read the document's children lists, where
    ///     a node listed under two parents keeps the first.
    /// </param>
    /// <param name="parents">On success, a new array of one parent per document node, minus one for a root.</param>
    /// <param name="cancellationToken">Cancellation checked once per node.</param>
    /// <returns>
    ///     False when the supplied list's count differs from the document's node count or an entry is outside minus one
    ///     through the count.
    /// </returns>
    internal static bool TryReadParents(ModelDocument document, IReadOnlyList<int>? nodeParents, out int[] parents,
        CancellationToken cancellationToken)
    {
        var count = document.Nodes.Count;
        parents = [];
        if (nodeParents is not null && nodeParents.Count != count)
        {
            return false;
        }

        var read = new int[count];
        Array.Fill(read, -1);
        for (var node = 0; node < count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (nodeParents is not null)
            {
                var parent = nodeParents[node];
                if (parent < -1 || parent >= count)
                {
                    return false;
                }

                read[node] = parent;
                continue;
            }

            foreach (var child in document.Nodes[node].Children)
            {
                if ((uint)child < (uint)count && child != node && read[child] < 0)
                {
                    read[child] = node;
                }
            }
        }

        parents = read;
        return true;
    }

    /// <summary>Collects the whole head: the head, its descendants and its twins.</summary>
    /// <param name="document">The posed document, whose skins and rest transforms tell where a node is bound.</param>
    /// <param name="parents">One parent per document node, minus one for a root (<see cref="TryReadParents" />).</param>
    /// <param name="head">The validated head node.</param>
    /// <param name="cancellationToken">Cancellation checked once per collected node.</param>
    /// <returns>The distinct nodes of the whole head, the head included.</returns>
    /// <remarks>
    ///     Descendants are every node reached from the head through the parents; each is visited once, so a cycle ends.
    ///     Twins are the head's siblings bound at its place (<see cref="AddTwins" />); their own descendants are not
    ///     added. Time and storage are O(nodes + skin joints).
    /// </remarks>
    internal static HashSet<int> Collect(ModelDocument document, int[] parents, int head,
        CancellationToken cancellationToken)
    {
        // Each node's children as a singly linked list in node order: first[p] is p's first child, next[n] the child
        // listed after n.
        var count = parents.Length;
        var first = new int[count];
        var next = new int[count];
        Array.Fill(first, -1);
        for (var node = count - 1; node >= 0; node--)
        {
            var parent = parents[node];
            if (parent >= 0)
            {
                next[node] = first[parent];
                first[parent] = node;
            }
        }

        var whole = new HashSet<int> { head };
        var pending = new Stack<int>();
        pending.Push(head);
        while (pending.Count != 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var child = first[pending.Pop()]; child >= 0; child = next[child])
            {
                if (whole.Add(child))
                {
                    pending.Push(child);
                }
            }
        }

        AddTwins(document, parents, head, whole);
        return whole;
    }

    /// <summary>Adds every other child of the head's parent that is bound at the head's place.</summary>
    /// <param name="document">The posed document.</param>
    /// <param name="parents">One parent per document node.</param>
    /// <param name="head">The head node.</param>
    /// <param name="whole">The whole head being collected.</param>
    /// <remarks>
    ///     A head that is a joint of a skin with inverse binds has as twins the joints of that skin with an equal inverse
    ///     bind matrix. Any other head has as twins the nodes with an equal rest local transform. A root has no twins:
    ///     a flat skeleton tells no place, and every node a root says that nothing is related.
    /// </remarks>
    private static void AddTwins(ModelDocument document, int[] parents, int head, HashSet<int> whole)
    {
        var parent = parents[head];
        if (parent < 0)
        {
            return;
        }

        var bound = false;
        foreach (var skin in document.Skins)
        {
            var joints = skin.JointNodeIndices;
            var binds = skin.InverseBindMatrices;
            if (skin.BindMode != SceneSkinBindMode.InverseBind || binds.Count != joints.Count)
            {
                continue;
            }

            for (var slot = 0; slot < joints.Count; slot++)
            {
                if (joints[slot] != head)
                {
                    continue;
                }

                bound = true;
                for (var other = 0; other < joints.Count; other++)
                {
                    var node = joints[other];
                    if (node != head && (uint)node < (uint)parents.Length && parents[node] == parent &&
                        binds[other] == binds[slot])
                    {
                        whole.Add(node);
                    }
                }
            }
        }

        if (bound)
        {
            return;
        }

        var rest = document.Nodes[head].LocalTransform;
        for (var node = 0; node < parents.Length; node++)
        {
            if (node != head && parents[node] == parent && document.Nodes[node].LocalTransform == rest)
            {
                whole.Add(node);
            }
        }
    }
}
