// SPDX-License-Identifier: 0BSD

using SharpGLTF.Schema2;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks common writer lowering, exact source identity and bounded saved-file roundtrips for auxiliary data.</summary>
public sealed class ModelGltfVertexAttributeTests
{
    private readonly ITestOutputHelper _output;

    /// <summary>Retains the existing test output channel for actual serialized size and hash evidence.</summary>
    /// <param name="output">The framework-owned receipt output.</param>
    public ModelGltfVertexAttributeTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>Selected COLOR_0 and unsupported channels leave holes without renaming or copying retained auxiliary payloads.</summary>
    [Fact]
    public void LoweringRetainsExactSupportedStorageAndOriginalOrdinalHoles()
    {
        var unsupported = new SceneAttributeStream("wide", "opaque", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float64, 1, 3, new byte[24]);
        var primary = new SceneAttributeStream("lighting", "color", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, Enumerable.Repeat((byte)255, 12).ToArray(), true,
            SceneColorSpace.Linear);
        var auxiliary = Stream();
        var source = Primitive([unsupported, primary, auxiliary], 1);
        var target = new SceneElementRef(SceneElementKind.Primitive, 0, 0);
        var result = ModelGltfGeometry.Apply(source, target, 1, TestContext.Current.CancellationToken);
        Assert.Same(auxiliary, Assert.Single(result.Primitive.Attributes));
        Assert.Null(result.Primitive.PrimaryColorAttributeIndex);
        Assert.Equal(source.Vertices, result.Primitive.Vertices);
        using var json = JsonDocument.Parse(result.Primitive.ExtrasJson!);
        var descriptor = Assert.Single(json.RootElement.GetProperty("multitoolVertexAttributes")
            .GetProperty("attributes").EnumerateArray());
        Assert.Equal(2, descriptor.GetProperty("ordinal").GetInt32());
        Assert.Equal("_MULTITOOL_ATTRIBUTE_0", descriptor.GetProperty("attribute").GetString());
        Assert.Equal(ModelFidelityOutcome.Dropped, Row(result.Fidelity, "geometry/source-attributes/0").Outcome);
        Assert.Equal(ModelFidelityOutcome.Dropped,
            Row(result.Fidelity, "geometry/source-attributes/1/native-layout").Outcome);
        var data = Row(result.Fidelity, "geometry/source-attributes/2");
        Assert.Equal(ModelFidelityOutcome.Exact, data.Outcome);
        Assert.Equal("geometry.source-attribute-data-preserved", data.ReasonCode);
        Assert.Contains("data preservation", data.Description, StringComparison.Ordinal);
        Assert.Contains("not implementation or proof", data.Description, StringComparison.Ordinal);
        Assert.Equal(ModelGltfGeometry.Plan(source, target, 1, TestContext.Current.CancellationToken), result.Fidelity);
        var repeated = ModelGltfGeometry.Apply(result.Primitive, target, 1, TestContext.Current.CancellationToken);
        Assert.Same(auxiliary, Assert.Single(repeated.Primitive.Attributes));
        Assert.Equal(result.Primitive.ExtrasJson, repeated.Primitive.ExtrasJson);
    }

