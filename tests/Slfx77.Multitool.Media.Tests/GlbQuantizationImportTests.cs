using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks quantized geometry against independently authored integer bytes and world-space expectations.</summary>
public sealed class GlbQuantizationImportTests
{
    private static readonly int[] TriangleIndices = [0, 1, 2];
    private static readonly int[] JointNodes = [1];

    /// <summary>Signed endpoints clamp to minus one while interior values retain the specified divisor and tangent handedness.</summary>
    /// <param name="componentType">The signed byte or short accessor component code.</param>
    /// <param name="maximum">The positive endpoint, also the normalization divisor.</param>
    [Theory]
    [InlineData(5120, 127)]
    [InlineData(5122, 32767)]
    public void SignedNormalizedPositionsDirectionsAndUvsRetainEndpoints(int componentType, int maximum)
    {
        var minimum = -maximum - 1;
        var fixture = new GlbQuantizationFixture();
        fixture.Attribute("POSITION", componentType, 3,
            [minimum, -maximum, maximum, -1, 0, 1, maximum, 1, -1], true);
        fixture.Attribute("NORMAL", componentType, 3,
            [minimum, 0, 0, 0, maximum, 0, 0, 0, -maximum], true);
        fixture.Attribute("TANGENT", componentType, 4,
            [0, maximum, 0, minimum, maximum, 0, 0, maximum, maximum, 0, 0, -maximum], true);
        fixture.Attribute("TEXCOORD_0", componentType, 2,
            [minimum, maximum, -1, 1, 0, -maximum], true);

        var primitive = Geometry(Read(fixture));
        Assert.Equal(new Vector3(-1, -1, 1), primitive.Vertices[0].Position);
        Assert.Equal(new Vector3(-1f / maximum, 0, 1f / maximum), primitive.Vertices[1].Position);
        Assert.Equal(new Vector3(1, 1f / maximum, -1f / maximum), primitive.Vertices[2].Position);
        Assert.Equal(-Vector3.UnitX, primitive.Vertices[0].Normal);
        Assert.Equal(Vector3.UnitY, primitive.Vertices[1].Normal);
        Assert.Equal(-Vector3.UnitZ, primitive.Vertices[2].Normal);
        Assert.Equal(new Vector4(0, 1, 0, -1), primitive.Tangents!.Values[0]);
        Assert.Equal(new Vector4(1, 0, 0, 1), primitive.Tangents.Values[1]);
        Assert.Equal(new Vector4(1, 0, 0, -1), primitive.Tangents.Values[2]);
        Assert.Equal(new Vector2(-1, 1), primitive.Vertices[0].TexCoord);
        Assert.Equal(new Vector2(-1f / maximum, 1f / maximum), primitive.Vertices[1].TexCoord);
        Assert.Equal(TriangleIndices, primitive.Indices);
    }

