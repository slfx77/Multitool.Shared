namespace Slfx77.Multitool.Core.Models;

/// <summary>An owned indexed scene snapshot for the supported rigid and morph feature set.</summary>
/// <remarks>Adapters must reject unsupported native capabilities before constructing this snapshot.</remarks>
public sealed class SceneDocument
{
    /// <summary>Copies all root collections; child contracts and encoded images are already immutable snapshots.</summary>
    public SceneDocument(string sourceFormat, string name, IEnumerable<SceneDefinition> scenes,
        IEnumerable<SceneNode> nodes, IEnumerable<SceneMesh> meshes,
        IEnumerable<SceneMaterial>? materials = null, IEnumerable<SceneImage>? images = null,
        IEnumerable<SceneSampler>? samplers = null, IEnumerable<SceneAnimation>? animations = null,
        int defaultSceneIndex = 0, string? sourceIdentity = null, string? extrasJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFormat);
        ArgumentNullException.ThrowIfNull(name);
        SourceFormat = sourceFormat;
        Name = name;
        Scenes = SceneCollections.Copy(scenes);
        Nodes = SceneCollections.Copy(nodes);
        Meshes = SceneCollections.Copy(meshes);
        Materials = SceneCollections.Copy(materials ?? []);
        Images = SceneCollections.Copy(images ?? []);
        Samplers = SceneCollections.Copy(samplers ?? []);
        Animations = SceneCollections.Copy(animations ?? []);
        DefaultSceneIndex = defaultSceneIndex;
        SourceIdentity = sourceIdentity;
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The adapter's source-family identifier.</summary>
    public string SourceFormat { get; }
    /// <summary>The source document label.</summary>
    public string Name { get; }
    /// <summary>An optional caller-supplied exact source identity; never an inferred filename match.</summary>
    public string? SourceIdentity { get; }
    /// <summary>Ordered scene definitions.</summary>
    public IReadOnlyList<SceneDefinition> Scenes { get; }
    /// <summary>Exact indexed nodes.</summary>
    public IReadOnlyList<SceneNode> Nodes { get; }
    /// <summary>Exact indexed reusable meshes.</summary>
    public IReadOnlyList<SceneMesh> Meshes { get; }
    /// <summary>Exact indexed surfaces.</summary>
    public IReadOnlyList<SceneMaterial> Materials { get; }
    /// <summary>Exact indexed encoded images.</summary>
    public IReadOnlyList<SceneImage> Images { get; }
    /// <summary>Exact indexed sampling policies.</summary>
    public IReadOnlyList<SceneSampler> Samplers { get; }
    /// <summary>Exact indexed morph clips.</summary>
    public IReadOnlyList<SceneAnimation> Animations { get; }
    /// <summary>The initially selected scene index.</summary>
    public int DefaultSceneIndex { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
