namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned triangle geometry with exact indices, material binding and morph target order.</summary>
public sealed class ScenePrimitive
{
    /// <summary>Copies source geometry without dropping triangles or merging vertices.</summary>
    /// <param name="name">The source primitive label, independent of its index.</param>
    /// <param name="vertices">Vertices in authored order, including coincident positions.</param>
    /// <param name="indices">Complete triangle indices into the copied vertex domain.</param>
    /// <param name="materialIndex">An optional material index in the containing document.</param>
    /// <param name="colorEncoding">The requested normalized integer or floating-point color representation.</param>
    /// <param name="morphTargets">Ordered complete morph targets; null supplies no targets.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata copied independently.</param>
    /// <param name="skinInfluences">An already owned vertex-major influence buffer, or null for rigid geometry.</param>
    /// <param name="tangents">An already owned authored tangent basis, or null when the source authors none.</param>
    /// <param name="additionalTextureCoordinates">Consecutive already owned sets starting with UV1; null retains only vertex UV0.</param>
    /// <remarks>Index, material, morph and weight domains are checked by <see cref="SceneValidation.Validate"/>.</remarks>
    /// <exception cref="ArgumentNullException">The name, vertex sequence or index sequence is null.</exception>
    /// <exception cref="ArgumentException">A morph target is null or metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public ScenePrimitive(string name, IEnumerable<SceneVertex> vertices, IEnumerable<int> indices,
        int? materialIndex = null, SceneColorEncoding colorEncoding = SceneColorEncoding.FloatingPoint,
        IEnumerable<SceneMorphTarget>? morphTargets = null, string? extrasJson = null,
        SceneSkinInfluences? skinInfluences = null, SceneTangents? tangents = null,
        IEnumerable<SceneTextureCoordinates>? additionalTextureCoordinates = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Vertices = SceneCollections.Copy(vertices);
        Indices = SceneCollections.Copy(indices);
        MaterialIndex = materialIndex;
        ColorEncoding = colorEncoding;
        MorphTargets = SceneCollections.Copy(morphTargets ?? []);
        ExtrasJson = SceneCollections.Extras(extrasJson);
        SkinInfluences = skinInfluences;
        Tangents = tangents;
        AdditionalTextureCoordinates = SceneCollections.Copy(additionalTextureCoordinates ?? []);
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
    /// <summary>Owned vertex-major skin influences, or no skin attributes for rigid geometry.</summary>
    public SceneSkinInfluences? SkinInfluences { get; }
    /// <summary>The authored tangent basis, or no tangents when the source carries none.</summary>
    public SceneTangents? Tangents { get; }
    /// <summary>Consecutive immutable texture-coordinate sets: list ordinal zero represents UV1, followed by UV2 and so on.</summary>
    public IReadOnlyList<SceneTextureCoordinates> AdditionalTextureCoordinates { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
