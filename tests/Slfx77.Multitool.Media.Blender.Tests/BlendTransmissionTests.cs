using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks ordinary transmission packaging, data sampling and its separation from source blend closures.</summary>
public sealed class BlendTransmissionTests
{
    /// <summary>The source-generated manifest preserves weight and full binding identity, and classifies its image as linear data.</summary>
    [Fact]
    public void ManifestRetainsTransmissionFactorAndIndependentDataBinding()
    {
        var binding = new SceneTextureBinding(0, 1)
        {
            TextureCoordinateSet = 2,
            Transform = new SceneTextureTransform(new(.25f, .5f), new(2, 3), .125f) { TextureCoordinateOverride = 4 }
        };
        var material = new SceneMaterial("transmitting", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, TransmissionFactor = .625f,
            TransmissionTexture = binding, IndexOfRefraction = 1, RoughnessFactor = .25f
        };
        var document = Single(materials: [material], images: [new SceneImage("weight", BlendTestPng.Create(64, 192, 255, 17))],
            samplers: [new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat), new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat)]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(), TestContext.Current.CancellationToken);
        var request = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
        var layout = BlenderPackageManifestBuilder.Build(request, TestContext.Current.CancellationToken);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var restored = JsonSerializer.Deserialize(bytes, BlenderPackageJsonContext.Default.BlenderPackageManifest)!;
        var mapped = Assert.Single(restored.Materials);

        Assert.Equal(.625f, mapped.TransmissionFactor);
        Assert.Equal(0, mapped.TransmissionTexture!.Image);
        Assert.Equal(1, mapped.TransmissionTexture.Sampler);
        Assert.Equal(2, mapped.TransmissionTexture.TextureCoordinateSet);
        Assert.Equal(4, mapped.TransmissionTexture.EffectiveTextureCoordinateSet);
        Assert.Equal(.125f, mapped.TransmissionTexture.Transform!.Rotation);
        Assert.Equal("Non-Color", Assert.Single(restored.Images).ColorSpace);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "transmission");
        Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
        Assert.Equal(BlendReasonCodes.OrdinaryTransmission, row.ReasonCode);
        Assert.Contains("linear-red", row.Description);
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId == "textures/transmission");
        BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Ordinary transmission cannot silently enter an unsupported unlit, lighting-model or double-blend closure.</summary>
    /// <param name="caseId">The independent incompatible material declaration.</param>
    [Theory]
    [InlineData("unlit")]
    [InlineData("lambert")]
    [InlineData("blend")]
    [InlineData("additive")]
    [InlineData("source-blend")]
    public void IncompatibleClosuresAreReportedAndRejected(string caseId)
    {
        var material = new SceneMaterial("unsupported", Vector4.One,
            alphaMode: caseId == "blend" ? SceneAlphaMode.Blend : caseId == "additive" ? SceneAlphaMode.Additive : SceneAlphaMode.Opaque,
            unlit: caseId == "unlit")
        {
            LightingModel = caseId == "lambert" ? SceneLightingModel.Lambert : SceneLightingModel.MetallicRoughness,
            TransmissionFactor = .5f,
            RenderState = caseId == "source-blend" ? new SceneRenderState(Blend()) : null
        };
        var document = Single(materials: [material]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(), TestContext.Current.CancellationToken);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "transmission");

        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.OrdinaryTransmissionUnsupported, row.ReasonCode);
        Assert.NotNull(BlendTransmission.Limitation(material));
        Assert.Throws<NotSupportedException>(() => BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Existing source blending with no ordinary transmission remains on its original path and has no extra transmission claim.</summary>
    [Fact]
    public void AbsentOrdinaryTransmissionDoesNotChangeSourceBlendAdmission()
    {
        var material = Blended(Blend());
        var document = Single(materials: [material]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(), TestContext.Current.CancellationToken);

        Assert.False(BlendTransmission.IsDeclared(material));
        Assert.Null(BlendTransmission.Limitation(material));
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "transmission");
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId.StartsWith("renderState/blend", StringComparison.Ordinal));
        BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates existing replacement blend algebra with both equations declared.</summary>
    /// <returns>A source blend state independent of the new ordinary weight.</returns>
    private static SceneBlendState Blend()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new(equation, equation);
    }
}
