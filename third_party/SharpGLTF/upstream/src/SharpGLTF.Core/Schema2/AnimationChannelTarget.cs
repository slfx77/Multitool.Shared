using System.Diagnostics;
using SharpGLTF.Collections;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <summary>
///     Child of <see cref="AnimationChannel" />
/// </summary>
internal sealed partial class AnimationChannelTarget : IChildOf<AnimationChannel>
{
    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate.IsNullOrIndex("Node", _node, validate.Root.LogicalNodes);

        var aptr = GetExtension<AnimationPointer>();
        if (aptr != null)
        {
        }
    }

    #endregion

    #region lifecycle

    internal AnimationChannelTarget()
    {
    }

    internal AnimationChannelTarget(Node targetNode, PropertyPath targetPath)
    {
        _node = targetNode.LogicalIndex;
        _path = targetPath;
    }

    internal AnimationChannelTarget(string pointer)
    {
        if (AnimationPointer.TryParseNodeTransform(pointer, out var nidx, out var nprop))
        {
            _node = nidx;
            _path = nprop;
            RemoveExtensions<AnimationPointer>();
        }
        else
        {
            _node = null;
            _path = PropertyPath.pointer;
            var aptr = UseExtension<AnimationPointer>();
            aptr.Pointer = pointer;
        }
    }

    AnimationChannel IChildOf<AnimationChannel>.LogicalParent => _Parent;

    void IChildOf<AnimationChannel>.SetLogicalParent(AnimationChannel parent)
    {
        _Parent = parent;
    }

    #endregion

    #region data

    private AnimationChannel _Parent;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    internal PropertyPath _NodePath => _path;

    #endregion

    #region API

    /// <summary>
    ///     Gets the index of the <see cref="Node" /> pointed by this animation,
    ///     or -1 if it points to a target that is not a <see cref="Node" />.
    /// </summary>
    /// <returns>A node index, or -1</returns>
    public int GetNodeIndex()
    {
        if (_node != null) return _node.Value;

        if (_NodePath == PropertyPath.pointer)
        {
            var aptr = GetExtension<AnimationPointer>();
            if (aptr != null && AnimationPointer.TryParseNodeIndex(aptr.Pointer, out var nidx)) return nidx;
        }

        return -1;
    }

    /// <summary>
    ///     If the target is a node, it returns a <see cref="PropertyPath" /> resolved to <see cref="PropertyPath.scale" />,
    ///     <see cref="PropertyPath.rotation" /> or <see cref="PropertyPath.translation" />
    ///     otherwise it will return <see cref="PropertyPath.pointer" />
    /// </summary>
    /// <returns>A <see cref="PropertyPath" /> value.</returns>
    public PropertyPath GetNodePath()
    {
        if (_NodePath == PropertyPath.pointer)
        {
            var aptr = GetExtension<AnimationPointer>();
            if (aptr != null && AnimationPointer.TryParseNodeTransform(aptr.Pointer, out _, out var nprop))
                return nprop;
        }

        return _NodePath;
    }

    /// <summary>
    ///     Returns a pointer path regardless of whether it's defined by default <see cref="PropertyPath" /> or by the
    ///     animation pointer extension.
    /// </summary>
    /// <returns>An animation pointer path.</returns>
    public string GetPointerPath()
    {
        var aptr = GetExtension<AnimationPointer>();
        if (aptr != null) return aptr.Pointer;

        if (_node == null || _node.Value < 0) return null;

        return $"/nodes/{_node.Value}/{_NodePath}";
    }

    #endregion
}
