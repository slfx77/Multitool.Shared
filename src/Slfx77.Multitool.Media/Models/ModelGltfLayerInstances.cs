// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Expands certified prepared transforms into bounded, choice-local hierarchies without resampling.</summary>
/// <remarks>
///     Choice zero retains the prepared node and skin indices. Later choices use explicit contiguous domains; meshes,
///     material resources and original clip identities remain shared. Disconnected source nodes remain declarations,
///     as in the non-instanced writer. No document or payload owned by the caller is mutated or disposed here.
/// </remarks>
internal sealed class ModelGltfLayerInstances
{
    private const int MaximumInstances = 1_048_576;
    private const long MaximumReferences = 16L * 1024 * 1024;
    internal const string ExtrasName = "multitoolLayerInstances";

    private static readonly string[] _instanceCarrierNames =
    [
        "multitoolAffineTransforms", ModelGltfGrannySrtMetadata.ExtrasName,
        ModelGltfSingletonMatrixMetadata.ExtrasName, ModelGltfGranny2StaticMetadata.ExtrasName
    ];

    private readonly ModelGltfLayerPlan _layers;
    private readonly ModelDocument _prepared;
    private readonly IReadOnlyList<int> _skinSources;

    /// <summary>Retains the exact immutable preparation and its completed expanded hierarchy.</summary>
    /// <param name="layers">Source-bound choices used to construct the output.</param>
    /// <param name="prepared">The original certified prepared node and skin domains.</param>
    /// <param name="document">The expanded hierarchy with animation emitted separately through this map.</param>
    /// <param name="skinSources">Exact original identities of compacted prepared skins.</param>
    private ModelGltfLayerInstances(ModelGltfLayerPlan layers, ModelDocument prepared, ModelDocument document,
        IReadOnlyList<int> skinSources)
    {
        _layers = layers;
        _prepared = prepared;
        Document = document;
        _skinSources = skinSources;
    }

    /// <summary>The expanded ordinary hierarchy; geometry and image objects are shared with preparation.</summary>
    internal ModelDocument Document { get; }

    /// <summary>The number of independently bound default and sole-layer choices.</summary>
    internal int ChoiceCount => _layers.InstanceChoices.Count;

    /// <summary>Rejects an unbounded source-by-choice product before allocating any per-choice arrays.</summary>
    /// <param name="nodes">The source or prepared node count.</param>
    /// <param name="choices">The number of static selections.</param>
    internal static void RequireNodeCount(int nodes, long choices)
    {
        if (nodes < 0 || choices < 1 || checked(nodes * choices) > MaximumInstances)
        {
            throw new NotSupportedException("Layer node instances exceed the bounded output domain.");
        }
    }