    /// <summary>
    ///     Unnormalized integers remain numeric coordinates, with dequantization retained on the node rather than baked
    ///     twice.
    /// </summary>
    /// <param name="componentType">One supported signed or unsigned integer component code.</param>
    /// <param name="maximum">The exact positive endpoint to encode.</param>
    [Theory]
    [InlineData(5120, 127)]
    [InlineData(5121, 255)]
    [InlineData(5122, 32767)]
    [InlineData(5123, 65535)]
    public void UnnormalizedPositionAndUvKeepValuesAndNodeDequantization(int componentType, int maximum)
    {
        var low = componentType is 5120 or 5122 ? -2 : 2;
        var fixture = new GlbQuantizationFixture();
        fixture.Attribute("POSITION", componentType, 3, [low, 0, 0, maximum, 0, 0, 0, 2, 0]);
        fixture.Attribute("TEXCOORD_0", componentType, 2, [low, 3, maximum, 5, 0, 6]);
        fixture.Root["nodes"]![0]!["translation"] = new JsonArray(10, 20, 30);
        fixture.Root["nodes"]![0]!["scale"] = new JsonArray(.5f, .5f, .5f);

        var document = Read(fixture);
        var primitive = Geometry(document);
        Assert.Equal(new Vector3(low, 0, 0), primitive.Vertices[0].Position);
        Assert.Equal(new Vector3(maximum, 0, 0), primitive.Vertices[1].Position);
        Assert.Equal(new Vector2(low, 3), primitive.Vertices[0].TexCoord);
        Assert.Equal(new Vector2(maximum, 5), primitive.Vertices[1].TexCoord);
        Assert.Equal(Matrix4x4.CreateScale(.5f) * Matrix4x4.CreateTranslation(10, 20, 30),
            document.Nodes[0].LocalTransform);
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(10 + maximum * .5f, 20, 30), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>
    ///     Unsigned normalized attributes retain their full range and an interior value independently of source integer
    ///     width.
    /// </summary>
    /// <param name="componentType">The unsigned byte or short component code.</param>
    /// <param name="maximum">The unsigned normalization divisor.</param>
    [Theory]
    [InlineData(5121, 255)]
    [InlineData(5123, 65535)]
    public void UnsignedNormalizedPositionsAndUvsKeepFractions(int componentType, int maximum)
    {
        var fixture = new GlbQuantizationFixture();
        fixture.Attribute("POSITION", componentType, 3, [0, 0, 0, maximum, 0, 0, 0, maximum / 2, 0], true);
        fixture.Attribute("TEXCOORD_0", componentType, 2, [0, maximum, maximum / 2, 1, maximum, 0], true);
        var primitive = Geometry(Read(fixture));
        Assert.Equal(Vector3.UnitX, primitive.Vertices[1].Position);
        Assert.Equal(maximum / 2 / (float)maximum, primitive.Vertices[2].Position.Y);
        Assert.Equal(Vector2.UnitY, primitive.Vertices[0].TexCoord);
        Assert.Equal(new Vector2(maximum / 2 / (float)maximum, 1f / maximum), primitive.Vertices[1].TexCoord);
    }

    /// <summary>Quantized morph deltas, complete skin lanes and inverse-bind dequantization survive together without baking.</summary>
    [Fact]
    public void MorphAndSkinDequantizationRemainIndependentOfMeshPlacement()
    {
        var fixture = Triangle();
        fixture.Attribute("NORMAL", 5120, 3, [0, 0, 127, 0, 0, 127, 0, 0, 127], true);
        fixture.Attribute("TANGENT", 5120, 4, [127, 0, 0, 127, 127, 0, 0, 127, 127, 0, 0, 127], true);
        fixture.Attribute("JOINTS_0", 5121, 4, new int[12]);
        fixture.Attribute("WEIGHTS_0", 5123, 4, [65535, 0, 0, 0, 65535, 0, 0, 0, 65535, 0, 0, 0], true);
        var position = fixture.Integers(5122, 3, [-32768, 0, 0, 32767, 0, 0, 0, 0, 0], true, true);
        var normal = fixture.Integers(5120, 3, [-127, 0, 0, 0, 0, 0, 0, 0, 0], true);
        var tangent = fixture.Integers(5120, 3, [0, 0, 127, 0, 0, 0, 0, 0, 0], true);
        fixture.Primitive["targets"] = new JsonArray(new JsonObject
            { ["POSITION"] = position, ["NORMAL"] = normal, ["TANGENT"] = tangent });
        fixture.Root["meshes"]![0]!["weights"] = new JsonArray(.5f);
        fixture.Root["meshes"]![0]!["extras"] = new JsonObject { ["targetNames"] = new JsonArray("offset") };
        var bind = fixture.Matrices([2, 0, 0, 0, 0, 2, 0, 0, 0, 0, 2, 0, 0, 0, 0, 1]);
        fixture.Root["skins"] = new JsonArray(new JsonObject
            { ["joints"] = new JsonArray(1), ["inverseBindMatrices"] = bind });
        fixture.Root["nodes"]![0]!["skin"] = 0;
        fixture.Root["nodes"]![0]!["translation"] = new JsonArray(100, 200, 300);
        fixture.Root["nodes"]!.AsArray().Add(new JsonObject
            { ["name"] = "joint", ["translation"] = new JsonArray(7, 8, 9) });
        fixture.Root["scenes"]![0]!["nodes"] = new JsonArray(0, 1);

        var document = Read(fixture);
        var primitive = Geometry(document);
        var morph = Assert.Single(primitive.MorphTargets);
        Assert.Equal("offset", morph.Name);
        Assert.Equal(-Vector3.UnitX, morph.PositionDeltas[0]);
        Assert.Equal(Vector3.UnitX, morph.PositionDeltas[1]);
        Assert.Equal(-Vector3.UnitX, morph.NormalDeltas![0]);
        Assert.Equal(Vector3.UnitZ, morph.TangentDeltas![0]);
        Assert.Equal(4, primitive.SkinInfluences!.InfluencesPerVertex);
        Assert.Equal(new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }, primitive.SkinInfluences.Weights);
        Assert.Equal(JointNodes, Assert.Single(document.Skins).JointNodeIndices);
        Assert.Equal(Matrix4x4.CreateScale(2), document.Skins[0].InverseBindMatrices[0]);
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(6, 8, 9), pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(new Vector3(28, 8, 9), pose.GetWorldPositions(0).Span[1]);
    }

