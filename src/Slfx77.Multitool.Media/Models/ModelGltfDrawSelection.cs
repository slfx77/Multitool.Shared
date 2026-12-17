// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Selects ordinary draw resources and their required image preparation inputs without dispatching on
///     application-native kinds.
/// </summary>
internal static class ModelGltfDrawSelection
{
    /// <summary>
    ///     Resolves selected node instances, Render primitives, ordinary material bindings, and recognized
    ///     normal-companion inputs.
    /// </summary>
    /// <param name="document">The immutable original source document.</param>
    /// <param name="layers">The exact document-bound layer plan; this implementation does not change hierarchy visibility.</param>
    /// <param name="cancellationToken">Cancels graph, primitive, binding, and evidence scans.</param>
    /// <returns>Immutable source-to-output maps, with an explicit unsupported result for invalidated morph targets.</returns>
    /// <exception cref="ArgumentException">The layer plan belongs to another source document.</exception>
    /// <exception cref="InvalidDataException">A relevant source index, purpose, role, or fidelity budget is invalid.</exception>
    /// <remarks>
    ///     No vertex or pixel data is read. A writer-recognized normal-companion recipe retains its scalar
    ///     input for preparation and remapping; material admission still validates the recipe. Final resource compaction
    ///     omits original images consumed only by derived outputs. Other unprojected source layers remain material-admission
    ///     issues and do not cause their images to be prepared or embedded. Images whose content is unresolved are never
    ///     planned; material admission reports each omitted binding.
    /// </remarks>
    internal static ModelGltfDrawPlan Plan(ModelDocument document, ModelGltfLayerPlan layers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layers);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(document, layers.Source))
        {
            throw new ArgumentException("The draw selection requires a layer plan bound to this exact document.",
                nameof(layers));
        }

        var reachable = ReachableNodes(document, layers, cancellationToken);
        var eligibleNodes = new bool[document.Nodes.Count];
        var usedMeshes = new bool[document.Meshes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.Role is { } role && !Enum.IsDefined(role))
            {
                throw new InvalidDataException("Unknown source node role.");
            }

            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            RequireIndex(mesh, document.Meshes.Count, "node mesh");
            eligibleNodes[index] = reachable[index] && layers.Nodes[index].KeepMesh && Ordinary(node.Role);
            if (eligibleNodes[index])
            {
                usedMeshes[mesh] = true;
            }
        }

        var primitives = new IReadOnlyList<int>[document.Meshes.Count];
        var usedMaterials = new bool[document.Materials.Count];
        for (var mesh = 0; mesh < document.Meshes.Count; mesh++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var selected = new List<int>();
            for (var primitive = 0; primitive < document.Meshes[mesh].Primitives.Count; primitive++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var source = document.Meshes[mesh].Primitives[primitive];
                if (!Enum.IsDefined(source.Purpose))
                {
                    throw new InvalidDataException("Unknown source primitive purpose.");
                }

                if (!usedMeshes[mesh] || source.Purpose != ScenePrimitivePurpose.Render)
                {
                    continue;
                }

                selected.Add(primitive);
                if (source.MaterialIndex is { } material)
                {
                    RequireIndex(material, usedMaterials.Length, "primitive material");
                    usedMaterials[material] = true;
                }
            }

            usedMeshes[mesh] = selected.Count != 0;
            primitives[mesh] = selected.AsReadOnly();
        }

        var usedImages = new bool[document.Images.Count];
        for (var material = 0; material < document.Materials.Count; material++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!usedMaterials[material])
            {
                continue;
            }

            var source = document.Materials[material];
            Include(document, source.Texture, usedImages);
            Include(document, source.NormalTexture, usedImages);
            Include(document, source.MetallicRoughnessTexture, usedImages);
            Include(document, source.SpecularTexture, usedImages);
            Include(document, source.SpecularColorTexture, usedImages);
            Include(document, source.OcclusionTexture, usedImages);
            Include(document, source.EmissiveTexture, usedImages);
            Include(document, source.TransmissionTexture, usedImages);
            Include(document, source.ClearcoatTexture, usedImages);
            Include(document, source.ClearcoatRoughnessTexture, usedImages);
            Include(document, source.ClearcoatNormalTexture, usedImages);
            var companion = ModelGltfNormalCompanion.Derive(source, out var packedLayer, out _, cancellationToken);
            if (packedLayer is not null)
            {
                Include(document, companion!.Material.SpecularTexture, usedImages);
            }
        }

        var meshMap = Map(usedMeshes, cancellationToken, out var meshIndices);
        var materialMap = Map(usedMaterials, cancellationToken, out var materialIndices);
        var imageMap = Map(usedImages, cancellationToken, out var imageIndices);
        var nodeMeshes = new int?[document.Nodes.Count];
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (eligibleNodes[node] && document.Nodes[node].MeshIndex is { } mesh && meshMap[mesh] >= 0)
            {
                nodeMeshes[node] = meshMap[mesh];
            }
        }

        var limitation = layers.Limitation;
        var rows = new List<ModelFidelityRow>();
        if (limitation is not null)
        {
            Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "draw/layer-selection",
                ModelFidelityOutcome.Degraded,
                "draw.layer-selection-unsupported", limitation));
        }

        RecordOmissions(document, reachable, layers, primitives, meshMap, materialMap, imageMap, nodeMeshes, rows,
            cancellationToken);
        for (var animation = 0; animation < document.Animations.Count; animation++)
        {
            for (var track = 0; track < document.Animations[animation].MorphTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var node = document.Animations[animation].MorphTracks[track].NodeIndex;
                RequireIndex(node, nodeMeshes.Length, "morph track node");
                if (nodeMeshes[node] is not null)
                {
                    continue;
                }

                if (RecordExclusiveOmission(document, layers, animation, node, "draw/morph-targets/" + track, rows))
                {
                    continue;
                }

                limitation ??=
                    "Suppressing a mesh would invalidate an existing morph animation target. Draw selection cannot silently drop or redirect that track.";
                Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, animation),
                    "draw/morph-targets/" + track,
                    ModelFidelityOutcome.Degraded, "draw.morph-target-suppressed",
                    "This original morph track targets a node whose mesh is not retained. Keeping its original target index requires further lowering; the track is not removed or redirected."));
            }

            for (var track = 0; track < document.Animations[animation].MorphTargetTracks.Count; track++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var node = document.Animations[animation].MorphTargetTracks[track].NodeIndex;
                RequireIndex(node, nodeMeshes.Length, "per-target morph track node");
                if (nodeMeshes[node] is not null)
                {
                    continue;
                }

                if (RecordExclusiveOmission(document, layers, animation, node, "draw/morph-target-tracks/" + track,
                        rows))
                {
                    continue;
                }

                limitation ??=
                    "Suppressing a mesh would invalidate an existing per-target morph animation. Draw selection cannot silently drop or redirect that track.";
                Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, animation),
                    "draw/morph-target-tracks/" + track,
                    ModelFidelityOutcome.Degraded, "draw.morph-target-suppressed",
                    "This original per-target morph track targets a node whose mesh is not retained. Its exact node and target ordinal cannot be preserved by dropping or redirecting the track."));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfDrawPlan(document, layers, meshMap, materialMap, imageMap, primitives, nodeMeshes,
            meshIndices, materialIndices, imageIndices, limitation, rows.AsReadOnly());
    }

    /// <summary>Reports one original track omitted solely because its ordinary mesh belongs to an unselected exclusive layer.</summary>
    /// <param name="source">The immutable original clip and node domain.</param>
    /// <param name="layers">The validated exclusive-member decisions.</param>
    /// <param name="animation">Original clip ordinal, independent of its possibly duplicated label.</param>
    /// <param name="node">Original morph target node.</param>
    /// <param name="feature">Original vector or scalar track identity.</param>
    /// <param name="rows">The bounded omission report.</param>
    /// <returns>True only for an allowed exclusive-layer omission.</returns>
    private static bool RecordExclusiveOmission(ModelDocument source, ModelGltfLayerPlan layers, int animation,
        int node, string feature, List<ModelFidelityRow> rows)
    {
        if (!ModelGltfExclusiveMorphs.Omits(layers, node))
        {
            return false;
        }

        Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, animation), feature,
            ModelFidelityOutcome.Dropped,
            "draw.exclusive-layer-morph-omitted", FormattableString.Invariant(
                $"Clip {animation} '{source.Animations[animation].Name}' omits this original morph track for node {node} in unselected exclusive layer '{layers.UnselectedExclusiveLayers[node]}'. The entire track is excluded from this static GLB selection; selected tracks and the original source clip remain unchanged.")));
        return true;
    }

    /// <summary>Marks actual scene reachability through already selected roots and child edges, sharing repeated source nodes.</summary>
    /// <param name="document">The original node domain.</param>
    /// <param name="layers">The selected scene and child edges.</param>
    /// <param name="token">Cancels every root and edge scan.</param>
    /// <returns>One inclusion bit per original node index.</returns>
    private static bool[] ReachableNodes(ModelDocument document, ModelGltfLayerPlan layers, CancellationToken token)
    {
        if (layers.Nodes.Count != document.Nodes.Count)
        {
            throw new InvalidDataException("Layer node domain differs from its source.");
        }

        var reachable = new bool[document.Nodes.Count];
        var queue = new Queue<int>();
        foreach (var scene in layers.Scenes)
        foreach (var root in scene.RootNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            RequireIndex(root, reachable.Length, "selected root");
            if (reachable[root])
            {
                continue;
            }

            reachable[root] = true;
            queue.Enqueue(root);
        }

        while (queue.TryDequeue(out var node))
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in layers.Nodes[node].Children)
            {
                token.ThrowIfCancellationRequested();
                RequireIndex(child, reachable.Length, "selected child");
                if (reachable[child])
                {
                    continue;
                }

                reachable[child] = true;
                queue.Enqueue(child);
            }
        }

        return reachable;
    }

    /// <summary>Builds stable compact output indices in original source order.</summary>
    /// <param name="used">The exact resource membership bits.</param>
    /// <param name="token">Cancels resource enumeration.</param>
    /// <param name="indices">Receives original resource indices in output order.</param>
    /// <returns>The original-to-output map with minus one for every omitted resource.</returns>
    private static int[] Map(bool[] used, CancellationToken token, out IReadOnlyList<int> indices)
    {
        var map = new int[used.Length];
        Array.Fill(map, -1);
        var selected = new List<int>();
        for (var index = 0; index < used.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!used[index])
            {
                continue;
            }

            map[index] = selected.Count;
            selected.Add(index);
        }

        indices = selected.AsReadOnly();
        return map;
    }

    /// <summary>Marks an image used by an ordinary binding or an explicitly recognized preparation recipe.</summary>
    /// <param name="document">The original image domain, used to recognize content that does not exist.</param>
    /// <param name="binding">The ordinary binding or required scalar-companion input.</param>
    /// <param name="images">The source image membership domain.</param>
    /// <remarks>
    ///     An image whose content is unresolved (<see cref="ModelGltfImages.IsUnresolved" />) is never marked: material
    ///     admission omits every ordinary binding to it with a Dropped row, so nothing would sample its planned output.
    /// </remarks>
    private static void Include(ModelDocument document, SceneTextureBinding? binding, bool[] images)
    {
        if (binding is not { } value)
        {
            return;
        }

        RequireIndex(value.ImageIndex, images.Length, "sampled image");
        if (ModelGltfImages.IsUnresolved(document.Images[value.ImageIndex]))
        {
            return;
        }

        images[value.ImageIndex] = true;
    }

    /// <summary>Classifies exact omissions without scanning vertices, image payloads, or application-native state.</summary>
    /// <param name="document">Original resource identities and declared purposes.</param>
    /// <param name="reachable">Selected scene reachability.</param>
    /// <param name="layers">Own-mesh layer decisions.</param>
    /// <param name="primitives">Retained original primitive indices by mesh.</param>
    /// <param name="meshes">Original mesh to output map.</param>
    /// <param name="materials">Original material to output map.</param>
    /// <param name="images">Original image to output map.</param>
    /// <param name="nodes">Output mesh bindings at original node indices.</param>
    /// <param name="rows">Bounded exact-target evidence.</param>
    /// <param name="token">Cancels every source domain scan.</param>
    private static void RecordOmissions(ModelDocument document, bool[] reachable, ModelGltfLayerPlan layers,
        IReadOnlyList<int>[] primitives, int[] meshes, int[] materials, int[] images, int?[] nodes,
        List<ModelFidelityRow> rows, CancellationToken token)
    {
        for (var node = 0; node < nodes.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            var source = document.Nodes[node];
            if (source.MeshIndex is null || nodes[node] is not null)
            {
                continue;
            }

            var ordinary = Ordinary(source.Role);
            Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, node),
                ordinary ? "draw/node-mesh" : "draw/node-role",
                ModelFidelityOutcome.Dropped, !ordinary
                    ? "draw.node-role-suppressed"
                    : !reachable[node] || !layers.Nodes[node].KeepMesh
                        ? "draw.node-layer-hidden"
                        : "draw.node-without-render-primitives",
                !ordinary
                    ? "Source node role " + source.Role +
                      " suppresses this node's own mesh. Child visibility remains solely the layer plan's decision."
                    : !reachable[node] || !layers.Nodes[node].KeepMesh
                        ? "This own-mesh binding is not drawn by the selected scene roots and layer child edges."
                        : "This source mesh has no retained Render-purpose primitives, so its node mesh binding is omitted."));
        }

        for (var mesh = 0; mesh < meshes.Length; mesh++)
        {
            token.ThrowIfCancellationRequested();
            if (meshes[mesh] < 0)
            {
                Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Mesh, mesh), "draw/mesh",
                    ModelFidelityOutcome.Dropped,
                    "draw.mesh-unused",
                    "No selected ordinary node instance retains a Render-purpose primitive from this source mesh."));
            }

            var retainedIndex = 0;
            for (var primitive = 0; primitive < document.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                if (retainedIndex < primitives[mesh].Count && primitives[mesh][retainedIndex] == primitive)
                {
                    retainedIndex++;
                    continue;
                }

                var purpose = document.Meshes[mesh].Primitives[primitive].Purpose;
                Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Primitive, mesh, primitive),
                    purpose == ScenePrimitivePurpose.Render ? "draw/primitive" : "draw/primitive-purpose",
                    ModelFidelityOutcome.Dropped,
                    purpose == ScenePrimitivePurpose.Render
                        ? "draw.primitive-unused"
                        : "draw.primitive-purpose-suppressed",
                    purpose == ScenePrimitivePurpose.Render
                        ? "This Render-purpose primitive has no retained ordinary node instance."
                        : "Source primitive purpose " + purpose +
                          " is not ordinary Render geometry and is not converted into a visible surface."));
            }
        }

        for (var material = 0; material < materials.Length; material++)
        {
            token.ThrowIfCancellationRequested();
            if (materials[material] < 0)
            {
                Add(rows, new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, material),
                    "draw/material", ModelFidelityOutcome.Dropped,
                    "draw.material-unused", "No retained Render-purpose primitive samples this material."));
            }
        }

        for (var image = 0; image < images.Length; image++)
        {
            token.ThrowIfCancellationRequested();
            if (images[image] < 0)
            {
                Add(rows, ModelGltfImages.IsUnresolved(document.Images[image])
                    ? new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, image), "draw/image",
                        ModelFidelityOutcome.Dropped, "draw.image-unresolved",
                        "The image content is unresolved, so it is neither planned nor embedded: " +
                        ModelGltfImages.Identity(document.Images[image]) +
                        ". Material admission reports each omitted binding that samples it.")
                    : new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, image), "draw/image",
                        ModelFidelityOutcome.Dropped,
                        "draw.image-unsampled",
                        "No retained ordinary material binding or recognized normal-companion recipe uses this image. Other unprojected source layers remain material-admission issues and their unsampled images are not embedded."));
            }
        }
    }

    /// <summary>Identifies ordinary own-mesh roles without applying visibility to their descendants.</summary>
    /// <param name="role">The declared role, or the legacy ordinary-node default.</param>
    /// <returns>Whether this role permits ordinary Render-purpose geometry.</returns>
    private static bool Ordinary(SceneNodeRole? role)
    {
        return role is null or SceneNodeRole.Transform or SceneNodeRole.Joint;
    }

    /// <summary>Determines whether each original own mesh can ever draw, independently of layer bookkeeping.</summary>
    /// <param name="document">Original roles, mesh references and primitive purposes; no payloads are inspected.</param>
    /// <param name="token">Cancels every metadata-domain scan, including declarations after the first Render primitive.</param>
    /// <returns>One eligibility bit per original node, without changing descendants or source identities.</returns>
    /// <exception cref="InvalidDataException">A role, purpose or referenced mesh/material index is invalid.</exception>
    internal static bool[] OwnMeshEligibility(ModelDocument document, CancellationToken token)
    {
        var hasRender = new bool[document.Meshes.Count];
        for (var mesh = 0; mesh < document.Meshes.Count; mesh++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                token.ThrowIfCancellationRequested();
                if (!Enum.IsDefined(primitive.Purpose))
                {
                    throw new InvalidDataException("Unknown source primitive purpose.");
                }

                if (primitive.MaterialIndex is { } material)
                {
                    RequireIndex(material, document.Materials.Count, "primitive material");
                }

                // Do not stop at the first Render: later source declarations still require validation.
                hasRender[mesh] |= primitive.Purpose == ScenePrimitivePurpose.Render;
            }
        }

        var eligible = new bool[document.Nodes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.Role is { } role && !Enum.IsDefined(role))
            {
                throw new InvalidDataException("Unknown source node role.");
            }

            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            RequireIndex(mesh, document.Meshes.Count, "node mesh");
            eligible[index] = Ordinary(node.Role) && hasRender[mesh];
        }

        return eligible;
    }

    /// <summary>Adds one bounded fidelity row without allowing unbounded omission reports.</summary>
    /// <param name="rows">The accumulated report.</param>
    /// <param name="row">One exact original-target result.</param>
    private static void Add(List<ModelFidelityRow> rows, ModelFidelityRow row)
    {
        if (rows.Count == 65536)
        {
            throw new InvalidDataException("Draw selection exceeds the bounded fidelity row budget.");
        }

        rows.Add(row);
    }

    /// <summary>Validates relevant source indices without silently skipping malformed references.</summary>
    /// <param name="index">The original index.</param>
    /// <param name="count">Its exact source domain size.</param>
    /// <param name="role">The reference role for diagnostics.</param>
    private static void RequireIndex(int index, int count, string role)
    {
        if ((uint)index >= (uint)count)
        {
            throw new InvalidDataException("Invalid draw-selection " + role + " index.");
        }
    }
}
