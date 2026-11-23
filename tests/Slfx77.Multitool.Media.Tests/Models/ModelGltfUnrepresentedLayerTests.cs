// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that environment, environment-mask and parallax layers, which have no ordinary glTF material field, are
///     omitted with named Degraded rows instead of refusing the material, that their images are never planned, and that
///     light maps and layer stacks still refuse.
/// </summary>
/// <remarks>
///     The design rules these roles Degraded (Slot 3 parallax, Slots 4 and 5 environment cube and mask), with the cube
///     named by SHA-256 in the row. The gate-2 census has 73 environment, 59 environment-mask and 3 parallax layers.
/// </remarks>
public sealed class ModelGltfUnrepresentedLayerTests
{
    private const long ImageBudget = 32L * 1024 * 1024;
    private static readonly byte[] CubeBytes = [1, 2, 3, 4, 5, 6, 7, 8];

    /// <summary>
    ///     Each omitted role gets its own non-blocking Degraded row naming its image, the cube row carries the cube's
    ///     declaration and SHA-256, and the base binding is unchanged. Control: the old writer blocked each of these
    ///     layers with material.source-lowering-unavailable, so the supported assertion fails there.
    /// </summary>
    [Fact]
    public void EnvironmentMaskAndParallaxLayersAreReportedWithoutBlocking()
    {
        var source = Document([
            Layer(SceneTextureLayerRole.BaseColor, 0), Layer(SceneTextureLayerRole.Environment, 1),
            Layer(SceneTextureLayerRole.EnvironmentMask, 2), Layer(SceneTextureLayerRole.Parallax, 3)
        ]);

        var plan = ModelGltfMaterials.Plan(source, 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations.Select(row => row.Description)));
        var environment = Row(plan.Fidelity, "material/source/layers/1");
        Assert.Equal(ModelFidelityOutcome.Degraded, environment.Outcome);
        Assert.Equal("material.environment-unrepresented", environment.ReasonCode);
        Assert.Contains("'cube' (cube map, original SHA-256 " + source.Images[1].Source!.Original!.Sha256 + ")",
            environment.Description, StringComparison.Ordinal);
        Assert.Contains("reflection term is not reproduced", environment.Description, StringComparison.Ordinal);
        var mask = Row(plan.Fidelity, "material/source/layers/2");
        Assert.Equal(ModelFidelityOutcome.Degraded, mask.Outcome);
        Assert.Equal("material.environment-mask-unrepresented", mask.ReasonCode);
        Assert.Contains("'mask'", mask.Description, StringComparison.Ordinal);
        var parallax = Row(plan.Fidelity, "material/source/layers/3");
        Assert.Equal(ModelFidelityOutcome.Degraded, parallax.Outcome);
        Assert.Equal("material.parallax-unrepresented", parallax.ReasonCode);
        Assert.Contains("unshifted texture coordinates", parallax.Description, StringComparison.Ordinal);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(plan.Fidelity, "material/source/layers/0").Outcome);
        Assert.Equal(new SceneTextureBinding(0, 0), plan.PortableMaterial.Texture);
        Assert.Null(plan.PortableMaterial.NormalTexture);
        Assert.Null(plan.PortableMaterial.EmissiveTexture);
        Assert.DoesNotContain(plan.Fidelity, row => row.ReasonCode == "material.source-lowering-unavailable");
    }

    /// <summary>
    ///     Light maps share Core's no-field issue but change the drawn base color, so they keep blocking, and a detail
    ///     layer beside an environment layer keeps blocking as a layer stack.
    /// </summary>
    /// <param name="role">The neighboring role that must still refuse.</param>
    /// <param name="reason">The refusal reason it must keep.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.LightMap, "material.source-lowering-unavailable")]
    [InlineData(SceneTextureLayerRole.Detail, "material.source-lowering-unavailable")]
    public void NeighboringRolesStillRefuse(SceneTextureLayerRole role, string reason)
    {
        var plan = ModelGltfMaterials.Plan(Document([
            Layer(SceneTextureLayerRole.BaseColor, 0),
            Layer(SceneTextureLayerRole.Environment, 1), Layer(role, 2)
        ]), 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        var refusal = Assert.Single(plan.Limitations, row => row.FeatureId == "material/source/layers/2");
        Assert.Equal(reason, refusal.ReasonCode);
        Assert.Equal("material.environment-unrepresented",
            Row(plan.Fidelity, "material/source/layers/1").ReasonCode);
    }

    /// <summary>
    ///     Through the writer, the undrawn cube is never planned, prepared or embedded: only the base image becomes output.
    ///     Control: binding the same cube as the base color is refused because a cube is not one two-dimensional surface,
    ///     so the cube's absence from planning is a property of its role, not of the image.
    /// </summary>
    [Fact]
    public void WriterNeverPlansTheUndrawnEnvironmentCube()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([
            Layer(SceneTextureLayerRole.BaseColor, 0), Layer(SceneTextureLayerRole.Environment, 1),
            Layer(SceneTextureLayerRole.EnvironmentMask, 2)
        ]);
        var plan = WriterPlan(source, token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Equal([0], plan.Draw.UsedImageIndices);
        Assert.False(plan.Images.ContainsKey(1));
        Assert.False(plan.Images.ContainsKey(2));
        var result = ModelGltfLowering.Apply(plan, ImageBudget, token);
        var image = Assert.Single(result.Document.Images);
        Assert.Equal("base", image.Name);
        Assert.Equal(new SceneTextureBinding(0, 0), Assert.Single(result.Document.Materials).Texture);
        Assert.Equal(ModelFidelityOutcome.Degraded, Assert.Single(result.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                   row.FeatureId == "material/source/layers/1").Outcome);

        var cubeAsBase = Document([Layer(SceneTextureLayerRole.BaseColor, 1)]);
        var refused = WriterPlan(cubeAsBase, token);
        Assert.False(refused.IsSupported);
        Assert.Contains("Image preparation requires one two-dimensional image surface.", refused.Limitations);
    }

    /// <summary>Plans the actual source-bound GLB writer admission.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="token">Cancels planning.</param>
    /// <returns>The writer plan, supported or not.</returns>
    private static ModelGlbPlan WriterPlan(ModelDocument source, CancellationToken token)
    {
        var writer = new ModelGlbWriter(ImageBudget);
        return ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, ImageBudget),
            new ModelConvertOptions(), token);
    }

    /// <summary>
    ///     Creates a lit triangle whose one source material declares the given layers over a PNG base, a cube, a mask
    ///     and a height image.
    /// </summary>
    /// <param name="layers">The ordered source layers.</param>
    /// <returns>A structurally valid source document in meter units and glTF basis.</returns>
    private static ModelDocument Document(SceneTextureLayer[] layers)
    {
        var material = SceneMaterial.FromSource("layered",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness, layers),
            new SceneRenderState(new SceneBlendState(Replace(), Replace(), false),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false)));
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        var png = PngExporter.Encode(new DecodedImage(1, 1, new byte[] { 10, 20, 30, 255 }),
            TestContext.Current.CancellationToken);
        SceneImage[] images =
        [
            new("base", png),
            new("cube", new SceneImageSource("dds", new SceneTextureDescriptor(4, 4, isCube: true),
                new SceneImagePayload("dds", CubeBytes))),
            new("mask", new SceneImageSource("dds", new SceneTextureDescriptor(4, 4),
                new SceneImagePayload("dds", new byte[] { 9, 9 }))),
            new("height", new SceneImageSource("dds", new SceneTextureDescriptor(4, 4),
                new SceneImagePayload("dds", new byte[] { 7, 7 })))
        ];
        return new ModelDocument("fixture", "unrepresented layers", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material], images, [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Creates a directly projectable modulation layer for one role and image.</summary>
    /// <param name="role">The declared layer role.</param>
    /// <param name="image">The sampled source image.</param>
    /// <returns>A source channel-times-accumulator layer with identity channels.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, int image)
    {
        var multiply =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero);
        return new SceneTextureLayer(role, new SceneTextureBinding(image, 0), SceneTextureSwizzle.Identity, multiply,
            multiply, Vector4.One, Vector4.One);
    }

    /// <summary>Creates exact replacement algebra for disabled blending.</summary>
    /// <returns>Source times one plus destination times zero.</returns>
    private static SceneBlendEquation Replace()
    {
        return new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
    }

    /// <summary>Selects one material-0 feature row, failing on omission or duplication.</summary>
    /// <param name="rows">The planned or resolved rows.</param>
    /// <param name="feature">The exact feature identifier.</param>
    /// <returns>The unique row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                                          row.FeatureId == feature);
    }
}
