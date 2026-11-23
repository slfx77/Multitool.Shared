using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises semantic scene fidelity independently of the graph builder's implementation.</summary>
public sealed class SceneGltfBuilderTests
{
    private static readonly int[] ExpectedChildren = [0, 2];
    private static readonly int[] ExpectedRoots = [1, 3];
    private static readonly float[] FastTimes = [0, 1, 2];
    private static readonly float[] SlowTimes = [0, 2, 4];
    private static readonly float[] OtherTimes = [0, 10, 20];
    private static readonly float[] HalfWeights = [0.5f, 0];
    private static readonly float[] QuarterWeights = [0.25f, 0];
    private static readonly float[] TwoKeyTimes = [0, 1];

    /// <summary>Exercises primitive metadata with the same reflection-disabled JSON setting used by portable applications.</summary>
    [Fact]
    public void SceneMetadataSerializationWorksWithoutReflection()
    {
        Assert.False(JsonSerializer.IsReflectionEnabledByDefault);
        var metadata = new JsonObject
        {
            ["signed"] = int.MinValue,
            ["unsigned"] = uint.MaxValue,
            ["wide"] = ulong.MaxValue,
            ["enabled"] = true,
            ["scale"] = 0.25f,
            ["label"] = "source",
            ["nested"] = new JsonArray(1, 2, 3)
        };
        var restored = JsonNode.Parse(SceneJson.Serialize(metadata))!;
        Assert.Equal(int.MinValue, restored["signed"]!.GetValue<int>());
        Assert.Equal(uint.MaxValue, restored["unsigned"]!.GetValue<uint>());
        Assert.Equal(ulong.MaxValue, restored["wide"]!.GetValue<ulong>());
        Assert.True(restored["enabled"]!.GetValue<bool>());
        Assert.Equal(0.25f, restored["scale"]!.GetValue<float>());
        Assert.Equal("source", restored["label"]!.GetValue<string>());
        Assert.Equal(3, restored["nested"]!.AsArray().Count);
    }

    /// <summary>Retains child-before-parent indices, duplicate labels and shared mesh identity across scenes.</summary>
    [Fact]
    public void HierarchyRetainsExactIdentityAndWorldTransforms()
    {
        var source = CreateFixture();
        var restored = RoundTrip(source);
        Assert.Equal(4, restored.LogicalNodes.Count);
        Assert.Equal(2, restored.LogicalMeshes.Count);
        Assert.Same(restored.LogicalNodes[1], restored.LogicalNodes[0].VisualParent);
        Assert.Equal(ExpectedChildren,
            restored.LogicalNodes[1].VisualChildren.Select(static node => node.LogicalIndex));
        Assert.Same(restored.LogicalMeshes[0], restored.LogicalNodes[0].Mesh);
        Assert.Same(restored.LogicalMeshes[0], restored.LogicalNodes[2].Mesh);
        Assert.Same(restored.LogicalMeshes[1], restored.LogicalNodes[3].Mesh);
        Assert.Equal(source.Nodes[0].LocalTransform * source.Nodes[1].LocalTransform,
            restored.LogicalNodes[0].WorldMatrix);
        Assert.Equal(ExpectedRoots, restored.LogicalScenes[0].VisualChildren.Select(static node => node.LogicalIndex));
        Assert.Same(restored.LogicalNodes[1], Assert.Single(restored.LogicalScenes[1].VisualChildren));
        Assert.Equal(6, SceneValidation.CountSceneTriangles(source, TestContext.Current.CancellationToken));
        var json = JsonNode.Parse(restored.GetJsonPreview())!;
        Assert.Equal("fixture:exact-record", json["extras"]!["multitoolSceneSource"]!["identity"]!.GetValue<string>());
        Assert.Equal(17, json["extras"]!["nativeDocument"]!.GetValue<int>());
        Assert.Equal("kept", json["nodes"]![0]!["extras"]!["nativeNode"]!.GetValue<string>());
    }

