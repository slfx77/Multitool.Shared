// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that a material whose vertex alpha is declared not to be opacity is admitted only under the writer's
///     coordinated promise, and that the coordinated primitive path writes COLOR_0 alpha as one with a reported row while
///     keeping RGB, so glTF cannot turn a non-opacity alpha into coverage.
/// </summary>
/// <remarks>
///     Two gate-2 grass samples (TallGrass) store a wind weight in vertex alpha under an alpha-tested material. glTF
///     multiplies COLOR_0 alpha into base-color alpha, so writing it unchanged would cut the grass away.
/// </remarks>
public sealed class ModelGltfNonOpacityVertexAlphaTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);
    private static readonly byte[] Rgba = [200, 100, 50, 0, 10, 20, 30, 31, 255, 128, 64, 255];

    /// <summary>
    ///     The material is admitted with an RGB-only modulation row only when the caller promises unit COLOR_0 alpha.
    ///     Controls: the ordinary plan and the promise-free writer overload keep refusing. The writer itself plans with
    ///     the promise and lowers with the matching primitive overload (<c>ModelGlbCoordinatedLoweringTests</c>).
    /// </summary>
    [Fact]
    public void MaterialIsAdmittedOnlyUnderTheVertexAlphaPromise()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(Use(false));

        var promised = ModelGltfMaterials.PlanForWriter(document, 0, true, token);
        var ordinary = ModelGltfMaterials.Plan(document, 0, token);
        var promiseFree = ModelGltfMaterials.PlanForWriter(document, 0, token);

        Assert.True(promised.IsSupported, string.Join(" ", promised.Limitations.Select(row => row.Description)));
        var row = Assert.Single(promised.Fidelity, value => value.FeatureId == "render-state/vertex-color-use");
        Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
        Assert.Equal("material.vertex-color-rgb-modulation", row.ReasonCode);
        Assert.Equal(SceneAlphaMode.Mask, promised.PortableMaterial.AlphaMode);
        foreach (var refused in new[] { ordinary, promiseFree })
        {
            Assert.Equal("material.vertex-color-routing-unavailable",
                Assert.Single(refused.Limitations).ReasonCode);
        }

        Assert.True(ModelGltfMaterials.WritesUnitVertexAlpha(document, 0));
        Assert.False(ModelGltfMaterials.WritesUnitVertexAlpha(document, null));
    }

    /// <summary>
    ///     Routing that differs in any other way stays blocking even under the promise: emissive vertex RGB, emissive-only
    ///     lighting, and nonunit neutral scaling.
    /// </summary>
    /// <param name="caseId">The independent neighboring routing.</param>
    [Theory]
    [InlineData("emissive-source")]
    [InlineData("emissive-lighting")]
    [InlineData("scaled")]
    public void OtherVertexColorRoutingStillRefuses(string caseId)
    {
        var use = caseId switch
        {
            "emissive-source" => new SceneVertexColorUse(SceneVertexColorSource.Emissive,
                SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, false),
            "emissive-lighting" => new SceneVertexColorUse(SceneVertexColorSource.AmbientDiffuse,
                SceneVertexLightingMode.Emissive, Vector4.One, false),
            "scaled" => new SceneVertexColorUse(SceneVertexColorSource.AmbientDiffuse,
                SceneVertexLightingMode.EmissiveAmbientDiffuse, new Vector4(2, 2, 2, 1), false),
            _ => throw new ArgumentOutOfRangeException(nameof(caseId))
        };
        var document = Document(use);

        var plan = ModelGltfMaterials.PlanForWriter(document, 0, true, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Equal("material.vertex-color-routing-unavailable", Assert.Single(plan.Limitations).ReasonCode);
        Assert.False(ModelGltfMaterials.WritesUnitVertexAlpha(document, 0));
    }

    /// <summary>
    ///     The coordinated primitive path writes alpha one, keeps RGB from the ordinary path, and reports the replaced
    ///     count as Dropped in both plan and application. Control: the material-unaware path keeps the stored alpha.
    /// </summary>
    [Fact]
    public void CoordinatedPrimitiveWritesUnitAlphaAndKeepsRgb()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive();
        var document = Document(Use(false), source);

        var planned = ModelGltfPrimitives.PlanDetailed(document, source, Target, 1, false, null, token);
        var applied = ModelGltfPrimitives.Apply(document, source, Target, 1, false, null, token);
        var unaware = ModelGltfPrimitives.Apply(source, Target, 1, token);

        Assert.True(planned.IsSupported, planned.Limitation);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        var row = Assert.Single(applied.Fidelity, value => value.FeatureId == ModelGltfPrimitives.VertexAlphaFeatureId);
        Assert.Equal(Target, row.Target);
        Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome);
        Assert.Equal("colors.non-opacity-alpha-omitted", row.ReasonCode);
        Assert.Contains("2 of 3 vertices", row.Description, StringComparison.Ordinal);
        for (var vertex = 0; vertex < 3; vertex++)
        {
            var written = applied.Primitive.Vertices[vertex].Color;
            var ordinary = unaware.Primitive.Vertices[vertex].Color;
            Assert.Equal(1f, written.W);
            Assert.Equal(new Vector3(ordinary.X, ordinary.Y, ordinary.Z), new Vector3(written.X, written.Y, written.Z));
            Assert.Equal(Rgba[vertex * 4 + 3] / 255f, ordinary.W);
        }

        Assert.DoesNotContain(unaware.Fidelity, value => value.FeatureId == ModelGltfPrimitives.VertexAlphaFeatureId);
    }

    /// <summary>The serialized COLOR_0 accessor carries alpha one and the ordinary RGB.</summary>
    [Fact]
    public void SerializedColorAlphaIsOne()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive();
        var applied = ModelGltfPrimitives.Apply(Document(Use(false), source), source, Target, 1, false, null, token);
        var output = new ModelDocument("synthetic", "unit alpha", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [applied.Primitive])],
            [new SceneMaterial("lowered", Vector4.One, alphaMode: SceneAlphaMode.Mask, alphaCutoff: .5f)]);

        SceneValidation.Validate(output, token);
        var graph = SceneGltfBuilder.BuildForModelWriter(output, GltfExportIntent.Interchange, token);
        var colors = ModelRoot.ParseGLB(GltfExporter.Encode(graph, token)).LogicalMeshes[0].Primitives[0]
            .GetVertexAccessor("COLOR_0").AsVector4Array();

        Assert.Equal(3, colors.Count);
        Assert.All(colors, color => Assert.Equal(1f, color.W));
        Assert.Equal(applied.Primitive.Vertices.Select(vertex => vertex.Color), colors);
    }

    /// <summary>
    ///     A primitive whose alpha is already one gets an Exact row and unchanged colors, and a material whose vertex alpha
    ///     is opacity gets no row and keeps its alpha, so the replacement follows the material, not the data.
    /// </summary>
    [Fact]
    public void ReplacementFollowsTheMaterialDeclaration()
    {
        var token = TestContext.Current.CancellationToken;
        var opaqueAlpha = Primitive([200, 100, 50, 255, 10, 20, 30, 255, 255, 128, 64, 255]);
        var exact = ModelGltfPrimitives.Apply(Document(Use(false), opaqueAlpha), opaqueAlpha, Target, 1, false,
            null, token);
        var row = Assert.Single(exact.Fidelity, value => value.FeatureId == ModelGltfPrimitives.VertexAlphaFeatureId);
        Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);
        Assert.Equal("colors.non-opacity-alpha-unit", row.ReasonCode);
        Assert.Equal(ModelGltfPrimitives.Apply(opaqueAlpha, Target, 1, token).Primitive.Vertices,
            exact.Primitive.Vertices);

        var source = Primitive();
        var opacity = ModelGltfPrimitives.Apply(Document(Use(true), source), source, Target, 1, false, null, token);
        Assert.DoesNotContain(opacity.Fidelity, value => value.FeatureId == ModelGltfPrimitives.VertexAlphaFeatureId);
        Assert.Equal(Rgba[3] / 255f, opacity.Primitive.Vertices[0].Color.W);
    }

    /// <summary>
    ///     Legacy vertex colors without a primary stream are replaced the same way, because SceneGltfBuilder writes them
    ///     as COLOR_0 too.
    /// </summary>
    [Fact]
    public void LegacyVertexColorsAlsoReceiveUnitAlpha()
    {
        var token = TestContext.Current.CancellationToken;
        var legacy = new ScenePrimitive("legacy",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, new Vector4(.5f, .25f, .125f, .25f), Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);

        var applied = ModelGltfPrimitives.Apply(Document(Use(false), legacy), legacy, Target, 1, false, null, token);

        Assert.Equal(new Vector4(.5f, .25f, .125f, 1), applied.Primitive.Vertices[0].Color);
        Assert.Contains("1 of 3 vertices",
            Assert.Single(applied.Fidelity, value => value.FeatureId == ModelGltfPrimitives.VertexAlphaFeatureId)
                .Description, StringComparison.Ordinal);
    }

    /// <summary>Creates the alpha-tested lit material with the given vertex-color routing.</summary>
    /// <param name="use">The source vertex-color routing.</param>
    /// <returns>A source-form material whose portable fields follow Core's shared derivation.</returns>
    private static SceneMaterial Material(SceneVertexColorUse use)
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return SceneMaterial.FromSource("grass",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness),
            new SceneRenderState(new SceneBlendState(replace, replace, false),
                new SceneAlphaTest(SceneCompareFunction.Greater, 92 / 255d, 92), vertexColorUse: use));
    }

    /// <summary>Creates the TallGrass routing: ambient and diffuse RGB, every lighting term, unit scale.</summary>
    /// <param name="alphaIsOpacity">Whether vertex alpha affects opacity.</param>
    /// <returns>The routing declaration.</returns>
    private static SceneVertexColorUse Use(bool alphaIsOpacity)
    {
        return new SceneVertexColorUse(SceneVertexColorSource.AmbientDiffuse,
            SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, alphaIsOpacity);
    }

    /// <summary>Creates a triangle whose primary color stream is linear normalized RGBA bytes.</summary>
    /// <param name="rgba">Twelve bytes, RGBA for each of the three vertices.</param>
    /// <returns>A primitive using material 0 with an explicitly selected primary color stream.</returns>
    private static ScenePrimitive Primitive(byte[]? rgba = null)
    {
        var stream = new SceneAttributeStream("colors", "fixture.vertex-color", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, rgba ?? Rgba, true, SceneColorSpace.Linear,
            SceneValueProvenance.Authored);
        return new ScenePrimitive("grass",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0)
        {
            Attributes = [stream],
            PrimaryColorAttributeIndex = 0
        };
    }

    /// <summary>Creates a document whose only material uses the given routing.</summary>
    /// <param name="use">The source vertex-color routing.</param>
    /// <param name="primitive">The drawn primitive, or a fixture triangle.</param>
    /// <returns>A document with one source material and no images.</returns>
    private static ModelDocument Document(SceneVertexColorUse use, ScenePrimitive? primitive = null)
    {
        return new ModelDocument("synthetic", "vertex alpha", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive ?? Primitive()])], [Material(use)]);
    }
}
