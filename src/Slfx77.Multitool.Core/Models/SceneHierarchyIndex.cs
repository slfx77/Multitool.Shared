namespace Slfx77.Multitool.Core.Models;

/// <summary>Indexes an already validated forest for constant-time root and ancestry queries.</summary>
internal sealed class SceneHierarchyIndex
{
    private readonly int[] _entry;
    private readonly int[] _exit;

    /// <summary>Visits each node and edge once without recursion, retaining exact source indices.</summary>
    /// <param name="nodes">A forest already checked for cycles and repeated parents.</param>
    /// <param name="cancellationToken">Cancellation checked during parent and traversal work.</param>
    internal SceneHierarchyIndex(IReadOnlyList<SceneNode> nodes, CancellationToken cancellationToken)
    {
        Roots = new int[nodes.Count];
        _entry = new int[nodes.Count];
        _exit = new int[nodes.Count];
        var hasParent = new bool[nodes.Count];
        foreach (var node in nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in node.Children)
            {
                hasParent[child] = true;
            }
        }

        var pending = new Stack<(int Node, int Root, bool Leaving)>();
        var next = 0;
        for (var root = 0; root < nodes.Count; root++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (hasParent[root])
            {
                continue;
            }

            pending.Push((root, root, false));
            while (pending.TryPop(out var visit))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (visit.Leaving)
                {
                    _exit[visit.Node] = next;
                    continue;
                }

                Roots[visit.Node] = visit.Root;
                _entry[visit.Node] = next++;
                pending.Push((visit.Node, visit.Root, true));
                foreach (var child in nodes[visit.Node].Children)
                {
                    pending.Push((child, visit.Root, false));
                }
            }
        }
    }

    /// <summary>Each node's exact topological root index.</summary>
    internal int[] Roots { get; }

    /// <summary>Tests inclusive ancestry using the validated forest's traversal interval.</summary>
    /// <param name="ancestor">A valid candidate ancestor index.</param>
    /// <param name="node">A valid candidate descendant index.</param>
    /// <returns>Whether the ancestor is the node itself or one of its parents.</returns>
    internal bool Contains(int ancestor, int node)
    {
        return _entry[ancestor] <= _entry[node] && _entry[node] < _exit[ancestor];
    }
}
