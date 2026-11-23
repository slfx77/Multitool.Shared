using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An indexed joint palette with an explicit source bind interpretation.</summary>
public sealed class SceneSkin
{
    /// <summary>Copies joint identities and parallel inverse bind matrices without recomputing the bind pose.</summary>
    /// <param name="name">The source label; duplicate labels are permitted.</param>
    /// <param name="jointNodeIndices">Exact scene node indices, in the order addressed by vertex influences.</param>
    /// <param name="inverseBindMatrices">
    ///     One finite affine matrix per joint in inverse-bind mode. Joint-local
    ///     identity mode permits either no matrices or one exact identity per joint; neither form is synthesized.
    /// </param>
    /// <param name="skeletonRootNodeIndex">An optional authored ancestor of all joints.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <remarks>
    ///     Validation checks matrix cardinality and domains against <see cref="BindMode" /> after initialization.
    ///     This constructor never infers a bind mode, generates identities or inverts a joint transform.
    /// </remarks>
    public SceneSkin(string name, IEnumerable<int> jointNodeIndices, IEnumerable<Matrix4x4> inverseBindMatrices,
        int? skeletonRootNodeIndex = null, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        JointNodeIndices = SceneCollections.Copy(jointNodeIndices);
        InverseBindMatrices = SceneCollections.Copy(inverseBindMatrices);
        SkeletonRootNodeIndex = skeletonRootNodeIndex;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The source label; the document index identifies this skin.</summary>
    public string Name { get; }

    /// <summary>The source relationship between positions and joint transforms; existing callers retain inverse binds.</summary>
    /// <remarks>
    ///     A joint retaining a typed Granny 2 frame uses that current frame's qualified composite arithmetic
    ///     when combining its stored world and inverse bind. Ordinary joints retain standard matrix multiplication.
    /// </remarks>
    public SceneSkinBindMode BindMode { get; init; } = SceneSkinBindMode.InverseBind;

    /// <summary>Exact joint node indices, independent of node names and topological ordering.</summary>
    public IReadOnlyList<int> JointNodeIndices { get; }

    /// <summary>
    ///     Authored row-vector inverse binds, parallel to the joint palette; joint-local identity mode
    ///     also permits an empty list, which remains distinct from an explicitly stored identity palette.
    /// </summary>
    public IReadOnlyList<Matrix4x4> InverseBindMatrices { get; }

    /// <summary>The optional authored armature root.</summary>
    public int? SkeletonRootNodeIndex { get; }

    /// <summary>Immutable object-shaped source metadata.</summary>
    public string? ExtrasJson { get; }
}
