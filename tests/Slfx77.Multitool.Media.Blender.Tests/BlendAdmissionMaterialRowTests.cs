using System.Numerics;
using System.Reflection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     One synthetic test per material row of the Blender admission (plan §1.9): layers, blend, alpha test, depth,
///     stencil, lighting.
/// </summary>
public sealed class BlendAdmissionMaterialRowTests
{
    private static readonly string[] BlendInputNames =
        ["Zero", "SourceColor", "DestinationColor", "SourceAlpha", "DestinationAlpha", "SourceAlphaSaturate"];

    /// <summary>Unused resource identity remains metadata and does not certify an invented material binding.</summary>
    [Fact]
    public async Task UnusedMaterialHasPersistentSourceMetadata()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendSourceCarrierTests.Document());
        var rows = plan.Fidelity.Rows.Where(row => row.ReasonCode == BlendReasonCodes.MaterialSourceCarrier).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row => Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome));
        Assert.Contains(rows, row => row.Target == new SceneElementRef(SceneElementKind.Material, 1));
    }

    /// <summary>
    ///     Every layer role has an explicit row, including converted transmission/clearcoat and unwired
    ///     parallax/environment roles.
    /// </summary>
    [Theory]
    [InlineData(SceneTextureLayerRole.BaseColor, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Normal, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Specular, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.SpecularColor, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Glow, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Parallax, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneTextureLayerRole.Environment, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneTextureLayerRole.EnvironmentMask, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneTextureLayerRole.Detail, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Dark, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Decal, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.LightMap, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Occlusion, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.MetallicRoughness, ModelFidelityOutcome.Exact)]
    [InlineData(SceneTextureLayerRole.Transmission, ModelFidelityOutcome.Converted)]
    [InlineData(SceneTextureLayerRole.Clearcoat, ModelFidelityOutcome.Converted)]
    [InlineData(SceneTextureLayerRole.ClearcoatRoughness, ModelFidelityOutcome.Converted)]
    [InlineData(SceneTextureLayerRole.ClearcoatNormal, ModelFidelityOutcome.Converted)]
    public async Task EveryLayerRoleHasARow(SceneTextureLayerRole role, ModelFidelityOutcome expected)
    {
        Assert.Equal(18, Enum.GetValues<SceneTextureLayerRole>().Length);
        using var tree = new BlendTestTree();
        var material = BlendTestScenes.Layered("layered", BlendTestScenes.Layer(role));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(material));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "layers/0");
        BlendFidelityRows.Expect(row, expected);
    }

    /// <summary>A detail layer on a second UV set stays exact (mix chain on that UV map).</summary>
    [Fact]
    public async Task LayersOnAnotherUvSetAreExact()
    {
        using var tree = new BlendTestTree();
        var material = BlendTestScenes.Layered("layered", BlendTestScenes.Layer(SceneTextureLayerRole.BaseColor),
            BlendTestScenes.Layer(SceneTextureLayerRole.Detail, 1));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(material, 1));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "layers/1"),
            ModelFidelityOutcome.Exact);
    }

    /// <summary>
    ///     The eleven measured FNV blend pairs, built as BMT's NIF reader builds them (clamped), take their display
    ///     rows: the three exact pairs are Exact (blend-display-exact, error 0), the other eight Degraded
    ///     (blend-display-degraded) with the set-B pin of display_blend_constants.json as the observed error, within
    ///     0.01/255, and every Degraded row states the framebuffer model's provenance.
    /// </summary>
    [Theory]
    [InlineData("SRC_ALPHA", "INV_SRC_ALPHA", 14.1854)]
    [InlineData("SRC_ALPHA", "ONE", 13.1153)]
    [InlineData("ZERO", "SRC_COLOR", 4.1849)]
    [InlineData("ONE", "ONE", 13.1153)]
    [InlineData("ONE", "ZERO", 0d)]
    [InlineData("SRC_COLOR", "ONE", 13.1153)]
    [InlineData("ZERO", "INV_SRC_ALPHA", 4.1849)]
    [InlineData("SRC_COLOR", "SRC_COLOR", 15.9039)]
    [InlineData("SRC_ALPHA", "SRC_COLOR", 16.1405)]
    [InlineData("SRC_COLOR", "ZERO", 0d)]
    [InlineData("ZERO", "ZERO", 0d)]
    public async Task TheElevenFnvBlendPairsTakeTheirDisplayRows(string source, string destination, double pin255)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", source, destination, clamp: true)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend");
        Assert.NotNull(row.Bounds);
        Assert.InRange(row.Bounds!.ObservedError!.Value * 255, pin255 - 0.01, pin255 + 0.01);
        Assert.Contains("reverse-engineered for the Fallout: New Vegas PC runtime", row.Description,
            StringComparison.Ordinal);
        if (pin255 == 0)
        {
            BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact, "blend-display-exact");
            return;
        }

        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, "blend-display-degraded");
        Assert.Contains("not established for Xbox 360 or PS3", row.Description, StringComparison.Ordinal);
        Assert.Contains("0.05/255 margin", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     ONE/ONE clamped and unclamped take the same additive code and bound: the bound compares displayed values,
    ///     which a display clips to [0, 1] either way (display-blend CHALLENGE item 8). Only the text differs: the unclamped
    ///     row does not assert the clamping 8-bit target (review finding 7).
    /// </summary>
    [Fact]
    public async Task ClampFlagDoesNotChangeTheBlendRow()
    {
        using var tree = new BlendTestTree();
        var clamped = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "ONE", "ONE", clamp: true)));
        var unclamped = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "ONE", "ONE", clamp: false)));
        var clampedRow = BlendFidelityRows.Single(clamped, BlendFidelityRows.Material(), "blend");
        var unclampedRow = BlendFidelityRows.Single(unclamped, BlendFidelityRows.Material(), "blend");
        BlendFidelityRows.Expect(clampedRow, ModelFidelityOutcome.Degraded, "blend-display-degraded");
        Assert.Equal(clampedRow.ReasonCode, unclampedRow.ReasonCode);
        Assert.Equal(clampedRow.Bounds!.ObservedError, unclampedRow.Bounds!.ObservedError);
        Assert.Contains("declares an unclamped blend target", unclampedRow.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("declares an unclamped blend target", clampedRow.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Subtract and reverse-subtract share one class under the affine corner rule; Min and Max are non-affine and
    ///     degrade.
    /// </summary>
    [Fact]
    public async Task SubtractFamiliesShareAClassAndMinMaxAreNonAffine()
    {
        Assert.Equal(5, Enum.GetValues<SceneBlendOperation>().Length);
        using var tree = new BlendTestTree();
        var subtract = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", "ONE",
                SceneBlendOperation.Subtract)));
        var reverse = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", "ONE",
                SceneBlendOperation.ReverseSubtract)));
        var subtractRow = BlendFidelityRows.Single(subtract, BlendFidelityRows.Material(), "blend");
        var reverseRow = BlendFidelityRows.Single(reverse, BlendFidelityRows.Material(), "blend");
        Assert.Equal(subtractRow.Outcome, reverseRow.Outcome);
        Assert.Equal(subtractRow.ReasonCode, reverseRow.ReasonCode);
        foreach (var operation in new[] { SceneBlendOperation.Min, SceneBlendOperation.Max })
        {
            var plan = await BlendTestWriter.PlanAsync(tree,
                BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "ONE", "ONE", operation)));
            BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend"),
                ModelFidelityOutcome.Degraded, "blend-nonaffine");
        }
    }

    /// <summary>A term that reads destination alpha, including alpha-saturate, has no plan-time error and degrades.</summary>
    [Theory]
    [InlineData("DST_ALPHA")]
    [InlineData("INV_DST_ALPHA")]
    [InlineData("SRC_ALPHA_SATURATE")]
    public async Task DestinationAlphaTermsAreDegraded(string destination)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", destination)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend"),
            ModelFidelityOutcome.Degraded, "blend-destination-alpha");
    }

    /// <summary>Every blend input value is exercised by the rows above; this pins the enum so a new input cannot go untested.</summary>
    [Fact]
    public void EveryBlendInputIsCoveredByARowTest()
    {
        Assert.Equal(BlendInputNames, Enum.GetNames<SceneBlendInput>());
    }

    /// <summary>Disabled blending is opaque and exact regardless of the retained equations.</summary>
    [Fact]
    public async Task DisabledBlendIsOpaqueAndExact()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", "INV_SRC_ALPHA",
                enabled: false)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact, "blend-disabled");
    }

    /// <summary>Every compare function is an exact Math compare on the undivided reference.</summary>
    [Theory]
    [InlineData(SceneCompareFunction.Never)]
    [InlineData(SceneCompareFunction.Less)]
    [InlineData(SceneCompareFunction.Equal)]
    [InlineData(SceneCompareFunction.LessEqual)]
    [InlineData(SceneCompareFunction.Greater)]
    [InlineData(SceneCompareFunction.NotEqual)]
    [InlineData(SceneCompareFunction.GreaterEqual)]
    [InlineData(SceneCompareFunction.Always)]
    public async Task EveryAlphaTestCompareIsExact(SceneCompareFunction compare)
    {
        Assert.Equal(8, Enum.GetValues<SceneCompareFunction>().Length);
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(alphaTest: new SceneAlphaTest(compare, 128, 128));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("tested", state)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "alphaTest"),
            ModelFidelityOutcome.Exact);
    }

    /// <summary>View-depth adjustment is explicitly degraded independently of raw raster bias or output scale.</summary>
    [Fact]
    public async Task ViewDepthOffsetReportsUnrepresentedRendering()
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(viewDepthOffset: new SceneViewDepthOffset(.9984, -.0016, -.00008));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("view-depth", state)),
            BlendTestWriter.Options(3));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "viewDepthOffset");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, BlendReasonCodes.ViewDepthOffsetUnrepresented);
        Assert.DoesNotContain(plan.Fidelity.Rows, item => item.FeatureId == "renderState/depth");
        Assert.Null(state.Depth);
    }

    /// <summary>Depth bias with draw order is approximated by a normal offset of exactly 0.0005 meters times the output scale.</summary>
    [Theory]
    [InlineData(1d)]
    [InlineData(3d)]
    public async Task DepthBiasIsApproximatedByTheScaledNormalOffset(double scale)
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(depth: new SceneDepthState(true, false, SceneCompareFunction.LessEqual, -1),
            drawOrder: new SceneDrawOrder(2, SceneDrawSort.BackToFront));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("decal", state)),
            BlendTestWriter.Options(scale));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "depth");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated);
        Assert.NotNull(row.Bounds);
        Assert.Equal("position", row.Bounds!.Domain);
        Assert.Equal("m", row.Bounds.Unit);
        Assert.Equal(0.0005 * scale, row.Bounds.MaximumError, 12);
        Assert.Equal(0.0005 * scale, row.Bounds.ObservedError!.Value, 12);
    }

    /// <summary>Depth testing switched off on ordinary geometry has no Blender equivalent and degrades.</summary>
    [Fact]
    public async Task DepthTestOffOnNonDecalGeometryIsDegraded()
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(depth: new SceneDepthState(false, true, SceneCompareFunction.LessEqual));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("nodepth", state)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "depth"),
            ModelFidelityOutcome.Degraded);
    }

    /// <summary>Stencil draw mode maps to backface culling (converted); a stencil test degrades.</summary>
    [Fact]
    public async Task StencilDrawModeIsConvertedAndStencilTestsDegrade()
    {
        using var tree = new BlendTestTree();
        var drawOnly = new SceneRenderState(stencil: new SceneStencilState(SceneStencilDrawMode.Both));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("stencil", drawOnly)));
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Material(), "stencil", ModelFidelityOutcome.Converted);

        var tested = new SceneRenderState(stencil: new SceneStencilState(SceneStencilDrawMode.Clockwise,
            new SceneStencilTest(SceneCompareFunction.Always, 1, 0xFF, 0xFF,
                passOperation: SceneStencilOperation.Replace)));
        var testedPlan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("stencil", tested)));
        Assert.Contains(BlendFidelityRows.Matching(testedPlan, BlendFidelityRows.Material(), "stencil"),
            row => row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Contains(BlendFidelityRows.Matching(testedPlan, BlendFidelityRows.Material(), "stencil"),
            row => row.Outcome == ModelFidelityOutcome.Converted);
    }

    /// <summary>View-angle opacity maps to a Layer Weight node exactly; emissive vertex color routes into emission exactly.</summary>
    [Fact]
    public async Task ViewAngleAndVertexColorRoutingAreExact()
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(viewAngleOpacity: new SceneViewAngleOpacity(0, 1, 0, 1),
            vertexColorUse: new SceneVertexColorUse(SceneVertexColorSource.Emissive, SceneVertexLightingMode.Emissive,
                Vector4.One));
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(BlendTestScenes.WithState("angle", state)));
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Material(), "view", ModelFidelityOutcome.Exact);
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Material(), "vertex", ModelFidelityOutcome.Exact);
    }

    /// <summary>
    ///     The lighting model is one document row: metallic-roughness exact, Lambert converted, the specular models
    ///     degraded.
    /// </summary>
    [Theory]
    [InlineData(SceneLightingModel.MetallicRoughness, ModelFidelityOutcome.Exact)]
    [InlineData(SceneLightingModel.Lambert, ModelFidelityOutcome.Converted)]
    [InlineData(SceneLightingModel.BlinnPhong, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneLightingModel.Phong, ModelFidelityOutcome.Degraded)]
    public async Task LightingModelIsOneDocumentRow(SceneLightingModel model, ModelFidelityOutcome expected)
    {
        Assert.Equal(4, Enum.GetValues<SceneLightingModel>().Length);
        using var tree = new BlendTestTree();
        var first = SceneMaterial.FromSource("lit-a", BlendTestScenes.Source(model, false));
        var second = SceneMaterial.FromSource("lit-b", BlendTestScenes.Source(model, false));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterials(first, second));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Document, "lighting");
        BlendFidelityRows.Expect(row, expected);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(), "lighting"));
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(1), "lighting"));
    }

    /// <summary>Source material scalars are carried verbatim as metadata on a materials/i/source row.</summary>
    [Fact]
    public async Task SourceMaterialValuesAreCarriedAsMetadata()
    {
        using var tree = new BlendTestTree();
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.BlinnPhong,
            ambientColor: new Vector3(0.2f),
            specularColor: new Vector3(0.5f), glossiness: 20, emissiveColor: new Vector3(0.1f), emissiveMultiplier: 2);
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.WithMaterial(SceneMaterial.FromSource("gamebryo", source)));
        BlendFidelityRows.Expect(Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Material()),
                candidate => candidate.FeatureId == "source"),
            ModelFidelityOutcome.Metadata);
    }

    /// <summary>The reason codes the plan names exist as constants with exactly those spellings.</summary>
    [Fact]
    public void PlannedReasonCodesAreDeclaredConstants()
    {
        var constants = typeof(BlendReasonCodes)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var code in new[]
                 {
                     "blender-not-located", "color-encoding", "blend-display-exact", "blend-display-approximated",
                     "blend-display-degraded", "blend-display-lit", "blend-lit-fallback", "blend-nonaffine",
                     "blend-destination-alpha",
                     "billboard-constraint", "image-missing"
                 })
        {
            Assert.Contains(code, constants);
        }

        // the same-space codes are retired: no render-state blend row is judged by same-space algebra any more
        Assert.DoesNotContain("blend-graph", constants);
        Assert.DoesNotContain("blend-out-of-bound", constants);
        Assert.Contains(constants, code => code.StartsWith("later-cut(", StringComparison.Ordinal));
    }
}
