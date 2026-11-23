// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Which nodes the package's importer shows under a layer selection, as its layer collections decide.</summary>
/// <remarks>
///     <para>
///         This restates the importer's rule (<c>_layer_visibility</c>, <c>_enclosing_set</c>, <c>_nearest_membership</c>
///         and <c>_make_layer_collections</c> in <c>import_model.py</c>). The importer creates every node, whatever scene
///         lists
///         it, in one Blender scene. Each layer set becomes a collection, visible when the selection shows the set:
///         Default and
///         All show the default-on sets, Explicit exactly the selected identities (ordinal). A set's collection is linked
///         under
///         the collection of its enclosing set, the lowest-numbered other set listing the nearest proper ancestor of the
///         set's
///         first member, unless the chain of enclosing sets loops, when it is linked under the scene collection. A node's
///         objects
///         move into the collections of the sets listing the node itself or, when none does, its nearest listed ancestor;
///         a node
///         no set reaches stays in the scene collection.
///     </para>
///     <para>
///         Blender shows an object when at least one collection holding it is visible together with every collection
///         enclosing that one, since a hidden collection hides its child collections.
///     </para>
/// </remarks>
internal static class BlendLayerVisibility
{
    /// <summary>Marks the nodes whose objects the importer shows under a layer selection.</summary>
    /// <param name="document">The document; a node claimed by two parents takes the first (the manifest refuses it).</param>
    /// <param name="selection">The conversion's layer selection.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>One flag per node index; every flag is set when the document declares no layer set.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    internal static bool[] ShownNodes(ModelDocument document, ModelLayerSelection selection, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selection);
        var count = document.Nodes.Count;
        var shown = new bool[count];
        Array.Fill(shown, true);
        var sets = document.LayerSets;
        if (sets.Count == 0)
        {
            return shown;
        }

        var parents = new int[count];
        Array.Fill(parents, -1);
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[index].Children)
            {
                if ((uint)child < (uint)count && parents[child] < 0)
                {
                    parents[child] = index;
                }
            }
        }

        var membership = new List<int>?[count];
        for (var set = 0; set < sets.Count; set++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var member in sets[set].Members)
            {
                if ((uint)member >= (uint)count)
                {
                    continue;
                }

                var owners = membership[member] ??= new List<int>();
                if (!owners.Contains(set))
                {
                    owners.Add(set);
                }
            }
        }

        var enclosing = Enclosing(sets, parents, membership);
        var linked = new int[sets.Count];
        for (var set = 0; set < sets.Count; set++)
        {
            linked[set] = LinkedUnder(set, enclosing, token);
        }

        var effective = new bool[sets.Count];
        for (var set = 0; set < sets.Count; set++)
        {
            token.ThrowIfCancellationRequested();
            var visible = true;
            var steps = 0;
            for (var current = set; current >= 0 && visible && steps <= sets.Count; current = linked[current], steps++)
            {
                visible = Selected(sets[current], selection);
            }

            effective[set] = visible;
        }

        for (var node = 0; node < count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (Nearest(node, parents, membership) is not { } owners)
            {
                continue;
            }

            var any = false;
            foreach (var owner in owners)
            {
                any |= effective[owner];
            }

            shown[node] = any;
        }

        return shown;
    }

    /// <summary>Whether the selection shows one set's own collection (<c>_layer_visibility</c>).</summary>
    /// <param name="set">The layer set.</param>
    /// <param name="selection">The conversion's layer selection.</param>
    /// <returns>For Explicit, whether its identity is selected; otherwise its default choice.</returns>
    private static bool Selected(SceneLayerSet set, ModelLayerSelection selection)
    {
        if (selection.Mode != ModelLayerSelectionMode.Explicit)
        {
            return set.DefaultOn;
        }

        foreach (var id in selection.Ids)
        {
            if (string.Equals(id, set.Id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every set's enclosing set (<c>_enclosing_set</c>), or -1 for none.</summary>
    /// <param name="sets">The document's layer sets.</param>
    /// <param name="parents">Each node's parent, or -1.</param>
    /// <param name="membership">The sets listing each node, in set order, or null.</param>
    /// <returns>One entry per set.</returns>
    private static int[] Enclosing(IReadOnlyList<SceneLayerSet> sets, int[] parents, List<int>?[] membership)
    {
        var enclosing = new int[sets.Count];
        for (var set = 0; set < sets.Count; set++)
        {
            enclosing[set] = -1;
            var members = sets[set].Members;
            if (members.Count == 0 || (uint)members[0] >= (uint)parents.Length)
            {
                continue;
            }

            var parent = parents[members[0]];
            for (var steps = 0; parent >= 0 && steps <= parents.Length && enclosing[set] < 0; steps++)
            {
                if (membership[parent] is { } owners)
                {
                    foreach (var owner in owners)
                    {
                        if (owner == set)
                        {
                            continue;
                        }

                        enclosing[set] = owner;
                        break;
                    }
                }

                parent = parents[parent];
            }
        }

        return enclosing;
    }

    /// <summary>The set whose collection one set's collection is linked under, or -1 for the scene collection.</summary>
    /// <param name="set">The set.</param>
    /// <param name="enclosing">Every set's enclosing set.</param>
    /// <param name="token">Cancels the walk.</param>
    /// <returns>
    ///     Its enclosing set when the chain of enclosing sets from it ends; -1 when it has none or the chain
    ///     loops.
    /// </returns>
    private static int LinkedUnder(int set, int[] enclosing, CancellationToken token)
    {
        var seen = new HashSet<int> { set };
        var parent = enclosing[set];
        while (parent >= 0 && seen.Add(parent))
        {
            token.ThrowIfCancellationRequested();
            parent = enclosing[parent];
        }

        return parent < 0 ? enclosing[set] : -1;
    }

    /// <summary>
    ///     The sets listing a node or its nearest listed ancestor (<c>_nearest_membership</c>), or null for
    ///     none.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="parents">Each node's parent, or -1.</param>
    /// <param name="membership">The sets listing each node, or null.</param>
    /// <returns>The owning sets, or null when no set reaches the node.</returns>
    private static List<int>? Nearest(int node, int[] parents, List<int>?[] membership)
    {
        var index = node;
        for (var steps = 0; index >= 0 && steps <= parents.Length; steps++)
        {
            if (membership[index] is { } owners)
            {
                return owners;
            }

            index = parents[index];
        }

        return null;
    }
}
