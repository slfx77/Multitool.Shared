// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Lowers a world model's source geometry forms, which the shared native scene stack refuses at pose admission, to the
///     portable form the stack draws, without changing what a world view draws.
/// </summary>
/// <remarks>
///     <para>
///         A reader that keeps a source's topology for exact export (face lists, point identities, typed attribute streams
///         such as XnGine's texel coordinates and plane ordinals, the provenance of its normals) or keeps its quantized
///         vertex normals verbatim produces a document the native stack refuses ("Source geometry requires explicit
///         lowering", "Vertex normals must be unit length"). Per primitive, the lowering drops the normal provenance (it
///         restates <see cref="ScenePrimitive.NormalMode" />, which stays), the face list and the point indices (the
///         reader's triangulation, which stays, is what is drawn), and every attribute stream when none is the primary
///         color (no other stream reaches a drawn pixel). On a <see cref="SceneNormalMode.Vertex" /> primitive it rescales
///         each vertex normal whose squared length is outside the admission's tolerance to unit length; shading uses the
///         direction, which the rescale keeps. A primitive whose skin retains Granny 2 four-weight bytes keeps its normals,
///         because the admission retains their amplitude there. Per document, it drops the source's extras, which a world
///         view never reads and which, for a model that is itself a composition, would carry that composition's whole
///         metadata into the world's: a Daggerfall city's 45 blocks exceed the composer's one Mi source-character budget
///         twice over.
///     </para>
///     <para>
///         It refuses rather than approximates (<see cref="NotSupportedException" />, naming the model, mesh and
///         primitive): a primary color stream (its values would have to replace the vertex colors), a purpose other than
///         <see cref="ScenePrimitivePurpose.Render" /> (such geometry is not drawn, and removing it would renumber the
///         mesh), a zero vertex normal on a rescaled primitive (there is no direction to keep), and a rescale on a
///         primitive with morph targets or tangents (their deltas and frames are authored against the source amplitude).
///         Everything else (vertex order, triangles, positions, colors, texture coordinates, skins, materials, images,
///         nodes, scenes, layer sets) is shared or copied unchanged, and the lowered document is the source itself when
///         nothing applies. This is interim, like <see cref="WorldSceneLayerLowering" />: the consumer's own renderer
///         replaces the shared default presenter later.
///     </para>
/// </remarks>
public sealed class WorldSceneSourceLowering
{
    /// <summary>The admission's squared-length tolerance for a vertex normal, which a lowered normal meets.</summary>
    public const float NormalLengthSquaredTolerance = 0.0001f;

    /// <summary>Retains a completed lowering.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="document">The lowered document.</param>
    /// <param name="modelKey">The world content key, or null.</param>
    /// <param name="counts">What was lowered.</param>
    private WorldSceneSourceLowering(ModelDocument source, ModelDocument document, string? modelKey, Tally counts)
    {
        Source = source;
        Document = document;
        ModelKey = modelKey;
        LoweredPrimitiveCount = counts.Primitives;
        NormalProvenanceCount = counts.Provenance;
        FaceListCount = counts.Faces;
        PointIndexCount = counts.Points;
        AttributeStreamCount = counts.Attributes;
        RenormalizedNormalCount = counts.Normals;
        MinimumRenormalizedLengthSquared = counts.Normals > 0 ? counts.MinimumLengthSquared : null;
        MaximumRenormalizedLengthSquared = counts.Normals > 0 ? counts.MaximumLengthSquared : null;
        ExtrasCharacterCount = counts.Extras;
    }

    /// <summary>Gets the source document.</summary>
    public ModelDocument Source { get; }

    /// <summary>Gets the lowered document; <see cref="Source" /> itself when nothing was lowered.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the world content key the source was loaded by, or null when the caller gave none.</summary>
    public string? ModelKey { get; }

    /// <summary>Gets the number of primitives that were replaced by a lowered copy.</summary>
    public int LoweredPrimitiveCount { get; }

    /// <summary>Gets the number of normal provenance declarations dropped.</summary>
    public int NormalProvenanceCount { get; }

    /// <summary>Gets the number of source face lists dropped.</summary>
    public int FaceListCount { get; }

    /// <summary>Gets the number of source point-index tables dropped.</summary>
    public int PointIndexCount { get; }

    /// <summary>Gets the number of source attribute streams dropped.</summary>
    public int AttributeStreamCount { get; }

    /// <summary>Gets the number of vertex normals rescaled to unit length.</summary>
    public int RenormalizedNormalCount { get; }

