// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks real custom-accessor storage against independent raw samples, identity and malformed-input oracles.</summary>
public sealed class SceneGlbVertexAttributeImportTests
{
    private const string Attribute = "_MULTITOOL_ATTRIBUTE_0";

    /// <summary>Actual saved exporter output retains unnormalized byte values zero and one without float reinterpretation.</summary>
    [Fact]
    public void SavedUInt8BooleanValuesRoundTrip()
    {
        byte[] expected = [0, 1, 0];
        var source = Source(new SceneAttributeStream("boolean", "game-switch", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, expected));
        var path = Path.GetFullPath(Path.Combine("TestOutput", "glb-vertex-" + Guid.NewGuid().ToString("N") + ".glb"));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, GlbImportFixture.Encode(source));
            var saved = File.ReadAllBytes(path);
            var accessor = ModelRoot.ParseGLB(saved).LogicalMeshes[0].Primitives[0].GetVertexAccessor(Attribute)!;
            Assert.Equal(EncodingType.UNSIGNED_BYTE, accessor.Encoding);
            Assert.False(accessor.Normalized);
            var raw = accessor.SourceBufferView.Content.AsSpan();
            for (var vertex = 0; vertex < expected.Length; vertex++)
            {
                Assert.Equal(expected[vertex],
                    raw[accessor.ByteOffset + vertex * accessor.SourceBufferView.ByteStride]);
            }

            var restored = Primitive(saved).Attributes[0];
            Assert.Equal(expected, restored.CopyContent());
            Assert.Equal(SceneAttributeComponentType.UInt8, restored.ComponentType);
            Assert.Equal(1, restored.ByteStride);
            Assert.False(restored.Normalized);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>Independent GLB binary samples preserve every admitted encoding and integer normalization declaration.</summary>
    /// <param name="type">The exact scalar representation.</param>
    /// <param name="normalized">The original interpretation flag.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int8, false)]
    [InlineData(SceneAttributeComponentType.Int8, true)]
    [InlineData(SceneAttributeComponentType.UInt8, false)]
    [InlineData(SceneAttributeComponentType.UInt8, true)]
    [InlineData(SceneAttributeComponentType.Int16, false)]
    [InlineData(SceneAttributeComponentType.Int16, true)]
    [InlineData(SceneAttributeComponentType.UInt16, false)]
    [InlineData(SceneAttributeComponentType.UInt16, true)]
    [InlineData(SceneAttributeComponentType.Float32, false)]
    public void RestoresExactSupportedEncodings(SceneAttributeComponentType type, bool normalized)
    {
        var width = Width(type);
        var expected = Samples(type, 1, width);
        var stream = Primitive(Raw(type, 1, width, normalized)).Attributes[0];
        Assert.Equal(type, stream.ComponentType);
        Assert.Equal(normalized, stream.Normalized);
        Assert.Equal(SceneAttributeDomain.Vertex, stream.Domain);
        Assert.Equal(SceneColorSpace.Srgb, stream.ColorSpace);
        Assert.Equal(SceneValueProvenance.Authored, stream.ColorSpaceProvenance);
        Assert.Equal("independent fixture", stream.ColorSpaceEvidence);
        Assert.Equal(expected, stream.CopyContent());
    }

    /// <summary>Every original padding byte survives, including the trailing padding in the final tuple.</summary>
    /// <param name="stride">The original tuple extent before GLB alignment.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public void PreservesOriginalPadding(int stride)
    {
        var stream = Primitive(Raw(sourceStride: stride)).Attributes[0];
        Assert.Equal(stride, stream.ByteStride);
        Assert.Equal(3 * stride, stream.ByteLength);
        Assert.Equal(Samples(SceneAttributeComponentType.UInt8, 1, stride), stream.CopyContent());
    }

    /// <summary>Float3 source rows retain their nonaligned original padding without interpreting it as a fourth component.</summary>
    [Fact]
    public void PreservesPaddedFloat3Tuples()
    {
        var stream = Primitive(Raw(SceneAttributeComponentType.Float32, 3, 13)).Attributes[0];
        Assert.Equal(13, stream.ByteStride);
        Assert.Equal(Samples(SceneAttributeComponentType.Float32, 3, 13), stream.CopyContent());
    }