    /// <summary>
    ///     The actual common writer retains typed data through material remapping and optional blend variants, import and
    ///     re-export.
    /// </summary>
    /// <param name="blend">Whether source blend preparation replaces the remapped material and primitive colors.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedWriterOutputRetainsAuxiliaryStorageAcrossImportAndReexport(bool blend)
    {
        var ordinary = Primitive([Stream(), Stream()]);
        var source = new ScenePrimitive(ordinary.Name, ordinary.Vertices, ordinary.Indices, 1)
            { Attributes = ordinary.Attributes };
        var material = blend ? BlendMaterial() : new SceneMaterial("used", Vector4.One);
        var document = new ModelDocument("fixture", "attributes", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [source])],
            [new SceneMaterial("unused", Vector4.One), material]);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(document, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Equal(2, plan.Fidelity.Rows.Count(row => row.ReasonCode == "geometry.source-attribute-data-preserved"));
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestOutput"));
        var directory = Path.Combine(root, "typed-vertex-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "typed.glb");
            var result =
                await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
            _output.WriteLine("Saved GLB: {0}; bytes={1}; sha256={2}", path, bytes.Length,
                Convert.ToHexString(SHA256.HashData(bytes)));
            Assert.Equal(bytes.Length, result.BytesWritten);
            Assert.Equal(2,
                result.Fidelity.Rows.Count(row => row.ReasonCode == "geometry.source-attribute-data-preserved"));
            var graph = ModelRoot.Load(path);
            Assert.Equal(3, graph.LogicalMeshes[0].Primitives[0].GetVertexAccessor("_MULTITOOL_ATTRIBUTE_0").Count);
            Assert.Equal(0, graph.LogicalMeshes[0].Primitives[0].Material!.LogicalIndex);
            Assert.Single(graph.LogicalMaterials);
            if (blend)
            {
                Assert.Contains(result.Fidelity.Rows,
                    row => row.ReasonCode == "material.blend-rendering-unverified" &&
                           row.Outcome == ModelFidelityOutcome.Degraded);
                Assert.Contains(result.Fidelity.Rows, row => row.ReasonCode == "material.fields-lowered-for-blend");
            }

            var imported = SceneGlbImporter.Read(bytes, "imported",
                cancellationToken: TestContext.Current.CancellationToken);
            var restored = imported.Meshes[0].Primitives[0];
            Assert.Equal(2, restored.Attributes.Count);
            for (var index = 0; index < source.Attributes.Count; index++)
            {
                Assert.Equal(source.Attributes[index].CopyContent(), restored.Attributes[index].CopyContent());
                Assert.Equal(source.Attributes[index].ByteStride, restored.Attributes[index].ByteStride);
                Assert.Equal(source.Attributes[index].ColorSpaceEvidence,
                    restored.Attributes[index].ColorSpaceEvidence);
                Assert.Equal(source.Attributes[index].Normalized, restored.Attributes[index].Normalized);
            }

            var repeat = GltfExporter.Encode(SceneGltfBuilder.Build(imported, GltfExportIntent.Interchange,
                TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
            var reimported =
                SceneGlbImporter.Read(repeat, "again", cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(source.Attributes[0].CopyContent(),
                reimported.Meshes[0].Primitives[0].Attributes[0].CopyContent());
            using var extras = JsonDocument.Parse(reimported.Meshes[0].Primitives[0].ExtrasJson!);
            Assert.True(SceneGltfVertexAttributes.TryGetMetadata(extras.RootElement, out var metadata,
                TestContext.Current.CancellationToken));
            Assert.Equal(new[] { 0, 1 },
                SceneGltfVertexAttributes.ReadMetadata(metadata, TestContext.Current.CancellationToken)
                    .Select(value => value.Ordinal));
        }
        finally
        {
            if (!Path.GetFullPath(directory)
                    .StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Test cleanup must remain within its owned output root.");
            }

            Directory.Delete(directory, true);
        }
    }

    /// <summary>Unrepresentable domains and wide types remain explicit source-data omissions rather than false exact rows.</summary>
    /// <param name="type">The source scalar encoding.</param>
    /// <param name="domain">The source tuple domain.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Float64, SceneAttributeDomain.Vertex)]
    [InlineData(SceneAttributeComponentType.UInt32, SceneAttributeDomain.Vertex)]
    [InlineData(SceneAttributeComponentType.UInt8, SceneAttributeDomain.Point)]
    [InlineData(SceneAttributeComponentType.UInt8, SceneAttributeDomain.Face)]
    [InlineData(SceneAttributeComponentType.UInt8, SceneAttributeDomain.FaceCorner)]
    public void UnrepresentedSourceChannelsRetainExistingExplicitOmissions(SceneAttributeComponentType type,
        SceneAttributeDomain domain)
    {
        var size = type == SceneAttributeComponentType.Float64 ? 8 : type == SceneAttributeComponentType.UInt32 ? 4 : 1;
        var count = domain == SceneAttributeDomain.Face ? 1 : 3;
        var stream = new SceneAttributeStream("unsupported", "opaque", domain, type, 1, count, new byte[count * size]);
        var ordinary = Primitive([stream]);
        var source = new ScenePrimitive(ordinary.Name, ordinary.Vertices, ordinary.Indices)
        {
            Attributes = ordinary.Attributes,
            PointIndices = domain == SceneAttributeDomain.Point ? new ScenePointIndices(3, [0, 1, 2]) : null,
            Faces = domain is SceneAttributeDomain.Face or SceneAttributeDomain.FaceCorner
                ? new SceneFaceList([3], [0, 1, 2])
                : null
        };
        SceneValidation.ValidateStructure(Document(source), TestContext.Current.CancellationToken);
        var result = ModelGltfGeometry.Apply(source, new SceneElementRef(SceneElementKind.Primitive, 0, 0), 1,
            TestContext.Current.CancellationToken);
        Assert.Empty(result.Primitive.Attributes);
        Assert.Null(result.Primitive.ExtrasJson);
        var row = Row(result.Fidelity, "geometry/source-attributes/0");
        Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
        Assert.Equal("geometry.source-attribute-storage-omitted", row.ReasonCode);
    }

    /// <summary>
    ///     Known identity cannot be forged to rename a real source channel; canceled lowering publishes no derived
    ///     result.
    /// </summary>
    [Fact]
    public void IdentityMismatchAndCancellationAreRefused()
    {
        var original = Primitive([Stream()]);
        var target = new SceneElementRef(SceneElementKind.Primitive, 0, 0);
        var valid = ModelGltfGeometry.Apply(original, target, 1, TestContext.Current.CancellationToken).Primitive;
        var wrong = new ScenePrimitive("mesh", original.Vertices, original.Indices,
                extrasJson: valid.ExtrasJson!.Replace("source channels", "different channels",
                    StringComparison.Ordinal))
            { Attributes = original.Attributes };
        Assert.Throws<InvalidDataException>(() =>
            ModelGltfGeometry.Plan(wrong, target, 1, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfGeometry.Apply(original, target, 1, cancellation.Token));
    }

    /// <summary>
    ///     Creates an existing admitted additive source equation without claiming its rendering loss is fixed by custom
    ///     data.
    /// </summary>
    /// <returns>A source material forcing the production blend-variant copy path.</returns>
    private static SceneMaterial BlendMaterial()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, clamp: false);
        var render = new SceneRenderState(new SceneBlendState(equation, equation),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        return SceneMaterial.FromSource("blend", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.MetallicRoughness), render);
    }

    /// <summary>Finds the single required feature without weakening evidence identity checks.</summary>
    /// <param name="rows">The complete current fidelity rows.</param>
    /// <param name="feature">The exact expected source feature.</param>
    /// <returns>The single matching source row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.FeatureId == feature);
    }

    /// <summary>Creates normalized integer bytes and distinctive trailing padding without a shader interpretation.</summary>
    /// <returns>The exact three-row immutable source attribute.</returns>
    private static SceneAttributeStream Stream()
    {
        return new SceneAttributeStream("source channels", "lighting input", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Int16, 2, 3,
            new byte[] { 0, 128, 255, 127, 0xa1, 0, 0, 1, 0, 0xb2, 255, 255, 0, 0, 0xc3 },
            true, SceneColorSpace.Unknown, SceneValueProvenance.ReverseEngineered, "typed reader declaration", 5);
    }

    /// <summary>Creates independent normalized fields and source channel identity without selecting by a semantic label.</summary>
    /// <param name="attributes">The exact original stream order.</param>
    /// <param name="primary">An explicitly selected source primary color, if any.</param>
    /// <returns>The immutable source primitive.</returns>
    private static ScenePrimitive Primitive(IReadOnlyList<SceneAttributeStream> attributes, int? primary = null)
    {
        return new ScenePrimitive("mesh",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2])
            { Attributes = attributes, PrimaryColorAttributeIndex = primary };
    }

    /// <summary>Wraps the exact source geometry for common model-writer planning.</summary>
    /// <param name="primitive">The complete source triangle.</param>
    /// <returns>The indexed immutable source document.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("fixture", "attributes",
            [new SceneDefinition("scene", [0])], [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])]);
    }
}
