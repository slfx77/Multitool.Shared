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
    /// <summary>The new role cannot silently rely on Principled saturation or an unproved channel program.</summary>
    /// <param name="arbitraryEquation">Whether the layer adds sample and prior value instead of multiplying them.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnboundedOrNonProjectableSourceTransmissionIsRejected(bool arbitraryEquation)
    {
        var multiply = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor);
        var equation = new SceneBlendEquation(arbitraryEquation ? SceneBlendTerm.One : multiply,
            arbitraryEquation ? SceneBlendTerm.One : SceneBlendTerm.Zero, clamp: false);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.Transmission, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity,
            equation, equation, Vector4.One, arbitraryEquation ? Vector4.One : new Vector4(3, 1, 1, 1));
        var material = SceneMaterial.FromSource("unsupported weight", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness, [layer], transmissionFactor: .5f));
        var document = Single(materials: [material],
            images: [new SceneImage("weight", BlendTestPng.Create(64, 192, 255, 17))],
            samplers: [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
        Assert.NotNull(BlendTransmission.Limitation(material));
        Assert.Throws<NotSupportedException>(() =>
            BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken));
        Assert.NotNull(BlendAnimationPropertyAdmission.Unsupported(document,
            new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0)));
    }

    /// <summary>
    ///     Independent source occurrences retain factor, linear-data sampling, animation targets and package-version
    ///     admission.
    /// </summary>
    [Fact]
    public async Task SourceTransmissionPreservesAnimatedOccurrenceInIndependentPackage()
    {
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.125f, -.25f), new Vector2(2, 3), .375f)
        };
        var equation =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero, clamp: false);

        // <summary>Builds distinct role occurrences even though their complete sampling bindings are equal.</summary>
        SceneTextureLayer Layer(SceneTextureLayerRole role)
        {
            return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, equation, equation, Vector4.One,
                Vector4.One);
        }

        var material = SceneMaterial.FromSource("source transmission",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
                [Layer(SceneTextureLayerRole.Occlusion), Layer(SceneTextureLayerRole.Transmission)],
                transmissionFactor: .625f),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false)));
        ScenePropertyTrack[] tracks =
        [
            new(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0), new SceneCurve(1, [0, 2], [0, 1])),
            new(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 1), new SceneCurve(1, [0, 2], [.5f, -.5f]))
        ];
        var document = Single(new ScenePrimitive("prim", Triangle(), [0, 1, 2], 0),
            [material], [new SceneImage("weight", BlendTestPng.Create(64, 192, 255, 17))],
            [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat)],
            [new SceneAnimation("sampling", [], propertyTracks: tracks)]);
        BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(),
            TestContext.Current.CancellationToken);
        Assert.Equal(BlendReasonCodes.LayerTransmission,
            Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "layers/1").ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Converted,
            Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "transmission").Outcome);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(4, package.Root.GetProperty("evaluationVersion").GetInt32());
        var source = Assert.Single(package.Root.GetProperty("materials").EnumerateArray()).GetProperty("source");
        Assert.Equal(.625f, source.GetProperty("transmissionFactor").GetSingle());
        var layers = source.GetProperty("layers").EnumerateArray().ToArray();
        Assert.Equal("Transmission", layers[1].GetProperty("role").GetString());
        Assert.Equal(layers[0].GetProperty("binding").GetRawText(), layers[1].GetProperty("binding").GetRawText());
        Assert.Equal(.375f,
            layers[1].GetProperty("binding").GetProperty("transform").GetProperty("rotation").GetSingle());
        Assert.Equal("Non-Color",
            Assert.Single(package.Root.GetProperty("images").EnumerateArray()).GetProperty("colorSpace").GetString());
        var channels = Assert.Single(package.Root.GetProperty("animations").EnumerateArray()).GetProperty("channels")
            .EnumerateArray().ToArray();
        Assert.Equal(2, channels.Length);
        for (var index = 0; index < channels.Length; index++)
        {
            Assert.Equal(index, channels[index].GetProperty("target").GetProperty("layerIndex").GetInt32());
            Assert.Equal(tracks[index].Curve.Values,
                package.Floats(channels[index].GetProperty("values").GetProperty("path").GetString()!));
        }

        Assert.Equal(.625f, material.Source!.TransmissionFactor);
        Assert.Equal(binding, material.Layers[1].Binding);
    }

    /// <summary>Null and explicit zero stay distinct and source values beyond the drawable range cannot be silently clamped.</summary>
    /// <param name="factor">The exact optional source declaration.</param>
    /// <param name="version">The required package protocol, independent of static evaluation.</param>
    /// <param name="refused">Whether the source weight exceeds the implemented transmission domain.</param>
    [Theory]
    [InlineData(null, 2, false)]
    [InlineData(0f, 11, false)]
    [InlineData(1.5f, 11, true)]
    public void SourceFactorPreservesDeclarationAndRejectsUnsupportedRange(float? factor, int version, bool refused)
    {
        var material = SceneMaterial.FromSource("factor", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.MetallicRoughness, transmissionFactor: factor),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false)));
        var document = Single(materials: [material]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(),
            TestContext.Current.CancellationToken);
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking),
            TestContext.Current.CancellationToken);
        Assert.Equal(version, layout.Manifest.PackageVersion);
        Assert.Equal(factor, Assert.Single(layout.Manifest.Materials).Source!.TransmissionFactor);
        Assert.Equal(refused, BlendTransmission.Limitation(material) is not null);
        if (refused)
        {
            Assert.Throws<NotSupportedException>(() =>
                BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken));
        }
        else
        {
            BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    ///     The source-generated manifest preserves weight and full binding identity, and classifies its image as linear
    ///     data.
    /// </summary>
    [Fact]
    public void ManifestRetainsTransmissionFactorAndIndependentDataBinding()
    {
        var binding = new SceneTextureBinding(0, 1)
        {
            TextureCoordinateSet = 2,
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, 3), .125f)
                { TextureCoordinateOverride = 4 }
        };
        var material = new SceneMaterial("transmitting", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, TransmissionFactor = .625f,
            TransmissionTexture = binding, IndexOfRefraction = 1, RoughnessFactor = .25f
        };
        var document = Single(materials: [material],
            images: [new SceneImage("weight", BlendTestPng.Create(64, 192, 255, 17))],
            samplers:
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat)
            ]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(),
            TestContext.Current.CancellationToken);
        var request = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
        var layout = BlenderPackageManifestBuilder.Build(request, TestContext.Current.CancellationToken);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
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
            alphaMode: caseId == "blend" ? SceneAlphaMode.Blend :
            caseId == "additive" ? SceneAlphaMode.Additive : SceneAlphaMode.Opaque,
            unlit: caseId == "unlit")
        {
            LightingModel = caseId == "lambert" ? SceneLightingModel.Lambert : SceneLightingModel.MetallicRoughness,
            TransmissionFactor = .5f,
            RenderState = caseId == "source-blend" ? new SceneRenderState(Blend()) : null
        };
        var document = Single(materials: [material]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(),
            TestContext.Current.CancellationToken);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "transmission");

        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.OrdinaryTransmissionUnsupported, row.ReasonCode);
        Assert.NotNull(BlendTransmission.Limitation(material));
        Assert.Throws<NotSupportedException>(() =>
            BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Existing source blending with no ordinary transmission remains on its original path and has no extra
    ///     transmission claim.
    /// </summary>
    [Fact]
    public void AbsentOrdinaryTransmissionDoesNotChangeSourceBlendAdmission()
    {
        var material = Blended(Blend());
        var document = Single(materials: [material]);
        var plan = BlendAdmission.Plan(document, UnlocatedEnvironment(), Options(),
            TestContext.Current.CancellationToken);

        Assert.False(BlendTransmission.IsDeclared(material));
        Assert.Null(BlendTransmission.Limitation(material));
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "transmission");
        Assert.Contains(plan.Fidelity.Rows,
            row => row.FeatureId.StartsWith("renderState/blend", StringComparison.Ordinal));
        BlendTransmission.RequireSupported(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates existing replacement blend algebra with both equations declared.</summary>
    /// <returns>A source blend state independent of the new ordinary weight.</returns>
    private static SceneBlendState Blend()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new SceneBlendState(equation, equation);
    }
}