    /// <summary>Gets the smallest squared length among the rescaled normals, or null when none was rescaled.</summary>
    public float? MinimumRenormalizedLengthSquared { get; }

    /// <summary>Gets the largest squared length among the rescaled normals, or null when none was rescaled.</summary>
    public float? MaximumRenormalizedLengthSquared { get; }

    /// <summary>Gets the length, in UTF-16 characters, of the document extras the lowered document does not carry.</summary>
    public int ExtrasCharacterCount { get; }

    /// <summary>Gets whether <see cref="Document" /> is a lowered copy.</summary>
    public bool IsLowered => !ReferenceEquals(Source, Document);

    /// <summary>Lowers a model's source geometry forms for a world view.</summary>
    /// <param name="document">The model, as a world's content provider returned it (after its layer sets are lowered).</param>
    /// <param name="modelKey">The world content key the model was loaded by, for the record and messages; null when unknown.</param>
    /// <param name="cancellationToken">Checked while walking meshes, primitives and vertices.</param>
    /// <returns>The lowering, whose <see cref="Document" /> carries no source geometry form.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">A primitive carries a form the lowering cannot lower exactly.</exception>
    /// <exception cref="OperationCanceledException">The lowering was canceled.</exception>
    public static WorldSceneSourceLowering Lower(ModelDocument document, string? modelKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var counts = new Tally();
        var label = modelKey ?? document.Name;
        SceneMesh[]? meshes = null;
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            ScenePrimitive[]? primitives = null;
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[primitiveIndex];
                var lowered = LowerPrimitive(primitive, new PrimitiveSite(label, meshIndex, primitiveIndex), counts,
                    cancellationToken);
                if (ReferenceEquals(lowered, primitive)) continue;
                primitives ??= [.. mesh.Primitives];
                primitives[primitiveIndex] = lowered;
            }

