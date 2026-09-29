using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharpGLTF.Transforms;

namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    internal Node _FindVisualParentNode(Node childNode)
    {
        var childIdx = _nodes.IndexOf(childNode);
        if (childIdx < 0) return null;

        // find the logical owner
        return _nodes.FirstOrDefault(item => item._HasVisualChild(childIdx));
    }

    public Node CreateLogicalNode()
    {
        var n = new Node();
        _nodes.Add(n);
        return n;
    }

    internal Node _CreateVisualNode(IList<int> parentChildren)
    {
        var n = CreateLogicalNode();
        parentChildren.Add(n.LogicalIndex);
        return n;
    }

    /// <summary>
    ///     Applies a world transform to all the scenes of the model.
    /// </summary>
    /// <param name="basisTransform">The transform to apply.</param>
    /// <param name="basisNodeName">The name of the new root node, if it needs to be created.</param>
    /// <remarks>
    ///     This method is appropiate to apply a general axis or scale change to the whole model.
    ///     Animations are preserved by encapsulating animated nodes inside a master basis transform node.
    ///     Meanwhile, unanimated nodes are transformed directly.
    ///     If the determinant of <paramref name="basisTransform" /> is negative, the face culling should be
    ///     flipped when rendering.
    /// </remarks>
    public void ApplyBasisTransform(Matrix4x4 basisTransform, string basisNodeName = "BasisTransform")
    {
        // TODO: nameless nodes with decomposed transform
        // could be considered intrinsic.

        Matrix4x4Factory.GuardMatrix(nameof(basisTransform), basisTransform,
            Matrix4x4Factory.MatrixCheck.WorldTransform);

        // gather all root nodes:
        var rootNodes = LogicalNodes
            .Where(item => item.VisualRoot == item)
            .ToList();

        // find all the nodes that cannot be modified
        static bool isSensible(Node node)
        {
            if (node.IsTransformAnimated) return true;
            if (node.IsTransformDecomposed) return true;
            return false;
        }

        var sensibleNodes = rootNodes
            .Where(item => isSensible(item))
            .ToList();

        // find all the nodes that we can change their transform matrix safely.
        var intrinsicNodes = rootNodes
            .Except(sensibleNodes)
            .ToList();

        // apply the transform to the nodes that are safe to change.
        foreach (var n in intrinsicNodes)
        {
            n.LocalMatrix *= basisTransform;
        }

        if (sensibleNodes.Count == 0) return;

        // create a proxy node to be used as the root for all sensible nodes.
        var basisNode = CreateLogicalNode();
        basisNode.Name = basisNodeName;
        basisNode.LocalMatrix = basisTransform;

        // add the basis node to all scenes
        foreach (var scene in LogicalScenes)
        {
            scene._UseVisualNode(basisNode);
        }

        // assign all the sensible nodes to the basis node.
        foreach (var n in sensibleNodes)
        {
            n._SetVisualParent(basisNode);
        }
    }
}
