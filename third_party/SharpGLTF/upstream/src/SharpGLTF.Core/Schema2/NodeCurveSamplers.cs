using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Transforms;

namespace SharpGLTF.Schema2;

/// <summary>
///     Represents an proxy to acccess the animation curves of a <see cref="Node" />.
///     Use <see cref="Node.GetCurveSamplers(Animation)" /> for access.
/// </summary>
[DebuggerDisplay("{_GetDebuggerDisplay(),nq}")]
public readonly struct NodeCurveSamplers : IEquatable<NodeCurveSamplers>
{
    #region debug

    private string _GetDebuggerDisplay()
    {
        if (TargetNode == null || Animation == null) return "Null";

        var txt = $"Node[{TargetNode.LogicalIndex}ᴵᵈˣ]";
        if (!string.IsNullOrWhiteSpace(TargetNode.Name)) txt += $" {TargetNode.Name}";

        txt += " <<< ";

        txt += $"Animation[{Animation.LogicalIndex}ᴵᵈˣ]";
        if (!string.IsNullOrWhiteSpace(Animation.Name)) txt += $" {Animation.Name}";

        return txt;
    }

    #endregion

    #region constructor

    internal NodeCurveSamplers(Node node, Animation animation)
    {
        TargetNode = node;
        Animation = animation;

        _ScaleSampler = null;
        _RotationSampler = null;
        _TranslationSampler = null;
        _MorphSampler = null;

        _VisibilitySampler = null;

        var visPath = $"/nodes/{node.LogicalIndex}/extensions/KHR_node_visibility/visible";

        foreach (var c in animation.FindChannels(node))
        {
            switch (c.TargetNodePath)
            {
                case PropertyPath.scale: _ScaleSampler = c._GetSampler(); break;
                case PropertyPath.rotation: _RotationSampler = c._GetSampler(); break;
                case PropertyPath.translation: _TranslationSampler = c._GetSampler(); break;
                case PropertyPath.weights: _MorphSampler = c._GetSampler(); break;
                case PropertyPath.pointer:
                {
                    if (c.TargetPointerPath == visPath) _VisibilitySampler = c._GetSampler();
                    break;
                }
            }
        }

        // if we have morphing animation, we might require to check this...
        // var morphWeights = node.MorphWeights;
        // if (morphWeights == null || morphWeights.Count == 0) { Morphing = null; MorphingSparse = null; }
    }

    #endregion

    #region data

    public readonly Node TargetNode;
    public readonly Animation Animation;

    private readonly AnimationSampler _ScaleSampler;
    private readonly AnimationSampler _RotationSampler;
    private readonly AnimationSampler _TranslationSampler;
    private readonly AnimationSampler _MorphSampler;

    private readonly AnimationSampler _VisibilitySampler;

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return TargetNode.GetHashCode() ^ Animation.GetHashCode();
    }

    /// <inheritdoc />
    public override bool Equals(object obj)
    {
        return base.Equals(obj);
    }

    public static bool operator ==(in NodeCurveSamplers a, in NodeCurveSamplers b)
    {
        return a.Equals(b);
    }

    public static bool operator !=(in NodeCurveSamplers a, in NodeCurveSamplers b)
    {
        return !a.Equals(b);
    }

    /// <inheritdoc />
    public bool Equals(NodeCurveSamplers other)
    {
        if (TargetNode != other.TargetNode) return false;
        if (Animation != other.Animation) return false;
        return true;
    }

    #endregion

    #region properties

    /// <summary>
    ///     True if any of <see cref="Scale" />, <see cref="Rotation" /> or <see cref="Translation" /> is defined.
    /// </summary>
    public bool HasTransformCurves => _ScaleSampler != null || _RotationSampler != null || _TranslationSampler != null;

    /// <summary>
    ///     True if there's a morphing curve.
    /// </summary>
    public bool HasMorphingCurves => _MorphSampler != null;

    /// <summary>
    ///     Gets the Scale sampler, or null if there's no curve defined.
    /// </summary>
    public IAnimationSampler<Vector3> Scale => _ScaleSampler;

    /// <summary>
    ///     Gets the Rotation sampler, or null if there's no curve defined.
    /// </summary>
    public IAnimationSampler<Quaternion> Rotation => _RotationSampler;

    /// <summary>
    ///     Gets the Translation sampler, or null if there's no curve defined.
    /// </summary>
    public IAnimationSampler<Vector3> Translation => _TranslationSampler;

    /// <summary>
    ///     Gets the raw Morphing sampler, or null if there's no curve defined.
    /// </summary>
    [Obsolete("Use GetMorphingSampler<T>()", true)]
    public IAnimationSampler<float[]> Morphing => GetMorphingSampler<float[]>();

    /// <summary>
    ///     Gets the SparseWeight8 Morphing sampler, or null if there's no curve defined.
    /// </summary>
    [Obsolete("Use GetMorphingSampler<T>()", true)]
    public IAnimationSampler<SparseWeight8> MorphingSparse => GetMorphingSampler<SparseWeight8>();


    public IAnimationSampler<bool> Visibility => _VisibilitySampler;

    #endregion

    #region API

    /// <summary>
    ///     Gets the morphing sampler, or null if there's no curve defined.
    /// </summary>
    /// <typeparam name="TWeights">
    ///     It must be one of these:<br />
    ///     <list type="table">
    ///         <item><see cref="float" />[]</item>
    ///         <item>
    ///             <see cref="Transforms.SparseWeight8" />
    ///         </item>
    ///         <item><see cref="ArraySegment{T}" /> of <see cref="float" /></item>
    ///     </list>
    /// </typeparam>
    /// <returns>A valid sampler, or null.</returns>
    public IAnimationSampler<TWeights> GetMorphingSampler<TWeights>()
    {
        return _MorphSampler as IAnimationSampler<TWeights>;
    }

    public AffineTransform GetLocalTransform(float time)
    {
        // An unrelated, morph-only or property-only clip must not decompose and reconstruct the authored rest matrix.
        if (!HasTransformCurves) return TargetNode.LocalTransform;

        var xform = TargetNode.LocalTransform.GetDecomposed();

        var s = Scale?.CreateCurveSampler()?.GetPoint(time) ?? xform.Scale;
        var r = Rotation?.CreateCurveSampler()?.GetPoint(time) ?? xform.Rotation;
        var t = Translation?.CreateCurveSampler()?.GetPoint(time) ?? xform.Translation;

        return new AffineTransform(s, r, t);
    }

    public IReadOnlyList<float> GetMorphingWeights<TWeight>(float time)
    {
        return GetMorphingSampler<float[]>()
                   ?.CreateCurveSampler()
                   ?.GetPoint(time)
               ?? TargetNode.MorphWeights;
    }

    public SparseWeight8 GetSparseMorphingWeights(float time)
    {
        return GetMorphingSampler<SparseWeight8>()
                   ?.CreateCurveSampler()
                   ?.GetPoint(time)
               ?? SparseWeight8.Create(TargetNode.MorphWeights);
    }

    #endregion
}
