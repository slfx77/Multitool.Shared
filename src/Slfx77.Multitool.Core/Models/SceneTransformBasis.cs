using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A constant per-clip affine post-transform for one node's sampled local components.</summary>
/// <remarks>
///     Sampling first retains the source component interpolation, then composes the complete local matrix as
///     <see cref="SceneTrs.ToMatrix" /> times <see cref="PostTransform" /> using row vectors.
///     Components without channels retain their authored values, so a basis may also be the node's only animation.
/// </remarks>
public sealed class SceneTransformBasis
{
    /// <summary>Retains an exact node identity and matrix value without decomposition or key baking.</summary>
    /// <param name="nodeIndex">The exact target node, which must have explicit authored local components.</param>
    /// <param name="postTransform">The finite affine matrix applied after the sampled local component matrix.</param>
    /// <remarks>
    ///     <see cref="SceneValidation.Validate" /> checks the node domain, authored components and matrix values,
    ///     and rejects repeated basis targets or a full matrix channel on the same node in the clip.
    /// </remarks>
    public SceneTransformBasis(int nodeIndex, Matrix4x4 postTransform)
    {
        NodeIndex = nodeIndex;
        PostTransform = postTransform;
    }

    /// <summary>The exact target node; names are not identities.</summary>
    public int NodeIndex { get; }

    /// <summary>The immutable affine matrix multiplied after the sampled local component matrix.</summary>
    public Matrix4x4 PostTransform { get; }
}
