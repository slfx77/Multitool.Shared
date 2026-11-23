// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Remembers the original vertex that last ruled out a discovery point in one clip candidate.</summary>
internal sealed class ModelGltfGranny2DiscoveryProbe
{
    private (int Node, int Ordinal, int Primitive) _identity = (-1, -1, -1);
    private int _vertex = -1;

    internal void Remember((int Node, int Ordinal, int Primitive) identity, int vertex)
    {
        _identity = identity;
        _vertex = vertex;
    }

    internal int PrimitiveOrdinal(int node, IReadOnlyList<int> kept)
    {
        var ordinal = _identity.Ordinal;
        return node == _identity.Node && (uint)ordinal < (uint)kept.Count && kept[ordinal] == _identity.Primitive
            ? ordinal : -1;
    }

    internal int VertexIndex((int Node, int Ordinal, int Primitive) identity, int count)
    {
        return _identity == identity && (uint)_vertex < (uint)count ? _vertex : -1;
    }

    // Visit the preferred index first, followed by all other indices in their original order.
    internal static int VisitIndex(int index, int preferred)
    {
        if (preferred < 0 || index > preferred)
        {
            return index;
        }

        return index == 0 ? preferred : index - 1;
    }

    /// <summary>Keeps each skin palette together and visits the preferred vertex's placement first.</summary>
    internal static IEnumerable<(int? Skin, IEnumerable<int> Nodes)> GroupNodes(int[] drawn, ModelDocument source,
        ModelGltfGranny2DiscoveryProbe? discovery, CancellationToken token)
    {
        var preferred = discovery?._identity.Node ?? -1;
        var index = preferred < 0 ? -1 : Array.IndexOf(drawn, preferred);
        if (index > 0)
        {
            // The array belongs to this geometry pass. Preserve the relative order of all other nodes.
            Array.Copy(drawn, 0, drawn, 1, index);
            drawn[0] = preferred;
        }

        var groups = drawn.ToLookup(node =>
        {
            token.ThrowIfCancellationRequested();
            return source.Nodes[node].SkinIndex;
        });
        var preferredSkin = index < 0 ? null : source.Nodes[preferred].SkinIndex;
        if (preferredSkin.HasValue)
        {
            yield return (preferredSkin, groups[preferredSkin]);
        }

        if (groups.Contains(null))
        {
            yield return (null, groups[null]);
        }

        foreach (var group in groups)
        {
            if (group.Key.HasValue && group.Key != preferredSkin)
            {
                yield return (group.Key, group);
            }
        }
    }
}
