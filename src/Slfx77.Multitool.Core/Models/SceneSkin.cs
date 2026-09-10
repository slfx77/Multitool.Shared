using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An indexed joint palette with authored inverse bind matrices.</summary>
public sealed class SceneSkin
{
    /// <summary>Copies joint identities and parallel inverse bind matrices without recomputing the bind pose.</summary>
    /// <param name="name">The source label; duplicate labels are permitted.</param>
    /// <param name="jointNodeIndices">Exact scene node indices, in the order addressed by vertex influences.</param>
    /// <param name="inverseBindMatrices">One finite affine matrix per joint, including explicit identity binds.</param>
    /// <param name="skeletonRootNodeIndex">An optional authored ancestor of all joints.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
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
    /// <summary>Exact joint node indices, independent of node names and topological ordering.</summary>
    public IReadOnlyList<int> JointNodeIndices { get; }
    /// <summary>Authored row-vector inverse bind matrices, parallel to the joint palette.</summary>
    public IReadOnlyList<Matrix4x4> InverseBindMatrices { get; }
    /// <summary>The optional authored armature root.</summary>
    public int? SkeletonRootNodeIndex { get; }
    /// <summary>Immutable object-shaped source metadata.</summary>
    public string? ExtrasJson { get; }
}