    /// <summary>Bounds repeated source text before layer application constructs expanded scene names or extras.</summary>
    /// <param name="source">The original document, before any choice-local construction.</param>
    /// <param name="choices">The default choice plus each sole-layer choice.</param>
    /// <param name="token">Cancels each source declaration visit.</param>
    /// <remarks>Six UTF-8 bytes per UTF-16 unit bound default JSON escaping, including surrogate pairs.</remarks>
    internal static void ReserveSourceText(ModelDocument source, int choices, CancellationToken token)
    {
        long repeated = 0;
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            repeated = checked(repeated + EscapedTextBytes(node.Name) + EscapedTextBytes(node.ExtrasJson));
        }

        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            repeated = checked(repeated + EscapedTextBytes(skin.Name) + EscapedTextBytes(skin.ExtrasJson));
        }

        foreach (var scene in source.Scenes)
        {
            token.ThrowIfCancellationRequested();
            repeated = checked(repeated + EscapedTextBytes(scene.Name) + EscapedTextBytes(scene.ExtrasJson));
        }

        var bytes = checked(repeated * choices);
        foreach (var layer in source.LayerSets)
        {
            token.ThrowIfCancellationRequested();
            // Apply appends " [layer " plus the ID and "]" to every original scene's name for this choice.
            bytes = checked(bytes + (4 + 6L * (layer.Id.Length + 8)) * source.Scenes.Count);
        }

        if (bytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException("Layer instance text exceeds the bounded output allowance.");
        }
    }

    /// <summary>Copies only hierarchy and palette references after all numeric lowering has completed.</summary>
    /// <param name="layers">The source-bound union and independent choices.</param>
    /// <param name="prepared">Certified transforms, compacted resources and lowered channels.</param>
    /// <param name="token">Cancels bounded planning, copying and final validation.</param>
    /// <returns>The exact instance map, or null when existing shared nodes already express every choice.</returns>
    internal static ModelGltfLayerInstances? Create(ModelGltfLayerPlan layers, ModelGltfLoweringResult prepared,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (layers.InstanceChoices.Count == 0)
        {
            return null;
        }

        if (!ReferenceEquals(prepared.SourceDocument, layers.Source))
        {
            throw new ArgumentException("Layer instances require preparation from the identical source document.",
                nameof(prepared));
        }

        var source = prepared.Document;
        ModelGltfGranny2Admission.RequireSupported(source, token);
        ModelGltfAnimationMetadata.RequireLegacyAdmission(source, token);
        foreach (var animation in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (animation.MatrixTracks.Count > 0 || animation.TransformBases.Count > 0)
            {
                throw new NotSupportedException(
                    "Full matrix animation and post-TRS transform bases require Viewer or explicit InterchangeWithMatrixSidecar intent; strict interchange has no declared fallback.");
            }
        }

        if (prepared.SkinSourceIndices.Count != source.Skins.Count)
        {
            throw new InvalidDataException("Prepared layer skins have no complete original identity map.");
        }

        var choices = layers.InstanceChoices.Count;
        RequireNodeCount(source.Nodes.Count, choices);
        Reserve(source, prepared, choices, token);
        var parents = Parents(source, token);
        var nodes = new List<SceneNode>(checked(source.Nodes.Count * choices));
        var skins = new List<SceneSkin>(checked(source.Skins.Count * choices));
        for (var choice = 0; choice < choices; choice++)
        {
            token.ThrowIfCancellationRequested();
            var decision = layers.InstanceChoices[choice];
            var needed = new bool[source.Nodes.Count];
            for (var node = 0; node < decision.Needed.Count; node++)
            {
                token.ThrowIfCancellationRequested();
                if (!decision.Needed[node])
                {
                    continue;
                }

                for (var ancestor = node; ancestor >= 0 && !needed[ancestor]; ancestor = parents[ancestor])
                {
                    token.ThrowIfCancellationRequested();
                    needed[ancestor] = true;
                }
            }

            var nodeOffset = checked(choice * source.Nodes.Count);
            var skinOffset = checked(choice * source.Skins.Count);
            for (var node = 0; node < source.Nodes.Count; node++)
            {
                token.ThrowIfCancellationRequested();
                var original = source.Nodes[node];
                var children = new List<int>(original.Children.Count);
                foreach (var child in original.Children)
                {
                    token.ThrowIfCancellationRequested();
                    if (!needed[node] || needed[child])
                    {
                        children.Add(checked(child + nodeOffset));
                    }
                }

                var keepMesh = node >= decision.Needed.Count || !decision.Needed[node] || decision.Active[node];
                nodes.Add(CopyNode(original, children, keepMesh, skinOffset));
            }

            foreach (var skin in source.Skins)
            {
                token.ThrowIfCancellationRequested();
                var joints = new int[skin.JointNodeIndices.Count];
                for (var joint = 0; joint < joints.Length; joint++)
                {
                    token.ThrowIfCancellationRequested();
                    joints[joint] = checked(skin.JointNodeIndices[joint] + nodeOffset);
                }

                skins.Add(new SceneSkin(skin.Name, joints, skin.InverseBindMatrices,
                    skin.SkeletonRootNodeIndex is { } root ? checked(root + nodeOffset) : null, skin.ExtrasJson)
                {
                    BindMode = skin.BindMode
                });
            }
        }

        var scenes = new SceneDefinition[source.Scenes.Count];
        for (var scene = 0; scene < scenes.Length; scene++)
        {
            token.ThrowIfCancellationRequested();
            var original = source.Scenes[scene];
            var offset = checked(scene / layers.Source.Scenes.Count * source.Nodes.Count);
            var roots = new int[original.RootNodeIndices.Count];
            for (var root = 0; root < roots.Length; root++)
            {
                token.ThrowIfCancellationRequested();
                roots[root] = checked(original.RootNodeIndices[root] + offset);
            }

            scenes[scene] = new SceneDefinition(original.Name, roots, original.ExtrasJson);
        }

        var expanded = new ModelDocument(source.SourceFormat, source.Name, scenes, nodes, source.Meshes,
            source.Materials, source.Images, source.Samplers, [], source.DefaultSceneIndex, source.SourceIdentity,
            source.ExtrasJson, skins, source.Diagnostics, source.Units, source.SourceBasis, source.NativeStates,
            source.LayerSets, source.Palettes, source.Cameras)
        {
            SourceProvenance = source.SourceProvenance
        };
        SceneValidation.ValidateWithVertexAttributes(expanded, token);
        return new ModelGltfLayerInstances(layers, source, expanded, prepared.SkinSourceIndices);
    }

    /// <summary>Enumerates exact output targets, omitting morph targets only where that instance has no mesh.</summary>
    /// <param name="node">An original prepared node index, including generated transform helpers.</param>
    /// <param name="requireMesh">Whether the channel requires an attached morph mesh.</param>
    /// <returns>Choice-ordered output node indices without matching names or copying key data.</returns>
    internal IEnumerable<int> Targets(int node, bool requireMesh = false)
    {
        if ((uint)node >= (uint)_prepared.Nodes.Count)
        {
            throw new InvalidDataException("An instanced channel targets an unknown prepared node.");
        }

        for (var choice = 0; choice < ChoiceCount; choice++)
        {
            var target = checked(choice * _prepared.Nodes.Count + node);
            if (!requireMesh || Document.Nodes[target].MeshIndex is not null)
            {
                yield return target;
            }
        }
    }

    /// <summary>Publishes the exact index domains without rewriting original source-recovery payloads.</summary>
    /// <param name="graph">Completed graph with the unchanged source carriers already attached.</param>
    /// <param name="token">Cancels bounded correspondence construction before publication.</param>
    internal void ApplyMetadata(ModelRoot graph, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var extras = graph.Extras?.AsObject() ?? throw new InvalidDataException("Source carriers are missing.");
        long reservation = checked(Encoding.UTF8.GetByteCount(extras.ToJsonString()) + 4096L +
                                   64L * _skinSources.Count + 6L * (_layers.Source.SourceIdentity?.Length ?? 0));
        for (var choice = 0; choice < ChoiceCount; choice++)
        {
            token.ThrowIfCancellationRequested();
            reservation = checked(reservation + 256L +
                                  (choice == 0 ? 0 : 6L * _layers.Source.LayerSets[choice - 1].Id.Length));
        }

        if (reservation > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException("Layer instance correspondence exceeds the existing metadata allowance.");
        }

        ModelGltfAnimationMetadata.RequireUnicodeText(_layers.Source.SourceIdentity, token);
        var choices = new JsonArray();
        for (var choice = 0; choice < ChoiceCount; choice++)
        {
            token.ThrowIfCancellationRequested();
            choices.Add(new JsonObject
            {
                ["choice"] = choice,
                ["layerId"] = choice == 0 ? null : _layers.Source.LayerSets[choice - 1].Id,
                ["nodeOffset"] = checked(choice * _prepared.Nodes.Count),
                ["skinOffset"] = checked(choice * _prepared.Skins.Count)
            });
        }

        var skinSources = new JsonArray();
        foreach (var source in _skinSources)
        {
            token.ThrowIfCancellationRequested();
            skinSources.Add(JsonValue.Create(source));
        }

        var mapping = new JsonObject
        {
            ["version"] = 1,
            ["sourceIdentity"] = _layers.Source.SourceIdentity,
            ["sourceNodeCount"] = _layers.Source.Nodes.Count,
            ["preparedNodeCount"] = _prepared.Nodes.Count,
            ["preparedSkinCount"] = _prepared.Skins.Count,
            ["preparedSkinSources"] = skinSources,
            ["sourceSceneCount"] = _layers.Source.Scenes.Count,
            ["nodeMapping"] =
                "outputNode = preparedNode + choice.nodeOffset; source nodes retain their prepared indices; appended prepared nodes are generated helpers",
            ["skinMapping"] =
                "outputSkin = preparedSkin + choice.skinOffset; palette entries retain their slots and map joint nodes through the same choice",
            ["sceneMapping"] =
                "outputScene = choice * sourceSceneCount + sourceScene; defaults precede sole-layer choices",
            ["carrierOutputDomain"] =
                "Existing outputNode, helperNode and outputSkin references describe choice zero. Their other instances are defined by this map; source indices and source-recovery bytes remain in the original document domain.",
            ["choices"] = choices
        };
        var completed = (JsonObject)extras.DeepClone();
        completed.Add(ExtrasName, mapping);
        foreach (var name in _instanceCarrierNames)
        {
            token.ThrowIfCancellationRequested();
            if (completed[name] is JsonObject carrier)
            {
                carrier["outputInstanceMap"] = ExtrasName;
                carrier["outputIndexDomain"] = "choiceZeroPreparedDomain";
            }
        }

        if (Encoding.UTF8.GetByteCount(completed.ToJsonString()) > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException("Layer instance correspondence exceeds the existing metadata allowance.");
        }

        token.ThrowIfCancellationRequested();
        graph.Extras = completed;
    }

    /// <summary>Builds exact parent links over the already validated prepared forest.</summary>
    /// <param name="source">The prepared hierarchy including coordinate and affine helpers.</param>
    /// <param name="token">Cancels every child visit.</param>
    /// <returns>Parent indices, or minus one for topological roots.</returns>
    private static int[] Parents(ModelDocument source, CancellationToken token)
    {
        var parents = new int[source.Nodes.Count];
        Array.Fill(parents, -1);
        for (var node = 0; node < parents.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in source.Nodes[node].Children)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)child >= (uint)parents.Length || parents[child] >= 0)
                {
                    throw new InvalidDataException("Prepared layer instances require a unique-parent forest.");
                }

                parents[child] = node;
            }
        }

        return parents;
    }

    /// <summary>Reserves graph references and channel copies before multiplying any output collection.</summary>
    /// <param name="source">The fully prepared payload domain.</param>
    /// <param name="prepared">Lowered standard and pointer channels.</param>
    /// <param name="choices">Number of copies.</param>
    /// <param name="token">Cancels per node, palette and channel.</param>
    private static void Reserve(ModelDocument source, ModelGltfLoweringResult prepared, int choices,
        CancellationToken token)
    {
        long references = source.Nodes.Count + (long)source.Skins.Count;
        long bytes = checked(512L * source.Nodes.Count + 256L * source.Skins.Count);
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            references = checked(references + node.Children.Count);
            bytes = checked(bytes + 16L * node.Children.Count + 4L * (node.MorphWeights?.Count ?? 0) +
                            EscapedTextBytes(node.Name) + EscapedTextBytes(node.ExtrasJson));
        }

        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            references = checked(references + skin.JointNodeIndices.Count);
            bytes = checked(bytes + 68L * skin.JointNodeIndices.Count + EscapedTextBytes(skin.Name) +
                            EscapedTextBytes(skin.ExtrasJson));
        }

        foreach (var clip in source.Animations)
        {
            foreach (var track in clip.TransformTracks)
            {
                token.ThrowIfCancellationRequested();
                references = checked(references + 1);
                bytes = checked(bytes + 1024 + 32L * (track.Times.Count + (long)track.Values.Count));
            }

            foreach (var track in clip.MorphTracks)
            {
                token.ThrowIfCancellationRequested();
                references = checked(references + 1);
                bytes = checked(bytes + 1024 + 32L * (track.Times.Count + (long)track.Weights.Count));
            }
        }

        foreach (var channel in prepared.VisibilityChannels)
        {
            token.ThrowIfCancellationRequested();
            references = checked(references + 1);
            bytes = checked(bytes + 1024 + 32L * channel.Curve.Times.Count);
        }

        long sceneReferences = 0;
        long sceneTextBytes = 0;
        foreach (var scene in source.Scenes)
        {
            token.ThrowIfCancellationRequested();
            sceneReferences = checked(sceneReferences + scene.RootNodeIndices.Count);
            // Prepared scenes already contain every choice and its complete suffixed name: charge once here.
            sceneTextBytes =
                checked(sceneTextBytes + EscapedTextBytes(scene.Name) + EscapedTextBytes(scene.ExtrasJson));
        }

        if (checked(references * choices + sceneReferences) > MaximumReferences ||
            checked(bytes * choices + 16 * sceneReferences + 128L * source.Scenes.Count + sceneTextBytes) >
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes ||
            checked((long)source.Skins.Count * choices) > MaximumInstances)
        {
            throw new NotSupportedException(
                "Layer instance graph and channel copies exceed the bounded output allowance.");
        }
    }

    /// <summary>Bounds quoted default-escaped UTF-8 JSON text without allocating an encoded or repeated string.</summary>
    /// <param name="value">One source name or raw extras object; null contributes no payload.</param>
    /// <returns>A checked conservative byte reservation, including framing.</returns>
    private static long EscapedTextBytes(string? value)
    {
        return checked(4 + 6L * (value?.Length ?? 0));
    }

    /// <summary>Copies a prepared ordinary transform and remaps only its hierarchy and palette binding.</summary>
    /// <param name="source">The certified node, never re-decomposed.</param>
    /// <param name="children">Choice-local ordered child references.</param>
    /// <param name="keepMesh">Whether this choice retains its own drawable binding.</param>
    /// <param name="skinOffset">This choice's skin-domain offset.</param>
    /// <returns>An independently owned node sharing immutable payload declarations.</returns>
    private static SceneNode CopyNode(SceneNode source, IReadOnlyList<int> children, bool keepMesh, int skinOffset)
    {
        var mesh = keepMesh ? source.MeshIndex : null;
        var skin = mesh is not null && source.SkinIndex is { } original ? checked(original + skinOffset) : (int?)null;
        var weights = mesh is not null ? source.MorphWeights : null;
        if (source.Granny2Transform is not null || source.LocalLinearTrs is not null ||
            source.RigidSkinBinding is not null)
        {
            throw new InvalidDataException("Layer instances require completed ordinary transform lowering.");
        }

        return source.LocalTrs is { } trs
            ? new SceneNode(source.Name, trs, children, mesh, source.ExtrasJson, skin, source.Presentation, weights,
                source.CameraIndex)
            {
                Visible = source.Visible,
                Role = source.Role,
                Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance,
                WorldComposition = source.WorldComposition
            }
            : new SceneNode(source.Name, source.LocalTransform, children, mesh, source.ExtrasJson, skin,
                source.Presentation, weights, source.CameraIndex)
            {
                Visible = source.Visible,
                Role = source.Role,
                Billboard = source.Billboard,
                RestPoseProvenance = source.RestPoseProvenance,
                WorldComposition = source.WorldComposition
            };
    }
}
