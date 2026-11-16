// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns a source-indexed visibility decision for one default or sole-layer choice.</summary>
/// <param name="Needed">Nodes retained by selected descendants or skin dependencies.</param>
/// <param name="Active">Nodes whose own mesh is selected, independently of descendant visibility.</param>
internal sealed record ModelGltfLayerChoice(IReadOnlyList<bool> Needed, IReadOnlyList<bool> Active)
{
    /// <summary>Materializes bounded per-choice decisions only after a conflicting shared root has been found.</summary>
    /// <param name="source">The validated source document.</param>
    /// <param name="defaults">Original default layer ordinals.</param>
    /// <param name="parents">Unique original parents.</param>
    /// <param name="order">Parent-before-child original traversal.</param>
    /// <param name="declared">Direct layer membership flags.</param>
    /// <param name="joints">Required source joint ancestors.</param>
    /// <param name="token">Cancels membership and ancestry traversal.</param>
    /// <returns>Owned default-first choices, without changing independently shareable layer plans.</returns>
    internal static IReadOnlyList<ModelGltfLayerChoice> Create(ModelDocument source, IReadOnlyList<int> defaults,
        int[] parents, int[] order, bool[] declared, bool[] joints, CancellationToken token)
    {
        var count = source.LayerSets.Count + 1;
        ModelGltfLayerInstances.RequireNodeCount(source.Nodes.Count, count);
        var result = new ModelGltfLayerChoice[count];
        for (var choice = 0; choice < count; choice++)
        {
            token.ThrowIfCancellationRequested();
            var active = new bool[parents.Length];
            var needed = new bool[parents.Length];
            IReadOnlyList<int> layers = choice == 0 ? defaults : new[] { choice - 1 };
            foreach (var layer in layers)
            {
                foreach (var member in source.LayerSets[layer].Members)
                {
                    token.ThrowIfCancellationRequested();
                    active[member] = true;
                }
            }

            foreach (var node in order)
            {
                token.ThrowIfCancellationRequested();
                if (!declared[node])
                {
                    active[node] = parents[node] < 0 || active[parents[node]];
                }

                needed[node] = active[node] || joints[node];
            }

            for (var index = order.Length - 1; index >= 0; index--)
            {
                token.ThrowIfCancellationRequested();
                var node = order[index];
                if (needed[node] && parents[node] >= 0)
                {
                    needed[parents[node]] = true;
                }
            }

            result[choice] = new ModelGltfLayerChoice(Array.AsReadOnly(needed), Array.AsReadOnly(active));
        }

        return Array.AsReadOnly(result);
    }
}
