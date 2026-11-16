// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks dynamic material proofs against existing static writer decisions and exact source occurrences.</summary>
public sealed class ModelGltfPropertyMaterialAdmissionTests
{
    /// <summary>
    ///     RGB modulation and alpha replacement expose separate affine coefficients without requiring rest-field
    ///     equality.
    /// </summary>
    [Fact]
    public void SourceFactorProofRetainsTintAndIndependentAlphaReplacement()
    {
        var layer = Layer(SceneTextureLayerRole.BaseColor, new Vector4(.5f, .25f, .75f, .5f), true);
        var material = Material([layer]);
        var plan = Plan(material);
        var rgb = Analyze(material, plan, ScenePropertyKind.MaterialBaseColor);
        var alpha = Analyze(material, plan, ScenePropertyKind.MaterialAlpha);
        Assert.Equal(3, rgb.Width);
        Assert.Equal(0, rgb.FirstChannel);
        Assert.Equal(3, alpha.FirstChannel);
        Assert.Equal(new SceneTextureLayerComponentProjection(true, .25), rgb.GetComponent(1));
        Assert.Equal(new SceneTextureLayerComponentProjection(false, .5), alpha.GetComponent(0));
        Assert.Equal(0, alpha.GetComponent(0).SourceMultiplier);
        Assert.Equal(.5, alpha.GetComponent(0).Constant);
        Assert.Equal(0, rgb.SourceLayerIndex);
        Assert.Equal(layer.Binding, rgb.Binding);
        Assert.Equal(SceneTextureLayerRole.BaseColor, rgb.Role);
        Assert.NotEqual(material.Source!.BaseColor, plan.PortableMaterial.BaseColor);
        Assert.Same(layer, Assert.Single(material.Layers));
        Assert.Throws<ArgumentOutOfRangeException>(() => alpha.GetComponent(1));
    }

    /// <summary>Every ordinary role retains its exact source ordinal even when seven distinct occurrences share one binding.</summary>
    [Fact]
    public void AllMapRolesKeepOccurrenceAndCoordinateOverride()
    {
        SceneTextureLayerRole[] roles =
        [
            SceneTextureLayerRole.Glow, SceneTextureLayerRole.Specular,
            SceneTextureLayerRole.BaseColor, SceneTextureLayerRole.Occlusion, SceneTextureLayerRole.SpecularColor,
            SceneTextureLayerRole.Normal, SceneTextureLayerRole.MetallicRoughness
        ];
        var binding = new SceneTextureBinding(0, 0)
        {
            TextureCoordinateSet = 1,
            Transform = new SceneTextureTransform(new Vector2(-.25f, .5f), new Vector2(2, 3), -.5f)
                { TextureCoordinateOverride = 2 }
        };
        var material = Material(roles.Select(role => Layer(role, binding: binding)));
        var plan = Plan(material);
        for (var index = 0; index < roles.Length; index++)
        {
            var proof = Analyze(material, plan, ScenePropertyKind.LayerOffsetV, index);
            Assert.Equal(index, proof.SourceLayerIndex);
            Assert.Equal(roles[index], proof.Role);
            Assert.Equal(binding, proof.Binding);
            Assert.Equal(2, proof.Binding!.Value.EffectiveTextureCoordinateSet);
            Assert.Equal(0, proof.FirstChannel);
            Assert.Equal(new SceneTextureLayerComponentProjection(true, 1), proof.GetComponent(0));
        }

        var emission = Analyze(material, plan, ScenePropertyKind.MaterialEmissiveColor);
        var strength = Analyze(material, plan, ScenePropertyKind.MaterialEmissiveStrength);
        var specular = Analyze(material, plan, ScenePropertyKind.MaterialSpecularColor);
        Assert.Equal(0, emission.SourceLayerIndex);
        Assert.Equal(0, strength.SourceLayerIndex);
        Assert.Equal(4, specular.SourceLayerIndex);
        Assert.Equal(new SceneTextureLayerComponentProjection(true, 1), strength.GetComponent(0));
    }

    /// <summary>Static clamping known safe at rest cannot establish a projection for arbitrary animated factors.</summary>
    [Fact]
    public void RestAdmittedClampDoesNotBecomeDynamicProof()
    {
        var material = Material([Layer(SceneTextureLayerRole.BaseColor, clamp: true)]);
        var plan = Plan(material);
        Assert.Throws<NotSupportedException>(() => Analyze(material, plan, ScenePropertyKind.MaterialBaseColor));
        Assert.Throws<NotSupportedException>(() => Analyze(material, plan, ScenePropertyKind.LayerScaleU, 0));
    }

