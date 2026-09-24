namespace Slfx77.Multitool.Core.Models;

/// <summary>An owned indexed scene snapshot retaining geometry, skins and authored animation channels.</summary>
/// <remarks>Renderer capability admission remains separate from source diagnostics. Warnings describe
/// incomplete source data without replacing scene geometry or claiming missing features are implemented.</remarks>
public sealed class SceneDocument
{
    /// <summary>Maximum diagnostic rows retained by one scene, including lazy adapter enumerations.</summary>
    public const int MaximumDiagnostics = 4096;

    /// <summary>Maximum native-state rows copied from an adapter's potentially lazy enumeration.</summary>
    public const int MaximumNativeStates = 65536;
    /// <summary>Maximum retained native JSON UTF-16 payload plus raw block bytes, excluding object and index overhead.</summary>
    public const long MaximumNativePayloadBytes = 256L * 1024 * 1024;

    /// <summary>Copies all root collections; child contracts and encoded images are already immutable snapshots.</summary>
    /// <param name="sourceFormat">A nonblank adapter-defined format identifier.</param>
    /// <param name="name">The document's display label.</param>
    /// <param name="scenes">Ordered scene definitions with explicit root-node indices.</param>
    /// <param name="nodes">Nodes in their exact source index order.</param>
    /// <param name="meshes">Reusable mesh definitions in their exact index order.</param>
    /// <param name="materials">Optional indexed materials; null supplies an empty collection.</param>
    /// <param name="images">Optional indexed encoded images; null supplies an empty collection.</param>
    /// <param name="samplers">Optional independent texture sampling policies.</param>
    /// <param name="animations">Optional indexed animation clips with their authored channel data.</param>
    /// <param name="defaultSceneIndex">The initially selected scene index.</param>
    /// <param name="sourceIdentity">An optional exact identity supplied by the adapter, without filename inference.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata copied independently.</param>
    /// <param name="skins">Optional palettes with exact joint indices and authored inverse bind matrices.</param>
    /// <param name="diagnostics">Optional incomplete-preview warnings, copied in adapter order with an explicit row limit.</param>
    /// <param name="units">Optional declared source units and evidence; null retains existing unspecified legacy conventions.</param>
    /// <param name="sourceBasis">Optional declared source directions and reader normalization provenance.</param>
    /// <param name="nativeStates">Optional bounded native-state rows, independent of typed appearance and extras.</param>
    /// <remarks>Construction owns the collections; <see cref="SceneValidation.Validate"/> checks their cross-references and numeric domains.</remarks>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">The source identifier is blank, a collection contains null, or metadata is not an object.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The diagnostic or native-state row/payload limit is exceeded; no partial document is returned.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public SceneDocument(string sourceFormat, string name, IEnumerable<SceneDefinition> scenes,
        IEnumerable<SceneNode> nodes, IEnumerable<SceneMesh> meshes,
        IEnumerable<SceneMaterial>? materials = null, IEnumerable<SceneImage>? images = null,
        IEnumerable<SceneSampler>? samplers = null, IEnumerable<SceneAnimation>? animations = null,
        int defaultSceneIndex = 0, string? sourceIdentity = null, string? extrasJson = null,
        IEnumerable<SceneSkin>? skins = null, IEnumerable<SceneDiagnostic>? diagnostics = null,
        SceneUnits? units = null, SceneSourceBasis? sourceBasis = null, IEnumerable<SceneNativeState>? nativeStates = null)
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
        Skins = SceneCollections.Copy(skins ?? []);
        Diagnostics = CopyDiagnostics(diagnostics);
        DefaultSceneIndex = defaultSceneIndex;
        SourceIdentity = sourceIdentity;
        ExtrasJson = SceneCollections.Extras(extrasJson);
        Units = units;
        SourceBasis = sourceBasis;
        NativeStates = CopyNativeStates(nativeStates);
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
    /// <summary>Exact indexed clips with morph, transform and matrix channels.</summary>
    public IReadOnlyList<SceneAnimation> Animations { get; }
    /// <summary>Exact indexed skin palettes with authored inverse bind matrices.</summary>
    public IReadOnlyList<SceneSkin> Skins { get; }
    /// <summary>Copied incomplete-preview warnings, independent of capability admission and indexed scene identities.</summary>
    public IReadOnlyList<SceneDiagnostic> Diagnostics { get; }
    /// <summary>The initially selected scene index.</summary>
    public int DefaultSceneIndex { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
    /// <summary>The source unit factor with its evidence, or null for a legacy document without a declaration.</summary>
    public SceneUnits? Units { get; }
    /// <summary>The exact source-basis declaration, or null when the legacy reader provides none.</summary>
    public SceneSourceBasis? SourceBasis { get; }
    /// <summary>Owned native state in source order, separate from portable fields and scoped extras.</summary>
    public IReadOnlyList<SceneNativeState> NativeStates { get; }

    /// <summary>Copies bounded native rows without truncation or repeated raw-block copies.</summary>
    /// <param name="states">Immutable source states; null supplies an empty collection.</param>
    /// <returns>An immutable ordered list preserving repeated native kinds and distinct element occurrences.</returns>
    /// <exception cref="ArgumentException">An entry is null or the declared row/payload budget is exceeded.</exception>
    /// <remarks>Each row already owns its raw payload. The document retains that immutable row and bounds the
    /// total declared payload even when a lazy source repeatedly yields the same row. Iterator failures propagate.</remarks>
    private static IReadOnlyList<SceneNativeState> CopyNativeStates(IEnumerable<SceneNativeState>? states)
    {
        if (states is null) return Array.Empty<SceneNativeState>();
        var copy = new List<SceneNativeState>();
        long bytes = 0;
        foreach (var state in states)
        {
            if (copy.Count == MaximumNativeStates)
                throw new ArgumentOutOfRangeException(nameof(states), "The model exceeds its native-state row budget.");
            if (state is null) throw new ArgumentException("Native-state rows cannot be null.", nameof(states));
            bytes += state.RawByteLength + 2L * state.PayloadJson.Length;
            if (bytes > MaximumNativePayloadBytes)
                throw new ArgumentOutOfRangeException(nameof(states), "The model exceeds its native-state payload budget.");
            copy.Add(state);
        }
        return copy.AsReadOnly();
    }

    /// <summary>Snapshots at most the diagnostic budget and rejects null entries without silently truncating lazy sources.</summary>
    /// <param name="diagnostics">Optional adapter warnings; null supplies an empty collection.</param>
    /// <returns>An immutable ordered collection owned by this scene.</returns>
    /// <exception cref="ArgumentException">A yielded diagnostic is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">More than the declared maximum number of rows is yielded.</exception>
    /// <remarks>Enumeration stops at the first excessive entry, disposes its enumerator and propagates iterator failures.</remarks>
    private static IReadOnlyList<SceneDiagnostic> CopyDiagnostics(IEnumerable<SceneDiagnostic>? diagnostics)
    {
        if (diagnostics is null) return Array.Empty<SceneDiagnostic>();
        var copy = new List<SceneDiagnostic>();
        foreach (var diagnostic in diagnostics)
        {
            if (copy.Count == MaximumDiagnostics)
                throw new ArgumentOutOfRangeException(nameof(diagnostics), "The scene exceeds the diagnostic row limit.");
            if (diagnostic is null) throw new ArgumentException("Scene diagnostics cannot contain null entries.", nameof(diagnostics));
            copy.Add(diagnostic);
        }
        return copy.AsReadOnly();
    }
}
