using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks material-field retention, explicit scalar conversions and rejection of unfinished rendering paths.</summary>
public sealed class ModelGltfMaterialTests
{
    /// <summary>
    ///     RGB transfer mismatches block conversion while unknown transfer stays explicit and alpha-only maps remain
    ///     independent.
    /// </summary>
    /// <param name="space">The source RGB transfer declaration.</param>
    /// <param name="alphaOnly">Whether the binding reads only the unaffected alpha channel.</param>
    /// <param name="supported">Whether the material can proceed without an unimplemented RGB conversion.</param>
    [Theory]
    [InlineData(SceneColorSpace.Linear, false, false)]
    [InlineData(SceneColorSpace.Unknown, false, true)]
    [InlineData(SceneColorSpace.Srgb, false, true)]
    [InlineData(SceneColorSpace.Srgb, true, true)]
    public void TextureTransferAdmissionRespectsTheSampledChannels(SceneColorSpace space, bool alphaOnly,
        bool supported)
    {
        var image = new SceneImage("typed", new SceneImageSource("fixture",
            new SceneTextureDescriptor(colorSpace: space),
            new SceneImagePayload("fixture", new byte[] { 1 })));
        var material = alphaOnly
            ? new SceneMaterial("alpha", Vector4.One, unlit: false) { SpecularTexture = new SceneTextureBinding(0, 0) }
            : new SceneMaterial("color", Vector4.One, new SceneTextureBinding(0, 0));
        var document = new ModelDocument("fixture", "transfer", [new SceneDefinition("scene", [])], [], [], [material],
            [image],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);
        Assert.Equal(supported, plan.IsSupported);
        if (space == SceneColorSpace.Unknown)
        {
            Assert.Contains(plan.Fidelity,
                row => row.ReasonCode == "material.texture-transfer-unknown" &&
                       row.Outcome == ModelFidelityOutcome.Degraded);
        }

        if (!supported)
        {
            Assert.Contains(plan.Limitations, row => row.ReasonCode == "material.texture-transfer-unimplemented");
        }

        Assert.Same(image, document.Images[0]);
    }

