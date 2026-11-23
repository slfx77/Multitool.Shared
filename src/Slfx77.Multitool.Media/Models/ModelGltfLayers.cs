// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Plans source-bound static membership and any required choice-local output hierarchies.</summary>
/// <remarks>
///     Direct overlapping memberships use any-selected inclusion. Otherwise visibility inherits from
///     the parent, starting enabled for unlayered roots. A selected descendant can override a disabled ancestor,
///     which survives without its mesh. This is an explicit writer policy, not inferred engine precedence.
///     All mode emits defaults followed by one sole-layer selection per source layer and original scene.
///     Conflicting choices retain a union for numerical preparation and separate source-bound decisions for final
///     node, skin and animation instancing. The preparation union is never an exported scene choice.
/// </remarks>
internal static class ModelGltfLayers
{
    private const int MaximumScenes = 65536;
    private const long MaximumRootReferences = 16L * 1024 * 1024;

    /// <summary>Builds exact source-bound scene/root/child decisions while retaining original layer metadata.</summary>
    /// <param name="document">The immutable source document; geometry and material admission remain separate.</param>
    /// <param name="selection">Defaults, exact explicit IDs, or defaults plus individual layer alternatives.</param>
    /// <param name="cancellationToken">Cancels hierarchy, membership, and alternative scans.</param>
    /// <returns>An immutable plan, including bounded instance choices and any unsupported source semantics.</returns>
    /// <exception cref="ArgumentException">Explicit IDs are unknown or violate a declared exclusive group.</exception>
    /// <exception cref="InvalidDataException">Source hierarchy, layer declarations, or bounded output shape is invalid.</exception>
    internal static ModelGltfLayerPlan Plan(ModelDocument document, ModelLayerSelection selection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selection);
        cancellationToken.ThrowIfCancellationRequested();
        var count = document.Nodes.Count;
        var parents = BuildHierarchy(document, cancellationToken, out var order, out var roots);
        var declared = new bool[count];
        var ids = ValidateLayers(document, declared, cancellationToken);
        var selected = SelectLayers(document, selection, ids, cancellationToken);
        var exclusiveMorphs = ModelGltfExclusiveMorphs.Select(document, selection, selected, roots, cancellationToken);
        var variants = selection.Mode == ModelLayerSelectionMode.All ? document.LayerSets.Count + 1L : 1;
        if (variants * document.Scenes.Count > MaximumScenes || document.LayerSets.Count >= 65536)
        {
            throw new InvalidDataException("Layer scene or fidelity output exceeds its bounded row budget.");
        }

        var ownMeshEligibility = ModelGltfDrawSelection.OwnMeshEligibility(document, cancellationToken);
        var requiredJoints = RequiredJointAncestors(document, parents, cancellationToken);
        var morphNodes = new bool[count];
        foreach (var animation in document.Animations)
        {
            foreach (var track in animation.MorphTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireIndex(track.NodeIndex, count, "morph node");
                morphNodes[track.NodeIndex] = true;
            }

            foreach (var track in animation.MorphTargetTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireIndex(track.NodeIndex, count, "per-target morph node");
                morphNodes[track.NodeIndex] = true;
            }
        }

        var globalNeeded = new bool[count];
        var globalActive = new bool[count];
        var chosenRoots = new bool[count];
        var active = new bool[count];
        var needed = new bool[count];
        var scenes = new List<ModelGltfLayerScene>();
        var unionNeeded = new bool[count];
        var unionActive = new bool[count];
        var requiresInstances = false;
        string? limitation = null;
        long rootReferences = 0;
        for (var variant = 0; variant < variants; variant++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<int> variantLayers = variant == 0 ? selected : new[] { variant - 1 };
            var selectedIds = Array.AsReadOnly(variantLayers.Select(index => document.LayerSets[index].Id).ToArray());
            Array.Clear(active);
            foreach (var layer in variantLayers)
            foreach (var node in document.LayerSets[layer].Members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                active[node] = true;
            }

            foreach (var node in order)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!declared[node])
                {
                    active[node] = parents[node] < 0 || active[parents[node]];
                }