    /// <summary>An absent view stride means packed storage when that storage agrees with the declared aligned rows.</summary>
    [Fact]
    public void AcceptsEquivalentImplicitPackedStride()
    {
        var bytes = GlbImportFixture.Edit(Raw(SceneAttributeComponentType.Float32, 1, 4), root =>
            root["bufferViews"]![1]!.AsObject().Remove("byteStride"));
        Assert.Equal(Samples(SceneAttributeComponentType.Float32, 1, 4), Primitive(bytes).Attributes[0].CopyContent());
    }

    /// <summary>A valid nonzero accessor offset selects its declared rows instead of copying a buffer-view prefix.</summary>
    [Fact]
    public void HonorsAlignedAccessorByteOffset()
    {
        var stream = Primitive(Raw(accessorOffset: 4)).Attributes[0];
        Assert.Equal(Samples(SceneAttributeComponentType.UInt8, 1, 1), stream.CopyContent());
    }

    /// <summary>All scalar/vector widths retain raw storage independently of source labels.</summary>
    /// <param name="components">The actual scalar or vector width.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RestoresScalarAndVectorWidths(int components)
    {
        var stream = Primitive(Raw(components: components, sourceStride: components)).Attributes[0];
        Assert.Equal(components, stream.Components);
        Assert.Equal(Samples(SceneAttributeComponentType.UInt8, components, components), stream.CopyContent());
    }

