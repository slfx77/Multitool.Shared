// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks explicit ignored-color lowering, source preservation and actual saved GLB color accessors.</summary>
public sealed class ModelGltfIgnoredVertexColorTests
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);
    private static readonly Vector4 BaseColor = new(128 / 255f, 0, 1, .75f);
    private static readonly byte[] Rgba = [200, 100, 50, 0, 10, 20, 30, 31, 255, 128, 64, 255];

    /// <summary>Only the coordinated writer may promise neutral colors; material-only callers remain refused.</summary>
    [Fact]
    public void AdmissionRequiresCoordinatedNeutralColors()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document(Ignore(), Primitive(true, SceneColorSpace.Linear));
        Assert.True(ModelGltfMaterials.PlanForWriter(document, 0, true, token).IsSupported);
        foreach (var plan in new[]
                 {
                     ModelGltfMaterials.Plan(document, 0, token),
                     ModelGltfMaterials.PlanForWriter(document, 0, token),
                     ModelGltfMaterials.PlanForWriter(document, 0, false, token)
                 })
        {
            Assert.Contains(plan.Limitations, row => row.ReasonCode == "material.vertex-color-routing-unavailable");
        }

        Assert.True(ModelGltfMaterials.WritesUnitVertexRgb(document, 0));
        Assert.False(ModelGltfMaterials.WritesUnitVertexRgb(document, null));
    }

    /// <summary>Restricted lighting, scaling and emissive routing retain their prior refusals.</summary>
    /// <param name="caseId">The independent neighboring declaration.</param>
    [Theory]
    [InlineData("lighting")]
    [InlineData("rgb-scale")]
    [InlineData("alpha-scale")]
    [InlineData("emissive")]
    public void OtherRoutingStillRefuses(string caseId)
    {
        var use = caseId switch
        {
            "lighting" => new SceneVertexColorUse(SceneVertexColorSource.Ignore,
                SceneVertexLightingMode.Emissive, Vector4.One, false),
            "rgb-scale" => new SceneVertexColorUse(SceneVertexColorSource.Ignore,
                SceneVertexLightingMode.EmissiveAmbientDiffuse, new Vector4(2, 1, 1, 1), false),
            "alpha-scale" => new SceneVertexColorUse(SceneVertexColorSource.Ignore,
                SceneVertexLightingMode.EmissiveAmbientDiffuse, new Vector4(1, 1, 1, .5f), false),
            "emissive" => new SceneVertexColorUse(SceneVertexColorSource.Emissive,
                SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, false),
            _ => throw new ArgumentOutOfRangeException(nameof(caseId))
        };
        var document = Document(use, Primitive(true, SceneColorSpace.Linear));
        var plan = ModelGltfMaterials.PlanForWriter(document, 0, true, TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, row => row.ReasonCode == "material.vertex-color-routing-unavailable");
        Assert.False(ModelGltfMaterials.WritesUnitVertexRgb(document, 0));
    }

    /// <summary>Saved COLOR_0 neutralizes ignored channels while retaining declared vertex opacity.</summary>
    /// <param name="primary">Whether colors are selected from an authored byte stream.</param>
    /// <param name="space">The declared primary stream transfer function.</param>
    [Theory]
    [InlineData(true, SceneColorSpace.Linear, false)]
    [InlineData(true, SceneColorSpace.Srgb, false)]
    [InlineData(false, SceneColorSpace.Linear, false)]
    [InlineData(true, SceneColorSpace.Srgb, true)]
    [InlineData(false, SceneColorSpace.Linear, true)]
    public async Task SavedGlbUsesNeutralColorAndReportsOriginalLoss(bool primary, SceneColorSpace space,
        bool vertexOpacity)
    {
        var token = TestContext.Current.CancellationToken;
        var primitive = Primitive(primary, space);
        var verticesBefore = primitive.Vertices.ToArray();
        var bytesBefore = primary ? primitive.Attributes[0].CopyContent() : null;
        var use = new SceneVertexColorUse(SceneVertexColorSource.Ignore,
            SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, vertexOpacity);
        var document = Document(use, primitive);
        Assert.Equal(!vertexOpacity, ModelGltfMaterials.WritesUnitVertexAlpha(document, 0));
        var plannedPrimitive = ModelGltfPrimitives.PlanDetailed(document, primitive, Target, 1, false, null, token);
        var appliedPrimitive = ModelGltfPrimitives.Apply(document, primitive, Target, 1, false, null, token);
        Assert.Equal(plannedPrimitive.Fidelity, appliedPrimitive.Fidelity);
        var omitted = Assert.Single(appliedPrimitive.Fidelity,
            row => row.FeatureId == ModelGltfPrimitives.IgnoredColorFeatureId);
        Assert.Equal(ModelFidelityOutcome.Dropped, omitted.Outcome);
        Assert.Equal(vertexOpacity ? "colors.ignored-rgb-omitted" : "colors.ignored-rgba-omitted", omitted.ReasonCode);
        Assert.Contains("3 of 3", omitted.Description, StringComparison.Ordinal);

        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(document, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var output = Path.Combine(Path.GetTempPath(), "mt-ignored-colors-" + Guid.NewGuid().ToString("N") + ".glb");
        try
        {
            var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            Assert.Equal(0, result.Fidelity.PendingCount);
            var graph = ModelRoot.Load(output);
            var colors = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives)
                .GetVertexAccessor("COLOR_0").AsVector4Array();
            Assert.Equal(3, colors.Count);
            var originalAlpha = primary ? new[] { 0f, 31 / 255f, 1f } : verticesBefore.Select(v => v.Color.W).ToArray();
            for (var index = 0; index < colors.Count; index++)
            {
                Assert.Equal(new Vector4(1f, 1f, 1f, vertexOpacity ? originalAlpha[index] : 1f), colors[index]);
            }
            Assert.Equal(BaseColor, Assert.Single(graph.LogicalMaterials).FindChannel("BaseColor")!.Value.Color);
            Assert.Contains(result.Fidelity.Rows, row => row.Target == Target &&
                                                         row.FeatureId == ModelGltfPrimitives.IgnoredColorFeatureId &&
                                                         row.Outcome == ModelFidelityOutcome.Dropped);
            if (primary)
            {
                Assert.Contains(result.Fidelity.Rows, row => row.Target == Target &&
                                                             row.FeatureId == ModelGltfVertexColors.ShadingFeatureId &&
                                                             row.ReasonCode == "colors.shading-ignored" &&
                                                             row.Outcome == ModelFidelityOutcome.Exact);
            }
        }
        finally
        {
            File.Delete(output);
        }

        Assert.Equal(verticesBefore, primitive.Vertices);
        if (primary)
        {
            Assert.Equal(bytesBefore, primitive.Attributes[0].CopyContent());
        }

        Assert.Equal(SceneVertexColorSource.Ignore, document.Materials[0].RenderState!.VertexColorUse!.Source);
        var unaware = ModelGltfPrimitives.Apply(primitive, Target, 1, token);
        Assert.Contains(unaware.Primitive.Vertices, vertex => vertex.Color != Vector4.One);
    }

    /// <summary>Already neutral legacy colors have an Exact row rather than a false loss claim.</summary>
    [Fact]
    public void AlreadyNeutralColorsRemainExact()
    {
        var source = Primitive(false, SceneColorSpace.Linear);
        var neutral = new ScenePrimitive("neutral",
            source.Vertices.Select(vertex => vertex with { Color = Vector4.One }),
            source.Indices, 0);
        var result = ModelGltfPrimitives.Apply(Document(Ignore(), neutral), neutral, Target, 1, false, null,
            TestContext.Current.CancellationToken);
        var row = Assert.Single(result.Fidelity, value => value.FeatureId == ModelGltfPrimitives.IgnoredColorFeatureId);
        Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);
        Assert.Equal("colors.ignored-rgba-unit", row.ReasonCode);
        Assert.Equal(neutral.Vertices, result.Primitive.Vertices);
    }

    /// <summary>Ignoring colors does not bypass the existing unknown-transfer storage refusal.</summary>
    [Fact]
    public void UnsupportedPrimaryStorageRemainsRefused()
    {
        var source = Primitive(true, SceneColorSpace.Unknown);
        var document = Document(Ignore(), source);
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfPrimitives.PlanDetailed(document, source, Target, 1, false, null, token);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity, row => row.ReasonCode == "colors.space-unknown");
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfPrimitives.Apply(document, source, Target, 1, false, null, token));
    }

    /// <summary>Creates precisely the ignored-RGBA routing admitted for coordinated output.</summary>
    /// <returns>Unit scale and ordinary lighting with no vertex alpha contribution.</returns>
    private static SceneVertexColorUse Ignore()
    {
        return new(SceneVertexColorSource.Ignore,
            SceneVertexLightingMode.EmissiveAmbientDiffuse, Vector4.One, false);
    }

    /// <summary>Creates one triangle, with primary colors or nonwhite legacy colors.</summary>
    /// <param name="primary">Whether the retained byte stream is explicitly selected.</param>
    /// <param name="space">The primary stream's known transfer function.</param>
    /// <returns>A primitive with material zero and independent immutable source buffers.</returns>
    private static ScenePrimitive Primitive(bool primary, SceneColorSpace space)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, new Vector4(.5f, .25f, .125f, 0), Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, new Vector4(.1f, .2f, .3f, .4f), Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, new Vector4(1, .5f, .25f, 1), Vector2.UnitY)
        ];
        if (!primary)
        {
            return new ScenePrimitive("ignored", vertices, [0, 1, 2], 0);
        }

        return new ScenePrimitive("ignored", vertices, [0, 1, 2], 0)
        {
            Attributes =
            [
                new SceneAttributeStream("colors", "fixture.vertex-color", SceneAttributeDomain.Vertex,
                    SceneAttributeComponentType.UInt8, 4, 3, Rgba, true, space, SceneValueProvenance.Authored)
            ],
            PrimaryColorAttributeIndex = 0
        };
    }

    /// <summary>Creates a source-form material and a document in the glTF basis, without external images.</summary>
    /// <param name="use">The independent authored vertex-color routing.</param>
    /// <param name="primitive">The only drawn primitive.</param>
    /// <returns>A bounded source document with explicit meter units.</returns>
    private static ModelDocument Document(SceneVertexColorUse use, ScenePrimitive primitive)
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var material = SceneMaterial.FromSource("constant",
            new SceneMaterialSource(BaseColor, false, SceneLightingModel.MetallicRoughness),
            new SceneRenderState(new SceneBlendState(replace, replace, false),
                new SceneAlphaTest(SceneCompareFunction.Greater, 92 / 255d, 92), vertexColorUse: use));
        return new ModelDocument("fixture", "ignored vertex colors", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material], units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
