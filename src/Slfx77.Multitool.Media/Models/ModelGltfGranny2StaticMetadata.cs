// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains exact Granny 2 sources beside independently certified ordinary output.</summary>
/// <remarks>
///     This carrier never activates a sampler or changes output geometry. Frames use scene row-vector
///     scale rows, not the original file's transposed layout. Normal amplitudes and signed zeros survive as raw bits.
///     Work is linear in clips, raw scalar payloads, source text, primitives, vertices and retained palette joints,
///     plus O(nodes * log(retained palettes + 1)) palette bookkeeping. Complete storage is admitted before allocation.
///     The caller owns the unpublished graph and must not mutate it concurrently. A failed publication discards that
///     graph; cancellation and ordinary admission failures leave its existing extras and binary buffers unchanged.
/// </remarks>
internal static class ModelGltfGranny2StaticMetadata
{
    /// <summary>The explicitly nonexecuting, versioned original-source carrier.</summary>
    internal const string ExtrasName = "multitoolGranny2StaticSources";

    /// <summary>Records original identities and exact bits after the ordinary root carriers exist.</summary>
    /// <param name="graph">The unpublished ordinary graph, preserving original node indices.</param>
    /// <param name="source">The unchanged original source; animated sources require an explicit emitted clip map.</param>
    /// <param name="draw">The exact source-bound mesh and primitive mapping used by the writer.</param>
    /// <param name="affineNodes">Applied helper recipes keyed by original node index.</param>
    /// <param name="token">Cancels validation, reservation, encoding, and publication.</param>
    /// <param name="animationMap">Actual source/prepared/final clip correspondence; null retains the static-only contract.</param>
    /// <exception cref="ArgumentException">The source and draw identities do not match.</exception>
    /// <exception cref="InvalidDataException">Source shape, graph correspondence, or reserved extras are invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     An animated source lacks a map or exceeds the existing metadata/working
    ///     allowance.
    /// </exception>
    /// <exception cref="OperationCanceledException">No completed carrier is published.</exception>
    internal static void Apply(ModelRoot graph, ModelDocument source, ModelGltfDrawPlan draw,
        IReadOnlyDictionary<int, ModelGltfAffineNode> affineNodes, CancellationToken token,
        ModelGltfAnimationMap? animationMap = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(affineNodes);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(source, draw.Source))
        {
            throw new ArgumentException("Granny 2 metadata requires the original draw-plan source.", nameof(draw));
        }

        if (animationMap is null && (source.Animations.Count != 0 || graph.LogicalAnimations.Count != 0))
        {
            throw new NotSupportedException(
                "Static Granny 2 source retention cannot omit or reinterpret any animation.");
        }

        animationMap?.RequireCounts(source.Animations.Count, animationMap.PreparedCount, graph.LogicalAnimations.Count);
        if (!draw.IsSupported || graph.LogicalNodes.Count < source.Nodes.Count ||
            draw.MeshMap.Count != source.Meshes.Count || draw.KeptPrimitiveIndices.Count != source.Meshes.Count ||
            draw.NodeMeshIndices.Count != source.Nodes.Count)
        {
            throw new InvalidDataException("Static Granny 2 source/output domains do not match.");
        }

        var extras = graph.Extras as JsonObject ??
                     throw new InvalidDataException("The model writer's root carriers are missing.");
        if (extras.ContainsKey(ExtrasName))
        {
            throw new InvalidDataException("Source metadata collides with the reserved static Granny 2 carrier.");
        }

        var existingJsonBytes = Encoding.UTF8.GetByteCount(extras.ToJsonString());
        var (binaryBytes, hasSource, paletteSkins) =
            Reserve(graph, source, draw, affineNodes, existingJsonBytes, token);
        if (!hasSource)
        {
            return;
        }