            if (primitives is null) continue;
            meshes ??= [.. document.Meshes];
            meshes[meshIndex] = new SceneMesh(mesh.Name, primitives, mesh.ExtrasJson, mesh.MorphWeights);
        }

        counts.Extras = document.ExtrasJson?.Length ?? 0;
        if (meshes is null && document.ExtrasJson is null)
            return new WorldSceneSourceLowering(document, document, modelKey, counts);
        cancellationToken.ThrowIfCancellationRequested();
        var result = new ModelDocument(document.SourceFormat, document.Name, document.Scenes, document.Nodes,
                meshes ?? document.Meshes, document.Materials, document.Images, document.Samplers, document.Animations,
                document.DefaultSceneIndex, document.SourceIdentity, null, document.Skins, document.Diagnostics,
                document.Units, document.SourceBasis, document.NativeStates, document.LayerSets, document.Palettes,
                document.Cameras)
            { SourceProvenance = document.SourceProvenance, ReflectedFaces = document.ReflectedFaces };
        return new WorldSceneSourceLowering(document, result, modelKey, counts);
    }

    /// <summary>Lowers one primitive, or returns it when it carries nothing to lower.</summary>
    /// <param name="primitive">The source primitive.</param>
    /// <param name="site">Where the primitive is, for refusals.</param>
    /// <param name="counts">The running counts.</param>
    /// <param name="cancellationToken">Checked every 1,024 vertices.</param>
    /// <returns>The lowered copy, or the source primitive.</returns>
    /// <exception cref="NotSupportedException">The primitive carries a form that cannot be lowered exactly.</exception>
    private static ScenePrimitive LowerPrimitive(ScenePrimitive primitive, PrimitiveSite site, Tally counts,
        CancellationToken cancellationToken)
    {
        if (primitive.Purpose != ScenePrimitivePurpose.Render)
            throw Refuse(site, primitive, "has the purpose " + primitive.Purpose + "; a world view draws only " +
                                          "render geometry and cannot remove it without renumbering the mesh");
        if (primitive.PrimaryColorAttributeIndex is not null)
            throw Refuse(site, primitive, "selects a primary color attribute stream, whose values a world view " +
                                          "cannot carry into the vertex colors exactly");

        var vertices = Renormalize(primitive, site, counts, cancellationToken);
        var forms = primitive.NormalProvenance is not null || primitive.Faces is not null ||
                    primitive.PointIndices is not null || primitive.Attributes.Count != 0;
        if (!forms && vertices is null) return primitive;

        counts.Primitives++;
        if (primitive.NormalProvenance is not null) counts.Provenance++;
        if (primitive.Faces is not null) counts.Faces++;
        if (primitive.PointIndices is not null) counts.Points++;
        counts.Attributes += primitive.Attributes.Count;
        return new ScenePrimitive(primitive.Name, vertices ?? primitive.Vertices, primitive.Indices,
            primitive.MaterialIndex, primitive.ColorEncoding, primitive.MorphTargets, primitive.ExtrasJson,
            primitive.SkinInfluences, primitive.Tangents, primitive.AdditionalTextureCoordinates, primitive.NormalMode)
        {
            Purpose = primitive.Purpose
        };
    }

    /// <summary>Rescales the vertex normals the admission would refuse, or returns null when none needs it.</summary>
    /// <param name="primitive">The source primitive.</param>
    /// <param name="site">Where the primitive is, for refusals.</param>
    /// <param name="counts">The running counts.</param>
    /// <param name="cancellationToken">Checked every 1,024 vertices.</param>
    /// <returns>The vertex copy with unit normals, or null.</returns>
    /// <exception cref="NotSupportedException">A normal is zero, or the primitive carries morph targets or tangents.</exception>
    private static SceneVertex[]? Renormalize(ScenePrimitive primitive, PrimitiveSite site, Tally counts,
        CancellationToken cancellationToken)
    {
        // Flat primitives ignore stored normals, and a retained Granny 2 skin keeps their amplitude by admission.
        if (primitive.NormalMode != SceneNormalMode.Vertex ||
            primitive.SkinInfluences?.Granny2FourWeightBytes is not null) return null;
        SceneVertex[]? vertices = null;
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var vertex = primitive.Vertices[index];
            var lengthSquared = vertex.Normal.LengthSquared();
            // A non-finite normal is left to the admission, which names it.
            if (!float.IsFinite(lengthSquared) || MathF.Abs(lengthSquared - 1) <= NormalLengthSquaredTolerance)
                continue;
            if (lengthSquared == 0)
                throw Refuse(site, primitive, string.Create(CultureInfo.InvariantCulture,
                    $"has a zero vertex normal (vertex {index}), which has no direction to keep"));
            if (primitive.MorphTargets.Count != 0 || primitive.Tangents is not null)
                throw Refuse(site, primitive, "needs its vertex normals rescaled but carries morph targets or " +
                                              "tangents authored against their source length");
            vertices ??= [.. primitive.Vertices];
            vertices[index] = vertex with { Normal = Vector3.Normalize(vertex.Normal) };
            counts.Normals++;
            counts.MinimumLengthSquared = MathF.Min(counts.MinimumLengthSquared, lengthSquared);
            counts.MaximumLengthSquared = MathF.Max(counts.MaximumLengthSquared, lengthSquared);
        }

        return vertices;
    }

    /// <summary>Builds the refusal for a primitive the lowering cannot lower exactly.</summary>
    /// <param name="site">Where the primitive is.</param>
    /// <param name="primitive">The primitive.</param>
    /// <param name="reason">What it carries, as a predicate.</param>
    /// <returns>The exception to throw.</returns>
    private static NotSupportedException Refuse(PrimitiveSite site, ScenePrimitive primitive, string reason)
    {
        return new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"World model '{site.Model}' mesh {site.Mesh} primitive {site.Primitive} ('{primitive.Name}') {reason}."));
    }

    /// <summary>Where a primitive is: its model's key or name, its mesh and its index in the mesh.</summary>
    /// <param name="Model">The model key, or the document name.</param>
    /// <param name="Mesh">The mesh index.</param>
    /// <param name="Primitive">The primitive index in the mesh.</param>
    private readonly record struct PrimitiveSite(string Model, int Mesh, int Primitive);

    /// <summary>The running counts of one lowering.</summary>
    private sealed class Tally
    {
        /// <summary>Gets or sets the primitives replaced by a lowered copy.</summary>
        public int Primitives { get; set; }

        /// <summary>Gets or sets the normal provenance declarations dropped.</summary>
        public int Provenance { get; set; }

        /// <summary>Gets or sets the face lists dropped.</summary>
        public int Faces { get; set; }

        /// <summary>Gets or sets the point-index tables dropped.</summary>
        public int Points { get; set; }

        /// <summary>Gets or sets the attribute streams dropped.</summary>
        public int Attributes { get; set; }

        /// <summary>Gets or sets the vertex normals rescaled.</summary>
        public int Normals { get; set; }

        /// <summary>Gets or sets the smallest squared length rescaled.</summary>
        public float MinimumLengthSquared { get; set; } = float.MaxValue;

        /// <summary>Gets or sets the largest squared length rescaled.</summary>
        public float MaximumLengthSquared { get; set; }

        /// <summary>Gets or sets the document extras characters dropped.</summary>
        public int Extras { get; set; }
    }
}
