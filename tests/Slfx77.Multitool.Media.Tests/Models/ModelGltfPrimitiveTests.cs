using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises composed geometry/color lowering through the existing graph builder and serialized GLB boundary.</summary>
public sealed class ModelGltfPrimitiveTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);

    /// <summary>
    ///     Real GLB color accessors contain the selected linear colors while geometry, morphs and UV/tangent channels
    ///     survive.
    /// </summary>
    [Fact]
    public void ComposedColorsAndMorphsSurviveSerializedGlbWithoutSourceAttributeLeakage()
    {
        var source = Source();
        var originalBytes = source.Attributes[1].CopyContent();
        SceneValidation.ValidateStructure(Document(source), TestContext.Current.CancellationToken);
        var plan = ModelGltfPrimitives.Plan(source, Target, 1, TestContext.Current.CancellationToken);

        var result = ModelGltfPrimitives.Apply(source, Target, 1, TestContext.Current.CancellationToken);
        var lowered = result.Primitive;
        SceneValidation.Validate(Document(lowered), TestContext.Current.CancellationToken);
        var graph = SceneGltfBuilder.BuildForModelWriter(Document(lowered), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken);
        var restored = ModelRoot.ParseGLB(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
        var output = restored.LogicalMeshes[0].Primitives[0];
        var colors = output.GetVertexAccessor("COLOR_0");

        Assert.Equal(EncodingType.FLOAT, colors.Encoding);
        Assert.InRange(
            Vector4.Distance(new Vector4(0, 0.003035270f, 0.21586050f, 64 / 255f), colors.AsVector4Array()[0]), 0,
            0.0000001f);
        Assert.NotEqual(source.Vertices[0].Color, colors.AsVector4Array()[0]);
        Assert.Equal(source.Vertices.Select(vertex => vertex.Position),
            output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(source.Vertices.Select(vertex => vertex.Normal),
            output.GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.Equal(new uint[] { 2, 0, 1 }, output.GetIndices());
        Assert.Equal(source.Vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        Assert.Equal(source.AdditionalTextureCoordinates[0].Values,
            output.GetVertexAccessor("TEXCOORD_1").AsVector2Array());
        Assert.Equal(source.Tangents!.Values, output.GetVertexAccessor("TANGENT").AsVector4Array());
        Assert.Equal(1, output.MorphTargetsCount);
        Assert.All(output.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array(),
            delta => Assert.Equal(new Vector3(0, 0, 0.25f), delta));
        Assert.DoesNotContain(output.VertexAccessors.Keys, key => key.StartsWith('_'));
        Assert.DoesNotContain("_source_private", restored.GetJsonPreview());
        Assert.DoesNotContain("_engine_private", restored.GetJsonPreview());
        Assert.Null(lowered.PrimaryColorAttributeIndex);
        Assert.Empty(lowered.Attributes);
        Assert.Null(lowered.Faces);
        Assert.Null(lowered.PointIndices);
        Assert.Null(lowered.NormalProvenance);
        Assert.Null(lowered.ExtrasJson);
        Assert.Null(lowered.MorphTargets[0].AbsolutePositions);
        Assert.Equal(plan, result.Fidelity);
        var report = new ModelFidelityReport(result.Fidelity, TestContext.Current.CancellationToken);
        Assert.Equal(1, report.PendingCount);
        Assert.Equal(ModelFidelityOutcome.Converted,
            Assert.Single(result.Fidelity, row => row.FeatureId == ModelGltfVertexColors.StorageFeatureId).Outcome);
        Assert.Null(Assert.Single(result.Fidelity, row => row.FeatureId == ModelGltfVertexColors.ShadingFeatureId)
            .Outcome);
        Assert.Equal(originalBytes, source.Attributes[1].CopyContent());
        Assert.Equal(1, source.PrimaryColorAttributeIndex);
        Assert.NotNull(source.MorphTargets[0].AbsolutePositions);
    }

    /// <summary>
    ///     Unsupported selected colors fail instead of becoming legacy placeholder colors after geometry clears their
    ///     binding.
    /// </summary>
    [Fact]
    public void UnknownSelectedColorSpaceCannotFallBackToLegacyVertices()
    {
        var source = Source(SceneColorSpace.Unknown);
        var plan = ModelGltfPrimitives.Plan(source, Target, 1, TestContext.Current.CancellationToken);

        Assert.Contains(plan,
            row => row.ReasonCode == "colors.space-unknown" && row.Outcome == ModelFidelityOutcome.Degraded);
        var failure = Assert.Throws<NotSupportedException>(() => ModelGltfPrimitives.Apply(source, Target, 1,
            TestContext.Current.CancellationToken));
        Assert.Contains("colors.space-unknown", failure.Message);
        Assert.Equal(1, source.PrimaryColorAttributeIndex);
        Assert.Equal(2, source.Attributes.Count);
    }

    /// <summary>An absent primary binding retains existing color values and storage encoding through composed publication.</summary>
    [Fact]
    public void LegacyColorsRemainUnchangedWhenNoPrimaryStreamIsSelected()
    {
        var source = Source(primary: null);
        var result = ModelGltfPrimitives.Apply(source, Target, 1, TestContext.Current.CancellationToken);
        var graph = SceneGltfBuilder.BuildForModelWriter(Document(result.Primitive), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken);
        var restored = ModelRoot.ParseGLB(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
        var colors = restored.LogicalMeshes[0].Primitives[0].GetVertexAccessor("COLOR_0");

        Assert.Equal(SceneColorEncoding.UnsignedByteNormalized, result.Primitive.ColorEncoding);
        Assert.Equal(EncodingType.UNSIGNED_BYTE, colors.Encoding);
        Assert.All(colors.AsVector4Array(), color => Assert.Equal(Vector4.One, color));
        Assert.DoesNotContain(result.Fidelity,
            row => row.FeatureId.StartsWith("vertex-colors/", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Constructs explicit source polygons, attributes, point identities and an absolute morph with simple exact
    ///     geometry.
    /// </summary>
    /// <param name="space">The selected stream's transfer-function declaration.</param>
    /// <param name="primary">The exact selected attribute ordinal, or null for the legacy-color control.</param>
    /// <returns>An immutable source triangle whose source-only fields cannot pass the strict builder directly.</returns>
    private static ScenePrimitive Source(SceneColorSpace space = SceneColorSpace.Srgb, int? primary = 1)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(0, 0)),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, new Vector2(0.3f, 0.7f)),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, new Vector2(-1, 2))
        ];
        var attributes = new SceneAttributeStream[]
        {
            new("_engine_private", "opaque", SceneAttributeDomain.Vertex, SceneAttributeComponentType.Int32,
                1, 3, new byte[12]),
            new("ambiguous", "opaque", SceneAttributeDomain.Vertex, SceneAttributeComponentType.UInt8,
                4, 3, new byte[] { 0, 10, 128, 64, 255, 64, 32, 128, 32, 200, 17, 255 }, true,
                space, SceneValueProvenance.Assumed)
        };
        return new ScenePrimitive("triangle", vertices, [2, 0, 1],
            colorEncoding: SceneColorEncoding.UnsignedByteNormalized,
            morphTargets:
            [
                new SceneMorphTarget("raised", [],
                    absolutePositions: vertices.Select(vertex => vertex.Position + new Vector3(0, 0, 0.25f)))
            ],
            extrasJson: "{\"_source_private\":true}",
            tangents: new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, -1), 3)),
            additionalTextureCoordinates:
            [
                new SceneTextureCoordinates([new Vector2(2, 3), new Vector2(4, 5), new Vector2(6, 7)],
                    TestContext.Current.CancellationToken)
            ])
        {
            Faces = new SceneFaceList([3], [2, 0, 1]), PointIndices = new ScenePointIndices(3, [0, 1, 2]),
            Attributes = attributes,
            PrimaryColorAttributeIndex = primary,
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
    }

    /// <summary>
    ///     Places the supplied primitive in a minimal reusable mesh and scene without material or application
    ///     dependencies.
    /// </summary>
    /// <param name="primitive">The source or derived triangle.</param>
    /// <returns>A complete indexed document suitable for structural or strict validation.</returns>
    private static ModelDocument Document(ScenePrimitive primitive)
    {
        return new ModelDocument("synthetic", "composed primitive", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])]);
    }
}
