using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An indexed node whose local matrix composes as local times parent for row vectors.</summary>
public sealed class SceneNode
{
    /// <summary>Copies child identities and retains an authored affine transform without decomposition.</summary>
    public SceneNode(string name, Matrix4x4 localTransform, IEnumerable<int>? children = null,
        int? meshIndex = null, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        LocalTransform = localTransform;
        Children = SceneCollections.Copy(children ?? []);
        MeshIndex = meshIndex;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The node label; repeated names are allowed.</summary>
    public string Name { get; }
    /// <summary>The authored model-space local matrix.</summary>
    public Matrix4x4 LocalTransform { get; }
    /// <summary>Exact child node indices, in source order.</summary>
    public IReadOnlyList<int> Children { get; }
    /// <summary>The reusable mesh index, or no geometry.</summary>
    public int? MeshIndex { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
