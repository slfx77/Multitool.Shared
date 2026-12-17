using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises exact per-map transforms through real encoded GLBs, strict import and untouched source UV domains.</summary>
public sealed class SceneTextureTransformTests
{
    private const string Extension = "KHR_texture_transform";

    private static readonly string[] Channels =
        ["BaseColor", "Normal", "MetallicRoughness", "SpecularFactor", "SpecularColor", "Occlusion", "Emissive"];

    /// <summary>Seven maps sharing an image preserve independent transforms, outer indices, overrides and all geometry.</summary>
    [Fact]
    public void SevenMapsRoundTripIndependentTransformsWithoutBakingOrDuplicatingGeometry()
    {
        var source = Document(true);
        var bytes = GlbImportFixture.Encode(source);
        var encoded = ModelRoot.ParseGLB(bytes);
        Assert.Contains(Extension, encoded.ExtensionsUsed);
        Assert.Contains(Extension, encoded.ExtensionsRequired);
        Assert.Single(encoded.LogicalImages);
        Assert.Single(encoded.LogicalTextures);
        Assert.Single(encoded.LogicalMeshes);
        var expected = Bindings(source.Materials[0]);
        for (var index = 0; index < Channels.Length; index++)
        {
            var channel = encoded.LogicalMaterials[0].FindChannel(Channels[index])!.Value;
            Assert.Equal(expected[index].TextureCoordinateSet, channel.TextureCoordinate);
            Assert.Equal(expected[index].Transform!.Value.Offset, channel.TextureTransform.Offset);
            Assert.Equal(expected[index].Transform!.Value.Scale, channel.TextureTransform.Scale);
            Assert.Equal(expected[index].Transform!.Value.Rotation, channel.TextureTransform.Rotation);
            Assert.Equal(expected[index].Transform!.Value.TextureCoordinateOverride,
                channel.TextureTransform.TextureCoordinateOverride);
        }

        var restored = Import(bytes);
        var actual = Bindings(restored.Materials[0]);
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], actual[index]);
            Assert.Equal(expected[index].EffectiveTextureCoordinateSet, actual[index].EffectiveTextureCoordinateSet);
        }

        Assert.Single(restored.Images);
        Assert.Single(restored.Meshes);
        var before = source.Meshes[0].Primitives[0];
        var after = restored.Meshes[0].Primitives[0];
        Assert.Equal(before.Vertices, after.Vertices);
        Assert.Equal(before.Indices, after.Indices);
        Assert.Equal(before.Tangents!.Values, after.Tangents!.Values);
        Assert.Equal(before.AdditionalTextureCoordinates[0].Values, after.AdditionalTextureCoordinates[0].Values);
        Assert.Contains("sourceSurface", restored.Materials[0].ExtrasJson, StringComparison.Ordinal);
        Assert.Contains("sourcePrimitive", after.ExtrasJson, StringComparison.Ordinal);
        Assert.Equal(actual, Bindings(Import(GlbImportFixture.Encode(restored)).Materials[0]));
    }

    /// <summary>Absent transforms retain the prior material path and do not introduce extension requirements.</summary>
    [Fact]
    public void OrdinaryMappedScenesRetainTheirNoTransformPath()
    {
        var source = Document();
        var bytes = GlbImportFixture.Encode(source);
        var encoded = ModelRoot.ParseGLB(bytes);
        Assert.DoesNotContain(Extension, encoded.ExtensionsUsed);
        Assert.DoesNotContain(Extension, encoded.ExtensionsRequired);
        Assert.All(Channels,
            name => Assert.Null(encoded.LogicalMaterials[0].FindChannel(name)!.Value.TextureTransform));
        Assert.Equal(Bindings(source.Materials[0]), Bindings(Import(bytes).Materials[0]));
    }

    /// <summary>Separate equal-valued source samplers stay separate while every repeated source reference is shared.</summary>
    /// <param name="defaultSampling">Whether both source identities contain only glTF default sampling values.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualSourceSamplersRetainTheirDistinctIndicesAndSharedAliases(bool defaultSampling)
    {
        var source = Document(true, true, defaultSampling);
        var bytes = GlbImportFixture.Encode(source);
        var graph = ModelRoot.ParseGLB(bytes);
        Assert.Equal(2, graph.LogicalTextureSamplers.Count);
        Assert.Equal(2, graph.LogicalTextures.Count);
        Assert.NotSame(graph.LogicalTextureSamplers[0], graph.LogicalTextureSamplers[1]);
        for (var index = 0; index < Channels.Length; index++)
        {
            Assert.Same(graph.LogicalTextureSamplers[index % 2],
                graph.LogicalMaterials[0].FindChannel(Channels[index])!.Value.TextureSampler);
        }

        Assert.Equal(Bindings(source.Materials[0]), Bindings(Import(bytes).Materials[0]));
    }

    /// <summary>Empty extension objects retain standard identity values without inventing a coordinate override.</summary>
    /// <param name="payload">An empty transform or explicitly authored defaults.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"offset\":[0,0],\"scale\":[1,1],\"rotation\":0}")]
    public void ExplicitIdentityImportsWithoutChangingCoordinates(string payload)
    {
        var restored = Import(WithTransform(payload));
        var binding = restored.Materials[0].Texture!.Value;
        Assert.Equal(SceneTextureTransform.Identity, binding.Transform);
        Assert.Equal(0, binding.TextureCoordinateSet);
        Assert.Equal(0, binding.EffectiveTextureCoordinateSet);
        Assert.Contains(Extension, restored.ExtrasJson, StringComparison.Ordinal);
        var roundTrip = Import(GlbImportFixture.Encode(restored)).Materials[0].Texture!.Value;
        Assert.Equal(SceneTextureTransform.Identity, roundTrip.Transform ?? SceneTextureTransform.Identity);
        Assert.Equal(binding.TextureCoordinateSet, roundTrip.TextureCoordinateSet);
    }

    /// <summary>An override wins while retaining the original outer index, including an unused outer domain.</summary>
    [Fact]
    public void OverrideSelectsItsActualAttributeWithoutReplacingOuterCoordinateIdentity()
    {
        var bytes = WithTransform("{\"texCoord\":1}", info => info["texCoord"] = 17);
        var restored = Import(bytes);
        var binding = restored.Materials[0].Texture!.Value;
        Assert.Equal(17, binding.TextureCoordinateSet);
        Assert.Equal(1, binding.Transform!.Value.TextureCoordinateOverride);
        Assert.Equal(1, binding.EffectiveTextureCoordinateSet);
        var reencoded = ModelRoot.ParseGLB(GlbImportFixture.Encode(restored));
        var channel = reencoded.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        Assert.Equal(17, channel.TextureCoordinate);
        Assert.Equal(1, channel.TextureTransform.TextureCoordinateOverride);
        Assert.Contains(Extension, reencoded.ExtensionsRequired);
    }

    /// <summary>Zero and reflected scales are preserved exactly rather than replaced with an identity or positive fit.</summary>
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-2f, .5f)]
    [InlineData(0f, -3f)]
    public void FiniteZeroAndNegativeScalesAreValid(float x, float y)
    {
        var payload = new JsonObject { ["scale"] = new JsonArray(x, y), ["rotation"] = -7.5f };
        var source = Import(WithTransform(payload.ToJsonString()));
        var transform = source.Materials[0].Texture!.Value.Transform!.Value;
        Assert.Equal(new Vector2(x, y), transform.Scale);
        Assert.Equal(-7.5f, transform.Rotation);
        Assert.Equal(transform, Import(GlbImportFixture.Encode(source)).Materials[0].Texture!.Value.Transform);
    }

    /// <summary>Malformed shapes, scalar types and coordinate indices fail before schema normalization can discard them.</summary>
    /// <param name="payload">The malformed extension JSON.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("0")]
    [InlineData("{\"offset\":[]}")]
    [InlineData("{\"offset\":[0]}")]
    [InlineData("{\"offset\":[0,0,0]}")]
    [InlineData("{\"offset\":{\"x\":0,\"y\":0}}")]
    [InlineData("{\"offset\":[\"0\",0]}")]
    [InlineData("{\"offset\":[1e100,0]}")]
    [InlineData("{\"scale\":null}")]
    [InlineData("{\"scale\":[1,1,1]}")]
    [InlineData("{\"scale\":[1,false]}")]
    [InlineData("{\"scale\":[1,-1e100]}")]
    [InlineData("{\"rotation\":[]}")]
    [InlineData("{\"rotation\":\"0\"}")]
    [InlineData("{\"rotation\":null}")]
    [InlineData("{\"rotation\":1e100}")]
    [InlineData("{\"texCoord\":-1}")]
    [InlineData("{\"texCoord\":1.5}")]
    [InlineData("{\"texCoord\":null}")]
    [InlineData("{\"texCoord\":\"1\"}")]
    [InlineData("{\"texCoord\":2147483648}")]
    [InlineData("{\"texCoord\":2}")]
    public void MalformedTransformsAndMissingEffectiveCoordinatesAreRejected(string payload)
    {
        Assert.Throws<InvalidDataException>(() => Import(WithTransform(payload)));
    }

    /// <summary>
    ///     The transform is legal only on real supported texture-info objects, including against path-shaped property
    ///     names.
    /// </summary>
    /// <param name="placement">The invalid structural owner receiving the otherwise valid extension.</param>
    [Theory]
    [InlineData("root")]
    [InlineData("material")]
    [InlineData("pbr")]
    [InlineData("texture")]
    [InlineData("node")]
    [InlineData("sampler")]
    [InlineData("specular")]
    [InlineData("fake-texture-info")]
    [InlineData("dotted-property")]
    [InlineData("nested-transform")]
    public void MisplacedTransformDoesNotBypassStructuralAdmission(string placement)
    {
        var bytes = GlbImportFixture.Edit(GlbImportFixture.Encode(Document()), root =>
        {
            Declare(root);
            var material = root["materials"]![0]!.AsObject();
            var owner = placement switch
            {
                "root" => root,
                "material" => material,
                "pbr" => material["pbrMetallicRoughness"]!.AsObject(),
                "texture" => root["textures"]![0]!.AsObject(),
                "node" => root["nodes"]![0]!.AsObject(),
                "sampler" => root["samplers"]![0]!.AsObject(),
                "specular" => material["extensions"]!["KHR_materials_specular"]!.AsObject(),
                "fake-texture-info" => SetObject(material, "unrecognizedTexture"),
                "dotted-property" => SetObject(material, "pbrMetallicRoughness.baseColorTexture"),
                "nested-transform" => SetTransform(BaseInfo(root), new JsonObject()),
                _ => throw new ArgumentOutOfRangeException(nameof(placement))
            };
            SetTransform(owner, new JsonObject());
        });
        Assert.Throws<NotSupportedException>(() => Import(bytes));
    }

    /// <summary>Supporting this extension does not admit unknown behavior nested inside it.</summary>
    [Theory]
    [InlineData("{\"extensions\":{\"VENDOR_unknown\":{}}}")]
    [InlineData("{\"skew\":0.5}")]
    public void UnknownTransformBehaviorRemainsExplicitlyUnsupported(string payload)
    {
        Assert.Throws<NotSupportedException>(() => Import(WithTransform(payload)));
    }

    /// <summary>Repeated transform members are rejected rather than selecting their last value.</summary>
    [Fact]
    public void DuplicateTransformValuesAreRejected()
    {
        var bytes = WithTransform("{\"rotation\":0.625}");
        using var json =
            JsonDocument.Parse(bytes.AsMemory(20, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12))));
        var original = json.RootElement.GetRawText();
        var duplicate = original.Replace("\"rotation\":0.625", "\"rotation\":0.5,\"rotation\":0.625",
            StringComparison.Ordinal);
        Assert.NotEqual(original, duplicate);
        Assert.Throws<InvalidDataException>(() => Import(GlbImportFixture.ReplaceJson(bytes, duplicate)));
    }

    /// <summary>Imports the actual binary scene under the test's cancellation lifetime.</summary>
    private static ModelDocument Import(byte[] bytes)
    {
        return SceneGlbImporter.Read(bytes, "texture-transform",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Adds caller-controlled extension JSON without changing any binary attributes or material peers.</summary>
    /// <param name="payload">The extension value, including malformed values for admission cases.</param>
    /// <param name="editInfo">An optional edit to the containing texture-info object.</param>
    /// <returns>A complete GLB retaining its original binary chunk.</returns>
    private static byte[] WithTransform(string payload, Action<JsonObject>? editInfo = null)
    {
        return GlbImportFixture.Edit(GlbImportFixture.Encode(Document()), root =>
        {
            Declare(root);
            var info = BaseInfo(root);
            SetTransform(info, JsonNode.Parse(payload));
            editInfo?.Invoke(info);
        });
    }

    /// <summary>Declares the supported extension while retaining unrelated source extension declarations.</summary>
    private static void Declare(JsonObject root)
    {
        var used = root["extensionsUsed"]?.AsArray() ?? new JsonArray();
        if (used.Parent is null)
        {
            root["extensionsUsed"] = used;
        }

        if (!used.Any(value => value!.GetValue<string>() == Extension))
        {
            used.Add((JsonNode)JsonValue.Create(Extension)!);
        }

        root["extensionsRequired"] = new JsonArray(Extension);
    }

    /// <summary>Finds the real base-color texture-info object, independently of the importer implementation.</summary>
    private static JsonObject BaseInfo(JsonObject root)
    {
        return root["materials"]![0]!["pbrMetallicRoughness"]!["baseColorTexture"]!.AsObject();
    }

    /// <summary>Creates an owned child object at an intentionally selected source property.</summary>
    private static JsonObject SetObject(JsonObject parent, string name)
    {
        var value = new JsonObject();
        parent[name] = value;
        return value;
    }

    /// <summary>Attaches an extension while retaining its owner's existing material extension objects.</summary>
    private static JsonObject SetTransform(JsonObject owner, JsonNode? transform)
    {
        var extensions = owner["extensions"]?.AsObject() ?? SetObject(owner, "extensions");
        extensions[Extension] = transform;
        return transform as JsonObject ?? owner;
    }

    /// <summary>Enumerates the seven independently addressed material occurrences in fixed expected order.</summary>
    private static SceneTextureBinding[] Bindings(SceneMaterial material)
    {
        return
        [
            material.Texture!.Value, material.NormalTexture!.Value, material.MetallicRoughnessTexture!.Value,
            material.SpecularTexture!.Value, material.SpecularColorTexture!.Value, material.OcclusionTexture!.Value,
            material.EmissiveTexture!.Value
        ];
    }

    /// <summary>Builds one unchanged triangle whose seven material maps share a single image and sampler.</summary>
    /// <param name="transformed">Whether each occurrence has distinct authored transform parameters.</param>
    /// <param name="distinctEqualSamplers">Whether alternating bindings use separate source indices with equal values.</param>
    /// <param name="defaultSampling">Whether every sampler consists entirely of default values.</param>
    /// <returns>A portable indexed scene with two full UV domains, an authored tangent basis and unrelated source extras.</returns>
    private static ModelDocument Document(bool transformed = false, bool distinctEqualSamplers = false,
        bool defaultSampling = false)
    {
        // <summary>Creates one map occurrence with alternating UV domains and optional distinct sampler indices and authored transforms.</summary>
        // <param name="index">The occurrence ordinal determining sampler, UV set, offset, scale, rotation and optional UV override.</param>
        // <returns>A binding to image zero using the captured fixture options; no texture coordinates are baked.</returns>
        SceneTextureBinding Binding(int index)
        {
            return new SceneTextureBinding(0, distinctEqualSamplers ? index % 2 : 0)
            {
                TextureCoordinateSet = index % 2,
                Transform = transformed
                    ? new SceneTextureTransform(new Vector2(index + .125f, -.5f), new Vector2(-2, index + .5f),
                            index * .25f)
                        { TextureCoordinateOverride = index == 1 ? null : (index + 1) % 2 }
                    : null
            };
        }

        var material = new SceneMaterial("seven maps", Vector4.One, Binding(0), unlit: false,
            extrasJson: "{\"sourceSurface\":37}")
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = Binding(1), MetallicRoughnessTexture = Binding(2), SpecularTexture = Binding(3),
            SpecularColorTexture = Binding(4), OcclusionTexture = Binding(5), EmissiveTexture = Binding(6),
            EmissiveFactor = new Vector3(.25f)
        };
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(-.5f, .25f)),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, new Vector2(1.5f, .75f)),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, new Vector2(.125f, 2.5f))
            ], [2, 0, 1], 0,
            extrasJson: "{\"sourcePrimitive\":11}",
            tangents: new SceneTangents([new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1)]),
            additionalTextureCoordinates:
            [new SceneTextureCoordinates([new Vector2(1, 2), new Vector2(3, 4), new Vector2(5, 6)])]);
        var sampler = defaultSampling
            ? new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            : new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge);
        return new ModelDocument("fixture", "transformed", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])], [material],
            [new SceneImage("shared pixel", PngExporter.WritePngToMemory(1, 1, [64, 128, 192, 255]))],
            distinctEqualSamplers ? [sampler, sampler] : [sampler]);
    }
}
