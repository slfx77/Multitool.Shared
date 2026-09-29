using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Collections;
using SharpGLTF.Transforms;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("AnimChannel {TargetPointerPath}")]
public sealed partial class AnimationChannel : IChildOfList<Animation>
{
    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate.IsNullOrIndex("Sampler", _sampler, LogicalParent._Samplers);
    }

    #endregion

    #region lifecycle

    internal AnimationChannel()
    {
    }

    /// <summary>
    ///     Sets the target property of this animation channel
    /// </summary>
    /// <param name="pointerPath">The path, as defined by AnimationChannel, as in '/nodes/0/rotation'</param>
    internal AnimationChannel(string pointerPath)
    {
        _SetChannelTarget(new AnimationChannelTarget(pointerPath));
        _sampler = -1;
    }

    internal AnimationChannel(Node targetNode, PropertyPath targetPath)
    {
        _SetChannelTarget(new AnimationChannelTarget(targetNode, targetPath));
        _sampler = -1;
    }

    internal void SetSampler(AnimationSampler sampler)
    {
        Guard.NotNull(sampler, nameof(sampler));
        Guard.IsTrue(LogicalParent == sampler.LogicalParent, nameof(sampler));

        _sampler = sampler.LogicalIndex;
    }

    void IChildOfList<Animation>.SetLogicalParent(Animation parent, int index)
    {
        LogicalParent = parent;
        LogicalIndex = index;
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets the zero-based index of this <see cref="Animation" /> at <see cref="ModelRoot.LogicalAnimations" />
    /// </summary>
    public int LogicalIndex { get; private set; } = -1;

    /// <summary>
    ///     Gets the <see cref="Animation" /> instance that owns this object.
    /// </summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Animation LogicalParent { get; private set; }

    /// <summary>
    ///     Gets the path to the property being animated by this channel.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The format is defined by
    ///         <see href="https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_animation_pointer">KHR_animation_pointer</see>
    ///     </para>
    ///     <para>
    ///         examples:<br />
    ///         "/nodes/0/rotation"<br />
    ///         "/materials/0/pbrMetallicRoughness/baseColorFactor"<br />
    ///     </para>
    /// </remarks>
    public string TargetPointerPath => _target?.GetPointerPath() ?? null;

    /// <summary>
    ///     Gets the <see cref="Node" /> which property is to be bound with this animation,
    ///     or NULL if the target is not a <see cref="Node" />
    /// </summary>
    public Node TargetNode
    {
        get
        {
            var idx = _target?.GetNodeIndex() ?? -1;
            if (idx < 0) return null;
            return LogicalParent.LogicalParent.LogicalNodes[idx];
        }
    }

    /// <summary>
    ///     Gets which property of the <see cref="Node" /> pointed by <see cref="TargetNode" /> is to be bound with this
    ///     animation.
    /// </summary>
    /// <remarks>
    ///     If the target is anything other than a <see cref="Node" /> transform property, the returned value will be
    ///     <see cref="PropertyPath.pointer" />
    /// </remarks>
    public PropertyPath TargetNodePath => _target?.GetNodePath() ?? PropertyPath.translation;

    #endregion

    #region API

    private void _SetChannelTarget(AnimationChannelTarget target)
    {
        new ChildSetter<AnimationChannel>(this).SetProperty(ref _target, target);
    }

    public IAnimationSampler<T> GetSamplerOrNull<T>()
    {
        return _GetSampler() as IAnimationSampler<T>;
    }

    internal AnimationSampler _GetSampler()
    {
        return LogicalParent._Samplers[_sampler];
    }

    public IAnimationSampler<Vector3> GetScaleSampler()
    {
        if (TargetNodePath != PropertyPath.scale) return null;
        return _GetSampler();
    }

    public IAnimationSampler<Quaternion> GetRotationSampler()
    {
        if (TargetNodePath != PropertyPath.rotation) return null;
        return _GetSampler();
    }

    public IAnimationSampler<Vector3> GetTranslationSampler()
    {
        if (TargetNodePath != PropertyPath.translation) return null;
        return _GetSampler();
    }

    public IAnimationSampler<SparseWeight8> GetSparseMorphSampler()
    {
        if (TargetNodePath != PropertyPath.weights) return null;
        return _GetSampler();
    }

    public IAnimationSampler<float[]> GetMorphSampler()
    {
        if (TargetNodePath != PropertyPath.weights) return null;
        return _GetSampler();
    }

    #endregion
}
