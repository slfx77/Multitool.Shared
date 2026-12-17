// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks real custom GLB accessor bytes independently of source labels and the descriptor writer.</summary>
public sealed class SceneGltfVertexAttributeTests
{
    /// <summary>Enumerates every admitted scalar/vector shape and integer normalization without inferring semantics.</summary>
    /// <returns>Twenty ordinary representations and four normalized integer representations.</returns>
    public static IEnumerable<object[]> Encodings()
    {
        foreach (var type in new[]
                 {
                     SceneAttributeComponentType.Int8, SceneAttributeComponentType.UInt8,
                     SceneAttributeComponentType.Int16, SceneAttributeComponentType.UInt16,
                     SceneAttributeComponentType.Float32
                 })
        {
            for (var components = 1; components <= 4; components++)
            {
                yield return [type, components, false];
            }

            if (type != SceneAttributeComponentType.Float32)
            {
                yield return [type, 3, true];
            }
        }
    }

    /// <summary>Parses serialized GLB framing and checks exact tuple bytes, original padding, aligned rows and declarations.</summary>
    /// <param name="type">The supported exact source scalar encoding.</param>
    /// <param name="components">The scalar/vector width.</param>
    /// <param name="normalized">The source integer normalization flag.</param>
    [Theory]
    [MemberData(nameof(Encodings))]
    public void EncodedAccessorsPreserveOriginalBitsAndPadding(SceneAttributeComponentType type, int components,
        bool normalized)
    {
        var stream = Attribute(type, components, normalized);
        var bytes = Encode(Primitive([stream]));
        using var json = Json(bytes);
        var primitive = json.RootElement.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var descriptor = Assert.Single(primitive.GetProperty("extras").GetProperty("multitoolVertexAttributes")
            .GetProperty("attributes").EnumerateArray());
        Assert.Equal(0, descriptor.GetProperty("ordinal").GetInt32());
        Assert.Equal("COLOR_0", descriptor.GetProperty("name").GetString());
        Assert.Equal("uninterpreted source lighting", descriptor.GetProperty("semantic").GetString());
        Assert.Equal(type.ToString(), descriptor.GetProperty("componentType").GetString());
        Assert.Equal(components, descriptor.GetProperty("components").GetInt32());
        Assert.Equal(normalized, descriptor.GetProperty("normalized").GetBoolean());
        Assert.Equal("Srgb", descriptor.GetProperty("colorSpace").GetString());
        Assert.Equal("Authored", descriptor.GetProperty("colorSpaceProvenance").GetString());
        Assert.Equal("fixture declaration", descriptor.GetProperty("colorSpaceEvidence").GetString());
        var attribute = primitive.GetProperty("attributes").GetProperty("_MULTITOOL_ATTRIBUTE_0").GetInt32();
        var accessor = json.RootElement.GetProperty("accessors")[attribute];
        Assert.Equal(ComponentEncoding(type), accessor.GetProperty("componentType").GetInt32());
        Assert.Equal(components == 1 ? "SCALAR" : "VEC" + components, accessor.GetProperty("type").GetString());
        Assert.Equal(3, accessor.GetProperty("count").GetInt32());
        Assert.Equal(normalized, accessor.TryGetProperty("normalized", out var flag) && flag.GetBoolean());
        var view = json.RootElement.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
        var stride = view.GetProperty("byteStride").GetInt32();
        Assert.Equal((stream.ByteStride + 3) & ~3, stride);
        Assert.Equal(stream.ByteStride, descriptor.GetProperty("sourceByteStride").GetInt32());
        Assert.Equal(stride, descriptor.GetProperty("byteStride").GetInt32());
        var origin = 28 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4)) +
                     OptionalOffset(view) + OptionalOffset(accessor);
        var source = stream.CopyContent();
        for (var row = 0; row < stream.Count; row++)
        {
            Assert.Equal(source.AsSpan(row * stream.ByteStride, stream.ByteStride).ToArray(),
                bytes.AsSpan(origin + row * stride, stream.ByteStride).ToArray());
            Assert.All(bytes.AsSpan(origin + row * stride + stream.ByteStride, stride - stream.ByteStride).ToArray(),
                value => Assert.Equal((byte)0, value));
        }

        var saved = ModelRoot.ParseGLB(bytes);
        Assert.Equal(5, Assert.Single(saved.LogicalMeshes).Primitives[0].VertexAccessors.Count);
        Assert.All(saved.LogicalMeshes[0].Primitives[0].GetVertexAccessor("COLOR_0").AsColorArray(),
            color => Assert.Equal(Vector4.One, color));
        Assert.Empty(saved.LogicalMaterials);
    }

    /// <summary>Empty auxiliary lists add neither metadata nor binary bytes to an ordinary existing scene.</summary>
    [Fact]
    public void OrdinaryOutputIsUnchangedWhenAuxiliaryListIsEmpty()
    {
        var source = new ScenePrimitive("mesh", Vertices(), [0, 1, 2]);
        Assert.Equal(Encode(source), Encode(Primitive([])));
        using var json = Json(Encode(source));
        Assert.False(json.RootElement.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("extras")
            .TryGetProperty("multitoolVertexAttributes", out _));
    }

    /// <summary>Custom storage survives alongside exact skin lanes, a morph target, and a real animated clip.</summary>
    [Fact]
    public void AuxiliaryChannelsCoexistWithSkinMorphsAndAnimation()
    {
        var influence = new SceneSkinInfluences(4, Enumerable.Repeat(0, 12),
            Enumerable.Range(0, 12).Select(index => index % 4 == 0 ? 1f : 0f));
        var primitive = new ScenePrimitive("mesh", Vertices(), [0, 1, 2],
                morphTargets: [new SceneMorphTarget("raise", Enumerable.Repeat(Vector3.UnitZ, 3))],
                skinInfluences: influence)
            { Attributes = [Attribute(SceneAttributeComponentType.Int16, 2, false)] };
        var document = new ModelDocument("fixture", "attributes", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("joint", Matrix4x4.Identity)
            ],
            [new SceneMesh("mesh", [primitive])],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity], 1)],
            animations: [new SceneAnimation("raise", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var saved = ModelRoot.ParseGLB(GltfExporter.Encode(SceneGltfBuilder.Build(document,
            GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken), TestContext.Current.CancellationToken));
        var output = Assert.Single(saved.LogicalMeshes).Primitives[0];
        Assert.Equal(3, output.GetVertexAccessor("_MULTITOOL_ATTRIBUTE_0").Count);
        Assert.Equal(EncodingType.SHORT, output.GetVertexAccessor("_MULTITOOL_ATTRIBUTE_0").Encoding);
        Assert.Equal(3, output.GetVertexAccessor("JOINTS_0").Count);
        Assert.All(output.GetVertexAccessor("WEIGHTS_0").AsVector4Array(),
            value => Assert.Equal(new Vector4(1, 0, 0, 0), value));
        Assert.All(output.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array(),
            value => Assert.Equal(Vector3.UnitZ, value));
        Assert.Same(saved.LogicalNodes[1], Assert.Single(Assert.Single(saved.LogicalSkins).Joints));
        var sampler = Assert.Single(saved.LogicalAnimations).FindMorphChannel(saved.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(new float[] { 0, 1 }, sampler.GetLinearKeys().Select(key => key.Key));
        Assert.Equal(new[] { 0.5f }, sampler.CreateCurveSampler().GetPoint(0.5f));
    }

    /// <summary>
    ///     Known metadata retains independently ordered original identities and duplicate labels rather than reindexing
    ///     them.
    /// </summary>
    [Fact]
    public void ValidPriorOrdinalsArePreservedWithoutSortingOrLabelDeduplication()
    {
        var stream = Attribute(SceneAttributeComponentType.UInt8, 1, false);
        var initial = Primitive([stream, stream]);
        var graph = SceneGltfBuilder.Build(Document(initial), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken);
        var extras = graph.Model.LogicalMeshes[0].Primitives[0].Extras!.DeepClone().AsObject();
        var map = extras["multitoolVertexAttributes"]!["attributes"]!.AsArray();
        map[0]!["ordinal"] = 7;
        map[1]!["ordinal"] = 2;
        var source = Primitive([stream, stream], SceneJson.Serialize(new JsonObject
        {
            ["glTFIndex"] = 0,
            ["glTFExtras"] = new JsonObject
                { ["multitoolVertexAttributes"] = extras["multitoolVertexAttributes"]!.DeepClone() }
        }));
        using var json = Json(Encode(source));
        var output = json.RootElement.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("extras")
            .GetProperty("multitoolVertexAttributes").GetProperty("attributes");
        Assert.Equal(new[] { 7, 2 }, output.EnumerateArray().Select(value => value.GetProperty("ordinal").GetInt32()));
        Assert.Equal(new[] { "COLOR_0", "COLOR_0" },
            output.EnumerateArray().Select(value => value.GetProperty("name").GetString()));
    }

    /// <summary>Wide integer/float encodings and matrix widths cannot silently narrow into custom GLB accessors.</summary>
    /// <param name="type">The unsupported scalar type.</param>
    /// <param name="components">The unsupported or ordinary shape width.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int32, 1)]
    [InlineData(SceneAttributeComponentType.UInt32, 3)]
    [InlineData(SceneAttributeComponentType.Int64, 1)]
    [InlineData(SceneAttributeComponentType.UInt64, 4)]
    [InlineData(SceneAttributeComponentType.Float64, 1)]
    [InlineData(SceneAttributeComponentType.Float32, 9)]
    public void UnsupportedEncodingIsRefusedBeforeGraphConstruction(SceneAttributeComponentType type, int components)
    {
        var size = type is SceneAttributeComponentType.Int64 or SceneAttributeComponentType.UInt64
            or SceneAttributeComponentType.Float64
            ? 8
            : 4;
        var stream = new SceneAttributeStream("unsupported", "opaque", SceneAttributeDomain.Vertex, type, components, 3,
            new byte[3 * components * size]);
        Assert.Throws<NotSupportedException>(() => Encode(Primitive([stream])));
    }

    /// <summary>Excessive stride and nonfinite float payloads fail rather than dropping channels.</summary>
    [Fact]
    public void UnsupportedStrideAndNonfiniteValuesAreRefused()
    {
        var tooWide = new SceneAttributeStream("wide", "opaque", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, new byte[3 * 253], byteStride: 253);
        Assert.Throws<NotSupportedException>(() => Encode(Primitive([tooWide])));
        var nonfinite = new byte[12];
        BinaryPrimitives.WriteSingleLittleEndian(nonfinite, float.NaN);
        var bad = new SceneAttributeStream("invalid", "opaque", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, 1, 3, nonfinite);
        Assert.Throws<InvalidDataException>(() => Encode(Primitive([bad])));
    }

    /// <summary>Tuple counts remain strict, and cancellation precedes any graph publication.</summary>
    [Fact]
    public void CountMismatchAndCancellationCannotPublishGraph()
    {
        var wrongCount = new SceneAttributeStream("short", "opaque", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 2, new byte[2]);
        Assert.Throws<InvalidDataException>(() => Encode(Primitive([wrongCount])));
        var empty = new ScenePrimitive("empty", Array.Empty<SceneVertex>(), Array.Empty<int>())
        {
            Attributes =
            [
                new SceneAttributeStream("empty", "opaque", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.UInt8, 1, 0, Array.Empty<byte>())
            ]
        };
        Assert.Throws<InvalidDataException>(() => Encode(empty));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneGltfBuilder.Build(Document(Primitive([
            Attribute(
                SceneAttributeComponentType.UInt8, 1, false)
        ])), GltfExportIntent.Interchange, cancellation.Token));
    }

    /// <summary>Aggregate admission is checked arithmetically before any source-sized attribute payload is allocated.</summary>
    [Fact]
    public void DescriptorBudgetIncludesAllAlignedRowsWithoutAllocatingTheirPayloads()
    {
        var graph = SceneGltfBuilder.Build(
            Document(Primitive([Attribute(SceneAttributeComponentType.UInt8, 1, false)])),
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken);
        var template =
            graph.Model.LogicalMeshes[0].Primitives[0].Extras!["multitoolVertexAttributes"]!["attributes"]![0]!
                .AsObject();
        var array = new JsonArray();
        var metadata = new JsonObject { ["version"] = 1, ["attributes"] = array };
        for (var index = 0; index < 5; index++)
        {
            var item = template.DeepClone().AsObject();
            item["attribute"] = "_MULTITOOL_ATTRIBUTE_" + index;
            item["ordinal"] = index;
            item["count"] = SceneAttributeStream.DefaultMaximumCount;
            item["sourceByteStride"] = 8;
            item["byteStride"] = 8;
            array.Add(item);
            using var json = JsonDocument.Parse(SceneJson.Serialize(metadata));
            if (index < 4)
            {
                Assert.Equal(index + 1,
                    SceneGltfVertexAttributes.ReadMetadata(json.RootElement, TestContext.Current.CancellationToken)
                        .Count);
            }
            else
            {
                Assert.Throws<InvalidDataException>(() =>
                    SceneGltfVertexAttributes.ReadMetadata(json.RootElement, TestContext.Current.CancellationToken));
            }
        }

        Assert.Equal(SceneAttributeStream.DefaultMaximumBytes,
            SceneGltfVertexAttributes.AddStorageBytes(SceneAttributeStream.DefaultMaximumBytes - 4, 1, 4));
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfVertexAttributes.AddStorageBytes(SceneAttributeStream.DefaultMaximumBytes, 1, 4));
    }

    /// <summary>The largest admitted aligned stride preserves all 251 padding bytes rather than trimming the source tuple.</summary>
    [Fact]
    public void MaximumStridePreservesCompleteOriginalTupleExtent()
    {
        var bytes = Enumerable.Range(0, 756).Select(index => (byte)(index % 256)).ToArray();
        var stream = new SceneAttributeStream("padded", "opaque", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, bytes, byteStride: 252);
        var saved = ModelRoot.ParseGLB(Encode(Primitive([stream])));
        var accessor = saved.LogicalMeshes[0].Primitives[0].GetVertexAccessor("_MULTITOOL_ATTRIBUTE_0");
        Assert.Equal(252, accessor.SourceBufferView.ByteStride);
        Assert.Equal(bytes, accessor.SourceBufferView.Content.ToArray());
    }

    /// <summary>Creates an immutable three-row stream with authored component bits and nonzero trailing padding.</summary>
    /// <param name="type">An admitted scalar encoding.</param>
    /// <param name="components">The supported tuple width.</param>
    /// <param name="normalized">Whether integer interpretation is normalized.</param>
    /// <returns>The exact padded source stream.</returns>
    private static SceneAttributeStream Attribute(SceneAttributeComponentType type, int components, bool normalized)
    {
        var size = type is SceneAttributeComponentType.Int8 or SceneAttributeComponentType.UInt8 ? 1 :
            type is SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16 ? 2 : 4;
        var stride = components * size + 1;
        var bytes = Enumerable.Repeat((byte)0xa7, 3 * stride).ToArray();
        for (var row = 0; row < 3; row++)
        for (var component = 0; component < components; component++)
        {
            var offset = row * stride + component * size;
            if (type == SceneAttributeComponentType.Float32)
            {
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(offset, 4),
                    row == 0 ? -0.0f : row + component * 0.25f);
            }
            else
            {
                for (var lane = 0; lane < size; lane++)
                {
                    bytes[offset + lane] = (byte)(0x80 + row * 17 + component * 3 + lane);
                }
            }
        }

        return new SceneAttributeStream("COLOR_0", "uninterpreted source lighting", SceneAttributeDomain.Vertex, type,
            components, 3, bytes, normalized, SceneColorSpace.Srgb, SceneValueProvenance.Authored,
            "fixture declaration", stride);
    }

    /// <summary>Returns the independent glTF component code for the source fixture.</summary>
    /// <param name="type">An admitted source scalar encoding.</param>
    /// <returns>The glTF component number.</returns>
    private static int ComponentEncoding(SceneAttributeComponentType type)
    {
        return type switch
        {
            SceneAttributeComponentType.Int8 => 5120, SceneAttributeComponentType.UInt8 => 5121,
            SceneAttributeComponentType.Int16 => 5122, SceneAttributeComponentType.UInt16 => 5123,
            SceneAttributeComponentType.Float32 => 5126, _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }

    /// <summary>Builds one strict primitive while allowing source metadata identity to be supplied explicitly.</summary>
    /// <param name="streams">The exact source channel order.</param>
    /// <param name="extras">Optional identity metadata.</param>
    /// <returns>A complete triangle with independent standard vertex colors.</returns>
    private static ScenePrimitive Primitive(IReadOnlyList<SceneAttributeStream> streams, string? extras = null)
    {
        return new ScenePrimitive("mesh", Vertices(), [0, 1, 2], extrasJson: extras) { Attributes = streams };
    }

    /// <summary>Creates independent positions with valid unit normals and untouched white COLOR_0 values.</summary>
    /// <returns>The three original triangle vertices.</returns>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Assembles one ordinary scene without material or coordinate fallbacks.</summary>
    /// <param name="primitive">The exact complete source primitive.</param>
    /// <returns>The immutable document.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("fixture", "attributes",
            [new SceneDefinition("scene", [0])], [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])]);
    }

    /// <summary>Encodes the actual graph to GLB bytes using the public production exporter.</summary>
    /// <param name="primitive">The exact complete source primitive.</param>
    /// <returns>The serialized self-contained GLB.</returns>
    private static byte[] Encode(ScenePrimitive primitive)
    {
        return GltfExporter.Encode(SceneGltfBuilder.Build(Document(primitive),
                GltfExportIntent.Interchange, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Reads the actual GLB JSON chunk independently of custom-accessor helpers.</summary>
    /// <param name="bytes">Complete production-encoded GLB bytes.</param>
    /// <returns>The owned parsed JSON document.</returns>
    private static JsonDocument Json(byte[] bytes)
    {
        return JsonDocument.Parse(bytes.AsMemory(20, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4))));
    }

    /// <summary>Reads an optional actual accessor/view byte offset without writer-internal assumptions.</summary>
    /// <param name="owner">The source accessor or buffer view.</param>
    /// <returns>The declared offset or zero.</returns>
    private static int OptionalOffset(JsonElement owner)
    {
        return owner.TryGetProperty("byteOffset", out var value) ? value.GetInt32() : 0;
    }
}
