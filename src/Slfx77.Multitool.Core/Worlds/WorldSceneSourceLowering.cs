// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Lowers a world model's source geometry forms and source images, which the shared native scene stack refuses at pose
///     admission and texture preparation, and its repeated samplers, which the stack charges past its descriptor cap, to
///     the portable form the stack draws, without changing what a world view draws.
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
///         direction, which the rescale keeps. A primitive whose skin retains Granny 2 four-weight bytes keeps its
///         normals,
///         because the admission retains their amplitude there. Per document, it drops the source's extras, which a world
///         view never reads and which, for a model that is itself a composition, would carry that composition's whole
///         metadata into the world's: a Daggerfall city's 45 blocks exceed the composer's one Mi source-character budget
///         twice over.
///     </para>
///     <para>
///         Per image, a source-form image (an original in its native container, such as an XnGine TEXTURE record or a
///         Shadowkey texture, with a PNG beside it) becomes a legacy PNG image of exactly the bytes the GLB writer copies
///         for it ("png-copy"), chosen in the writer's order: a derived image's produced payload; otherwise the original
///         when it is PNG, else a PNG or DDS standard payload, else, when neither is a PNG, DDS or TGA container, a
///         derivation's payload. The native stack's texture preparation copies only legacy PNG content ("Source images
///         require explicit lowering before copying legacy PNG content"); the image name and extras are kept, and the
///         source's palette reference and provenance are not carried.
///     </para>
///     <para>
///         Per document, equal-valued samplers are merged into the first sampler of their value, and every material and
///         source-layer binding is remapped to it. A classic scene reader composes its sub-models, so each keeps its own
///         copy of one sampler value (177 in Daggerfall's Privateer's Hold, 321 in Battlespire's first level, 479 on
///         Redguard's island), and the native stack, which keeps equal-valued samplers distinct by index, charges each
///         its own descriptor table past its sampler-descriptor cap. A <see cref="SceneSampler" /> is only its wrap and
///         filter values, so what is drawn is unchanged; distinct values stay distinct and in their first order.
///     </para>
///     <para>
///         It refuses rather than approximates (<see cref="NotSupportedException" />, naming the model, mesh and
///         primitive): a primary color stream (its values would have to replace the vertex colors), a purpose other than
///         <see cref="ScenePrimitivePurpose.Render" /> (such geometry is not drawn, and removing it would renumber the
///         mesh), a zero vertex normal on a rescaled primitive (there is no direction to keep), and a rescale on a
///         primitive with morph targets or tangents (their deltas and frames are authored against the source amplitude);
///         and, naming the model and image, a source image whose selected payload is not PNG (a DDS or TGA would need a
///         decode this lowering does not do), one with display transforms, and premultiplied or auxiliary alpha.
///         Everything else (vertex order, triangles, positions, colors, texture coordinates, skins, material values,
///         sampler values, nodes apart from their roles, scenes, layer sets) is shared or copied unchanged, and the
///         lowered
///         document is the source itself when nothing applies. This is interim, like
///         <see cref="WorldSceneLayerLowering" />: the consumer's own renderer
///         replaces the shared default presenter later.
///     </para>
///     <para>
///         Per node, a source role other than <see cref="SceneNodeRole.Transform" /> is restated as Transform, because the
///         pose admission refuses any other role ("requires explicit source-role or billboard lowering") even when the
///         node's layer set is hidden: a Brotherhood of Steel level keeps its placements as
///         <see cref="SceneNodeRole.Marker" />
///         nodes for the GLB and Blender writers. It follows the GLB writer's draw rule (a node's own mesh is drawn under
///         no
///         role, Transform or Joint): a <see cref="SceneNodeRole.Joint" /> keeps its geometry; a helper, marker, collision
///         or no-draw node loses its own mesh with its skin, morph weights and rigid binding, and keeps its authored
///         transform form, visibility, children (whose drawing stays the layer sets' decision), presentation and
///         billboard.
///         An undefined role is left to the admission, which names it.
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
        LoweredImageCount = counts.Images;
        MergedSamplerCount = counts.Samplers;
        LoweredRoleNodeCount = counts.Roles;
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

    /// <summary>Gets the number of source-form images replaced by a legacy PNG of their selected payload.</summary>
    public int LoweredImageCount { get; }

    /// <summary>Gets the number of samplers merged into an earlier sampler of equal value (and so not carried).</summary>
    public int MergedSamplerCount { get; }

    /// <summary>Gets the number of nodes whose source role was restated as <see cref="SceneNodeRole.Transform" />.</summary>
    public int LoweredRoleNodeCount { get; }

    /// <summary>Gets whether <see cref="Document" /> is a lowered copy.</summary>
    public bool IsLowered => !ReferenceEquals(Source, Document);

    /// <summary>Lowers a model's source geometry forms for a world view.</summary>
    /// <param name="document">The model, as a world's content provider returned it (after its layer sets are lowered).</param>
    /// <param name="modelKey">The world content key the model was loaded by, for the record and messages; null when unknown.</param>
    /// <param name="cancellationToken">Checked while walking meshes, primitives and vertices.</param>
    /// <returns>The lowering, whose <see cref="Document" /> carries no source geometry form.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">A primitive or an image carries a form the lowering cannot lower exactly.</exception>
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
                if (ReferenceEquals(lowered, primitive))
                {
                    continue;
                }

                primitives ??= [.. mesh.Primitives];
                primitives[primitiveIndex] = lowered;
            }

            if (primitives is null)
            {
                continue;
            }

            meshes ??= [.. document.Meshes];
            meshes[meshIndex] = new SceneMesh(mesh.Name, primitives, mesh.ExtrasJson, mesh.MorphWeights);
        }

        var images = LowerImages(document, label, counts, cancellationToken);
        var samplers = MergeSamplers(document, counts, cancellationToken);
        var nodes = LowerRoles(document, counts, cancellationToken);
        counts.Extras = document.ExtrasJson?.Length ?? 0;
        if (meshes is null && images is null && samplers is null && nodes is null && document.ExtrasJson is null)
        {
            return new WorldSceneSourceLowering(document, document, modelKey, counts);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = new ModelDocument(document.SourceFormat, document.Name, document.Scenes, nodes ?? document.Nodes,
                meshes ?? document.Meshes, samplers?.Materials ?? document.Materials, images ?? document.Images,
                samplers?.Samplers ?? document.Samplers, document.Animations,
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
        {
            throw Refuse(site, primitive, "has the purpose " + primitive.Purpose + "; a world view draws only " +
                                          "render geometry and cannot remove it without renumbering the mesh");
        }

        if (primitive.PrimaryColorAttributeIndex is not null)
        {
            throw Refuse(site, primitive, "selects a primary color attribute stream, whose values a world view " +
                                          "cannot carry into the vertex colors exactly");
        }

        var vertices = Renormalize(primitive, site, counts, cancellationToken);
        var forms = primitive.NormalProvenance is not null || primitive.Faces is not null ||
                    primitive.PointIndices is not null || primitive.Attributes.Count != 0;
        if (!forms && vertices is null)
        {
            return primitive;
        }

        counts.Primitives++;
        if (primitive.NormalProvenance is not null)
        {
            counts.Provenance++;
        }

        if (primitive.Faces is not null)
        {
            counts.Faces++;
        }

        if (primitive.PointIndices is not null)
        {
            counts.Points++;
        }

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
            primitive.SkinInfluences?.Granny2FourWeightBytes is not null)
        {
            return null;
        }

        SceneVertex[]? vertices = null;
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var vertex = primitive.Vertices[index];
            var lengthSquared = vertex.Normal.LengthSquared();
            // A non-finite normal is left to the admission, which names it.
            if (!float.IsFinite(lengthSquared) || MathF.Abs(lengthSquared - 1) <= NormalLengthSquaredTolerance)
            {
                continue;
            }

            if (lengthSquared == 0)
            {
                throw Refuse(site, primitive, string.Create(CultureInfo.InvariantCulture,
                    $"has a zero vertex normal (vertex {index}), which has no direction to keep"));
            }

            if (primitive.MorphTargets.Count != 0 || primitive.Tangents is not null)
            {
                throw Refuse(site, primitive, "needs its vertex normals rescaled but carries morph targets or " +
                                              "tangents authored against their source length");
            }

            vertices ??= [.. primitive.Vertices];
            vertices[index] = vertex with { Normal = Vector3.Normalize(vertex.Normal) };
            counts.Normals++;
            counts.MinimumLengthSquared = MathF.Min(counts.MinimumLengthSquared, lengthSquared);
            counts.MaximumLengthSquared = MathF.Max(counts.MaximumLengthSquared, lengthSquared);
        }

        return vertices;
    }

    /// <summary>Replaces each source-form image by a legacy PNG of the payload the GLB writer copies, or returns null.</summary>
    /// <param name="document">The model.</param>
    /// <param name="label">The model key or name, for refusals.</param>
    /// <param name="counts">The running counts.</param>
    /// <param name="cancellationToken">Checked per image.</param>
    /// <returns>The image list with lowered copies, or null when no image is in source form.</returns>
    /// <exception cref="NotSupportedException">An image's form cannot be carried by a legacy PNG exactly.</exception>
    private static SceneImage[]? LowerImages(ModelDocument document, string label, Tally counts,
        CancellationToken cancellationToken)
    {
        SceneImage[]? images = null;
        for (var index = 0; index < document.Images.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = document.Images[index];
            if (image.Source is not { } source)
            {
                continue;
            }

            if (source.DisplayTransforms.Count != 0)
            {
                throw RefuseImage(label, index, image, "declares display transforms, which a legacy PNG cannot carry");
            }

            if (source.Descriptor.AlphaMeaning is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
            {
                throw RefuseImage(label, index, image,
                    "declares " + source.Descriptor.AlphaMeaning + " alpha, which a legacy PNG cannot carry");
            }

            var payload = SelectPayload(source) ??
                          throw RefuseImage(label, index, image, "has no content (" + source.MissingReason + ")");
            if (!IsContainer(payload.Container, "png"))
            {
                throw RefuseImage(label, index, image, "would be copied from a " + payload.Container +
                                                       " payload, which needs a decode this lowering does not do");
            }

            images ??= [.. document.Images];
            images[index] = new SceneImage(image.Name, payload.Content, image.ExtrasJson);
            counts.Images++;
        }

        return images;
    }

    /// <summary>
    ///     Merges each sampler into the first sampler of its value and remaps every material binding, or returns null when
    ///     every value is distinct.
    /// </summary>
    /// <param name="document">The model.</param>
    /// <param name="counts">The running counts.</param>
    /// <param name="cancellationToken">Checked per sampler and per material.</param>
    /// <returns>The remapped materials and the distinct samplers in their first order, or null.</returns>
    private static MergedSamplers? MergeSamplers(ModelDocument document, Tally counts,
        CancellationToken cancellationToken)
    {
        var first = new Dictionary<SceneSampler, int>();
        var targets = new int[document.Samplers.Count];
        var kept = new List<SceneSampler>();
        for (var index = 0; index < targets.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sampler = document.Samplers[index];
            if (!first.TryGetValue(sampler, out var target))
            {
                target = kept.Count;
                first.Add(sampler, target);
                kept.Add(sampler);
            }

            targets[index] = target;
        }

        if (kept.Count == targets.Length)
        {
            return null;
        }

        counts.Samplers = targets.Length - kept.Count;
        var materials = new SceneMaterial[document.Materials.Count];
        for (var index = 0; index < materials.Length; index++)
        {
            // An index outside the sampler list is left as it is for the document's own validation to name.
            materials[index] = ModelCompositionResources.Material(document.Materials[index],
                binding => (uint)binding.SamplerIndex < (uint)targets.Length
                    ? binding with { SamplerIndex = targets[binding.SamplerIndex] }
                    : binding, cancellationToken);
        }

        return new MergedSamplers(materials, [.. kept]);
    }

    /// <summary>
    ///     The payload the GLB writer selects for a source image (<c>ModelGltfImages</c>, kept in the same order): a derived
    ///     image's produced payload; otherwise the original, replaced by a PNG or DDS standard payload when the original is
    ///     not PNG, then by a derivation's payload when the choice is still no PNG, DDS or TGA container.
    /// </summary>
    /// <param name="source">The image source.</param>
    /// <returns>The selected payload, or null when the content is unresolved.</returns>
    private static SceneImagePayload? SelectPayload(SceneImageSource source)
    {
        if (source.Origin == SceneImageOrigin.Derived)
        {
            return source.Derivation?.Payload;
        }

        if (source.Original is not { } payload)
        {
            return null;
        }

        if (!IsContainer(payload.Container, "png") && source.StandardPayload?.Payload is { } standard &&
            (IsContainer(standard.Container, "png") || IsContainer(standard.Container, "dds")))
        {
            payload = standard;
        }

        if (!IsContainer(payload.Container, "png") && !IsContainer(payload.Container, "dds") &&
            !IsContainer(payload.Container, "tga") && source.Derivation?.Payload is { } recovery)
        {
            payload = recovery;
        }

        return payload;
    }

    /// <summary>The writer's explicit container aliases: the bare format or its image/ media type (and DDS/TGA's own).</summary>
    /// <param name="container">The declared container.</param>
    /// <param name="format">png, dds or tga.</param>
    private static bool IsContainer(string container, string format)
    {
        return container.Equals(format, StringComparison.OrdinalIgnoreCase) ||
               container.Equals("image/" + format, StringComparison.OrdinalIgnoreCase) ||
               (format == "dds" && container.Equals("image/vnd-ms.dds", StringComparison.OrdinalIgnoreCase)) ||
               (format == "tga" && container.Equals("image/x-tga", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Builds the refusal for an image the lowering cannot lower exactly.</summary>
    /// <param name="label">The model key or name.</param>
    /// <param name="index">The image index.</param>
    /// <param name="image">The image.</param>
    /// <param name="reason">What it carries, as a predicate.</param>
    /// <returns>The exception to throw.</returns>
    private static NotSupportedException RefuseImage(string label, int index, SceneImage image, string reason)
    {
        return new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"World model '{label}' image {index} ('{image.Name}') {reason}."));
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

    /// <summary>Restates every node role other than Transform (see the type remarks), or returns null when none is declared.</summary>
    /// <param name="document">The model.</param>
    /// <param name="counts">The running counts.</param>
    /// <param name="cancellationToken">Checked every 1,024 nodes.</param>
    /// <returns>The lowered node list, or null when no node declares such a role.</returns>
    private static SceneNode[]? LowerRoles(ModelDocument document, Tally counts, CancellationToken cancellationToken)
    {
        SceneNode[]? nodes = null;
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var node = document.Nodes[index];
            if (node.Role is not { } role || role == SceneNodeRole.Transform || !Enum.IsDefined(role))
            {
                continue;
            }

            nodes ??= [.. document.Nodes];
            nodes[index] = Ordinary(node, role == SceneNodeRole.Joint);
            counts.Roles++;
        }

        return nodes;
    }

    /// <summary>
    ///     A copy of a node declaring <see cref="SceneNodeRole.Transform" /> in its own authored transform form (a Granny 2
    ///     frame, a linear slot or TRS components keep their constructor), with or without its geometry: the mesh, skin and
    ///     morph weights, and the rigid binding, which needs the mesh.
    /// </summary>
    /// <param name="source">The node.</param>
    /// <param name="keepGeometry">Whether the node keeps its own mesh.</param>
    /// <returns>The copy.</returns>
    private static SceneNode Ordinary(SceneNode source, bool keepGeometry)
    {
        var mesh = keepGeometry ? source.MeshIndex : null;
        var skin = keepGeometry ? source.SkinIndex : null;
        var morphWeights = keepGeometry ? source.MorphWeights : null;
        var rigid = keepGeometry ? source.RigidSkinBinding : null;
        if (source.Granny2Transform is { } granny2)
        {
            return new SceneNode(source.Name, granny2, source.Children, mesh, source.ExtrasJson, skin,
                source.Presentation, morphWeights, source.CameraIndex)
            {
                Visible = source.Visible, Role = SceneNodeRole.Transform, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition,
                RigidSkinBinding = rigid
            };
        }

        if (source.LocalLinearTrs is { } linear)
        {
            return new SceneNode(source.Name, linear, source.Children, mesh, source.ExtrasJson, skin,
                source.Presentation, morphWeights, source.CameraIndex)
            {
                Visible = source.Visible, Role = SceneNodeRole.Transform, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition,
                RigidSkinBinding = rigid
            };
        }

        if (source.LocalTrs is { } trs)
        {
            return new SceneNode(source.Name, trs, source.Children, mesh, source.ExtrasJson, skin,
                source.Presentation, morphWeights, source.CameraIndex)
            {
                Visible = source.Visible, Role = SceneNodeRole.Transform, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition,
                RigidSkinBinding = rigid
            };
        }

        return new SceneNode(source.Name, source.LocalTransform, source.Children, mesh, source.ExtrasJson, skin,
            source.Presentation, morphWeights, source.CameraIndex)
        {
            Visible = source.Visible, Role = SceneNodeRole.Transform, Billboard = source.Billboard,
            RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition,
            RigidSkinBinding = rigid
        };
    }

    /// <summary>A sampler merge: every material with its bindings remapped, and the distinct samplers.</summary>
    /// <param name="Materials">The document's materials, in order, each remapped.</param>
    /// <param name="Samplers">The distinct samplers, in the order of their first occurrence.</param>
    private sealed record MergedSamplers(SceneMaterial[] Materials, SceneSampler[] Samplers);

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

        /// <summary>Gets or sets the source images lowered to legacy PNG.</summary>
        public int Images { get; set; }

        /// <summary>Gets or sets the samplers merged into an earlier sampler of equal value.</summary>
        public int Samplers { get; set; }

        /// <summary>Gets or sets the nodes whose source role was restated as Transform.</summary>
        public int Roles { get; set; }
    }
}