    /// <summary>Preserves coincident vertices, indexed triangle order and explicit normalized-short colors.</summary>
    [Fact]
    public void GeometryRetainsCoincidentVerticesIndicesAndColorPrecision()
    {
        var source = CreateFixture();
        var restored = RoundTrip(source);
        var primitive = restored.LogicalMeshes[0].Primitives[0];
        Assert.Equal(new uint[] { 0, 1, 2, 3, 2, 1 }, primitive.GetIndices());
        Assert.Equal(4, primitive.GetVertexAccessor("POSITION").Count);
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices.Select(static vertex => vertex.Position),
            primitive.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(EncodingType.UNSIGNED_SHORT, primitive.GetVertexAccessor("COLOR_0").Encoding);
        var colors = primitive.GetVertexAccessor("COLOR_0").AsColorArray();
        Assert.InRange(MathF.Abs(colors[0].X - 0.12345f), 0, 1f / ushort.MaxValue);
        Assert.NotEqual(colors[0], colors[3]);
        Assert.Equal("draw", primitive.Extras!["multitoolPrimitiveName"]!.GetValue<string>());
        Assert.Equal(9, primitive.Extras!["nativePrimitive"]!.GetValue<int>());
    }

    /// <summary>One encoded image can serve two distinct samplers and material alpha policies.</summary>
    [Fact]
    public void MaterialsRetainEncodedImageAndPerBindingSampler()
    {
        var restored = RoundTrip(CreateFixture());
        Assert.Single(restored.LogicalImages);
        Assert.Equal(SHA256.HashData(Png()), SHA256.HashData(restored.LogicalImages[0].Content.Content.ToArray()));
        var repeat = restored.LogicalMaterials[0].FindChannel("BaseColor")!.Value;
        var clamp = restored.LogicalMaterials[1].FindChannel("BaseColor")!.Value;
        Assert.Same(repeat.Texture!.PrimaryImage, clamp.Texture!.PrimaryImage);
        Assert.NotSame(repeat.TextureSampler, clamp.TextureSampler);
        Assert.Equal(TextureWrapMode.REPEAT, repeat.TextureSampler!.WrapS);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, clamp.TextureSampler!.WrapS);
        Assert.Equal(TextureInterpolationFilter.NEAREST, repeat.TextureSampler.MagFilter);
        Assert.Equal(TextureInterpolationFilter.LINEAR, clamp.TextureSampler.MagFilter);
        Assert.Equal(AlphaMode.MASK, restored.LogicalMaterials[0].Alpha);
        Assert.Equal(0.4f, restored.LogicalMaterials[0].AlphaCutoff);
        Assert.Equal(AlphaMode.BLEND, restored.LogicalMaterials[1].Alpha);
        Assert.True(restored.LogicalMaterials[0].DoubleSided);
        Assert.Equal("additive-original", restored.LogicalMaterials[1].Extras!["nativePolicy"]!.GetValue<string>());
        Assert.NotNull(
            JsonNode.Parse(restored.GetJsonPreview())!["materials"]![0]!["extensions"]!["KHR_materials_unlit"]);
    }

    /// <summary>Duplicate names cannot redirect animation; every explicitly addressed instance keeps its timing.</summary>
    [Fact]
    public void MorphTracksRetainExactNodeTargetsTimesAndInterpolatedPose()
    {
        var restored = RoundTrip(CreateFixture());
        var animation = Assert.Single(restored.LogicalAnimations);
        Assert.Equal(3, animation.Channels.Count);
        var fast = animation.FindMorphChannel(restored.LogicalNodes[0]).GetMorphSampler();
        var slow = animation.FindMorphChannel(restored.LogicalNodes[2]).GetMorphSampler();
        var otherMesh = animation.FindMorphChannel(restored.LogicalNodes[3]).GetMorphSampler();
        Assert.Equal(FastTimes, fast.GetLinearKeys().Select(static key => key.Key));
        Assert.Equal(SlowTimes, slow.GetLinearKeys().Select(static key => key.Key));
        Assert.Equal(OtherTimes, otherMesh.GetLinearKeys().Select(static key => key.Key));
        Assert.Equal(HalfWeights, fast.CreateCurveSampler().GetPoint(0.5f));
        Assert.Equal(QuarterWeights, slow.CreateCurveSampler().GetPoint(0.5f));
        var delta = restored.LogicalMeshes[0].Primitives[0].GetMorphTargetAccessors(0)["POSITION"].AsVector3Array();
        Assert.Equal(new Vector3(0, 0, 3), delta[3]);
        Assert.Equal(new Vector3(0, 0, 1.5f), delta[3] * fast.CreateCurveSampler().GetPoint(0.5f)[0]);
    }

    /// <summary>The full weight vector is preserved beyond sparse-eight convenience representations.</summary>
    [Fact]
    public void MoreThanEightMorphTargetsAndStepKeysRemainComplete()
    {
        var targets = Enumerable.Range(0, 12).Select(index => new SceneMorphTarget("pose" + index,
            Enumerable.Repeat(new Vector3(0, index, 0), 4))).ToArray();
        var primitive = new ScenePrimitive("many", Vertices(), [0, 1, 2], morphTargets: targets);
        var weights = new float[24];
        weights[11] = 0.25f;
        weights[23] = 1;
        var source = new ModelDocument("fixture", "many", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            animations:
            [
                new SceneAnimation("step", [new SceneMorphTrack(0, 12, [0, 1], weights, SceneInterpolation.Step)])
            ]);
        var restored = RoundTrip(source);
        var sampler = restored.LogicalAnimations[0].FindMorphChannel(restored.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(12, restored.LogicalMeshes[0].Primitives[0].MorphTargetsCount);
        Assert.Equal(AnimationInterpolationMode.STEP, sampler.InterpolationMode);
        Assert.Equal(12, sampler.CreateCurveSampler().GetPoint(0.5f).Length);
        Assert.Equal(0.25f, sampler.CreateCurveSampler().GetPoint(0.5f)[11]);
        Assert.Equal(1, sampler.CreateCurveSampler().GetPoint(1)[11]);
    }

    /// <summary>Mutating parser buffers or a returned encoded-image copy cannot alter the scene snapshot.</summary>
    [Fact]
    public void SnapshotOwnsGeometryTargetsTimesImagesAndCollections()
    {
        var vertices = Vertices();
        int[] indices = [0, 1, 2];
        Vector3[] deltas = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ];
        float[] times = [0, 1];
        float[] weights = [0, 1];
        var bytes = Png();
        var image = new SceneImage("owned", bytes);
        var primitive = new ScenePrimitive("owned", vertices, indices,
            morphTargets: [new SceneMorphTarget("rise", deltas)]);
        var track = new SceneMorphTrack(0, 1, times, weights);
        var nodes = new List<SceneNode> { new("owned", Matrix4x4.Identity, meshIndex: 0) };
        var scene = new ModelDocument("fixture", "owned", [new SceneDefinition("scene", [0])], nodes,
            [new SceneMesh("owned", [primitive])], images: [image],
            animations: [new SceneAnimation("clip", [track])]);
        vertices[0] = vertices[0] with { Position = new Vector3(99) };
        indices[0] = 99;
        deltas[0] = new Vector3(99);
        times[1] = 99;
        weights[1] = 99;
        bytes[0] = 0;
        image.CopyContent()[0] = 0;
        nodes.Clear();
        var restored = RoundTrip(scene);
        Assert.Equal(Vector3.Zero,
            restored.LogicalMeshes[0].Primitives[0].GetVertexAccessor("POSITION").AsVector3Array()[0]);
        Assert.Equal(new uint[] { 0, 1, 2 }, restored.LogicalMeshes[0].Primitives[0].GetIndices());
        Assert.Equal(Png(), restored.LogicalImages[0].Content.Content.ToArray());
        Assert.Equal(TwoKeyTimes, restored.LogicalAnimations[0].FindMorphChannel(restored.LogicalNodes[0])
            .GetMorphSampler().GetLinearKeys().Select(static key => key.Key));
    }

    /// <summary>Rejects graph corruption, including a cycle outside the visible scene.</summary>
    [Theory]
    [InlineData("cycle")]
    [InlineData("duplicate-parent")]
    [InlineData("root-is-child")]
    [InlineData("bad-mesh")]
    [InlineData("non-finite-matrix")]
    public void InvalidGraphCannotProduceOutput(string fault)
    {
        SceneNode[] nodes = fault switch
        {
            "cycle" => [new SceneNode("a", Matrix4x4.Identity, [1]), new SceneNode("b", Matrix4x4.Identity, [0])],
            "duplicate-parent" =>
            [
                new SceneNode("a", Matrix4x4.Identity, [2]), new SceneNode("b", Matrix4x4.Identity, [2]),
                new SceneNode("c", Matrix4x4.Identity)
            ],
            "root-is-child" => [new SceneNode("a", Matrix4x4.Identity, [1]), new SceneNode("b", Matrix4x4.Identity)],
            "bad-mesh" => [new SceneNode("a", Matrix4x4.Identity, meshIndex: 7)],
            _ => [new SceneNode("a", Matrix4x4.CreateTranslation(float.NaN, 0, 0))]
        };
        var roots = fault == "root-is-child" ? new[] { 1 } : Array.Empty<int>();
        var scene = new ModelDocument("fixture", "bad", [new SceneDefinition("scene", roots)], nodes, []);
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(scene, GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed key domains fail instead of dropping keys or inventing interpolation.</summary>
    [Theory]
    [InlineData("duplicate-time")]
    [InlineData("non-finite-weight")]
    [InlineData("incomplete-weight")]
    [InlineData("target-count")]
    [InlineData("unknown-interpolation")]
    public void InvalidMorphTracksCannotBeSilentlyRewritten(string fault)
    {
        var fixture = CreateFixture();
        var times = fault == "duplicate-time" ? new[] { 0f, 0f } : new[] { 0f, 1f };
        float[] weights = fault == "incomplete-weight" ? [0, 0, 1] : [0, 0, 1, 0];
        if (fault == "non-finite-weight")
        {
            weights[0] = float.NaN;
        }

        var targetCount = fault == "target-count" ? 3 : 2;
        var interpolation = fault == "unknown-interpolation" ? (SceneInterpolation)99 : SceneInterpolation.Linear;
        var track = new SceneMorphTrack(0, targetCount, times, weights, interpolation);
        var scene = new ModelDocument("fixture", "bad", fixture.Scenes, fixture.Nodes, fixture.Meshes,
            fixture.Materials, fixture.Images, fixture.Samplers, [new SceneAnimation("bad", [track])]);
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(scene, GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
    }

    /// <summary>Refuses metadata collisions and does not mutate caller-owned metadata when building.</summary>
    [Fact]
    public void ReservedMetadataIsNotOverwrittenAndCancellationPrecedesWork()
    {
        var fixture = CreateFixture();
        var collision = new ModelDocument("fixture", "collision", fixture.Scenes, fixture.Nodes, fixture.Meshes,
            fixture.Materials, fixture.Images, fixture.Samplers, extrasJson: "{\"multitoolSceneSource\":42}");
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(collision, GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGltfBuilder.Build(fixture, GltfExportIntent.Viewer, cancellation.Token));
        Assert.Equal("{\"nativeDocument\":17}", fixture.ExtrasJson);
    }

    /// <summary>Rejects malformed parallel buffers and invalid surface references before a GLB can be returned.</summary>
    [Theory]
    [InlineData("bad-index")]
    [InlineData("partial-triangle")]
    [InlineData("non-finite-position")]
    [InlineData("short-morph")]
    [InlineData("bad-material")]
    [InlineData("zero-normal")]
    [InlineData("scaled-normal")]
    public void InvalidGeometryCannotBeDroppedOrClamped(string fault)
    {
        var vertices = Vertices();
        if (fault == "non-finite-position")
        {
            vertices[0] = vertices[0] with { Position = new Vector3(float.PositiveInfinity) };
        }

        if (fault == "zero-normal")
        {
            vertices[0] = vertices[0] with { Normal = Vector3.Zero };
        }

        if (fault == "scaled-normal")
        {
            vertices[0] = vertices[0] with { Normal = Vector3.UnitZ * 2 };
        }

        int[] indices = fault switch
        {
            "bad-index" => [0, 1, 99],
            "partial-triangle" => [0, 1, 2, 3],
            _ => [0, 1, 2]
        };
        var targets = fault == "short-morph" ? new[] { new SceneMorphTarget("short", [Vector3.UnitZ]) } : [];
        var primitive = new ScenePrimitive("bad", vertices, indices, fault == "bad-material" ? 99 : null,
            morphTargets: targets);
        var scene = new ModelDocument("fixture", "bad", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])]);
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(scene, GltfExportIntent.Viewer, TestContext.Current.CancellationToken));
    }

    /// <summary>Promotes the reserved unsigned-short maximum even when the vertex domain fits in sixteen bits.</summary>
    [Theory]
    [InlineData(65534, EncodingType.UNSIGNED_SHORT)]
    [InlineData(65535, EncodingType.UNSIGNED_INT)]
    public void IndexEncodingReservesPrimitiveRestartValues(int maximumIndex, EncodingType expectedEncoding)
    {
        var vertices = Enumerable.Repeat(new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero), 65536)
            .ToArray();
        vertices[1] = vertices[1] with { Position = Vector3.UnitX };
        vertices[maximumIndex] = vertices[maximumIndex] with { Position = Vector3.UnitY };
        var primitive = new ScenePrimitive("boundary", vertices, [0, 1, maximumIndex]);
        var source = new ModelDocument("fixture", "boundary", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])]);
        var model = RoundTrip(source);
        var indices = model.LogicalMeshes[0].Primitives[0].GetIndexAccessor();
        Assert.Equal(expectedEncoding, indices.Encoding);
        Assert.Equal(new uint[] { 0, 1, (uint)maximumIndex }, indices.AsIndicesArray());
    }

    /// <summary>Builds and parses the actual binary output rather than inspecting only the in-memory builder.</summary>
    private static ModelRoot RoundTrip(ModelDocument source)
    {
        var graph = SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, TestContext.Current.CancellationToken);
        return ModelRoot.ParseGLB(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates distinct coincident vertices whose source identities affect both color and deformation.</summary>
    private static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, new Vector4(0.12345f, 0.2f, 0.3f, 1), Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY),
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, new Vector4(0.9f, 0.8f, 0.7f, 1), new Vector2(0.5f))
        ];
    }

    /// <summary>Returns independently encoded one-pixel PNG bytes whose exact payload must survive export.</summary>
    private static byte[] Png()
    {
        return Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==");
    }

    /// <summary>Assembles a fixture with explicit expected identities, sampling and independent animation timing.</summary>
    private static ModelDocument CreateFixture()
    {
        var targets = new[]
        {
            new SceneMorphTarget("rise", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, new Vector3(0, 0, 3)]),
            new SceneMorphTarget("twist", Enumerable.Repeat(Vector3.UnitX, 4))
        };
        var first = new ScenePrimitive("draw", Vertices(), [0, 1, 2, 3, 2, 1], 0,
            SceneColorEncoding.UnsignedShortNormalized, targets, "{\"nativePrimitive\":9}");
        var second = new ScenePrimitive("draw", Vertices(), [0, 2, 1, 3, 1, 2], 1, morphTargets: targets);
        var parent = Matrix4x4.CreateScale(2) * Matrix4x4.CreateRotationZ(MathF.PI / 2) *
                     Matrix4x4.CreateTranslation(10, 0, 0);
        return new ModelDocument("fixture", "same",
            [new SceneDefinition("first", [1, 3]), new SceneDefinition("second", [1])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(1, 0, 0), meshIndex: 0,
                    extrasJson: "{\"nativeNode\":\"kept\"}"),
                new SceneNode("parent", parent, [0, 2]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1)
            ],
            [new SceneMesh("same", [first]), new SceneMesh("same", [second])],
            [
                new SceneMaterial("same", Vector4.One, new SceneTextureBinding(0, 0), SceneAlphaMode.Mask, 0.4f, true),
                new SceneMaterial("same", new Vector4(0.5f), new SceneTextureBinding(0, 1), SceneAlphaMode.Blend,
                    extrasJson: "{\"nativePolicy\":\"additive-original\"}")
            ],
            [new SceneImage("same", Png())],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                    SceneTextureFilter.Nearest),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Linear,
                    SceneTextureFilter.Linear)
            ],
            [
                new SceneAnimation("move",
                [
                    new SceneMorphTrack(0, 2, [0, 1, 2], [0, 0, 1, 0, 0, 1]),
                    new SceneMorphTrack(2, 2, [0, 2, 4], [0, 0, 1, 0, 0, 1]),
                    new SceneMorphTrack(3, 2, [0, 10, 20], [0, 0, 1, 0, 0, 1])
                ])
            ],
            sourceIdentity: "fixture:exact-record", extrasJson: "{\"nativeDocument\":17}");
    }
}