                needed[node] = active[node] || requiredJoints[node];
            }

            for (var index = order.Length - 1; index >= 0; index--)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var node = order[index];
                if (needed[node] && parents[node] >= 0)
                {
                    needed[parents[node]] = true;
                }
            }

            var includedRoots = new bool[count];
            for (var sourceScene = 0; sourceScene < document.Scenes.Count; sourceScene++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var retained = new List<int>();
                foreach (var root in document.Scenes[sourceScene].RootNodeIndices)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!needed[root])
                    {
                        continue;
                    }

                    if (++rootReferences > MaximumRootReferences)
                    {
                        throw new InvalidDataException("Layer scene-root output exceeds its reference budget.");
                    }

                    retained.Add(root);
                    includedRoots[root] = true;
                }

                scenes.Add(new ModelGltfLayerScene(sourceScene,
                    variant == 0 ? null : document.LayerSets[variant - 1].Id,
                    selectedIds, retained.AsReadOnly()));
            }

            foreach (var node in order)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var root = roots[node];
                if (!includedRoots[root])
                {
                    continue;
                }

                unionNeeded[node] |= needed[node];
                unionActive[node] |= active[node];
                if (needed[node] && !active[node] && document.Nodes[node].MeshIndex is not null && morphNodes[node] &&
                    exclusiveMorphs[node] is null &&
                    (selection.Mode != ModelLayerSelectionMode.All || !ownMeshEligibility[node]))
                {
                    limitation ??=
                        "A disabled mesh is required as an ancestor or joint and has morph animation. Removing its mesh would invalidate the unchanged animation target; this visibility case remains unsupported.";
                }

                if (!chosenRoots[root])
                {
                    globalNeeded[node] = needed[node];
                    globalActive[node] = active[node];
                }
                else if (!SameNodeDecision(document.Nodes[node], node, ownMeshEligibility[node], globalNeeded,
                             globalActive, needed, active))
                {
                    requiresInstances = true;
                }
            }

            for (var index = 0; index < count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                chosenRoots[index] |= includedRoots[index];
            }
        }

        if (requiresInstances)
        {
            ModelGltfLayerInstances.ReserveSourceText(document, checked((int)variants), cancellationToken);
            globalNeeded = unionNeeded;
            globalActive = unionActive;
        }

        var nodes = new ModelGltfLayerNode[count];
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Nodes[index];
            var children = source.Children;
            if (globalNeeded[index])
            {
                var retained = new List<int>();
                foreach (var child in source.Children)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (globalNeeded[child])
                    {
                        retained.Add(child);
                    }
                }

                if (retained.Count != source.Children.Count)
                {
                    children = retained.AsReadOnly();
                }
            }

            nodes[index] = new ModelGltfLayerNode(index, !globalNeeded[index] || globalActive[index], children);
        }

        var fidelity = Evidence(document, selection, limitation, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfLayerPlan(document, selection, scenes.AsReadOnly(), Array.AsReadOnly(nodes), limitation,
            fidelity)
        {
            UnselectedExclusiveLayers = Array.AsReadOnly(exclusiveMorphs),
            InstanceChoices = requiresInstances
                ? ModelGltfLayerChoice.Create(document, selected, parents, order, declared, requiredJoints,
                    cancellationToken)
                : []
        };
    }

    /// <summary>Applies an exact source-bound plan without changing node indices, geometry, skins, or animation channels.</summary>
    /// <param name="document">The same source object supplied to Plan.</param>
    /// <param name="plan">The immutable visibility decision bound to that source.</param>
    /// <param name="cancellationToken">Cancels node/scene construction and final document publication.</param>
    /// <returns>A derived document with selected scene membership and no source LayerSets.</returns>
    /// <exception cref="ArgumentException">The plan belongs to another source object.</exception>
    /// <exception cref="NotSupportedException">A retained source feature cannot be lowered by the existing policy.</exception>
    internal static ModelDocument Apply(ModelDocument document, ModelGltfLayerPlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(plan);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(document, plan.Source))
        {
            throw new ArgumentException("The layer plan belongs to a different source document.", nameof(plan));
        }

        if (!plan.IsSupported)
        {
            throw new NotSupportedException(plan.Limitation);
        }

        var nodes = new SceneNode[document.Nodes.Count];
        for (var index = 0; index < nodes.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = document.Nodes[index];
            var decision = plan.Nodes[index];
            if (decision.KeepMesh && ReferenceEquals(source.Children, decision.Children))
            {
                nodes[index] = source;
            }
            else
            {
                nodes[index] = CopyNode(source, decision);
            }
        }

        var scenes = new SceneDefinition[plan.Scenes.Count];
        for (var index = 0; index < scenes.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var decision = plan.Scenes[index];
            var source = document.Scenes[decision.SourceSceneIndex];
            var name = decision.LayerId is null ? source.Name : source.Name + " [layer " + decision.LayerId + "]";
            scenes[index] = new SceneDefinition(name, decision.RootNodeIndices, source.ExtrasJson);
        }

        var result = new ModelDocument(document.SourceFormat, document.Name, scenes, nodes, document.Meshes,
                document.Materials, document.Images, document.Samplers, document.Animations, document.DefaultSceneIndex,
                document.SourceIdentity, document.ExtrasJson, document.Skins, document.Diagnostics,
                document.Units, document.SourceBasis, document.NativeStates, null, document.Palettes,
                document.Cameras)
            { SourceProvenance = document.SourceProvenance };
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Checks the original forest and scene-root domains and produces a parent-before-child traversal.</summary>
    /// <param name="document">The source hierarchy.</param>
    /// <param name="token">Cancels bounded traversal.</param>
    /// <param name="order">Receives every original node once, with parents before children.</param>
    /// <param name="roots">Receives each node's original topological root.</param>
    /// <returns>Original parent indices, with minus one for topological roots.</returns>
    private static int[] BuildHierarchy(ModelDocument document, CancellationToken token, out int[] order,
        out int[] roots)
    {
        var count = document.Nodes.Count;
        var parents = new int[count];
        Array.Fill(parents, -1);
        order = new int[count];
        roots = new int[count];
        for (var node = 0; node < count; node++)
        {
            foreach (var child in document.Nodes[node].Children)
            {
                token.ThrowIfCancellationRequested();
                RequireIndex(child, count, "child");
                if (parents[child] >= 0)
                {
                    throw new InvalidDataException("Layer selection requires unique original node parents.");
                }

                parents[child] = node;
            }
        }

        var tail = 0;
        for (var node = 0; node < count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (parents[node] >= 0)
            {
                continue;
            }

            order[tail++] = node;
            roots[node] = node;
        }

        for (var head = 0; head < tail; head++)
        {
            foreach (var child in document.Nodes[order[head]].Children)
            {
                token.ThrowIfCancellationRequested();
                roots[child] = roots[order[head]];
                order[tail++] = child;
            }
        }

        if (tail != count)
        {
            throw new InvalidDataException("Layer selection cannot apply to a cyclic hierarchy.");
        }

        if (document.Scenes.Count == 0 || (uint)document.DefaultSceneIndex >= (uint)document.Scenes.Count)
        {
            throw new InvalidDataException("Layer selection requires a valid original default scene.");
        }

        foreach (var scene in document.Scenes)
        {
            token.ThrowIfCancellationRequested();
            var seen = new HashSet<int>();
            foreach (var root in scene.RootNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                RequireIndex(root, count, "scene root");
                if (parents[root] >= 0 || !seen.Add(root))
                {
                    throw new InvalidDataException("Original scenes must contain distinct topological roots.");
                }
            }
        }

        return parents;
    }

    /// <summary>
    ///     Validates ordinal layer identity, exact members, and exclusive defaults without inferring source-kind
    ///     behavior.
    /// </summary>
    /// <param name="document">The source layer declarations.</param>
    /// <param name="declared">Receives whether a node has any direct source membership.</param>
    /// <param name="token">Cancels declaration scans.</param>
    /// <returns>The exact layer ID to original ordinal mapping.</returns>
    private static Dictionary<string, int> ValidateLayers(ModelDocument document, bool[] declared,
        CancellationToken token)
    {
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        var defaults = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < document.LayerSets.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var layer = document.LayerSets[index];
            if (layer.Id.Length > 1024 || !ids.TryAdd(layer.Id, index))
            {
                throw new InvalidDataException(
                    "Layer IDs must be unique ordinal values within the bounded metadata limit.");
            }

            if (layer.DefaultOn && layer.ExclusiveGroup is { } group && !defaults.Add(group))
            {
                throw new InvalidDataException("An exclusive layer group cannot declare multiple default-on choices.");
            }

            foreach (var member in layer.Members)
            {
                token.ThrowIfCancellationRequested();
                RequireIndex(member, declared.Length, "layer member");
                declared[member] = true;
            }
        }

        return ids;
    }

    /// <summary>Resolves default or exact explicit IDs in source order and rejects mutually exclusive choices.</summary>
    /// <param name="document">The source layer declarations.</param>
    /// <param name="selection">The requested immutable policy.</param>
    /// <param name="ids">Validated exact source IDs.</param>
    /// <param name="token">Cancels ID resolution and declaration scans.</param>
    /// <returns>Selected original layer ordinals.</returns>
    private static ReadOnlyCollection<int> SelectLayers(ModelDocument document, ModelLayerSelection selection,
        Dictionary<string, int> ids, CancellationToken token)
    {
        var requested = new HashSet<int>();
        if (selection.Mode == ModelLayerSelectionMode.Explicit)
        {
            foreach (var id in selection.Ids)
            {
                token.ThrowIfCancellationRequested();
                if (!ids.TryGetValue(id, out var index))
                {
                    throw new ArgumentException("Unknown layer ID: " + id, nameof(selection));
                }

                requested.Add(index);
            }
        }

        var chosen = new List<int>();
        var exclusive = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < document.LayerSets.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var layer = document.LayerSets[index];
            if (!(selection.Mode == ModelLayerSelectionMode.Explicit
                    ? requested.Contains(index)
                    : layer.DefaultOn))
            {
                continue;
            }

            if (layer.ExclusiveGroup is { } group && !exclusive.Add(group))
            {
                throw new ArgumentException("Selected layers violate an exclusive group.", nameof(selection));
            }

            chosen.Add(index);
        }

        return chosen.AsReadOnly();
    }

    /// <summary>Keeps every source skin palette's original joint ancestry even when its drawing branch is disabled.</summary>
    /// <param name="document">Source skin palettes; no inverse binds or indices are changed.</param>
    /// <param name="parents">The original forest.</param>
    /// <param name="token">Cancels palette traversal.</param>
    /// <returns>Transform dependencies that cannot be detached without changing skin interpretation.</returns>
    private static bool[] RequiredJointAncestors(ModelDocument document, int[] parents, CancellationToken token)
    {
        var required = new bool[parents.Length];
        foreach (var skin in document.Skins)
        {
            token.ThrowIfCancellationRequested();
            foreach (var joint in skin.JointNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                RequireIndex(joint, parents.Length, "skin joint");
                for (var node = joint; node >= 0 && !required[node]; node = parents[node])
                {
                    token.ThrowIfCancellationRequested();
                    required[node] = true;
                }
            }

            if (skin.SkeletonRootNodeIndex is { } skeleton)
            {
                RequireIndex(skeleton, parents.Length, "skeleton root");
                for (var node = skeleton; node >= 0 && !required[node]; node = parents[node])
                {
                    token.ThrowIfCancellationRequested();
                    required[node] = true;
                }
            }
        }

        return required;
    }

    /// <summary>Compares actual produced bindings and edges, rather than requiring identical internal visibility bookkeeping.</summary>
    /// <param name="source">The original node and child order.</param>
    /// <param name="index">Its exact index.</param>
    /// <param name="ownMeshEligible">Whether validated original declarations permit this node's ordinary Render mesh.</param>
    /// <param name="firstNeeded">The previously selected shared hierarchy.</param>
    /// <param name="firstActive">Its own-node draw choices.</param>
    /// <param name="secondNeeded">The proposed alternative hierarchy.</param>
    /// <param name="secondActive">Its own-node draw choices.</param>
    /// <returns>Whether one original node can serve both scene alternatives unchanged.</returns>
    private static bool SameNodeDecision(SceneNode source, int index, bool ownMeshEligible, bool[] firstNeeded,
        bool[] firstActive,
        bool[] secondNeeded, bool[] secondActive)
    {
        if (ownMeshEligible && (!firstNeeded[index] || firstActive[index]) !=
            (!secondNeeded[index] || secondActive[index]))
        {
            return false;
        }

        foreach (var child in source.Children)
        {
            if ((!firstNeeded[index] || firstNeeded[child]) != (!secondNeeded[index] || secondNeeded[child]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Copies only a changed node, preserving authored TRS, linear-slot components, transform, roles, billboard state,
    ///     and source indices.
    /// </summary>
    /// <param name="source">The original immutable node.</param>
    /// <param name="decision">The retained children and own-mesh decision.</param>
    /// <returns>The derived node at the same array index.</returns>
    /// <remarks>
    ///     Linear-slot components keep their own constructor, so a selected node's exact stored slot reaches transform
    ///     lowering; rebuilding it from its matrix would refuse its component channels.
    /// </remarks>
    private static SceneNode CopyNode(SceneNode source, ModelGltfLayerNode decision)
    {
        if (source.RigidSkinBinding is not null && !decision.KeepMesh)
        {
            throw new NotSupportedException(
                "Removing a rigid palette mesh while retaining its node requires explicit transform lowering.");
        }

        var mesh = decision.KeepMesh ? source.MeshIndex : null;
        var skin = decision.KeepMesh ? source.SkinIndex : null;
        var weights = decision.KeepMesh ? source.MorphWeights : null;
        if (source.LocalLinearTrs is { } linear)
        {
            return new SceneNode(source.Name, linear, decision.Children, mesh, source.ExtrasJson, skin,
                source.Presentation, weights, source.CameraIndex)
            {
                Visible = source.Visible, Role = source.Role, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition,
                RigidSkinBinding = source.RigidSkinBinding
            };
        }

        return source.Granny2Transform is { } granny2
            ? new SceneNode(source.Name, granny2, decision.Children, mesh, source.ExtrasJson, skin, source.Presentation,
                weights, source.CameraIndex)
            {
                Visible = source.Visible, Role = source.Role, Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance, WorldComposition = source.WorldComposition,
                RigidSkinBinding = source.RigidSkinBinding
            }
            : source.LocalTrs is { } trs
                ? new SceneNode(source.Name, trs, decision.Children, mesh, source.ExtrasJson, skin, source.Presentation,
                    weights, source.CameraIndex)
                {
                    Visible = source.Visible, Role = source.Role, Billboard = source.Billboard,
                    WorldComposition = source.WorldComposition, RigidSkinBinding = source.RigidSkinBinding
                }
                : new SceneNode(source.Name, source.LocalTransform, decision.Children, mesh, source.ExtrasJson, skin,
                    source.Presentation, weights, source.CameraIndex)
                {
                    Visible = source.Visible, Role = source.Role, Billboard = source.Billboard,
                    WorldComposition = source.WorldComposition, RigidSkinBinding = source.RigidSkinBinding
                };
    }

    /// <summary>
    ///     Lists exact source IDs/defaults and the bounded static selection policy separately from engine runtime
    ///     behavior.
    /// </summary>
    /// <param name="document">The original source declarations.</param>
    /// <param name="selection">The selected export mode.</param>
    /// <param name="limitation">Any unresolved hierarchy variant.</param>
    /// <param name="token">Cancels row creation.</param>
    /// <returns>Frozen metadata rows with stable ordinal feature identities.</returns>
    private static ReadOnlyCollection<ModelFidelityRow> Evidence(ModelDocument document, ModelLayerSelection selection,
        string? limitation, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Document);
        var rows = new List<ModelFidelityRow>
        {
            new(target, "layers/selection",
                limitation is null ? ModelFidelityOutcome.Metadata : ModelFidelityOutcome.Degraded,
                limitation is null ? "layers.static-selection" : "layers.shared-hierarchy-unsupported",
                limitation ?? "Mode " + selection.Mode +
                ": direct overlapping memberships use any-selected inclusion; other nodes inherit visibility. Selected descendants retain disabled ancestors as transform-only. Unlayered base roots remain. All emits defaults and one sole-layer alternative per original scene; exclusive alternatives are never combined. Runtime toggles and engine precedence are not implemented. Original skin joint ancestry is retained.")
        };
        for (var index = 0; index < document.LayerSets.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var layer = document.LayerSets[index];
            rows.Add(new ModelFidelityRow(target, "layers/source/" + index, ModelFidelityOutcome.Metadata,
                "layers.source-declaration",
                "Source layer ID \"" + JsonEncodedText.Encode(layer.Id) + "\"; defaultOn=" +
                (layer.DefaultOn ? "true" : "false") +
                ". Exact membership, label, source kind, and exclusive-group identity remain in the source-bound plan for writer metadata."));
        }

        return rows.AsReadOnly();
    }

    /// <summary>Rejects out-of-domain source references without interpreting names or wrapping signed indices.</summary>
    /// <param name="index">The original index.</param>
    /// <param name="count">The node-domain size.</param>
    /// <param name="role">The failing reference's role.</param>
    private static void RequireIndex(int index, int count, string role)
    {
        if ((uint)index >= (uint)count)
        {
            throw new InvalidDataException("Invalid layer " + role + " index.");
        }
    }
}
