namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned triangle geometry with exact indices, material binding and morph target order.</summary>
public sealed class ScenePrimitive
{
    /// <summary>Copies source geometry without dropping triangles or merging vertices.</summary>
    public ScenePrimitive(string name, IEnumerable<SceneVertex> vertices, IEnumerable<int> indices,
        int? materialIndex = null, SceneColorEncoding colorEncoding = SceneColorEncoding.FloatingPoint,
        IEnumerable<SceneMorphTarget>? morphTargets = null, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Vertices = SceneCollections.Copy(vertices);
        Indices = SceneCollections.Copy(indices);
        MaterialIndex = materialIndex;
        ColorEncoding = colorEncoding;
        MorphTargets = SceneCollections.Copy(morphTargets ?? []);
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The source primitive label.</summary>
    public string Name { get; }
    /// <summary>Vertices in source order.</summary>
    public IReadOnlyList<SceneVertex> Vertices { get; }
    /// <summary>Complete ordered triangle index triples.</summary>
    public IReadOnlyList<int> Indices { get; }
    /// <summary>An exact material index, or no material.</summary>
    public int? MaterialIndex { get; }
    /// <summary>The requested glTF color component encoding.</summary>
    public SceneColorEncoding ColorEncoding { get; }
    /// <summary>Targets in the exact mesh-wide target order.</summary>
    public IReadOnlyList<SceneMorphTarget> MorphTargets { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
