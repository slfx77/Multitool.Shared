using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned geometry with reader-supplied triangles, optional source topology and exact attribute domains.</summary>
public sealed class ScenePrimitive
{
    private readonly IReadOnlyList<SceneAttributeStream> _attributes = Array.Empty<SceneAttributeStream>();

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
    /// <param name="additionalTextureCoordinates">
    ///     Consecutive already owned sets starting with UV1; null retains only vertex
    ///     UV0.
    /// </param>
    /// <param name="normalMode">Whether rendering uses authored vertex normals or derives flat normals from posed triangles.</param>
    /// <remarks>Index, material, morph and weight domains are checked by <see cref="SceneValidation.Validate" />.</remarks>
    /// <exception cref="ArgumentNullException">The name, vertex sequence or index sequence is null.</exception>
    /// <exception cref="ArgumentException">A morph target is null or metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public ScenePrimitive(string name, IEnumerable<SceneVertex> vertices, IEnumerable<int> indices,
        int? materialIndex = null, SceneColorEncoding colorEncoding = SceneColorEncoding.FloatingPoint,
        IEnumerable<SceneMorphTarget>? morphTargets = null, string? extrasJson = null,
        SceneSkinInfluences? skinInfluences = null, SceneTangents? tangents = null,
        IEnumerable<SceneTextureCoordinates>? additionalTextureCoordinates = null,
        SceneNormalMode normalMode = SceneNormalMode.Vertex)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Vertices = SceneCollections.Copy(vertices);
        Indices = SceneCollections.Copy(indices);
        MaterialIndex = materialIndex;
        ColorEncoding = colorEncoding;
        NormalMode = normalMode;
        MorphTargets = SceneCollections.Copy(morphTargets ?? []);
        ExtrasJson = SceneCollections.Extras(extrasJson);
        SkinInfluences = skinInfluences;
        Tangents = tangents;
        AdditionalTextureCoordinates = SceneCollections.Copy(additionalTextureCoordinates ?? []);
    }

    /// <summary>Shares already owned source buffers and metadata while selecting a target list and material identity.</summary>
    /// <param name="source">The immutable primitive whose geometry and attributes are retained.</param>
    /// <param name="morphTargets">An already owned immutable target-list snapshot.</param>
    /// <param name="materialIndex">The exact material in the containing document, or no material.</param>
    /// <param name="indices">An already owned replacement triangle domain, or null to retain the source indices.</param>
    private ScenePrimitive(ScenePrimitive source, IReadOnlyList<SceneMorphTarget> morphTargets, int? materialIndex,
        IReadOnlyList<int>? indices = null)
    {
        Name = source.Name;
        Vertices = source.Vertices;
        Indices = indices ?? source.Indices;
        MaterialIndex = materialIndex;
        ColorEncoding = source.ColorEncoding;
        NormalMode = source.NormalMode;
        MorphTargets = morphTargets;
        ExtrasJson = source.ExtrasJson;
        SkinInfluences = source.SkinInfluences;
        Tangents = source.Tangents;
        AdditionalTextureCoordinates = source.AdditionalTextureCoordinates;
        Faces = source.Faces;
        PointIndices = source.PointIndices;
        _attributes = source._attributes;
        PrimaryColorAttributeIndex = source.PrimaryColorAttributeIndex;
        Purpose = source.Purpose;
        NormalProvenance = source.NormalProvenance;
        // A replacement of the same count keeps each triangle's place (a winding flip), so the records stay valid.
        Ps1Ordering = Indices.Count == source.Indices.Count ? source.Ps1Ordering : null;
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

    /// <summary>Whether shading uses authored vertex normals or flat normals derived from the posed triangle surface.</summary>
    public SceneNormalMode NormalMode { get; }

    /// <summary>Targets in the exact mesh-wide target order.</summary>
    public IReadOnlyList<SceneMorphTarget> MorphTargets { get; }

    /// <summary>Owned vertex-major skin influences, or no skin attributes for rigid geometry.</summary>
    public SceneSkinInfluences? SkinInfluences { get; }

    /// <summary>
    ///     The authored tangent basis, retained but ignored for flat shading, or no tangents when the source carries
    ///     none.
    /// </summary>
    public SceneTangents? Tangents { get; }

    /// <summary>Consecutive immutable texture-coordinate sets: list ordinal zero represents UV1, followed by UV2 and so on.</summary>
    public IReadOnlyList<SceneTextureCoordinates> AdditionalTextureCoordinates { get; }

    /// <summary>Original polygon sizes and ordered vertex corners, independent of the reader's triangulation.</summary>
    /// <remarks>
    ///     The contract checks index domains, not whether the triangles geometrically reproduce the polygons.
    ///     Readers supply that triangulation; writer admission and fidelity checks establish correspondence.
    /// </remarks>
    public SceneFaceList? Faces { get; init; }

    /// <summary>Explicit source point identities for every split vertex, including the original point-domain size.</summary>
    public ScenePointIndices? PointIndices { get; init; }

    /// <summary>Owned typed source streams in original order; duplicate names retain independent list identities.</summary>
    /// <remarks>
    ///     Reading returns the owned ordered snapshot. Initialization copies immutable stream references
    ///     under the primitive's count and byte limits.
    /// </remarks>
    public IReadOnlyList<SceneAttributeStream> Attributes
    {
        get => _attributes;
        init => _attributes = SceneSourceGeometryValidation.CopyAttributes(value);
    }

    /// <summary>The exact attribute-list ordinal supplying primary RGB/RGBA color, or null to retain legacy vertex colors.</summary>
    /// <remarks>
    ///     Names and semantic labels never identify the primary stream. The selected stream must use a vertex
    ///     or explicitly mapped point domain with three or four Float32 or normalized integer components. Its declared
    ///     color space remains authoritative; unknown interpretation requires an explicit writer limitation.
    /// </remarks>
    public int? PrimaryColorAttributeIndex { get; init; }

    /// <summary>The source geometry's intended use; defaults preserve ordinary legacy render geometry.</summary>
    public ScenePrimitivePurpose Purpose { get; init; } = ScenePrimitivePurpose.Render;

    /// <summary>Optional source normal provenance, separate from the legacy shading mode.</summary>
    public SceneNormalProvenance? NormalProvenance { get; init; }

    /// <summary>
    ///     The PlayStation ordering-table inputs of each triangle, for a PS1 GPU route; null for ordinary geometry.
    /// </summary>
    /// <remarks>
    ///     Only a PS1 GPU route reads it (<see cref="ScenePs1GpuValidation" />); GLB and .blend writers ignore it. A
    ///     copy that replaces the triangle indices keeps it only for the same triangle count. Omitted from model dumps
    ///     when null.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenePs1Ordering? Ps1Ordering { get; init; }

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }

    /// <summary>Copies a replacement target list while sharing this primitive's already owned immutable data.</summary>
    /// <param name="morphTargets">The complete ordered target domain to snapshot.</param>
    /// <returns>A new primitive retaining every field except its target-list container.</returns>
    internal ScenePrimitive WithMorphTargets(IEnumerable<SceneMorphTarget> morphTargets)
    {
        return new ScenePrimitive(this, SceneCollections.Copy(morphTargets), MaterialIndex);
    }

    /// <summary>Rebinds the material while sharing every already owned geometry, morph and source-attribute buffer.</summary>
    /// <param name="materialIndex">The replacement document-relative material index, or no material.</param>
    /// <returns>An immutable primitive differing only in its material identity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The supplied material index is negative.</exception>
    public ScenePrimitive WithMaterialIndex(int? materialIndex)
    {
        if (materialIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(materialIndex));
        }

        return new ScenePrimitive(this, MorphTargets, materialIndex);
    }

    /// <summary>Copies replacement triangle indices while sharing every immutable vertex and attribute buffer.</summary>
    /// <param name="indices">The replacement corner order; document validation checks complete triples and vertex references.</param>
    /// <returns>A new primitive retaining geometry attributes, morphs, complete influences and source metadata.</returns>
    /// <exception cref="ArgumentNullException">The replacement index sequence is null.</exception>
    public ScenePrimitive WithTriangleIndices(IEnumerable<int> indices)
    {
        return new ScenePrimitive(this, MorphTargets, MaterialIndex, SceneCollections.Copy(indices));
    }
}
