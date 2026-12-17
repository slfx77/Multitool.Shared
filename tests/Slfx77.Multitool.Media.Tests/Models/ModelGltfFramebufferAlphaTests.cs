// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that a blend whose RGB equation is the portable Blend or Opaque algebra, and whose only difference from that
///     profile is the separate alpha-channel equation, is written with that mode and a non-blocking Degraded
///     framebuffer-alpha row, while every neighboring alpha refusal stays blocking.
/// </summary>
/// <remarks>
///     The NIF reader repeats the RGB factors in the alpha equation (SRC_ALPHA and INV_SRC_ALPHA for both, the Direct3D 9
///     default), while the portable Blend profile's alpha equation is ONE and INV_SRC_ALPHA; 75 gate-2 materials have this
///     shape. The RGB factors read source alpha only, so the alpha equation changes only the alpha stored in the
///     framebuffer.
/// </remarks>
public sealed class ModelGltfFramebufferAlphaTests
{
    private const long ImageBudget = 32L * 1024 * 1024;
    private static readonly Vector4 BaseFactor = new(.5f, .25f, .75f, .5f);

    /// <summary>
    ///     Over blending with the RGB factors repeated in the alpha equation becomes BLEND with an Exact RGB row and a
    ///     Degraded framebuffer-alpha row that does not block. Control: before this change the same material was refused
    ///     with material.alpha-lowering-unavailable, so the supported assertion fails on the old writer.
    /// </summary>
    [Fact]
    public void OverBlendWithRepeatedAlphaFactorsIsWrittenAsBlend()
    {
        var plan = ModelGltfMaterials.Plan(Document(Material(Over(), Over())), 0,
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations.Select(row => row.Description)));
        Assert.Equal(SceneAlphaMode.Blend, plan.PortableMaterial.AlphaMode);
        Assert.Null(plan.BlendPlan);
        var alpha = Row(plan.Fidelity, "material/alpha");
        Assert.Equal(ModelFidelityOutcome.Exact, alpha.Outcome);
        Assert.Equal("material.rgb-blend-retained", alpha.ReasonCode);
        Assert.Contains("portable Blend algebra", alpha.Description, StringComparison.Ordinal);
        var framebuffer = Row(plan.Fidelity, "render-state/framebuffer-alpha");
        Assert.Equal(ModelFidelityOutcome.Degraded, framebuffer.Outcome);
        Assert.Equal("material.framebuffer-alpha-unrepresented", framebuffer.ReasonCode);
        Assert.Contains("separate alpha equation does not match", framebuffer.Description, StringComparison.Ordinal);
        Assert.Contains("drawn RGB is unchanged", framebuffer.Description, StringComparison.Ordinal);
        Assert.Empty(plan.Limitations);
    }

    /// <summary>
    ///     Replacement RGB (ONE and ZERO) with a different alpha equation becomes OPAQUE, not BLEND: the mode follows the
    ///     recognized RGB algebra, which a wrong mapping to one fixed mode would fail.
    /// </summary>
    [Fact]
    public void ReplacementRgbWithAnotherAlphaEquationIsWrittenAsOpaque()
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var plan = ModelGltfMaterials.Plan(Document(Material(replace, Over())), 0,
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations.Select(row => row.Description)));
        Assert.Equal(SceneAlphaMode.Opaque, plan.PortableMaterial.AlphaMode);
        Assert.Equal("material.rgb-blend-retained", Row(plan.Fidelity, "material/alpha").ReasonCode);
        Assert.Contains("portable Opaque algebra", Row(plan.Fidelity, "material/alpha").Description,
            StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Degraded, Row(plan.Fidelity, "render-state/framebuffer-alpha").Outcome);
    }

    /// <summary>
    ///     A state that already matches the portable profile keeps the existing exact path and gains no framebuffer row,
    ///     so the new branch does not reclassify exact algebra.
    /// </summary>
    [Fact]
    public void ProfileAlphaEquationKeepsTheExactPath()
    {
        var profile = new SceneBlendEquation(SceneBlendTerm.One, InverseSourceAlpha());
        var plan = ModelGltfMaterials.Plan(Document(Material(Over(), profile)), 0,
            TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal(SceneAlphaMode.Blend, plan.PortableMaterial.AlphaMode);
        Assert.Equal("material.alpha-algebra-retained", Row(plan.Fidelity, "material/alpha").ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "render-state/framebuffer-alpha");
    }

    /// <summary>
    ///     Neighboring refusals stay blocking: changed RGB algebra, a simultaneous alpha test, differing final clamping, an
    ///     undeclared alpha test, and destination-alpha RGB factors.
    /// </summary>
    /// <param name="caseId">The independent neighboring input.</param>
    [Theory]
    [InlineData("min-rgb")]
    [InlineData("blend-and-test")]
    [InlineData("clamp-differs")]
    [InlineData("undeclared-test")]
    [InlineData("destination-alpha-rgb")]
    public void NeighboringAlphaRefusalsRemainBlocking(string caseId)
    {
        var plan = ModelGltfMaterials.Plan(Document(Neighbor(caseId)), 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        var refusal = Assert.Single(plan.Limitations, row => row.FeatureId == "material/alpha");
        Assert.Equal("material.alpha-lowering-unavailable", refusal.ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.ReasonCode == "material.rgb-blend-retained");
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "render-state/framebuffer-alpha");
    }

    /// <summary>Strict zero testing adds no source-over effect when a discarded sample cannot write depth or stencil.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void ZeroAlphaTestRequiresNoRasterWrites(bool writesDepth, bool testsStencil, bool supported)
    {
        var stencil = testsStencil ? new SceneStencilState(SceneStencilDrawMode.Both,
            new SceneStencilTest(SceneCompareFunction.Always, 0, 255, 255,
                passOperation: SceneStencilOperation.Replace)) : null;
        var state = new SceneRenderState(new SceneBlendState(Over(), Over()),
            new SceneAlphaTest(SceneCompareFunction.Greater, 0, 0),
            new SceneDepthState(true, writesDepth, SceneCompareFunction.LessEqual), stencil);
        var material = SceneMaterial.FromSource("zero-alpha",
            new SceneMaterialSource(BaseFactor, false, SceneLightingModel.MetallicRoughness), state);
        var plan = ModelGltfMaterials.Plan(Document(material), 0, TestContext.Current.CancellationToken);

        Assert.Equal(supported, plan.IsSupported);
        if (supported)
        {
            Assert.Equal(SceneAlphaMode.Blend, plan.PortableMaterial.AlphaMode);
            Assert.Equal("material.zero-alpha-test-redundant", Row(plan.Fidelity, "render-state/alpha-test").ReasonCode);
            Assert.Equal(ModelFidelityOutcome.Degraded, Row(plan.Fidelity, "render-state/framebuffer-alpha").Outcome);
            Assert.True(material.RenderState!.AlphaTest!.Enabled);
        }
        else
        {
            Assert.Contains(plan.Limitations, row => row.ReasonCode == "material.alpha-lowering-unavailable");
        }
    }

    /// <summary>
    ///     Through the actual writer admission and lowering, the material is written as BLEND with its factors and the
    ///     framebuffer row resolved, and the vertex colors are unchanged.
    /// </summary>
    [Fact]
    public void WriterAdmitsAndLowersTheRepeatedAlphaFactors()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(Material(Over(), Over()));
        var writer = new ModelGlbWriter(ImageBudget);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, ImageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var result = ModelGltfLowering.Apply(plan, ImageBudget, token);

        var output = Assert.Single(result.Document.Materials);
        Assert.Equal(SceneAlphaMode.Blend, output.AlphaMode);
        Assert.Equal(BaseFactor, output.BaseColor);
        Assert.Null(output.RenderState);
        Assert.Equal(0, output.TransmissionFactor);
        Assert.Equal(0, result.Fidelity.PendingCount);
        var framebuffer = Assert.Single(result.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                   row.FeatureId == "render-state/framebuffer-alpha");
        Assert.Equal(ModelFidelityOutcome.Degraded, framebuffer.Outcome);
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices, result.Document.Meshes[0].Primitives[0].Vertices);
    }

    /// <summary>Creates the exact neighboring state named by a test case.</summary>
    /// <param name="caseId">The test case identifier.</param>
    /// <returns>A source material whose alpha must remain blocking.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The case is undefined.</exception>
    private static SceneMaterial Neighbor(string caseId)
    {
        var disabled = new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false);
        return caseId switch
        {
            "min-rgb" => Material(
                new SceneBlendEquation(SourceAlpha(), InverseSourceAlpha(), SceneBlendOperation.Min), Over()),
            "blend-and-test" => Material(Over(), Over(),
                new SceneAlphaTest(SceneCompareFunction.Greater, 128 / 255d, 128)),
            "clamp-differs" => Material(Over(),
                new SceneBlendEquation(SceneBlendTerm.One, InverseSourceAlpha(), clamp: false)),
            "undeclared-test" => SceneMaterial.FromSource("undeclared",
                new SceneMaterialSource(BaseFactor, false, SceneLightingModel.MetallicRoughness),
                new SceneRenderState(new SceneBlendState(Over(), Over()))),
            "destination-alpha-rgb" => Material(
                new SceneBlendEquation(SourceAlpha(),
                    new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationAlpha)), Over(),
                disabled),
            _ => throw new ArgumentOutOfRangeException(nameof(caseId))
        };
    }

    /// <summary>Creates an untextured lit source material with exact blend and alpha-test declarations.</summary>
    /// <param name="color">The RGB blend equation.</param>
    /// <param name="alpha">The separate alpha-channel blend equation.</param>
    /// <param name="test">The alpha test, disabled when omitted.</param>
    /// <returns>A source-form material whose portable fields follow Core's shared derivation.</returns>
    private static SceneMaterial Material(SceneBlendEquation color, SceneBlendEquation alpha,
        SceneAlphaTest? test = null)
    {
        return SceneMaterial.FromSource("blend",
            new SceneMaterialSource(BaseFactor, false, SceneLightingModel.MetallicRoughness),
            new SceneRenderState(new SceneBlendState(color, alpha),
                test ?? new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false)));
    }

    /// <summary>Creates the SRC_ALPHA and INV_SRC_ALPHA over equation with final clamping.</summary>
    /// <returns>The source-over equation the NIF reader also repeats for alpha.</returns>
    private static SceneBlendEquation Over()
    {
        return new SceneBlendEquation(SourceAlpha(), InverseSourceAlpha());
    }

    /// <summary>Creates the SRC_ALPHA factor.</summary>
    /// <returns>A factor equal to source alpha in every component.</returns>
    private static SceneBlendTerm SourceAlpha()
    {
        return new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
    }

    /// <summary>Creates the INV_SRC_ALPHA factor.</summary>
    /// <returns>A factor equal to one minus source alpha in every component.</returns>
    private static SceneBlendTerm InverseSourceAlpha()
    {
        return new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);
    }

    /// <summary>Creates a drawn triangle in explicit meter units and glTF basis so coordinate normalization is neutral.</summary>
    /// <param name="material">The only material, used by the triangle.</param>
    /// <returns>An owned source document without images.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, new Vector4(1, .5f, .25f, .75f), Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        return new ModelDocument("fixture", "framebuffer alpha", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Selects one material-0 feature row, failing on omission or duplication.</summary>
    /// <param name="rows">The planned rows.</param>
    /// <param name="feature">The exact feature identifier.</param>
    /// <returns>The unique row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                                          row.FeatureId == feature);
    }
}