        // One private payload avoids per-vertex objects, buffer-view deduplication, and partial graph mutation.
        var bytes = new byte[checked((int)binaryBytes)];
        var nodes = new JsonArray();
        var primitives = new JsonArray();
        var rigidBindings = new JsonArray();
        var palettes = new JsonArray();
        var offset = 0;
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[index].RigidSkinBinding is { } binding)
            {
                rigidBindings.Add(new JsonObject
                {
                    ["sourceNode"] = index, ["outputNode"] = index,
                    ["sourceSkin"] = binding.SkinIndex, ["jointIndex"] = binding.JointIndex,
                    ["jointNode"] = source.Skins[binding.SkinIndex].JointNodeIndices[binding.JointIndex]
                });
            }

            if (source.Nodes[index].Granny2Transform is not { } frame)
            {
                continue;
            }

            var start = offset;
            WriteFrame(bytes, ref offset, frame);
            nodes.Add(new JsonObject
            {
                ["sourceNode"] = index, ["outputNode"] = index,
                ["helperNode"] = affineNodes.TryGetValue(index, out var recipe) ? recipe.HelperNodeIndex : null,
                ["components"] = (int)frame.Components, ["precision"] = frame.Precision.ToString(),
                ["frameByteOffset"] = start
            });
        }

        foreach (var skinIndex in paletteSkins)
        {
            token.ThrowIfCancellationRequested();
            var encoded = Palette(bytes, ref offset, source.Skins[skinIndex], skinIndex, token);
            if (source.Animations.Count != 0)
            {
                encoded["extrasJson"] = source.Skins[skinIndex].ExtrasJson;
            }

            palettes.Add(encoded);
        }

        for (var mesh = 0; mesh < source.Meshes.Count; mesh++)
        {
            var kept = draw.KeptPrimitiveIndices[mesh];
            var outputPrimitive = 0;
            for (var primitive = 0; primitive < source.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                var selected = outputPrimitive < kept.Count && kept[outputPrimitive] == primitive;
                var original = source.Meshes[mesh].Primitives[primitive];
                var encoded = Primitive(bytes, ref offset, original, token);
                encoded["sourceMesh"] = mesh;
                encoded["sourcePrimitive"] = primitive;
                encoded["outputMesh"] = selected ? draw.MeshMap[mesh] : null;
                encoded["outputPrimitive"] = selected ? outputPrimitive++ : null;
                primitives.Add(encoded);
            }
        }

        var version = paletteSkins.Count == 0 ? 1 : 2;
        if (source.Animations.Count != 0)
        {
            version = 3;
        }

        var carrier = new JsonObject
        {
            ["version"] = version,
            ["execution"] = "sourceMetadataOnly", ["sourceAnimationCount"] = source.Animations.Count,
            ["binaryBufferView"] = bytes.Length == 0 ? null : graph.LogicalBufferViews.Count,
            ["byteOrder"] = "littleEndian",
            ["frameLayout"] = "float32:Txyz,Qxyzw,scaleShearSceneRows3x3",
            ["normalLayout"] = "float32:originalLocalXYZUnnormalized",
            ["jointLayout"] = "uint32:originalSkinPaletteIndicesFourOrderedSlots",
            ["weightLayout"] = "uint8:originalFourOrderedSlots",
            ["outputMapping"] = "drawPlanBeforeReflectedFaceMeshVariants",
            ["nodes"] = nodes, ["primitives"] = primitives
        };
        if (paletteSkins.Count != 0)
        {
            carrier["paletteJointLayout"] = "int32:originalDocumentNodeIndicesInPaletteOrder";
            carrier["paletteInverseLayout"] = "float32:originalRowMajor4x4;emptyJointLocalIdentityBindsRemainEmpty";
        }

        if (rigidBindings.Count != 0)
        {
            carrier["rigidBindingPolicy"] = "exactSourcePaletteWorld;ordinaryUnskinnedPositionAndNormalArithmetic";
            carrier["rigidBindings"] = rigidBindings;
        }

        if (source.Animations.Count == 0 && paletteSkins.Count != 0)
        {
            carrier["rigidPalettes"] = palettes;
        }

        if (source.Animations.Count != 0)
        {
            carrier["preparedAnimationCount"] = animationMap!.PreparedCount;
            carrier["outputAnimationCount"] = animationMap.OutputCount;
            carrier["animationMapping"] = "actualPreparedAndFinalSourceIndexMap";
            carrier["curveLayout"] = "float32:originalKnotsAndControlMajorComponents;noNormalization";
            carrier["clockLayout"] = "float32:frequency,phaseSeconds,startSeconds,stopSeconds;nestedClipThenTrack";
            carrier["timingLayout"] = "float64:originalFramesPerSecondAndRawRate";
            carrier["palettes"] = palettes;
            carrier["skinBindings"] = ModelGltfGranny2AnimationMetadata.SkinBindings(graph, source, token);
            carrier["clips"] =
                ModelGltfGranny2AnimationMetadata.Clips(source, affineNodes, animationMap, bytes, ref offset, token);
        }

        if (offset != bytes.Length)
        {
            throw new InvalidDataException("Granny 2 source payload differs from its reserved size.");
        }

        var completed = (JsonObject)extras.DeepClone();
        completed.Add(ExtrasName, carrier);
        if (Encoding.UTF8.GetByteCount(completed.ToJsonString()) > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException(
                "Static Granny 2 sources exceed the complete four MiB JSON carrier allowance.");
        }

        token.ThrowIfCancellationRequested();
        if (bytes.Length != 0)
        {
            var view = graph.UseBufferView(bytes);
            if (view.LogicalIndex != carrier["binaryBufferView"]!.GetValue<int>())
            {
                throw new InvalidDataException("The unpublished graph changed during static source retention.");
            }
        }

        graph.Extras = completed;
    }

    /// <summary>Admits every source row and payload before allocating any new JSON tree or binary buffer.</summary>
    /// <param name="graph">The already built ordinary graph.</param>
    /// <param name="source">The original static source.</param>
    /// <param name="draw">The source-index mapping.</param>
    /// <param name="recipes">Actual appended helper identities.</param>
    /// <param name="existingJsonBytes">The existing bounded carrier size.</param>
    /// <param name="token">Cancellation per source record.</param>
    /// <returns>The exact binary size, source presence and sorted palette identities; animated sources retain all palettes.</returns>
    private static (long Bytes, bool HasSource, SortedSet<int> RigidSkins) Reserve(ModelRoot graph,
        ModelDocument source, ModelGltfDrawPlan draw,
        IReadOnlyDictionary<int, ModelGltfAffineNode> recipes, int existingJsonBytes, CancellationToken token)
    {
        var json = checked((long)existingJsonBytes + 1024);
        long binary = 0;
        var hasSource = false;
        var rigidSkins = new SortedSet<int>();
        RequireBudget(json, binary);
        if (source.Animations.Count != 0)
        {
            RequireBudget(checked(json + 512L * source.Skins.Count), binary);
            for (var skin = 0; skin < source.Skins.Count; skin++)
            {
                token.ThrowIfCancellationRequested();
                rigidSkins.Add(skin);
            }

            hasSource = true;
        }

        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[index].RigidSkinBinding is { } binding)
            {
                if ((uint)binding.SkinIndex >= (uint)source.Skins.Count ||
                    (uint)binding.JointIndex >= (uint)source.Skins[binding.SkinIndex].JointNodeIndices.Count)
                {
                    throw new InvalidDataException(
                        "A retained rigid binding is outside the original skin palette domain.");
                }

                rigidSkins.Add(binding.SkinIndex);
                json = checked(json + 512);
                hasSource = true;
                RequireBudget(json, binary);
            }

            if (source.Nodes[index].Granny2Transform is null)
            {
                continue;
            }

            if (recipes.TryGetValue(index, out var recipe) &&
                (recipe.HelperNodeIndex < source.Nodes.Count || recipe.HelperNodeIndex >= graph.LogicalNodes.Count ||
                 graph.LogicalNodes[index].VisualParent != graph.LogicalNodes[recipe.HelperNodeIndex]))
            {
                throw new InvalidDataException("A retained Granny 2 helper does not match its original output node.");
            }

            hasSource = true;
            json = checked(json + 512);
            binary = checked(binary + 16 * sizeof(float));
            RequireBudget(json, binary);
        }

        foreach (var skinIndex in rigidSkins)
        {
            token.ThrowIfCancellationRequested();
            var skin = source.Skins[skinIndex];
            json = checked(json + 512 + 6L * skin.Name.Length);
            binary = checked(binary + sizeof(int) * (long)skin.JointNodeIndices.Count +
                             16L * sizeof(float) * skin.InverseBindMatrices.Count);
            RequireBudget(json, binary);
        }

        for (var mesh = 0; mesh < source.Meshes.Count; mesh++)
        {
            token.ThrowIfCancellationRequested();
            var kept = draw.KeptPrimitiveIndices[mesh];
            var mapped = draw.MeshMap[mesh];
            if (mapped < -1 || (mapped < 0 && kept.Count != 0) ||
                (mapped >= 0 && (mapped >= graph.LogicalMeshes.Count ||
                                 graph.LogicalMeshes[mapped].Primitives.Count != kept.Count)))
            {
                throw new InvalidDataException(
                    "The retained Granny 2 mesh mapping differs from the output primitive domain.");
            }

            var previous = -1;
            foreach (var primitive in kept)
            {
                token.ThrowIfCancellationRequested();
                if (primitive <= previous || primitive >= source.Meshes[mesh].Primitives.Count)
                {
                    throw new InvalidDataException(
                        "Retained primitive indices must preserve their ordered source identities.");
                }

                previous = primitive;
            }

            foreach (var primitive in source.Meshes[mesh].Primitives)
            {
                token.ThrowIfCancellationRequested();
                json = checked(json + 512);
                binary = checked(binary + 3L * sizeof(float) * primitive.Vertices.Count);
                if (primitive.SkinInfluences is { Granny2FourWeightBytes: { } weights } skin)
                {
                    var count = 4L * primitive.Vertices.Count;
                    if (skin.InfluencesPerVertex != 4 || skin.JointIndices.Count != count ||
                        skin.Weights.Count != count || weights.Count != count)
                    {
                        throw new InvalidDataException(
                            "Raw Granny 2 influence metadata must retain all four slots per vertex.");
                    }

                    hasSource = true;
                    binary = checked(binary + count * (sizeof(int) + sizeof(byte)));
                }

                RequireBudget(json, binary);
            }
        }

        if (source.Animations.Count != 0)
        {
            ModelGltfGranny2AnimationMetadata.Reserve(graph, source, recipes, ref json, ref binary, token);
        }

        return (binary, hasSource, rigidSkins);
    }

    /// <summary>Retains an entire original palette once, independently of compact output skin identities.</summary>
    /// <param name="bytes">The reserved source payload.</param>
    /// <param name="offset">The next unused byte.</param>
    /// <param name="skin">Original ordered joints and authored bind storage.</param>
    /// <param name="index">Original skin identity.</param>
    /// <param name="token">Cancellation per joint and inverse matrix.</param>
    /// <returns>Source-only offsets and bind semantics; no destination palette behavior is inferred.</returns>
    private static JsonObject Palette(byte[] bytes, ref int offset, SceneSkin skin, int index, CancellationToken token)
    {
        var result = new JsonObject
        {
            ["sourceSkin"] = index, ["name"] = skin.Name, ["bindMode"] = skin.BindMode.ToString(),
            ["skeletonRootNode"] = skin.SkeletonRootNodeIndex, ["jointCount"] = skin.JointNodeIndices.Count,
            ["jointByteOffset"] = offset, ["inverseBindCount"] = skin.InverseBindMatrices.Count
        };
        foreach (var joint in skin.JointNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), joint);
            offset += sizeof(int);
        }

        result["inverseBindByteOffset"] = offset;
        foreach (var inverse in skin.InverseBindMatrices)
        {
            token.ThrowIfCancellationRequested();
            for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                WriteFloat(bytes, ref offset, inverse[row, column]);
            }
        }

        return result;
    }

    /// <summary>Checks the existing JSON allowance and bounded private/copy/serialization payload working allowance.</summary>
    /// <param name="json">Conservative complete JSON bytes, including every fixed schema record.</param>
    /// <param name="binary">Exact new retained source payload bytes.</param>
    /// <remarks>
    ///     The working reservation includes two binary copies and four JSON byte-equivalents. Existing graph
    ///     geometry and managed object headers remain under their caller-owned budgets, as with other source carriers.
    /// </remarks>
    internal static void RequireBudget(long json, long binary)
    {
        if (json > ModelGltfCarriers.MaximumMetadataBytes ||
            checked(2 * binary + 4 * json) > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException(
                "Static Granny 2 sources exceed the existing JSON or binary working allowance.");
        }
    }

    /// <summary>Stores the complete frame in declared scene row-vector order without evaluating its matrix.</summary>
    /// <param name="bytes">The reserved owned payload.</param>
    /// <param name="offset">The next scalar byte offset.</param>
    /// <param name="frame">The exact original typed frame.</param>
    private static void WriteFrame(byte[] bytes, ref int offset, SceneGranny2Frame frame)
    {
        var transform = frame.Transform;
        var scale = transform.ScaleShear;
        ReadOnlySpan<float> values =
        [
            transform.Translation.X, transform.Translation.Y, transform.Translation.Z,
            transform.Rotation.X, transform.Rotation.Y, transform.Rotation.Z, transform.Rotation.W,
            scale.M11, scale.M12, scale.M13, scale.M21, scale.M22, scale.M23, scale.M31, scale.M32, scale.M33
        ];
        foreach (var value in values)
        {
            WriteFloat(bytes, ref offset, value);
        }
    }

    /// <summary>Stores original normal amplitudes and optional complete ordered raw skin lanes for one primitive.</summary>
    /// <param name="bytes">The reserved owned payload.</param>
    /// <param name="offset">The next record byte offset.</param>
    /// <param name="source">The original primitive, including undrawn vertices.</param>
    /// <param name="token">Cancellation per vertex/slot.</param>
    /// <returns>A source declaration whose offsets are relative to the carrier's single buffer view.</returns>
    private static JsonObject Primitive(byte[] bytes, ref int offset, ScenePrimitive source, CancellationToken token)
    {
        var result = new JsonObject
        {
            ["vertexCount"] = source.Vertices.Count, ["normalByteOffset"] = offset,
            ["jointByteOffset"] = null, ["weightByteOffset"] = null, ["influencesPerVertex"] = null
        };
        foreach (var normal in source.Vertices.Select(static vertex => vertex.Normal))
        {
            token.ThrowIfCancellationRequested();
            WriteFloat(bytes, ref offset, normal.X);
            WriteFloat(bytes, ref offset, normal.Y);
            WriteFloat(bytes, ref offset, normal.Z);
        }

        if (source.SkinInfluences is not { Granny2FourWeightBytes: { } weights } skin)
        {
            return result;
        }

        result["jointByteOffset"] = offset;
        result["influencesPerVertex"] = 4;
        foreach (var joint in skin.JointIndices)
        {
            token.ThrowIfCancellationRequested();
            if (joint < 0)
            {
                throw new InvalidDataException("An original skin palette index is negative.");
            }

            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), (uint)joint);
            offset += sizeof(uint);
        }

        result["weightByteOffset"] = offset;
        foreach (var weight in weights)
        {
            token.ThrowIfCancellationRequested();
            bytes[offset++] = weight;
        }

        return result;
    }

    /// <summary>Writes one finite Float32 value without normalization, decimal conversion, or signed-zero loss.</summary>
    /// <param name="bytes">The reserved owned buffer.</param>
    /// <param name="offset">The next scalar offset.</param>
    /// <param name="value">An exact original stored component.</param>
    private static void WriteFloat(byte[] bytes, ref int offset, float value)
    {
        if (!float.IsFinite(value))
        {
            throw new InvalidDataException("Static Granny 2 source metadata contains a nonfinite scalar.");
        }

        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), BitConverter.SingleToInt32Bits(value));
        offset += sizeof(float);
    }
}
