using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Scene[{LogicalIndex}] {Name}")]
public sealed partial class Scene : IVisualNodeContainer
{
    #region lifecycle

    internal Scene()
    {
        _nodes = new List<int>();
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        // check out of range indices
        foreach (var idx in _nodes)
        {
            validate.IsNullOrIndex(nameof(VisualChildren), idx, LogicalParent.LogicalNodes);
        }

        // checks if a root node is being used as a child.
        foreach (var node in LogicalParent.LogicalNodes)
        {
            if (_nodes.Any(ridx => node._HasVisualChild(ridx)))
                validate.GetContext(node)._LinkThrow("Children", "Root nodes cannot be children.");
        }

        // check duplicated indices
        // if (this._nodes.Distinct().Count() != this._nodes.Count) result.AddError(this, "has duplicated node references");
    }

    #endregion

    #region properties

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    internal IReadOnlyList<int> _VisualChildrenIndices => _nodes;

    public IEnumerable<Node> VisualChildren => _nodes.Select(idx => LogicalParent.LogicalNodes[idx]);

    #endregion

    #region API

    /// <summary>
    ///     Creates a new <see cref="Node" /> instance,
    ///     adds it to <see cref="ModelRoot.LogicalNodes" />
    ///     and references it as a child in the current graph.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Node" /> instance.</returns>
    public Node CreateNode(string name = null)
    {
        var n = LogicalParent._CreateVisualNode(_nodes);
        n.Name = name;
        return n;
    }

    internal bool _ContainsVisualNode(Node node, bool recursive)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));

        if (_nodes.Contains(node.LogicalIndex)) return true;

        if (!recursive) return false;

        return VisualChildren.Any(item => item._ContainsVisualNode(node, true));
    }

    internal void _RemoveVisualNode(Node node)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));

        _nodes.Remove(node.LogicalIndex);
    }

    internal void _UseVisualNode(Node node)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));

        var lidx = node.LogicalIndex;

        if (_nodes.Contains(lidx)) return; // already in.

        // a root node cannot be a child of another node.
        node._RemoveFromVisualParent();

        _nodes.Add(lidx);
    }

    #endregion
}
