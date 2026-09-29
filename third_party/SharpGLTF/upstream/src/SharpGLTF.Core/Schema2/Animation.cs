using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using SharpGLTF.Collections;
using SharpGLTF.Reflection;
using SharpGLTF.Transforms;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Animation[{LogicalIndex}] {Name}")]
public sealed partial class Animation
{
    #region lifecycle

    internal Animation()
    {
        _channels = new ChildrenList<AnimationChannel, Animation>(this);
        _samplers = new ChildrenList<AnimationSampler, Animation>(this);
    }

    #endregion

    #region properties

    internal IReadOnlyList<AnimationSampler> _Samplers => _samplers;

    public IReadOnlyList<AnimationChannel> Channels => _channels;

    public float Duration => _samplers.Select(item => item.Duration).Max();

    #endregion

    #region API

    public IEnumerable<AnimationChannel> FindChannels(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath)) throw new ArgumentNullException(nameof(rootPath));
        if (rootPath[0] != '/') throw new ArgumentException($"invalid path: {rootPath}", nameof(rootPath));

        if (rootPath.EndsWith("/"))
        {
            return Channels.Where(item => item.TargetPointerPath.StartsWith(rootPath));
        }

        return Channels.Where(item => item.TargetPointerPath == rootPath);
    }

    public IEnumerable<AnimationChannel> FindChannels(Node node)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));

        return Channels.Where(item => item.TargetNode == node);
    }

    public AnimationChannel FindScaleChannel(Node node)
    {
        return _FindChannel(node, PropertyPath.scale);
    }

    public AnimationChannel FindRotationChannel(Node node)
    {
        return _FindChannel(node, PropertyPath.rotation);
    }

    public AnimationChannel FindTranslationChannel(Node node)
    {
        return _FindChannel(node, PropertyPath.translation);
    }

    public AnimationChannel FindMorphChannel(Node node)
    {
        return _FindChannel(node, PropertyPath.weights);
    }

    private AnimationChannel _FindChannel(Node node, PropertyPath path)
    {
        return FindChannels(node).FirstOrDefault(item => item.TargetNodePath == path);
    }

    #endregion

    #region API - Create

    private AnimationSampler _CreateSampler(AnimationInterpolationMode interpolation)
    {
        var sampler = new AnimationSampler(interpolation);

        _samplers.Add(sampler);

        return sampler;
    }

    /// <remarks>
    ///     There can only be one <see cref="AnimationChannel" /> for every node and path
    /// </remarks>
    private AnimationChannel _UseChannel(Node node, PropertyPath path)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));

        var channel = _channels.FirstOrDefault(item => item.TargetNode == node && item.TargetNodePath == path);
        if (channel != null) return channel;

        channel = new AnimationChannel(node, path);

        _channels.Add(channel);

        return channel;
    }

    /// <remarks>
    ///     There can only be one <see cref="AnimationChannel" /> for every node and path
    /// </remarks>
    private AnimationChannel _UseChannel(string pointerPath)
    {
        var channel = new AnimationChannel(pointerPath);

        _channels.Add(channel);

        return channel;
    }

    public void CreateMaterialPropertyChannel<T>(Material material, string propertyName,
        IReadOnlyDictionary<float, T> keyframes, bool linear = true)
    {
        Guard.NotNull(material, nameof(material));
        Guard.MustShareLogicalParent(this, material, nameof(material));
        Guard.NotNullOrEmpty(propertyName, nameof(propertyName));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        DangerousCreatePointerChannel($"/materials/{material.LogicalIndex}/{propertyName}", keyframes, linear);
    }

    /// <summary>
    ///     Creates an animation channel, dynamically targeting an object in the DOM using a KHR_animation_pointer path.
    /// </summary>
    /// <typeparam name="T">The type of the property targeted by the path.</typeparam>
    /// <param name="pointerPath">The path to the porperty, ex: '/nodes/0/rotation'.</param>
    /// <param name="keyframes">The keyframes to set</param>
    /// <param name="linear">Whether the keyframes are linearly interporlated or not.</param>
    public void DangerousCreatePointerChannel<T>(string pointerPath, IReadOnlyDictionary<float, T> keyframes,
        bool linear = true, bool verifyBackingFieldExists = true)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        if (verifyBackingFieldExists) FieldInfo.Verify(LogicalParent, pointerPath);

        var sampler = _CreateSampler(linear ? AnimationInterpolationMode.LINEAR : AnimationInterpolationMode.STEP);

        switch (keyframes)
        {
            case IReadOnlyDictionary<float, float> typed: sampler.SetKeys(typed); break;
            case IReadOnlyDictionary<float, Vector2> typed: sampler.SetKeys(typed); break;
            case IReadOnlyDictionary<float, Vector3> typed: sampler.SetKeys(typed); break;
            case IReadOnlyDictionary<float, Vector4> typed: sampler.SetKeys(typed); break;
            case IReadOnlyDictionary<float, Quaternion> typed: sampler.SetKeys(typed); break;
            default: throw new NotSupportedException(typeof(T).Name);
        }

        _UseChannel(pointerPath).SetSampler(sampler);
    }

    /// <summary>
    ///     Creates a numeric CUBICSPLINE channel targeting a KHR_animation_pointer property.
    /// </summary>
    /// <typeparam name="T">Single, Vector2, Vector3 or Vector4; four-component values have no quaternion semantics.</typeparam>
    /// <param name="pointerPath">The complete pointer to the numeric property.</param>
    /// <param name="keyframes">Incoming derivative, value and outgoing derivative at each source time.</param>
    /// <param name="verifyBackingFieldExists">
    ///     Whether to verify the target against the current model before creating sampler
    ///     data.
    /// </param>
    /// <remarks>
    ///     Backing-field verification retains the same explicit opt-out as ordinary pointer channels.
    ///     It does not validate whether a property is mutable or whether its numeric range matches the keys.
    ///     The existing cubic setters zero the unused first incoming and last outgoing tangents only.
    ///     Call ModelRoot.UseAnimationPointer to declare an explicit required-extension policy.
    /// </remarks>
    public void DangerousCreatePointerChannel<T>(string pointerPath,
        IReadOnlyDictionary<float, (T TangentIn, T Value, T TangentOut)> keyframes,
        bool verifyBackingFieldExists = true)
    {
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        if (verifyBackingFieldExists) FieldInfo.Verify(LogicalParent, pointerPath);

        var sampler = _CreateSampler(AnimationInterpolationMode.CUBICSPLINE);

        switch (keyframes)
        {
            case IReadOnlyDictionary<float, (float, float, float)> typed: sampler.SetCubicKeys(typed); break;
            case IReadOnlyDictionary<float, (Vector2, Vector2, Vector2)> typed: sampler.SetCubicKeys(typed); break;
            case IReadOnlyDictionary<float, (Vector3, Vector3, Vector3)> typed: sampler.SetCubicKeys(typed); break;
            case IReadOnlyDictionary<float, (Vector4, Vector4, Vector4)> typed: sampler.SetCubicKeys(typed); break;
            default: throw new NotSupportedException(typeof(T).Name);
        }

        _UseChannel(pointerPath).SetSampler(sampler);
    }

    public void CreateScaleChannel(Node node, IReadOnlyDictionary<float, Vector3> keyframes, bool linear = true)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(linear ? AnimationInterpolationMode.LINEAR : AnimationInterpolationMode.STEP);

        sampler.SetKeys(keyframes);

        _UseChannel(node, PropertyPath.scale)
            .SetSampler(sampler);
    }

    public void CreateScaleChannel(Node node,
        IReadOnlyDictionary<float, (Vector3 TangentIn, Vector3 Value, Vector3 TangentOut)> keyframes)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(AnimationInterpolationMode.CUBICSPLINE);

        sampler.SetCubicKeys(keyframes);

        _UseChannel(node, PropertyPath.scale)
            .SetSampler(sampler);
    }

    public void CreateRotationChannel(Node node, IReadOnlyDictionary<float, Quaternion> keyframes, bool linear = true)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(linear ? AnimationInterpolationMode.LINEAR : AnimationInterpolationMode.STEP);

        sampler.SetKeys(keyframes);

        _UseChannel(node, PropertyPath.rotation)
            .SetSampler(sampler);
    }

    public void CreateRotationChannel(Node node,
        IReadOnlyDictionary<float, (Quaternion TangentIn, Quaternion Value, Quaternion TangentOut)> keyframes)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(AnimationInterpolationMode.CUBICSPLINE);

        sampler.SetCubicKeys(keyframes);

        _UseChannel(node, PropertyPath.rotation)
            .SetSampler(sampler);
    }

    public void CreateTranslationChannel(Node node, IReadOnlyDictionary<float, Vector3> keyframes, bool linear = true)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(linear ? AnimationInterpolationMode.LINEAR : AnimationInterpolationMode.STEP);

        sampler.SetKeys(keyframes);

        _UseChannel(node, PropertyPath.translation)
            .SetSampler(sampler);
    }

    public void CreateTranslationChannel(Node node,
        IReadOnlyDictionary<float, (Vector3 TangentIn, Vector3 Value, Vector3 TangentOut)> keyframes)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(AnimationInterpolationMode.CUBICSPLINE);

        sampler.SetCubicKeys(keyframes);

        _UseChannel(node, PropertyPath.translation)
            .SetSampler(sampler);
    }

    public void CreateMorphChannel<TWeights>(Node node, IReadOnlyDictionary<float, TWeights> keyframes, int morphCount,
        bool linear = true)
        where TWeights : IReadOnlyList<float>
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(linear ? AnimationInterpolationMode.LINEAR : AnimationInterpolationMode.STEP);

        sampler.SetKeys(keyframes, morphCount);

        _UseChannel(node, PropertyPath.weights)
            .SetSampler(sampler);
    }

    public void CreateMorphChannel<TWeights>(Node node,
        IReadOnlyDictionary<float, (TWeights TangentIn, TWeights Value, TWeights TangentOut)> keyframes, int morphCount)
        where TWeights : IReadOnlyList<float>
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(AnimationInterpolationMode.CUBICSPLINE);

        sampler.SetCubicKeys(keyframes, morphCount);

        _UseChannel(node, PropertyPath.weights)
            .SetSampler(sampler);
    }

    public void CreateMorphChannel(Node node, IReadOnlyDictionary<float, SparseWeight8> keyframes, int morphCount,
        bool linear = true)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(linear ? AnimationInterpolationMode.LINEAR : AnimationInterpolationMode.STEP);

        sampler.SetKeys(keyframes, morphCount);

        _UseChannel(node, PropertyPath.weights)
            .SetSampler(sampler);
    }

    public void CreateMorphChannel(Node node,
        IReadOnlyDictionary<float, (SparseWeight8 TangentIn, SparseWeight8 Value, SparseWeight8 TangentOut)> keyframes,
        int morphCount)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(AnimationInterpolationMode.CUBICSPLINE);

        sampler.SetCubicKeys(keyframes, morphCount);

        _UseChannel(node, PropertyPath.weights)
            .SetSampler(sampler);
    }

    public void CreateVisibilityChannel(Node node, IReadOnlyDictionary<float, bool> keyframes)
    {
        Guard.NotNull(node, nameof(node));
        Guard.MustShareLogicalParent(this, node, nameof(node));
        Guard.NotNullOrEmpty(keyframes, nameof(keyframes));

        var sampler = _CreateSampler(AnimationInterpolationMode.STEP);

        sampler.SetKeys(keyframes);

        var ext = node.GetExtension<_NodeVisibility>();

        var pointerPath = $"/nodes/{node.LogicalIndex}/extensions/{_NodeVisibility.SCHEMANAME}/visible";

        _UseChannel(pointerPath).SetSampler(sampler);
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        validate
            .IsSetCollection("Samplers", _samplers)
            .IsSetCollection("Channels", _channels);

        base.OnValidateReferences(validate);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);
    }

    #endregion
}