    /// <summary>Import borrows exactly the supplied input slice and returns geometry independent of its later mutation.</summary>
    [Fact]
    public void InputSliceRemainsUnchangedAndReturnedCoordinatesAreOwned()
    {
        var encoded = Triangle().Encode();
        var backing = Enumerable.Repeat((byte)0xcd, encoded.Length + 23).ToArray();
        encoded.CopyTo(backing, 9);
        var original = (byte[])backing.Clone();
        var document = SceneGlbImporter.Read(backing.AsMemory(9, encoded.Length), "quantized", "archive:7/entry:3",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(original, backing);
        backing.AsSpan().Clear();
        Assert.Equal("archive:7/entry:3", document.SourceIdentity);
        Assert.Equal(new Vector3(10, 0, 0), Geometry(document).Vertices[1].Position);
    }

    /// <summary>The typeless extension must be declared once in both lists and must not acquire a payload object.</summary>
    /// <param name="defect">One independent malformed extension declaration.</param>
    [Theory]
    [InlineData("missing-used")]
    [InlineData("missing-required")]
    [InlineData("duplicate-used")]
    [InlineData("duplicate-required")]
    [InlineData("payload")]
    public void InvalidExtensionDeclarationsAreMalformed(string defect)
    {
        var fixture = Triangle();
        switch (defect)
        {
            case "missing-used": fixture.Root.Remove("extensionsUsed"); break;
            case "missing-required": fixture.Root.Remove("extensionsRequired"); break;
            case "duplicate-used":
                fixture.Root["extensionsUsed"]!.AsArray().Add(JsonValue.Create("KHR_mesh_quantization")); break;
            case "duplicate-required":
                fixture.Root["extensionsRequired"]!.AsArray().Add(JsonValue.Create("KHR_mesh_quantization")); break;
            case "payload":
                fixture.Primitive["extensions"] =
                    new JsonObject { ["KHR_mesh_quantization"] = new JsonObject() }; break;
        }

        Assert.Throws<InvalidDataException>(() => Read(fixture));
    }

    /// <summary>Quantization expands specific semantic encodings, without legalizing arbitrary integer geometry.</summary>
    /// <param name="defect">An independently invalid attribute representation.</param>
    [Theory]
    [InlineData("position-uint")]
    [InlineData("normal-unnormalized")]
    [InlineData("normal-unsigned")]
    [InlineData("tangent-vec3")]
    [InlineData("morph-position-unsigned")]
    [InlineData("morph-normal-unnormalized")]
    public void InvalidSemanticEncodingsAreMalformed(string defect)
    {
        var fixture = Triangle();
        switch (defect)
        {
            case "position-uint": fixture.Attribute("POSITION", 5125, 3, [0, 0, 0, 10, 0, 0, 0, 10, 0]); break;
            case "normal-unnormalized": fixture.Attribute("NORMAL", 5120, 3, [0, 0, 1, 0, 0, 1, 0, 0, 1]); break;
            case "normal-unsigned":
                fixture.Attribute("NORMAL", 5121, 3, [0, 0, 255, 0, 0, 255, 0, 0, 255], true); break;
            case "tangent-vec3": fixture.Attribute("TANGENT", 5120, 3, [127, 0, 0, 127, 0, 0, 127, 0, 0], true); break;
            case "morph-position-unsigned":
                fixture.Primitive["targets"] = new JsonArray(new JsonObject
                    { ["POSITION"] = fixture.Integers(5123, 3, [1, 0, 0, 1, 0, 0, 1, 0, 0], bounds: true) });
                break;
            case "morph-normal-unnormalized":
                fixture.Primitive["targets"] = new JsonArray(new JsonObject
                    { ["NORMAL"] = fixture.Integers(5120, 3, [1, 0, 0, 1, 0, 0, 1, 0, 0]) });
                break;
        }

        Assert.Throws<InvalidDataException>(() => Read(fixture));
    }

    /// <summary>Vertex alignment remains mandatory when the optional buffer target is absent.</summary>
    [Fact]
    public void MissingBufferTargetDoesNotPermitPackedThreeByteVertices()
    {
        var fixture = new GlbQuantizationFixture();
        fixture.Attribute("POSITION", 5120, 3, [0, 0, 0, 1, 0, 0, 0, 1, 0]);
        var view = fixture.Root["bufferViews"]![0]!.AsObject();
        view.Remove("target");
        view.Remove("byteStride");
        Assert.Throws<InvalidDataException>(() => Read(fixture));
    }

    /// <summary>Admitting quantization does not hide an unsupported morph UV or another declared extension.</summary>
    [Fact]
    public void UnrepresentedFeaturesRetainExplicitCapabilityFailures()
    {
        var morph = Triangle();
        morph.Primitive["targets"] = new JsonArray(new JsonObject
            { ["TEXCOORD_0"] = morph.Integers(5122, 2, [1, 0, 1, 0, 1, 0]) });
        Assert.Throws<NotSupportedException>(() => Read(morph));
        var unknown = Triangle();
        unknown.Root["extensionsUsed"]!.AsArray().Add(JsonValue.Create("MULTITOOL_unsupported_quantized_feature"));
        var error = Assert.Throws<NotSupportedException>(() => Read(unknown));
        Assert.Contains("MULTITOOL_unsupported_quantized_feature", error.Message);
    }

    /// <summary>Compressed source lanes do not evade expanded budgets, source bounds, or cancellation.</summary>
    [Fact]
    public void BudgetsTruncationAndCancellationRejectBeforePublication()
    {
        var source = Triangle().Encode();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(source, "input-budget",
            limits: new SceneGlbImportLimits { MaximumInputBytes = source.Length - 1 }, cancellationToken: token));
        Assert.Throws<InvalidDataException>(() => SceneGlbImporter.Read(source, "decoded-budget",
            limits: new SceneGlbImportLimits { MaximumDecodedBytes = 35 }, cancellationToken: token));
        Assert.Throws<InvalidDataException>(() =>
            SceneGlbImporter.Read(source.AsMemory(0, source.Length - 1), "truncated", cancellationToken: token));
        var overrun = Triangle();
        overrun.Root["accessors"]![0]!["count"] = 4;
        Assert.Throws<InvalidDataException>(() => Read(overrun));
        var enormous = Triangle();
        enormous.Root["accessors"]![0]!["count"] = int.MaxValue;
        Assert.Throws<InvalidDataException>(() => Read(enormous));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGlbImporter.Read(source, "canceled", cancellationToken: cancellation.Token));
    }

    /// <summary>Creates a signed-short triangle whose unnormalized positions are independently known.</summary>
    /// <returns>A mutable three-vertex fixture with no optional attributes or transforms.</returns>
    private static GlbQuantizationFixture Triangle()
    {
        var fixture = new GlbQuantizationFixture();
        fixture.Attribute("POSITION", 5122, 3, [0, 0, 0, 10, 0, 0, 0, 10, 0]);
        return fixture;
    }

    /// <summary>Imports the fixture through the public boundary with the active test cancellation token.</summary>
    /// <param name="fixture">The independently encoded source.</param>
    /// <returns>The owned normalized scene, or the importer's public failure.</returns>
    private static ModelDocument Read(GlbQuantizationFixture fixture)
    {
        return SceneGlbImporter.Read(fixture.Encode(), "quantized",
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Selects the primitive bound to the scene placement rather than assuming a parser-created material or mesh
    ///     index.
    /// </summary>
    /// <param name="document">The returned document with its original placement identity.</param>
    /// <returns>The single primitive owned by that placement's mesh.</returns>
    private static ScenePrimitive Geometry(ModelDocument document)
    {
        return Assert.Single(document.Meshes[document.Nodes[0].MeshIndex!.Value].Primitives);
    }
}