    /// <summary>
    ///     Pointwise normal and scalar conversions retain each source occurrence's independent UV domain.
    /// </summary>
    [Fact]
    public void NormalAndScalarPreparationRetainBothUvOccurrences()
    {
        var normal = Layer(SceneTextureLayerRole.Normal);
        var flip = Material([normal], SceneNormalGreen.Down);
        var flipPlan = Plan(flip);
        Assert.True(flipPlan.NormalMapPlan!.RequiresPixelChanges);
        Assert.Null(flipPlan.NormalMapPlan.Specular);
        Assert.Equal(0, Analyze(flip, flipPlan, ScenePropertyKind.LayerRotation, 0).SourceLayerIndex);
        var companion = Material([
            normal, Layer(SceneTextureLayerRole.Specular,
                alphaChannel: SceneTextureChannel.Red)
        ], SceneNormalGreen.Down);
        var companionPlan = Plan(companion);
        Assert.Null(companionPlan.NormalMapPlan!.Specular);
        Assert.NotNull(companionPlan.ScalarAlphaPlan);
        Assert.Equal(0, Analyze(companion, companionPlan, ScenePropertyKind.LayerOffsetU, 0).SourceLayerIndex);
        var scalar = Analyze(companion, companionPlan, ScenePropertyKind.LayerOffsetU, 1);
        Assert.Equal(1, scalar.SourceLayerIndex);
        Assert.Equal(companion.Layers[1].Binding, scalar.Binding);
        Assert.Equal(SceneTextureLayerRole.Specular, scalar.Role);
    }

    /// <summary>An equal scalar binding cannot substitute a different source occurrence in the animation proof.</summary>
    [Fact]
    public void ScalarUvPreparationRequiresExactSourceOccurrence()
    {
        var original = Layer(SceneTextureLayerRole.Specular, alphaChannel: SceneTextureChannel.Red);
        var material = Material([original]);
        var plan = Plan(material);
        var differentOccurrence = Layer(SceneTextureLayerRole.Specular, alphaChannel: SceneTextureChannel.Red);
        Assert.Equal(original.Binding, differentOccurrence.Binding);
        var substituted = new ModelGltfMaterialPlan(material, 0, plan.PortableMaterial, plan.NormalMapPlan,
            plan.RequiresDocumentLightingApproximation, plan.Fidelity, plan.Limitations,
            scalarAlphaPlan: new ModelGltfScalarAlphaPlan(0, 0, differentOccurrence));

        Assert.Throws<NotSupportedException>(() => Analyze(material, substituted, ScenePropertyKind.LayerOffsetU, 0));
        Assert.Equal(0, Analyze(material, plan, ScenePropertyKind.LayerOffsetU, 0).SourceLayerIndex);
    }

    /// <summary>Static blend preparation cannot be reused when an animated factor changes its source pixels or formula.</summary>
    [Fact]
    public void BlendPreparedMaterialRefusesFactorTransport()
    {
        var material = new SceneMaterial("additive", new Vector4(.5f), alphaMode: SceneAlphaMode.Additive);
        var plan = Plan(material);
        Assert.NotNull(plan.BlendPlan);
        Assert.Throws<NotSupportedException>(() => Analyze(material, plan, ScenePropertyKind.MaterialBaseColor));
    }

    /// <summary>Unlit defaults and Lambert's inactive specular response cannot silently gain animated lighting.</summary>
    [Fact]
    public void LightingAdmissionRequiresRetainedOrExplicitlyConvertedResponse()
    {
        var unlit = new SceneMaterial("unlit", Vector4.One);
        var unlitPlan = Plan(unlit);
        Assert.Throws<NotSupportedException>(() => Analyze(unlit, unlitPlan, ScenePropertyKind.MaterialEmissiveColor));
        Assert.Throws<NotSupportedException>(() =>
            Analyze(unlit, unlitPlan, ScenePropertyKind.MaterialEmissiveStrength));
        Assert.Throws<NotSupportedException>(() => Analyze(unlit, unlitPlan, ScenePropertyKind.MaterialSpecularColor));
        var lambert = new SceneMaterial("lambert", Vector4.One, unlit: false);
        Assert.Throws<NotSupportedException>(() =>
            Analyze(lambert, Plan(lambert), ScenePropertyKind.MaterialSpecularColor));
        var phong = Material([], lighting: SceneLightingModel.Phong);
        var phongPlan = Plan(phong);
        Assert.True(phongPlan.RequiresDocumentLightingApproximation);
        Assert.Equal(3, Analyze(phong, phongPlan, ScenePropertyKind.MaterialSpecularColor).Width);
    }