    /// <summary>Duplicate labels and nonmonotonic source ordinals remain separate in array order through re-export.</summary>
    [Fact]
    public void ReexportPreservesDuplicateLabelsAndUnsortedOrdinalHoles()
    {
        var first = new SceneAttributeStream("same", "same", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, new byte[] { 0, 1, 2 });
        var second = new SceneAttributeStream("same", "same", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, new byte[] { 9, 8, 7 });
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Source(first, second)), root =>
        {
            var declarations = Descriptors(root);
            declarations[0]!["ordinal"] = 7;
            declarations[1]!["ordinal"] = 2;
        });
        var imported =
            SceneGlbImporter.Read(bytes, "identity", cancellationToken: TestContext.Current.CancellationToken);
        var primitive = imported.Meshes[0].Primitives[0];
        Assert.Equal(new[] { "same", "same" }, primitive.Attributes.Select(value => value.Name));
        Assert.Equal(first.CopyContent(), primitive.Attributes[0].CopyContent());
        Assert.Equal(second.CopyContent(), primitive.Attributes[1].CopyContent());
        Assert.Null(primitive.PrimaryColorAttributeIndex);
        using var retained = JsonDocument.Parse(primitive.ExtrasJson!);
        var old = retained.RootElement.GetProperty("glTFExtras").GetProperty(SceneGltfVertexAttributes.MetadataKey)
            .GetProperty("attributes");
        Assert.Equal(7, old[0].GetProperty("ordinal").GetInt32());
        Assert.Equal(2, old[1].GetProperty("ordinal").GetInt32());

        var reexported = GlbImportFixture.Encode(imported);
        var root = JsonNode.Parse(ModelRoot.ParseGLB(reexported).GetJsonPreview())!.AsObject();
        var metadata = Descriptors(root);
        Assert.Equal(7, metadata[0]!["ordinal"]!.GetValue<int>());
        Assert.Equal(2, metadata[1]!["ordinal"]!.GetValue<int>());
        var reread = Primitive(reexported);
        Assert.Equal(first.CopyContent(), reread.Attributes[0].CopyContent());
        Assert.Equal(second.CopyContent(), reread.Attributes[1].CopyContent());
    }

    /// <summary>Auxiliary data coexists with UVs, tangents, skins and morphs, and owns its bytes after input disposal.</summary>
    [Fact]
    public void RetainsStandardChannelsAndOwnedBytes()
    {
        byte[] expected = [0, 1, 255];
        var bytes = GlbImportFixture.Encode(Source(new SceneAttributeStream("switch", "custom",
            SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 1, 3, expected)));
        ModelDocument document;
        using (var owner = new GlbImportTestMemory(bytes))
        {
            document = SceneGlbImporter.Read(owner.Memory, "owned",
                cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.All(bytes, value => Assert.Equal(0, value));
        var primitive = document.Meshes[0].Primitives[0];
        Assert.Equal(expected, primitive.Attributes[0].CopyContent());
        Assert.Equal(Vector3.UnitZ, primitive.Vertices[0].Normal);
        Assert.Equal(Vector2.UnitX, primitive.Vertices[1].TexCoord);
        Assert.Equal(Vector2.One, primitive.AdditionalTextureCoordinates[0].Values[2]);
        Assert.Equal(new Vector4(1, 0, 0, 1), primitive.Tangents!.Values[0]);
        Assert.Equal(new[] { 1f, 0, 0, 0 }, primitive.SkinInfluences!.Weights.Take(4));
        Assert.Equal(Vector3.UnitY, primitive.MorphTargets[0].PositionDeltas[0]);
        Assert.Equal(new[] { 0, 1, 2 }, primitive.Indices);
        Assert.Equal(0, document.Nodes[0].SkinIndex);
    }

    /// <summary>Known wire metadata is rejected without inferred defaults, enum coercion or silently dropped descriptors.</summary>
    /// <param name="problem">The independently applied descriptor defect.</param>
    [Theory]
    [InlineData("version")]
    [InlineData("attributes-kind")]
    [InlineData("missing-field")]
    [InlineData("field-kind")]
    [InlineData("components")]
    [InlineData("short-source-stride")]
    [InlineData("large-source-stride")]
    [InlineData("aligned-stride")]
    [InlineData("negative-ordinal")]
    [InlineData("duplicate-ordinal")]
    [InlineData("noncanonical-key")]
    [InlineData("unknown-enum")]
    [InlineData("uint32")]
    [InlineData("float64")]
    [InlineData("normalized-float")]
    [InlineData("unknown-field")]
    [InlineData("empty-name")]
    [InlineData("negative-count")]
    public void RejectsMalformedDescriptors(string problem)
    {
        var bytes = GlbImportFixture.Edit(Raw(), root =>
        {
            var map = Metadata(root);
            var items = Descriptors(root);
            var item = items[0]!.AsObject();
            switch (problem)
            {
                case "version": map["version"] = 2; break;
                case "attributes-kind": map["attributes"] = new JsonObject(); break;
                case "missing-field": item.Remove("semantic"); break;
                case "field-kind": item["normalized"] = "false"; break;
                case "components": item["components"] = 5; break;
                case "short-source-stride": item["components"] = 2; break;
                case "large-source-stride": item["sourceByteStride"] = 253; break;
                case "aligned-stride": item["byteStride"] = 8; break;
                case "negative-ordinal": item["ordinal"] = -1; break;
                case "duplicate-ordinal":
                    var other = item.DeepClone();
                    other["attribute"] = "_MULTITOOL_ATTRIBUTE_1";
                    items.Add(other);
                    break;
                case "noncanonical-key": item["attribute"] = "_MULTITOOL_ATTRIBUTE_00"; break;
                case "unknown-enum": item["colorSpace"] = "1"; break;
                case "uint32": item["componentType"] = "UInt32"; break;
                case "float64": item["componentType"] = "Float64"; break;
                case "normalized-float":
                    item["componentType"] = "Float32";
                    item["sourceByteStride"] = 4;
                    item["normalized"] = true;
                    break;
                case "unknown-field": item["payload"] = "not an accessor"; break;
                case "empty-name": item["name"] = " "; break;
                case "negative-count": item["count"] = -1; break;
                default: throw new ArgumentOutOfRangeException(nameof(problem));
            }
        });
        Assert.Throws<InvalidDataException>(() => Primitive(bytes));
    }

    /// <summary>Accessor bindings and actual dense storage must independently agree with the declared source identity.</summary>
    /// <param name="problem">The independently applied actual-accessor defect.</param>
    [Theory]
    [InlineData("missing-binding")]
    [InlineData("count")]
    [InlineData("encoding")]
    [InlineData("unsupported-encoding")]
    [InlineData("dimensions")]
    [InlineData("normalization")]
    [InlineData("stride")]
    [InlineData("sparse")]
    [InlineData("missing-view")]
    [InlineData("index-view")]
    [InlineData("short-view")]
    [InlineData("last-padding")]
    public void RejectsAccessorDescriptorDisagreement(string problem)
    {
        var bytes = GlbImportFixture.Edit(Raw(sourceStride: 3, storageStride: problem == "stride" ? 8 : null), root =>
        {
            var accessor = root["accessors"]![1]!.AsObject();
            var view = root["bufferViews"]![1]!.AsObject();
            switch (problem)
            {
                case "missing-binding": RootPrimitive(root)["attributes"]!.AsObject().Remove(Attribute); break;
                case "count": accessor["count"] = 2; break;
                case "encoding": accessor["componentType"] = 5120; break;
                case "unsupported-encoding": accessor["componentType"] = 5125; break;
                case "dimensions": accessor["type"] = "VEC2"; break;
                case "normalization": accessor["normalized"] = true; break;
                case "stride": break; // The independent fixture already stores valid eight-byte rows.
                case "sparse":
                    root["bufferViews"]!.AsArray().Add(new JsonObject
                        { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = 1 });
                    root["bufferViews"]!.AsArray().Add(new JsonObject
                        { ["buffer"] = 0, ["byteOffset"] = 36, ["byteLength"] = 1 });
                    accessor["sparse"] = new JsonObject
                    {
                        ["count"] = 1,
                        ["indices"] = new JsonObject { ["bufferView"] = 2, ["componentType"] = 5121 },
                        ["values"] = new JsonObject { ["bufferView"] = 3 }
                    };
                    break;
                case "missing-view":
                    accessor.Remove("bufferView");
                    accessor.Remove("byteOffset");
                    break;
                case "index-view":
                    view["target"] = 34963;
                    view.Remove("byteStride");
                    break;
                case "short-view": view["byteLength"] = 8; break;
                case "last-padding": view["byteLength"] = 9; break;
                default: throw new ArgumentOutOfRangeException(nameof(problem));
            }
        });
        Assert.Throws<InvalidDataException>(() => Primitive(bytes));
    }

    /// <summary>Unknown undeclared custom accessors are never silently accepted as mapped streams.</summary>
    /// <param name="removeDeclarations">Whether to remove all declarations or append a separate unknown binding.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RefusesUndeclaredCustomAccessors(bool removeDeclarations)
    {
        var bytes = GlbImportFixture.Edit(Raw(), root =>
        {
            if (removeDeclarations)
            {
                RootPrimitive(root).Remove("extras");
            }
            else
            {
                RootPrimitive(root)["attributes"]!["_UNDECLARED"] = 1;
            }
        });
        Assert.Throws<NotSupportedException>(() => Primitive(bytes));
    }

    /// <summary>Duplicate metadata fields cannot hide a conflicting known declaration behind JSON last-value behavior.</summary>
    /// <param name="field">The known object layer receiving a duplicate field.</param>
    [Theory]
    [InlineData("map")]
    [InlineData("descriptor")]
    [InlineData("extras")]
    public void RejectsDuplicateKnownFields(string field)
    {
        var original = Raw();
        var length = BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(12));
        var json = Encoding.UTF8.GetString(original, 20, length);
        json = field switch
        {
            "map" => json.Replace("\"version\":1,", "\"version\":1,\"version\":1,", StringComparison.Ordinal),
            "descriptor" => json.Replace("\"ordinal\":0,", "\"ordinal\":0,\"ordinal\":7,", StringComparison.Ordinal),
            "extras" => json.Replace("\"multitoolVertexAttributes\":",
                "\"multitoolVertexAttributes\":null,\"multitoolVertexAttributes\":", StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        Assert.Throws<InvalidDataException>(() => Primitive(GlbImportFixture.ReplaceJson(original, json)));
    }

    /// <summary>Conflicting direct and wrapped identities reject instead of silently choosing one source ordinal.</summary>
    [Fact]
    public void RejectsConflictingDirectAndWrappedMaps()
    {
        var bytes = GlbImportFixture.Edit(Raw(), root =>
        {
            var other = Metadata(root).DeepClone();
            other["attributes"]![0]!["ordinal"] = 9;
            RootPrimitive(root)["extras"]!["glTFExtras"] = new JsonObject
                { [SceneGltfVertexAttributes.MetadataKey] = other };
        });
        Assert.Throws<InvalidDataException>(() => Primitive(bytes));
    }

    /// <summary>A declared final padding prefix is checked against its actual view, even when unused buffer bytes exist.</summary>
    [Fact]
    public void RejectsMissingFinalPaddingInsideOtherwiseValidAccessor()
    {
        var bytes = GlbImportFixture.Edit(Raw(sourceStride: 3), root => root["bufferViews"]![1]!["byteLength"] = 9);
        var model = ModelRoot.ParseGLB(bytes);
        Assert.Equal(3, model.LogicalMeshes[0].Primitives[0].GetVertexAccessor(Attribute)!.Count);
        var error = Assert.Throws<InvalidDataException>(() => Primitive(bytes));
        Assert.Contains("tuple-padding", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Raw transient and immutable-owned copies both count toward the aggregate decoded-storage budget.</summary>
    [Fact]
    public void ChargesBothTemporaryAndOwnedTupleBuffers()
    {
        var bytes = Raw(sourceStride: 3);
        WithContext(bytes, 128 + 17, context =>
        {
            var descriptors = SceneGltfVertexAttributes.ReadMetadata(
                context.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("extras")
                    .GetProperty(SceneGltfVertexAttributes.MetadataKey), context.CancellationToken);
            Assert.Throws<InvalidDataException>(() => GlbVertexAttributeReader.Read(
                context.Model.LogicalMeshes[0].Primitives[0], descriptors, 3, context));
        });
        WithContext(bytes, 128 + 18, context =>
        {
            var descriptors = SceneGltfVertexAttributes.ReadMetadata(
                context.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("extras")
                    .GetProperty(SceneGltfVertexAttributes.MetadataKey), context.CancellationToken);
            Assert.Equal(Samples(SceneAttributeComponentType.UInt8, 1, 3),
                GlbVertexAttributeReader.Read(context.Model.LogicalMeshes[0].Primitives[0], descriptors, 3, context)[0]
                    .CopyContent());
        });
    }

    /// <summary>Known metadata has its own allocation admission before the shared descriptor parser constructs owned strings.</summary>
    [Fact]
    public void ChargesMetadataBeforeDescriptorAllocation()
    {
        WithContext(Raw(), 1, context => Assert.Throws<InvalidDataException>(() =>
            GlbVertexAttributeReader.ReadDescriptors(context.Root.GetProperty("meshes")[0].GetProperty("primitives")[0],
                context)));
    }

    /// <summary>Both entry and prepared-accessor boundaries observe the supplied token before returning owned streams.</summary>
    [Fact]
    public void CancellationStopsImportAndPreparedCopy()
    {
        var bytes = Raw();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGlbImporter.Read(bytes, "canceled", cancellationToken: canceled.Token));
        WithContext(bytes, 4096, context =>
        {
            var descriptors = SceneGltfVertexAttributes.ReadMetadata(
                context.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("extras")
                    .GetProperty(SceneGltfVertexAttributes.MetadataKey), TestContext.Current.CancellationToken);
            Assert.Throws<OperationCanceledException>(() => GlbVertexAttributeReader.Read(
                context.Model.LogicalMeshes[0].Primitives[0], descriptors, 3, context));
            Assert.Throws<OperationCanceledException>(() => GlbVertexAttributeReader.ReadDescriptors(
                context.Root.GetProperty("meshes")[0].GetProperty("primitives")[0], context));
        }, canceled.Token);
    }

    /// <summary>Reads one actual GLB through the public importer and returns its sole owned primitive.</summary>
    /// <param name="bytes">Complete source GLB bytes.</param>
    /// <returns>The imported geometry.</returns>
    private static ScenePrimitive Primitive(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "attributes", cancellationToken: TestContext.Current.CancellationToken)
            .Meshes[0].Primitives[0];
    }

    /// <summary>Creates one skinned triangle carrying standard channels alongside the caller's auxiliary streams.</summary>
    /// <param name="attributes">Ordered immutable streams whose names may repeat.</param>
    /// <returns>A strict ordinary source scene.</returns>
    private static ModelDocument Source(params SceneAttributeStream[] attributes)
    {
        var primitive = new ScenePrimitive("triangle",
                [
                    new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                    new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                ], [0, 1, 2], 0,
                morphTargets: [new SceneMorphTarget("idle", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY])],
                skinInfluences: new SceneSkinInfluences(4, new int[12],
                    new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }),
                tangents: new SceneTangents([
                    new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1)
                ]),
                additionalTextureCoordinates: [new SceneTextureCoordinates([Vector2.Zero, Vector2.UnitX, Vector2.One])])
            { Attributes = attributes };
        return new ModelDocument("fixture", "custom", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("joint", Matrix4x4.Identity)
            ],
            [new SceneMesh("mesh", [primitive])], [new SceneMaterial("surface", Vector4.One)],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity], 1)]);
    }

    /// <summary>Returns the sole mutable primitive in the caller's JSON fixture.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The original primitive object.</returns>
    private static JsonObject RootPrimitive(JsonObject root)
    {
        return root["meshes"]![0]!["primitives"]![0]!.AsObject();
    }

    /// <summary>Returns the direct versioned metadata object for independent mutation.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The metadata object.</returns>
    private static JsonObject Metadata(JsonObject root)
    {
        return RootPrimitive(root)["extras"]![SceneGltfVertexAttributes.MetadataKey]!.AsObject();
    }

    /// <summary>Returns original descriptor-array order without sorting source ordinals.</summary>
    /// <param name="root">The fixture root.</param>
    /// <returns>The mutable descriptor array.</returns>
    private static JsonArray Descriptors(JsonObject root)
    {
        return Metadata(root)["attributes"]!.AsArray();
    }

    /// <summary>Authors a complete GLB independently of the production exporter, including exact aligned raw custom rows.</summary>
    /// <param name="type">Supported scalar representation.</param>
    /// <param name="components">Scalar or vector width.</param>
    /// <param name="sourceStride">The complete original tuple prefix including padding.</param>
    /// <param name="normalized">Integer interpretation only.</param>
    /// <param name="storageStride">Optional actual row spacing, independent of the declaration for mismatch cases.</param>
    /// <param name="accessorOffset">An aligned view prefix preceding actual attribute rows.</param>
    /// <returns>A triangle with independently encoded POSITION and one declared custom accessor.</returns>
    private static byte[] Raw(SceneAttributeComponentType type = SceneAttributeComponentType.UInt8,
        int components = 1, int sourceStride = 1, bool normalized = false, int? storageStride = null,
        int accessorOffset = 0)
    {
        var stride = (sourceStride + 3) & ~3;
        var storedStride = storageStride ?? stride;
        var source = Samples(type, components, sourceStride);
        var binary = new byte[36 + accessorOffset + 3 * storedStride];
        BinaryPrimitives.WriteSingleLittleEndian(binary.AsSpan(12), 1);
        BinaryPrimitives.WriteSingleLittleEndian(binary.AsSpan(28), 1);
        for (var vertex = 0; vertex < 3; vertex++)
        {
            source.AsSpan(vertex * sourceStride, sourceStride)
                .CopyTo(binary.AsSpan(36 + accessorOffset + vertex * storedStride));
        }

        var encoding = type switch
        {
            SceneAttributeComponentType.Int8 => 5120, SceneAttributeComponentType.UInt8 => 5121,
            SceneAttributeComponentType.Int16 => 5122, SceneAttributeComponentType.UInt16 => 5123,
            SceneAttributeComponentType.Float32 => 5126, _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        var root = JsonNode.Parse("""
                                  {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0}],
                                   "meshes":[{"primitives":[{"attributes":{"POSITION":0,"_MULTITOOL_ATTRIBUTE_0":1},"mode":4}]}],
                                   "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,0],"max":[1,1,0]},{}],
                                   "bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":36,"byteStride":12,"target":34962},{}],"buffers":[{}]}
                                  """)!.AsObject();
        root["accessors"]![1] = new JsonObject
        {
            ["bufferView"] = 1, ["byteOffset"] = accessorOffset, ["componentType"] = encoding, ["count"] = 3,
            ["type"] = components == 1 ? "SCALAR" : "VEC" + components, ["normalized"] = normalized
        };
        root["bufferViews"]![1] = new JsonObject
        {
            ["buffer"] = 0, ["byteOffset"] = 36, ["byteLength"] = accessorOffset + 3 * storedStride,
            ["byteStride"] = storedStride, ["target"] = 34962
        };
        root["buffers"]![0]!["byteLength"] = binary.Length;
        RootPrimitive(root)["extras"] = new JsonObject
        {
            [SceneGltfVertexAttributes.MetadataKey] = new JsonObject
            {
                ["version"] = 1, ["attributes"] = new JsonArray(new JsonObject
                {
                    ["attribute"] = Attribute, ["ordinal"] = 0, ["name"] = "source", ["semantic"] = "uninterpreted",
                    ["componentType"] = type.ToString(), ["components"] = components, ["count"] = 3,
                    ["normalized"] = normalized, ["sourceByteStride"] = sourceStride, ["byteStride"] = stride,
                    ["colorSpace"] = "Srgb", ["colorSpaceProvenance"] = "Authored",
                    ["colorSpaceEvidence"] = "independent fixture"
                })
            }
        };
        var json = Encoding.UTF8.GetBytes(root.ToJsonString());
        var padded = (json.Length + 3) & ~3;
        var result = new byte[28 + padded + binary.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(result, 0x46546c67);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8), result.Length);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12), padded);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(16), 0x4e4f534a);
        result.AsSpan(20, padded).Fill(32);
        json.CopyTo(result, 20);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(20 + padded), binary.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24 + padded), 0x004e4942);
        binary.CopyTo(result, 28 + padded);
        return result;
    }

    /// <summary>Creates independent component bits and recognizable original padding for three tuples.</summary>
    /// <param name="type">Supported scalar encoding.</param>
    /// <param name="components">Components per tuple.</param>
    /// <param name="stride">Original complete tuple width.</param>
    /// <returns>Little-endian raw rows with no normalized conversion.</returns>
    private static byte[] Samples(SceneAttributeComponentType type, int components, int stride)
    {
        var bytes = new byte[3 * stride];
        var width = Width(type);
        for (var vertex = 0; vertex < 3; vertex++)
        {
            bytes.AsSpan(vertex * stride, stride).Fill((byte)(0xa0 + vertex));
            for (var component = 0; component < components; component++)
            {
                var sample = bytes.AsSpan(vertex * stride + component * width, width);
                switch (type)
                {
                    case SceneAttributeComponentType.UInt8:
                        sample[0] = vertex switch { 0 => 0, 1 => 1, _ => 255 }; break;
                    case SceneAttributeComponentType.Int8:
                        sample[0] = vertex switch { 0 => 128, 1 => 255, _ => 1 }; break;
                    case SceneAttributeComponentType.UInt16:
                        BinaryPrimitives.WriteUInt16LittleEndian(sample,
                            vertex switch { 0 => 0, 1 => 1, _ => ushort.MaxValue }); break;
                    case SceneAttributeComponentType.Int16:
                        BinaryPrimitives.WriteInt16LittleEndian(sample,
                            vertex switch { 0 => short.MinValue, 1 => -1, _ => 1 }); break;
                    case SceneAttributeComponentType.Float32:
                        BinaryPrimitives.WriteSingleLittleEndian(sample,
                            vertex switch { 0 => .25f, 1 => -1.5f, _ => 2f }); break;
                    default: throw new ArgumentOutOfRangeException(nameof(type));
                }
            }
        }

        return bytes;
    }

    /// <summary>Maps only the five independent fixture encodings to their exact scalar byte widths.</summary>
    /// <param name="type">The supported scalar representation.</param>
    /// <returns>One, two or four bytes.</returns>
    private static int Width(SceneAttributeComponentType type)
    {
        return type switch
        {
            SceneAttributeComponentType.Int8 or SceneAttributeComponentType.UInt8 => 1,
            SceneAttributeComponentType.Int16 or SceneAttributeComponentType.UInt16 => 2,
            SceneAttributeComponentType.Float32 => 4, _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }

    /// <summary>Exercises the actual production raw-reader boundary with a caller-selected budget and token.</summary>
    /// <param name="bytes">Complete independently authored GLB bytes.</param>
    /// <param name="budget">Decoded bytes admitted to this boundary.</param>
    /// <param name="assertion">Focused assertions while the borrowed JSON remains alive.</param>
    /// <param name="token">Optional cancellation state.</param>
    private static void WithContext(byte[] bytes, long budget, Action<GlbImportContext> assertion,
        CancellationToken token = default)
    {
        var length = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
        using var json = JsonDocument.Parse(bytes.AsMemory(20, length));
        var model = ModelRoot.ParseGLB(bytes);
        assertion(new GlbImportContext(model, json.RootElement, new SceneGlbImportLimits(), new GlbImportBudget(budget),
            token));
    }
}