    /// <summary>All ordinary factors and seven independent map occurrences survive planning and output remapping.</summary>
    [Fact]
    public void LegacyMaterialPreservesEveryOrdinaryBindingAndFactor()
    {
        var source = new SceneMaterial("legacy", new Vector4(.2f, .3f, .4f, .5f), Binding(0), SceneAlphaMode.Mask,
            .375f,
            true, false, "{\"private\":42}")
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = Binding(1), NormalScale = -.5f,
            MetallicRoughnessTexture = Binding(2), MetallicFactor = .3f, RoughnessFactor = .4f,
            IndexOfRefraction = 1.75f,
            SpecularTexture = Binding(3), SpecularFactor = .6f,
            SpecularColorTexture = Binding(4), SpecularColorFactor = new Vector3(.7f, 1.2f, .9f),
            OcclusionTexture = Binding(5), OcclusionStrength = .25f,
            EmissiveTexture = Binding(6), EmissiveFactor = new Vector3(.1f, .2f, .3f), EmissiveStrength = 12
        };
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported);
        Assert.Same(source, plan.Source);
        Assert.Null(plan.NormalMapPlan);
        Assert.False(plan.RequiresDocumentLightingApproximation);
        var visited = new List<SceneTextureBinding>();
        var output = ModelGltfMaterials.Apply(plan, binding =>
        {
            visited.Add(binding);
            return binding with { ImageIndex = binding.ImageIndex + 10 };
        }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(7, visited.Count);
        Assert.Equal(Enumerable.Range(0, 7), visited.Select(binding => binding.ImageIndex).Order());
        Assert.Equal(source.Name, output.Name);
        Assert.Equal(source.BaseColor, output.BaseColor);
        Assert.Equal(source.AlphaMode, output.AlphaMode);
        Assert.Equal(source.AlphaCutoff, output.AlphaCutoff);
        Assert.Equal(source.DoubleSided, output.DoubleSided);
        Assert.Equal(source.Unlit, output.Unlit);
        Assert.Equal(source.LightingModel, output.LightingModel);
        Assert.Equal(source.NormalScale, output.NormalScale);
        Assert.Equal(source.MetallicFactor, output.MetallicFactor);
        Assert.Equal(source.RoughnessFactor, output.RoughnessFactor);
        Assert.Equal(source.IndexOfRefraction, output.IndexOfRefraction);
        Assert.Equal(source.SpecularFactor, output.SpecularFactor);
        Assert.Equal(source.SpecularColorFactor, output.SpecularColorFactor);
        Assert.Equal(source.OcclusionStrength, output.OcclusionStrength);
        Assert.Equal(source.EmissiveFactor, output.EmissiveFactor);
        Assert.Equal(source.EmissiveStrength, output.EmissiveStrength);
        Assert.Equal(Binding(0) with { ImageIndex = 10 }, output.Texture);
        Assert.Equal(Binding(1) with { ImageIndex = 11 }, output.NormalTexture);
        Assert.Equal(Binding(2) with { ImageIndex = 12 }, output.MetallicRoughnessTexture);
        Assert.Equal(Binding(3) with { ImageIndex = 13 }, output.SpecularTexture);
        Assert.Equal(Binding(4) with { ImageIndex = 14 }, output.SpecularColorTexture);
        Assert.Equal(Binding(5) with { ImageIndex = 15 }, output.OcclusionTexture);
        Assert.Equal(Binding(6) with { ImageIndex = 16 }, output.EmissiveTexture);
        Assert.Null(output.Source);
        Assert.Null(output.RenderState);
        Assert.Null(output.ExtrasJson);
        Assert.NotNull(source.ExtrasJson);
        var compacted = ModelGltfMaterials.Rebind(output,
            binding => binding with { ImageIndex = binding.ImageIndex - 10 },
            TestContext.Current.CancellationToken);
        Assert.Equal(source.Texture, compacted.Texture);
        Assert.Equal(source.NormalTexture, compacted.NormalTexture);
        Assert.Equal(source.MetallicRoughnessTexture, compacted.MetallicRoughnessTexture);
        Assert.Equal(source.SpecularTexture, compacted.SpecularTexture);
        Assert.Equal(source.SpecularColorTexture, compacted.SpecularColorTexture);
        Assert.Equal(source.OcclusionTexture, compacted.OcclusionTexture);
        Assert.Equal(source.EmissiveTexture, compacted.EmissiveTexture);
        Assert.Equal(source.EmissiveStrength, compacted.EmissiveStrength);
    }

    /// <summary>
    ///     Source glossiness uses the declared mapping, normal pixels remain required, and shared-alpha specular retains
    ///     independent sampling.
    /// </summary>
    [Fact]
    public void SourcePhongPlansRoughnessAndRequiredNormalPreparation()
    {
        var normalBinding = Binding(0);
        var specularBinding = Binding(3) with { ImageIndex = 0 };
        var source = SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.BlinnPhong,
                [
                    Layer(SceneTextureLayerRole.Normal, normalBinding),
                    Layer(SceneTextureLayerRole.Specular, specularBinding)
                ],
                glossiness: 6, specularFactor: .625f,
                normalGreen: new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored)),
            DisabledState());
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.True(plan.RequiresDocumentLightingApproximation);
        Assert.Equal(.5f, plan.PortableMaterial.RoughnessFactor);
        Assert.Equal(SceneLightingModel.MetallicRoughness, plan.PortableMaterial.LightingModel);
        Assert.Equal(ModelFidelityOutcome.Converted,
            Assert.Single(plan.Fidelity, row => row.FeatureId == "material/glossiness").Outcome);
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId.Contains("lighting-model", StringComparison.Ordinal));
        Assert.True(plan.NormalMapPlan!.RequiresPixelChanges);
        Assert.Contains(plan.NormalMapPlan.Fidelity[0], plan.Fidelity);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfMaterials.Apply(plan, Identity, cancellationToken: TestContext.Current.CancellationToken));

        var output = ModelGltfMaterials.Apply(plan, binding => binding with { ImageIndex = binding.ImageIndex + 7 }, 42,
            TestContext.Current.CancellationToken);

        Assert.Equal(normalBinding with { ImageIndex = 42 }, output.NormalTexture);
        Assert.Equal(specularBinding with { ImageIndex = 42 }, output.SpecularTexture);
        Assert.NotEqual(output.NormalTexture!.Value.SamplerIndex, output.SpecularTexture!.Value.SamplerIndex);
        Assert.Equal(.625f, output.SpecularFactor);
        Assert.Equal(6f, source.Glossiness);
        Assert.Null(output.Source);
        Assert.Null(output.RenderState);
    }

    /// <summary>HDR source strength receives explicit approximate F0 transport without changing the exact source.</summary>
    /// <param name="lighting">The declared source response already requiring PBR approximation.</param>
    [Theory]
    [InlineData(SceneLightingModel.Phong)]
    [InlineData(SceneLightingModel.BlinnPhong)]
    public void StaticPhongStrengthUsesHdrColorAndUnitScalar(SceneLightingModel lighting)
    {
        var source = SceneMaterial.FromSource("HDR specular", new SceneMaterialSource(Vector4.One, false,
            lighting, specularColor: new Vector3(.5f, .25f, 1), specularFactor: 3, glossiness: 30), DisabledState());
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.True(plan.RequiresDocumentLightingApproximation);
        Assert.True(plan.ApproximatesPhongSpecularStrength);
        Assert.Equal(1f, plan.PortableMaterial.SpecularFactor);
        Assert.Equal(new Vector3(1.5f, .75f, 3), plan.PortableMaterial.SpecularColorFactor);
        var row = Assert.Single(plan.Fidelity, row => row.FeatureId == "material/source/specular-factor");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("material.phong-strength-to-f0-color", row.ReasonCode);
        Assert.Contains("clamps F0", row.Description);
        Assert.Contains("F90", row.Description);
        Assert.Contains("not preserved", row.Description);
        Assert.Same(source, plan.Source);
        Assert.Equal(3f, source.Source!.SpecularFactor);
        Assert.Equal(new Vector3(.5f, .25f, 1), source.Source.SpecularColor);
        var output = ModelGltfMaterials.Apply(plan, Identity, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(plan.PortableMaterial.SpecularColorFactor, output.SpecularColorFactor);
        Assert.Equal(1f, output.SpecularFactor);
    }

    /// <summary>Existing unit-domain strength keeps its independent scalar and color without the new approximation.</summary>
    /// <param name="strength">A source factor in the already supported domain.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.625f)]
    [InlineData(1f)]
    public void UnitPhongStrengthKeepsExistingTransport(float strength)
    {
        var source = SceneMaterial.FromSource("unit", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, specularColor: new Vector3(.5f), specularFactor: strength), DisabledState());
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported);
        Assert.False(plan.ApproximatesPhongSpecularStrength);
        Assert.Equal(strength, plan.PortableMaterial.SpecularFactor);
        Assert.Equal(new Vector3(.5f), plan.PortableMaterial.SpecularColorFactor);
        Assert.DoesNotContain(plan.Fidelity, row => row.ReasonCode == "material.phong-strength-to-f0-color");
    }

    /// <summary>Authored PBR and source-free factors do not acquire the source-Phong approximation.</summary>
    /// <param name="sourceBacked">Whether the invalid PBR scalar belongs to an explicit source declaration.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NonPhongHdrStrengthKeepsExistingRefusal(bool sourceBacked)
    {
        var material = sourceBacked
            ? SceneMaterial.FromSource("PBR", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.MetallicRoughness, specularFactor: 3), DisabledState())
            : new SceneMaterial("ordinary", Vector4.One, unlit: false) { SpecularFactor = 3 };
        var plan = ModelGltfMaterials.Plan(Document(material), 0, TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.False(plan.ApproximatesPhongSpecularStrength);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfMaterials.Apply(plan, Identity, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Negative source values and a finite-input HDR product overflow remain refusals.</summary>
    /// <param name="failure">The invalid source domain or product.</param>
    [Theory]
    [InlineData("negative strength")]
    [InlineData("negative color")]
    [InlineData("overflow")]
    public void InvalidPhongStrengthCannotBeHiddenByColorLowering(string failure)
    {
        var color = failure switch
        {
            "negative color" => new Vector3(-.5f, 1, 1),
            "overflow" => new Vector3(float.MaxValue, 1, 1),
            _ => Vector3.One
        };
        var source = SceneMaterial.FromSource("invalid", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.BlinnPhong, specularColor: color,
            specularFactor: failure == "negative strength" ? -3 : 3), DisabledState());
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.False(plan.ApproximatesPhongSpecularStrength);
        Assert.Contains(plan.Limitations, row => row.FeatureId == "material/source/specular-factor");
    }

    /// <summary>The source boundary continues rejecting nonfinite strength and color before any material plan exists.</summary>
    /// <param name="value">A nonfinite input value.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfinitePhongInputsRemainInvalid(float value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, specularFactor: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, specularFactor: 3, specularColor: new Vector3(value, 1, 1)));
    }

    /// <summary>Only a unique unclamped unit mask can use raw source strength as the static scalar coefficient.</summary>
    /// <param name="failure">The source layer dependency that must not be erased by alpha routing.</param>
    [Theory]
    [InlineData("color layer")]
    [InlineData("duplicate")]
    [InlineData("equation clamp")]
    [InlineData("result clamp")]
    [InlineData("alpha equation clamp")]
    [InlineData("alpha result clamp")]
    [InlineData("scale")]
    [InlineData("sample clamp")]
    [InlineData("vertex factor")]
    [InlineData("generated coordinates")]
    public void ComplexPhongMasksKeepTheirRefusal(string failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var multiply = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            SceneBlendTerm.Zero, clamp: false);
        var equation = failure is "equation clamp" or "alpha equation clamp"
            ? new SceneBlendEquation(multiply.SourceFactor, multiply.DestinationFactor, clamp: true)
            : multiply;
        var generator = failure == "generated coordinates"
            ? new SceneTextureCoordinateGenerator(SceneTextureCoordinateGeneratorKind.ViewSphereScreen, "normal",
                Vector2.Zero, 1, Vector2.One, Vector2.One, Vector2.One,
                SceneTextureCoordinateInterpolation.ScreenLinear,
                new SceneMaterialRule("test", SceneValueProvenance.Authored))
            : null;
        var layer = new SceneTextureLayer(SceneTextureLayerRole.Specular, new SceneTextureBinding(0, 0),
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green,
                SceneTextureChannel.Blue,
                failure.StartsWith("alpha", StringComparison.Ordinal)
                    ? SceneTextureChannel.Alpha
                    : SceneTextureChannel.Red), multiply, equation,
            failure == "scale" ? new Vector4(2) : Vector4.One, Vector4.One,
            failure is "result clamp" or "alpha result clamp", generator,
            failure == "vertex factor" ? new SceneVertexAttributeSelection(null, 0, 4) : null,
            failure == "sample clamp");
        var layers = new List<SceneTextureLayer> { layer };
        if (failure == "duplicate")
        {
            layers.Add(layer);
        }

        if (failure == "color layer")
        {
            layers.Add(Layer(SceneTextureLayerRole.SpecularColor, new SceneTextureBinding(1, 0)));
        }

        var source = SceneMaterial.FromSource("layered", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, layers, specularFactor: 3), DisabledState());
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);
        Assert.False(plan.IsSupported);
        Assert.False(plan.ApproximatesPhongSpecularStrength);
    }

    /// <summary>A replacement mask ignores raw source strength and must not spuriously multiply specular color.</summary>
    [Fact]
    public void ReplacingPhongMaskDoesNotUseIgnoredSourceStrength()
    {
        var layer = new SceneTextureLayer(SceneTextureLayerRole.Specular, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity, Replace(), Replace(), Vector4.One, Vector4.One);
        var source = SceneMaterial.FromSource("replacement", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Phong, [layer], specularFactor: 3), DisabledState());
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported);
        Assert.False(plan.ApproximatesPhongSpecularStrength);
        Assert.Equal(1f, plan.PortableMaterial.SpecularFactor);
        Assert.Equal(Vector3.One, plan.PortableMaterial.SpecularColorFactor);
    }

    /// <summary>Only the declared normalized eight-bit strict threshold uses the half-step conversion.</summary>
    /// <param name="raw">The original eight-bit threshold.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(127)]
    [InlineData(254)]
    public void DeclaredEightBitGreaterUsesHalfStepMask(int raw)
    {
        var state = new SceneRenderState(DisabledState().Blend,
            new SceneAlphaTest(SceneCompareFunction.Greater, raw / 255d, (ulong)raw));
        var source = SceneMaterial.FromSource("alpha",
            new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert), state);
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.Equal(SceneAlphaMode.Mask, plan.PortableMaterial.AlphaMode);
        Assert.Equal((float)((raw + .5d) / 255d), plan.PortableMaterial.AlphaCutoff);
        var row = Assert.Single(plan.Fidelity, row => row.FeatureId == "material/alpha");
        Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
        Assert.Contains("unfiltered eight-bit", row.Description);
        Assert.Contains("not established", row.Description);
    }

    /// <summary>
    ///     Strict comparison without the exact source byte-domain declaration is not silently reduced to the half-step
    ///     recipe.
    /// </summary>
    /// <param name="reference">The source comparison threshold.</param>
    /// <param name="raw">The optional original raw threshold, negative for absent.</param>
    [Theory]
    [InlineData(1, 255)]
    [InlineData(.5, 127)]
    [InlineData(.5, -1)]
    public void UnadmittedGreaterThresholdCannotUseSummaryFallback(double reference, int raw)
    {
        var state = new SceneRenderState(DisabledState().Blend,
            new SceneAlphaTest(SceneCompareFunction.Greater, reference, raw < 0 ? null : (ulong)raw));
        var source = SceneMaterial.FromSource("alpha",
            new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert), state);
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, row => row.FeatureId == "material/alpha");
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfMaterials.Apply(plan, Identity, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Independent unrepresentable raster fields remain explicit degraded defaults without erasing their source
    ///     evidence.
    /// </summary>
    [Fact]
    public void RasterDefaultsHaveSeparateDegradedRows()
    {
        var state = new SceneRenderState(DisabledState().Blend, DisabledState().AlphaTest,
            new SceneDepthState(false, false, SceneCompareFunction.Greater, .002, 1),
            new SceneStencilState(SceneStencilDrawMode.Both,
                new SceneStencilTest(SceneCompareFunction.Never, 7, 255, 255)),
            drawOrder: new SceneDrawOrder(7, SceneDrawSort.BackToFront),
            viewAngleOpacity: new SceneViewAngleOpacity(0, 1, 0, 1),
            viewDepthOffset: new SceneViewDepthOffset(.9984, -.0016, -.00008));
        var source = new SceneMaterial("raster", Vector4.One) { RenderState = state };
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        foreach (var feature in new[]
                 {
                     "render-state/depth", "render-state/stencil-test", "render-state/draw-order",
                     "render-state/view-angle-opacity", "render-state/view-depth-offset"
                 })
        {
            Assert.Equal(ModelFidelityOutcome.Degraded,
                Assert.Single(plan.Fidelity, row => row.FeatureId == feature).Outcome);
        }

        Assert.True(plan.PortableMaterial.DoubleSided);
        Assert.Same(state, plan.Source.RenderState);
        Assert.Null(ModelGltfMaterials.Apply(plan, Identity, cancellationToken: TestContext.Current.CancellationToken)
            .RenderState);
    }

    /// <summary>
    ///     Unimplemented layer, alpha, orientation and unlit paths cannot escape admission through source summary
    ///     defaults.
    /// </summary>
    /// <param name="caseId">The independent unsupported input case.</param>
    [Theory]
    [InlineData("min-blend")]
    [InlineData("blend-test")]
    [InlineData("less")]
    [InlineData("front-cull")]
    [InlineData("all-cull")]
    [InlineData("clockwise")]
    [InlineData("unlit-emission")]
    [InlineData("swizzle")]
    [InlineData("stack")]
    [InlineData("negative-gloss")]
    public void UnimplementedMaterialPathsAreBlocking(string caseId)
    {
        var source = Unsupported(caseId);
        var plan = ModelGltfMaterials.Plan(Document(source), 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        Assert.All(plan.Limitations, row =>
        {
            Assert.Equal(new SceneElementRef(SceneElementKind.Material, 0), row.Target);
            Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
            Assert.Contains(row, plan.Fidelity);
        });
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfMaterials.Apply(plan, Identity, cancellationToken: TestContext.Current.CancellationToken));
        if (caseId == "stack")
        {
            Assert.DoesNotContain(plan.Fidelity, row => row.ReasonCode == "material.layer-projected");
        }
    }

    /// <summary>Cancellation is honored both before planning and when caller remapping invalidates an in-progress copy.</summary>
    [Fact]
    public void CancellationCannotReturnAPartialMaterial()
    {
        var source = new SceneMaterial("cancel", Vector4.One, Binding(0));
        var document = Document(source);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfMaterials.Plan(document, 0, cancellation.Token));
        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);
        using var duringRemap = new CancellationTokenSource();

        Assert.Throws<OperationCanceledException>(() => ModelGltfMaterials.Apply(plan, binding =>
        {
            duringRemap.Cancel();
            return binding;
        }, cancellationToken: duringRemap.Token));
        Assert.Equal(Binding(0), source.Texture);
    }

    /// <summary>Creates the exact unsupported input named by a bounded test case.</summary>
    /// <param name="caseId">The test case identifier.</param>
    /// <returns>A material whose missing conversion must remain blocking.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The test case is undefined.</exception>
    private static SceneMaterial Unsupported(string caseId)
    {
        return caseId switch
        {
            "min-blend" => new SceneMaterial("minimum", Vector4.One)
            {
                RenderState = new SceneRenderState(
                    new SceneBlendState(
                        new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, SceneBlendOperation.Min),
                        Replace()),
                    new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false))
            },
            "blend-test" => new SceneMaterial("both", Vector4.One)
            {
                RenderState = new SceneRenderState(new SceneBlendState(Replace(), Replace()),
                    new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5))
            },
            "less" => new SceneMaterial("less", Vector4.One)
            {
                RenderState = new SceneRenderState(DisabledState().Blend,
                    new SceneAlphaTest(SceneCompareFunction.Less, .5))
            },
            "front-cull" => new SceneMaterial("front", Vector4.One)
            {
                RenderState = new SceneRenderState(cull: SceneCullMode.Front,
                    frontFace: SceneFaceWinding.CounterClockwise)
            },
            "all-cull" => new SceneMaterial("none", Vector4.One)
                { RenderState = new SceneRenderState(cull: SceneCullMode.FrontAndBack) },
            "clockwise" => new SceneMaterial("clockwise", Vector4.One)
                { RenderState = new SceneRenderState(frontFace: SceneFaceWinding.Clockwise) },
            "unlit-emission" => new SceneMaterial("unlit", Vector4.One) { EmissiveFactor = new Vector3(.1f) },
            "swizzle" => SceneMaterial.FromSource("swizzle", new SceneMaterialSource(Vector4.One, true,
                SceneLightingModel.Lambert,
                [
                    new SceneTextureLayer(SceneTextureLayerRole.BaseColor, Binding(0), new SceneTextureSwizzle(
                            SceneTextureChannel.Blue,
                            SceneTextureChannel.Green,
                            SceneTextureChannel.Red, SceneTextureChannel.Alpha), Replace(), Replace(), Vector4.One,
                        Vector4.One)
                ]), DisabledState()),
            "stack" => SceneMaterial.FromSource("stack", new SceneMaterialSource(Vector4.One, true,
                SceneLightingModel.Lambert,
                [
                    Layer(SceneTextureLayerRole.BaseColor, Binding(0)),
                    Layer(SceneTextureLayerRole.BaseColor, Binding(1))
                ]), DisabledState()),
            "negative-gloss" => SceneMaterial.FromSource("gloss",
                new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Phong, glossiness: -1), DisabledState()),
            _ => throw new ArgumentOutOfRangeException(nameof(caseId))
        };
    }

    /// <summary>
    ///     Builds source-domain metadata with deliberately undecodable image bytes, proving material planning does not
    ///     read pixels.
    /// </summary>
    /// <param name="material">The original material under test.</param>
    /// <returns>A small document containing seven image identities and two sampler identities.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        return new ModelDocument("fixture", "material fixture", [new SceneDefinition("scene", [])], [], [],
            [material], Enumerable.Range(0, 7).Select(index => new SceneImage("image" + index, new byte[] { 0 })),
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.Repeat)
            ]);
    }

    /// <summary>Creates independent per-map sampler, coordinate-set and transform declarations.</summary>
    /// <param name="index">The source image identity and deterministic sampling variation.</param>
    /// <returns>A binding retaining map-specific coordinates and transform.</returns>
    private static SceneTextureBinding Binding(int index)
    {
        return new SceneTextureBinding(index, index % 2)
        {
            TextureCoordinateSet = index,
            Transform = new SceneTextureTransform(new Vector2(index / 10f, .25f), new Vector2(.5f, 2), .125f)
                { TextureCoordinateOverride = index + 1 }
        };
    }

    /// <summary>Creates a directly projectable modulation layer without channel reinterpretation.</summary>
    /// <param name="role">The explicitly declared ordinary map role.</param>
    /// <param name="binding">The independent source sampling identity.</param>
    /// <returns>A source channel-times-accumulator program.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding)
    {
        var multiply =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero);
        return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One,
            Vector4.One);
    }

    /// <summary>Creates explicit disabled blend and alpha-test declarations, avoiding inferred alpha defaults.</summary>
    /// <returns>A fully declared ordinary opaque alpha state.</returns>
    private static SceneRenderState DisabledState()
    {
        return new SceneRenderState(new SceneBlendState(Replace(), Replace(), false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
    }

    /// <summary>Creates exact replacement algebra for small test render states.</summary>
    /// <returns>Source times one plus destination times zero.</returns>
    private static SceneBlendEquation Replace()
    {
        return new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
    }

    /// <summary>Keeps a binding in its existing domain when testing scalar-only application.</summary>
    /// <param name="binding">The unchanged binding.</param>
    /// <returns>The same image and sampling identity.</returns>
    private static SceneTextureBinding Identity(SceneTextureBinding binding)
    {
        return binding;
    }
}