    /// <summary>A constant Phong fold keeps independent specular mask UV animation and its exact source occurrence.</summary>
    /// <param name="kind">An independently transported specular sampling property.</param>
    [Theory]
    [InlineData(ScenePropertyKind.LayerOffsetU)]
    [InlineData(ScenePropertyKind.LayerOffsetV)]
    [InlineData(ScenePropertyKind.LayerScaleU)]
    [InlineData(ScenePropertyKind.LayerScaleV)]
    [InlineData(ScenePropertyKind.LayerRotation)]
    public void ApproximatePhongStrengthRetainsIndependentMaskAnimation(ScenePropertyKind kind)
    {
        var material = SceneMaterial.FromSource("HDR Phong", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, [Layer(SceneTextureLayerRole.Specular, alphaChannel: SceneTextureChannel.Red)],
            specularFactor: 3), State());
        var plan = Plan(material);
        Assert.True(plan.ApproximatesPhongSpecularStrength);
        var proof = Analyze(material, plan, kind, 0);
        Assert.Equal(0, proof.SourceLayerIndex);
        Assert.Equal(material.Layers[0].Binding, proof.Binding);
        Assert.Equal(new SceneTextureLayerComponentProjection(true, 1), proof.GetComponent(0));
        Assert.Equal(3, Analyze(material, plan, ScenePropertyKind.MaterialBaseColor).Width);
    }

    /// <summary>Source color curves cannot overwrite the static strength folded into portable specular RGB.</summary>
    [Fact]
    public void ApproximatePhongStrengthRefusesCoupledColorAnimation()
    {
        var material = SceneMaterial.FromSource("HDR Phong", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, specularFactor: 3), State());
        var plan = Plan(material);
        Assert.True(plan.ApproximatesPhongSpecularStrength);
        Assert.Throws<NotSupportedException>(() => Analyze(material, plan, ScenePropertyKind.MaterialSpecularColor));
    }

    /// <summary>Even zero source strength does not make normalized HDR emission color independent from its multiplier.</summary>
    [Fact]
    public void EmissionNormalizationCannotHideBehindZeroStrength()
    {
        var material = SceneMaterial.FromSource("HDR", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.MetallicRoughness, emissiveColor: new Vector3(2, 1, .5f), emissiveMultiplier: 0),
            State());
        var staticPlan = ModelGltfMaterials.Plan(Document(material), 0, TestContext.Current.CancellationToken);
        Assert.False(staticPlan.IsSupported);
        // Exercise the independent dynamic dependency guard even if a future static policy admits HDR splitting.
        var candidate = new ModelGltfMaterialPlan(material, 0, staticPlan.PortableMaterial, null, false, [], []);
        Assert.Throws<NotSupportedException>(() =>
            Analyze(material, candidate, ScenePropertyKind.MaterialEmissiveColor));
        Assert.Throws<NotSupportedException>(() =>
            Analyze(material, candidate, ScenePropertyKind.MaterialEmissiveStrength));
    }

    /// <summary>Plan identity, static limitations, exact role uniqueness and cancellation remain mandatory.</summary>
    [Fact]
    public void IdentityStaticAdmissionAndCancellationCannotBeBypassed()
    {
        var material = Material([Layer(SceneTextureLayerRole.BaseColor)]);
        var plan = Plan(material);
        var lookalike = Material([Layer(SceneTextureLayerRole.BaseColor)]);
        Assert.Throws<InvalidDataException>(() => Analyze(lookalike, plan, ScenePropertyKind.MaterialBaseColor));
        Assert.Throws<InvalidDataException>(() => Analyze(material, plan, ScenePropertyKind.MaterialBaseColor, 0));
        Assert.Throws<InvalidDataException>(() => Analyze(material, plan, ScenePropertyKind.LayerOffsetU, 1));
        var duplicated = Material([Layer(SceneTextureLayerRole.BaseColor), Layer(SceneTextureLayerRole.BaseColor)]);
        var duplicatedPlan = ModelGltfMaterials.Plan(Document(duplicated), 0, TestContext.Current.CancellationToken);
        Assert.False(duplicatedPlan.IsSupported);
        Assert.Throws<NotSupportedException>(() =>
            Analyze(duplicated, duplicatedPlan, ScenePropertyKind.LayerOffsetU, 0));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfPropertyMaterialAdmission.Analyze(material, plan,
            ScenePropertyKind.MaterialBaseColor, -1, canceled.Token));
        Assert.Same(material, plan.Source);
    }

    /// <summary>Uses the same entry point as property-channel planning with the test's cancellation lifetime.</summary>
    /// <param name="material">The exact original material.</param>
    /// <param name="plan">Its static writer decision.</param>
    /// <param name="kind">The factor or source-layer property.</param>
    /// <param name="layer">The source ordinal, or minus one for a factor.</param>
    /// <returns>The admitted dynamic proof.</returns>
    private static ModelGltfPropertyMaterialProof Analyze(SceneMaterial material, ModelGltfMaterialPlan plan,
        ScenePropertyKind kind, int layer = -1)
    {
        return ModelGltfPropertyMaterialAdmission.Analyze(material, plan, kind, layer,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Requires the existing static writer to admit the fixture before checking dynamic behavior.</summary>
    /// <param name="material">The exact source or portable material.</param>
    /// <returns>A supported real static plan.</returns>
    private static ModelGltfMaterialPlan Plan(SceneMaterial material)
    {
        var plan = ModelGltfMaterials.Plan(Document(material), 0, TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        return plan;
    }

    /// <summary>Provides the resource domains needed for metadata-only material planning.</summary>
    /// <param name="material">The selected material.</param>
    /// <returns>A document with one retained PNG signature and sampler; pixels are never decoded by these tests.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        return new ModelDocument("fixture", "material projection",
            [new SceneDefinition("scene", [])], [], [], [material],
            [new SceneImage("map", new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>Declares exact source values without folding texture-layer factors into them.</summary>
    /// <param name="layers">The original ordered source occurrences.</param>
    /// <param name="green">The authored normal convention.</param>
    /// <param name="lighting">The explicit source lighting response.</param>
    /// <returns>A source-backed material with exact mask alpha state.</returns>
    private static SceneMaterial Material(IEnumerable<SceneTextureLayer> layers,
        SceneNormalGreen green = SceneNormalGreen.Up,
        SceneLightingModel lighting = SceneLightingModel.MetallicRoughness)
    {
        return SceneMaterial.FromSource("source",
            new SceneMaterialSource(new Vector4(.25f, .375f, .5f, .625f), false, lighting, layers,
                specularColor: new Vector3(.5f), emissiveColor: new Vector3(.125f), emissiveMultiplier: 2,
                normalGreen: new SceneNormalGreenConvention(green, SceneValueProvenance.Authored)), State());
    }

    /// <summary>Declares disabled blending and an independently exact mask comparison.</summary>
    /// <returns>The admitted source alpha state.</returns>
    private static SceneRenderState State()
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        return new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .4f));
    }

    /// <summary>Creates a unique source occurrence while retaining independent alpha algebra and sampling identity.</summary>
    /// <param name="role">The original semantic role.</param>
    /// <param name="constant">The optional sampled-channel tint.</param>
    /// <param name="replaceAlpha">Whether alpha replaces its source factor.</param>
    /// <param name="clamp">Whether source equations declare clamps.</param>
    /// <param name="binding">The optional original sampling identity.</param>
    /// <param name="alphaChannel">The original alpha selector.</param>
    /// <returns>The immutable source layer.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, Vector4? constant = null,
        bool replaceAlpha = false, bool clamp = false, SceneTextureBinding? binding = null,
        SceneTextureChannel alphaChannel = SceneTextureChannel.Alpha)
    {
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            SceneBlendTerm.Zero, clamp: clamp);
        var alpha = replaceAlpha
            ? new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: clamp)
            : multiply;
        return new SceneTextureLayer(role, binding ?? new SceneTextureBinding(0, 0), new SceneTextureSwizzle(
            SceneTextureChannel.Red, SceneTextureChannel.Green,
            SceneTextureChannel.Blue, alphaChannel), multiply, alpha, Vector4.One, constant ?? Vector4.One);
    }
}
