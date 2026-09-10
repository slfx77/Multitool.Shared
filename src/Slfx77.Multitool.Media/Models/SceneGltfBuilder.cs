using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Builds an owned indexed glTF graph from the supported neutral rigid/morph scene contracts.</summary>
/// <remarks>No native material fallback, coordinate conversion, smoothing or vertex deduplication occurs here.</remarks>
public static class SceneGltfBuilder
{
    /// <summary>Validates and builds a graph while preserving exact node and mesh index identities.</summary>
    public static GltfDocument Build(SceneDocument document, GltfExportIntent intent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(intent)) throw new ArgumentOutOfRangeException(nameof(intent));
        SceneValidation.Validate(document, cancellationToken);
        var model = CreateHierarchy(document, cancellationToken);
        AddMaterials(model, document, cancellationToken);
        AddMeshes(model, document, cancellationToken);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Nodes[index].MeshIndex is { } mesh)
                model.LogicalNodes[index].Mesh = model.LogicalMeshes[mesh];
        }
        AddAnimations(model, document, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new GltfDocument(model, document.SourceFormat, document.Name, intent);
    }

    /// <summary>Uses the public schema reader for the small hierarchy so arbitrary source node order survives.</summary>
    private static ModelRoot CreateHierarchy(SceneDocument document, CancellationToken cancellationToken)
    {
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["scene"] = document.DefaultSceneIndex
        };
        var extras = CloneExtras(document.ExtrasJson);
        AddReserved(extras, "multitoolSceneSource", new JsonObject
        {
            ["format"] = document.SourceFormat,
            ["name"] = document.Name,
            ["identity"] = document.SourceIdentity
        });
        root["extras"] = extras;
        var nodes = new JsonArray();
        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = new JsonObject { ["name"] = node.Name };
            if (node.LocalTransform != Matrix4x4.Identity) item["matrix"] = MatrixJson(node.LocalTransform);
            if (node.Children.Count > 0) item["children"] = IntArray(node.Children);
            if (node.ExtrasJson is not null) item["extras"] = CloneExtras(node.ExtrasJson);
            nodes.Add(item);
        }
        if (nodes.Count > 0) root["nodes"] = nodes;
        var scenes = new JsonArray();
        foreach (var scene in document.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = new JsonObject { ["name"] = scene.Name };
            if (scene.RootNodeIndices.Count > 0) item["nodes"] = IntArray(scene.RootNodeIndices);
            if (scene.ExtrasJson is not null) item["extras"] = CloneExtras(scene.ExtrasJson);
            scenes.Add(item);
        }
        root["scenes"] = scenes;
        using var json = new MemoryStream(Encoding.UTF8.GetBytes(SceneJson.Serialize(root)));
        var context = ReadContext.Create(static _ => throw new InvalidDataException("The hierarchy has no external resources."));
        var model = context.ReadTextSchema2(json);
        cancellationToken.ThrowIfCancellationRequested();
        return model;
    }

    /// <summary>Copies encoded images and binds independent sampling policies without matching labels.</summary>
    private static void AddMaterials(ModelRoot model, SceneDocument document, CancellationToken cancellationToken)
    {
        foreach (var source in document.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = model.CreateImage(source.Name);
            image.Content = new MemoryImage(source.CopyContent());
            if (source.ExtrasJson is not null) image.Extras = CloneExtras(source.ExtrasJson);
        }
        foreach (var source in document.Materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = model.CreateMaterial(source.Name);
            if (source.Unlit) material.InitializeUnlit();
            else
            {
                material.InitializePBRMetallicRoughness();
                var lighting = material.FindChannel("MetallicRoughness")!.Value;
                lighting.SetFactor("MetallicFactor", 0);
                lighting.SetFactor("RoughnessFactor", 1);
            }
            var color = material.FindChannel("BaseColor")!.Value;
            color.Color = source.BaseColor;
            if (source.Texture is { } binding)
            {
                var sampler = document.Samplers[binding.SamplerIndex];
                var gltfSampler = model.UseTextureSampler(Wrap(sampler.WrapU), Wrap(sampler.WrapV),
                    MinFilter(sampler.MinFilter), MagFilter(sampler.MagFilter));
                color.SetTexture(0, model.UseTexture(model.LogicalImages[binding.ImageIndex], gltfSampler));
            }
            material.Alpha = source.AlphaMode switch
            {
                SceneAlphaMode.Opaque => AlphaMode.OPAQUE,
                SceneAlphaMode.Mask => AlphaMode.MASK,
                SceneAlphaMode.Blend => AlphaMode.BLEND,
                _ => throw new InvalidDataException("Unsupported alpha mode.")
            };
            material.AlphaCutoff = source.AlphaCutoff;
            material.DoubleSided = source.DoubleSided;
            if (source.ExtrasJson is not null) material.Extras = CloneExtras(source.ExtrasJson);
        }
    }

    /// <summary>Creates one logical mesh per source index and retains ordered primitives and targets.</summary>
    private static void AddMeshes(ModelRoot model, SceneDocument document, CancellationToken cancellationToken)
    {
        foreach (var source in document.Meshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mesh = model.CreateMesh(source.Name);
            if (source.ExtrasJson is not null) mesh.Extras = CloneExtras(source.ExtrasJson);
            foreach (var primitive in source.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var output = mesh.CreatePrimitive();
                output.DrawPrimitiveType = PrimitiveType.TRIANGLES;
                if (primitive.MaterialIndex is { } material) output.Material = model.LogicalMaterials[material];
                var extras = CloneExtras(primitive.ExtrasJson);
                AddReserved(extras, "multitoolPrimitiveName", JsonValue.Create(primitive.Name)!);
                if (primitive.MorphTargets.Count > 0)
                {
                    var names = new JsonArray();
                    foreach (var target in primitive.MorphTargets) names.Add((JsonNode)target.Name);
                    AddReserved(extras, "multitoolMorphTargetNames", names);
                }
                output.Extras = extras;
                AddVertices(model, output, primitive, cancellationToken);
                AddIndices(model, output, primitive, cancellationToken);
                for (var target = 0; target < primitive.MorphTargets.Count; target++)
                    output.SetMorphTargetAccessors(target, new Dictionary<string, Accessor>
                    {
                        ["POSITION"] = CreateMorphAccessor(model, primitive.MorphTargets[target], cancellationToken)
                    });
            }
            if (source.Primitives[0].MorphTargets.Count > 0)
                mesh.SetMorphWeights(new float[source.Primitives[0].MorphTargets.Count]);
        }
    }

    /// <summary>Writes one interleaved vertex buffer with explicit little-endian components.</summary>
    private static void AddVertices(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive,
        CancellationToken cancellationToken)
    {
        var colorSize = primitive.ColorEncoding switch
        {
            SceneColorEncoding.UnsignedByteNormalized => 4,
            SceneColorEncoding.UnsignedShortNormalized => 8,
            SceneColorEncoding.FloatingPoint => 16,
            _ => throw new InvalidDataException("Unsupported vertex color encoding.")
        };
        var stride = 32 + colorSize;
        var bytes = new byte[checked(primitive.Vertices.Count * stride)];
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var vertex = primitive.Vertices[index];
            var destination = bytes.AsSpan(index * stride, stride);
            WriteVector3(destination, vertex.Position);
            WriteVector3(destination[12..], vertex.Normal);
            WriteColor(destination[24..], vertex.Color, primitive.ColorEncoding);
            BinaryPrimitives.WriteSingleLittleEndian(destination[(24 + colorSize)..], vertex.TexCoord.X);
            BinaryPrimitives.WriteSingleLittleEndian(destination[(28 + colorSize)..], vertex.TexCoord.Y);
        }
        var view = model.UseBufferView(bytes, byteStride: stride, target: BufferMode.ARRAY_BUFFER);
        output.SetVertexAccessor("POSITION", VertexAccessor(model, view, 0, primitive.Vertices.Count, DimensionType.VEC3));
        output.SetVertexAccessor("NORMAL", VertexAccessor(model, view, 12, primitive.Vertices.Count, DimensionType.VEC3));
        var encoding = primitive.ColorEncoding switch
        {
            SceneColorEncoding.UnsignedByteNormalized => EncodingType.UNSIGNED_BYTE,
            SceneColorEncoding.UnsignedShortNormalized => EncodingType.UNSIGNED_SHORT,
            _ => EncodingType.FLOAT
        };
        output.SetVertexAccessor("COLOR_0", VertexAccessor(model, view, 24, primitive.Vertices.Count,
            DimensionType.VEC4, encoding, encoding != EncodingType.FLOAT));
        output.SetVertexAccessor("TEXCOORD_0", VertexAccessor(model, view, 24 + colorSize,
            primitive.Vertices.Count, DimensionType.VEC2));
    }

    /// <summary>Creates a typed view into already owned vertex bytes.</summary>
    private static Accessor VertexAccessor(ModelRoot model, BufferView view, int offset, int count,
        DimensionType dimensions, EncodingType encoding = EncodingType.FLOAT, bool normalized = false)
    {
        var accessor = model.CreateAccessor();
        accessor.SetVertexData(view, offset, count, new AttributeFormat(dimensions, encoding, normalized));
        return accessor;
    }

    /// <summary>Writes the exact original triangle indices without builder-side welding or triangle filtering.</summary>
    private static void AddIndices(ModelRoot model, MeshPrimitive output, ScenePrimitive primitive,
        CancellationToken cancellationToken)
    {
        var shortIndices = UseShortIndices(primitive.Indices, cancellationToken);
        var size = shortIndices ? 2 : 4;
        var bytes = new byte[checked(primitive.Indices.Count * size)];
        for (var index = 0; index < primitive.Indices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            if (shortIndices) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * size), (ushort)primitive.Indices[index]);
            else BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index * size), (uint)primitive.Indices[index]);
        }
        var accessor = model.CreateAccessor();
        accessor.SetIndexData(model.UseBufferView(bytes, target: BufferMode.ELEMENT_ARRAY_BUFFER),
            0, primitive.Indices.Count, shortIndices ? IndexEncodingType.UNSIGNED_SHORT : IndexEncodingType.UNSIGNED_INT);
        output.SetIndexAccessor(accessor);
    }

    /// <summary>Reserves the component maximum for primitive restart as required by glTF 2.0.</summary>
    private static bool UseShortIndices(IReadOnlyList<int> indices, CancellationToken cancellationToken)
    {
        for (var index = 0; index < indices.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            if (indices[index] >= ushort.MaxValue) return false;
        }
        return true;
    }

    /// <summary>Copies position deltas in the same vertex order as the rest geometry.</summary>
    private static Accessor CreateMorphAccessor(ModelRoot model, SceneMorphTarget target,
        CancellationToken cancellationToken)
    {
        var bytes = new byte[checked(target.PositionDeltas.Count * 12)];
        for (var index = 0; index < target.PositionDeltas.Count; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            WriteVector3(bytes.AsSpan(index * 12), target.PositionDeltas[index]);
        }
        return VertexAccessor(model, model.UseBufferView(bytes, target: BufferMode.ARRAY_BUFFER),
            0, target.PositionDeltas.Count, DimensionType.VEC3);
    }

    /// <summary>Uses exact logical node indices and complete target arrays, including more than eight targets.</summary>
    private static void AddAnimations(ModelRoot model, SceneDocument document, CancellationToken cancellationToken)
    {
        foreach (var source in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var animation = model.CreateAnimation(source.Name);
            if (source.ExtrasJson is not null) animation.Extras = CloneExtras(source.ExtrasJson);
            foreach (var track in source.MorphTracks)
            {
                var keys = new Dictionary<float, ArraySegment<float>>(track.Times.Count);
                for (var key = 0; key < track.Times.Count; key++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var weights = new float[track.TargetCount];
                    for (var target = 0; target < weights.Length; target++)
                        weights[target] = track.Weights[key * track.TargetCount + target];
                    keys.Add(track.Times[key], weights);
                }
                animation.CreateMorphChannel(model.LogicalNodes[track.NodeIndex], keys, track.TargetCount,
                    track.Interpolation == SceneInterpolation.Linear);
            }
        }
    }

    /// <summary>Converts an explicit wrapping policy without a platform-dependent default.</summary>
    private static TextureWrapMode Wrap(SceneTextureWrap value) => value switch
    {
        SceneTextureWrap.Repeat => TextureWrapMode.REPEAT,
        SceneTextureWrap.ClampToEdge => TextureWrapMode.CLAMP_TO_EDGE,
        SceneTextureWrap.MirroredRepeat => TextureWrapMode.MIRRORED_REPEAT,
        _ => throw new InvalidDataException("Unsupported texture wrapping.")
    };

    /// <summary>Retains explicit or consumer-default minification instead of introducing a new mip policy.</summary>
    private static TextureMipMapFilter MinFilter(SceneTextureFilter value) => value switch
    {
        SceneTextureFilter.Automatic => TextureMipMapFilter.DEFAULT,
        SceneTextureFilter.Nearest => TextureMipMapFilter.NEAREST,
        SceneTextureFilter.Linear => TextureMipMapFilter.LINEAR,
        _ => throw new InvalidDataException("Unsupported minification filter.")
    };

    /// <summary>Retains explicit or consumer-default magnification.</summary>
    private static TextureInterpolationFilter MagFilter(SceneTextureFilter value) => value switch
    {
        SceneTextureFilter.Automatic => TextureInterpolationFilter.DEFAULT,
        SceneTextureFilter.Nearest => TextureInterpolationFilter.NEAREST,
        SceneTextureFilter.Linear => TextureInterpolationFilter.LINEAR,
        _ => throw new InvalidDataException("Unsupported magnification filter.")
    };

    /// <summary>Creates independent mutable output metadata from the immutable source representation.</summary>
    private static JsonObject CloneExtras(string? json) => json is null ? new JsonObject() : JsonNode.Parse(json)!.AsObject();

    /// <summary>Refuses to overwrite application data with a shared metadata key.</summary>
    private static void AddReserved(JsonObject extras, string key, JsonNode value)
    {
        if (extras.ContainsKey(key)) throw new InvalidDataException($"Source extras already contain reserved key '{key}'.");
        extras.Add(key, value);
    }

    /// <summary>Copies exact integer references into the graph seed without serializer reflection.</summary>
    private static JsonArray IntArray(IEnumerable<int> values)
    {
        var array = new JsonArray();
        foreach (var value in values) array.Add((JsonNode)value);
        return array;
    }

    /// <summary>Preserves row-vector matrix component order in glTF's column-major JSON convention.</summary>
    private static JsonArray MatrixJson(Matrix4x4 matrix) =>
        new(matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44);

    /// <summary>Writes three IEEE single-precision components in little-endian order.</summary>
    private static void WriteVector3(Span<byte> destination, Vector3 value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination, value.X);
        BinaryPrimitives.WriteSingleLittleEndian(destination[4..], value.Y);
        BinaryPrimitives.WriteSingleLittleEndian(destination[8..], value.Z);
    }

    /// <summary>Quantizes only when the adapter explicitly requests normalized integer colors.</summary>
    private static void WriteColor(Span<byte> destination, Vector4 color, SceneColorEncoding encoding)
    {
        Span<float> values = [color.X, color.Y, color.Z, color.W];
        for (var index = 0; index < values.Length; index++)
        {
            switch (encoding)
            {
                case SceneColorEncoding.UnsignedByteNormalized:
                    destination[index] = (byte)MathF.Round(values[index] * byte.MaxValue);
                    break;
                case SceneColorEncoding.UnsignedShortNormalized:
                    BinaryPrimitives.WriteUInt16LittleEndian(destination[(index * 2)..], (ushort)MathF.Round(values[index] * ushort.MaxValue));
                    break;
                default:
                    BinaryPrimitives.WriteSingleLittleEndian(destination[(index * 4)..], values[index]);
                    break;
            }
        }
    }
}
