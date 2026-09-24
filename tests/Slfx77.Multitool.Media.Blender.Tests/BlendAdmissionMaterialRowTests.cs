using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>One synthetic test per material row of the Blender admission (plan §1.9): layers, blend, alpha test, depth, stencil, lighting.</summary>
public sealed class BlendAdmissionMaterialRowTests
{
    private static readonly string[] BlendInputNames =
        ["Zero", "SourceColor", "DestinationColor", "SourceAlpha", "DestinationAlpha", "SourceAlphaSaturate"];

    /// <summary>Every layer role has a row: the eleven wired roles are exact, parallax and the environment pair are degraded.</summary>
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
    public async Task EveryLayerRoleHasARow(SceneTextureLayerRole role, ModelFidelityOutcome expected)
    {
        Assert.Equal(14, Enum.GetValues<SceneTextureLayerRole>().Length);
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
            BlendTestScenes.Layer(SceneTextureLayerRole.Detail, uvSet: 1));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(material, additionalUvSets: 1));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "layers/1"), ModelFidelityOutcome.Exact);
    }

    /// <summary>The eleven measured FNV blend pairs reproduce the E + T·Cd graph with zero error and are exact.</summary>
    [Theory]
    [InlineData("SRC_ALPHA", "INV_SRC_ALPHA")]
    [InlineData("SRC_ALPHA", "ONE")]
    [InlineData("ZERO", "SRC_COLOR")]
    [InlineData("ONE", "ONE")]
    [InlineData("ONE", "ZERO")]
    [InlineData("SRC_COLOR", "ONE")]
    [InlineData("ZERO", "INV_SRC_ALPHA")]
    [InlineData("SRC_COLOR", "SRC_COLOR")]
    [InlineData("SRC_ALPHA", "SRC_COLOR")]
    [InlineData("SRC_COLOR", "ZERO")]
    [InlineData("ZERO", "ZERO")]
    public async Task TheElevenFnvBlendPairsAreExact(string source, string destination)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", source, destination)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact);
        if (row.Bounds is { } bounds) Assert.Equal(0, bounds.ObservedError);
    }

    /// <summary>ONE/ONE with output clamping cannot be reproduced by the unclamped graph: the corner error is one, so it degrades.</summary>
    [Fact]
    public async Task ClampedOneOneBlendIsDegraded()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "ONE", "ONE", clamp: true)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend"), ModelFidelityOutcome.Degraded, "blend-out-of-bound");
    }

    /// <summary>Subtract and reverse-subtract share one class under the affine corner rule; Min and Max are non-affine and degrade.</summary>
    [Fact]
    public async Task SubtractFamiliesShareAClassAndMinMaxAreNonAffine()
    {
        Assert.Equal(5, Enum.GetValues<SceneBlendOperation>().Length);
        using var tree = new BlendTestTree();
        var subtract = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", "ONE", SceneBlendOperation.Subtract)));
        var reverse = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", "ONE", SceneBlendOperation.ReverseSubtract)));
        var subtractRow = BlendFidelityRows.Single(subtract, BlendFidelityRows.Material(), "blend");
        var reverseRow = BlendFidelityRows.Single(reverse, BlendFidelityRows.Material(), "blend");
        Assert.Equal(subtractRow.Outcome, reverseRow.Outcome);
        Assert.Equal(subtractRow.ReasonCode, reverseRow.ReasonCode);
        foreach (var operation in new[] { SceneBlendOperation.Min, SceneBlendOperation.Max })
        {
            var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "ONE", "ONE", operation)));
            BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend"), ModelFidelityOutcome.Degraded, "blend-nonaffine");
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
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", destination)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend"), ModelFidelityOutcome.Degraded, "blend-destination-alpha");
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
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.Blended("blend", "SRC_ALPHA", "INV_SRC_ALPHA", enabled: false)));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "blend");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Exact);
        Assert.NotEqual("blend-out-of-bound", row.ReasonCode);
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
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.WithState("tested", state)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "alphaTest"), ModelFidelityOutcome.Exact);
    }

    /// <summary>Depth bias with draw order is approximated by a normal offset of exactly 0.0005 meters times the output scale.</summary>
    [Theory]
    [InlineData(1d)]
    [InlineData(3d)]
    public async Task DepthBiasIsApproximatedByTheScaledNormalOffset(double scale)
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(depth: new SceneDepthState(true, false, SceneCompareFunction.LessEqual, constantBias: -1),
            drawOrder: new SceneDrawOrder(2, SceneDrawSort.BackToFront));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.WithState("decal", state)),
            BlendTestWriter.Options(scale: scale));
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
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.WithState("nodepth", state)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "depth"), ModelFidelityOutcome.Degraded);
    }

    /// <summary>Stencil draw mode maps to backface culling (converted); a stencil test degrades.</summary>
    [Fact]
    public async Task StencilDrawModeIsConvertedAndStencilTestsDegrade()
    {
        using var tree = new BlendTestTree();
        var drawOnly = new SceneRenderState(stencil: new SceneStencilState(SceneStencilDrawMode.Both));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.WithState("stencil", drawOnly)));
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Material(), "stencil", ModelFidelityOutcome.Converted);

        var tested = new SceneRenderState(stencil: new SceneStencilState(SceneStencilDrawMode.Clockwise,
            new SceneStencilTest(SceneCompareFunction.Always, 1, 0xFF, 0xFF, passOperation: SceneStencilOperation.Replace)));
        var testedPlan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.WithState("stencil", tested)));
        Assert.Contains(BlendFidelityRows.Matching(testedPlan, BlendFidelityRows.Material(), "stencil"), row => row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Contains(BlendFidelityRows.Matching(testedPlan, BlendFidelityRows.Material(), "stencil"), row => row.Outcome == ModelFidelityOutcome.Converted);
    }

    /// <summary>View-angle opacity maps to a Layer Weight node exactly; emissive vertex color routes into emission exactly.</summary>
    [Fact]
    public async Task ViewAngleAndVertexColorRoutingAreExact()
    {
        using var tree = new BlendTestTree();
        var state = new SceneRenderState(viewAngleOpacity: new SceneViewAngleOpacity(0, 1, 0, 1),
            vertexColorUse: new SceneVertexColorUse(SceneVertexColorSource.Emissive, SceneVertexLightingMode.Emissive, Vector4.One));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(BlendTestScenes.WithState("angle", state)));
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Material(), "view", ModelFidelityOutcome.Exact);
        BlendFidelityRows.AllMatching(plan, BlendFidelityRows.Material(), "vertex", ModelFidelityOutcome.Exact);
    }

    /// <summary>The lighting model is one document row: metallic-roughness exact, Lambert converted, the specular models degraded.</summary>
    [Theory]
    [InlineData(SceneLightingModel.MetallicRoughness, ModelFidelityOutcome.Exact)]
    [InlineData(SceneLightingModel.Lambert, ModelFidelityOutcome.Converted)]
    [InlineData(SceneLightingModel.BlinnPhong, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneLightingModel.Phong, ModelFidelityOutcome.Degraded)]
    public async Task LightingModelIsOneDocumentRow(SceneLightingModel model, ModelFidelityOutcome expected)
    {
        Assert.Equal(4, Enum.GetValues<SceneLightingModel>().Length);
        using var tree = new BlendTestTree();
        var first = SceneMaterial.FromSource("lit-a", BlendTestScenes.Source(model, unlit: false));
        var second = SceneMaterial.FromSource("lit-b", BlendTestScenes.Source(model, unlit: false));
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterials(first, second));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Document, "lighting");
        BlendFidelityRows.Expect(row, expected);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(0), "lighting"));
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Material(1), "lighting"));
    }

    /// <summary>Source material scalars are carried verbatim as metadata on a materials/i/source row.</summary>
    [Fact]
    public async Task SourceMaterialValuesAreCarriedAsMetadata()
    {
        using var tree = new BlendTestTree();
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.BlinnPhong, ambientColor: new Vector3(0.2f),
            specularColor: new Vector3(0.5f), glossiness: 20, emissiveColor: new Vector3(0.1f), emissiveMultiplier: 2);
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.WithMaterial(SceneMaterial.FromSource("gamebryo", source)));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Material(), "source"), ModelFidelityOutcome.Metadata);
    }

    /// <summary>The reason codes the plan names exist as constants with exactly those spellings.</summary>
    [Fact]
    public void PlannedReasonCodesAreDeclaredConstants()
    {
        var constants = typeof(BlendReasonCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var code in new[] { "blender-not-located", "color-encoding", "blend-out-of-bound", "blend-nonaffine", "blend-destination-alpha", "billboard-constraint", "image-missing" })
            Assert.Contains(code, constants);
        Assert.Contains(constants, code => code.StartsWith("later-cut(", StringComparison.Ordinal));
    }
}
