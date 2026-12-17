// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks exact coat declarations, data sampling and construction protocol retention.</summary>
public sealed class BlendClearcoatTests
{
    /// <summary>All bindings retain independent identities and data channels, including a normal separate from the base.</summary>
    [Fact]
    public async Task PortableCoatRetainsBindingsAndExistingStaticProtocol()
    {
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, 3), .375f)
        };
        var material = new SceneMaterial("coat", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            ClearcoatFactor = .75f, ClearcoatRoughnessFactor = .375f, ClearcoatNormalScale = -.5f,
            ClearcoatTexture = binding, ClearcoatRoughnessTexture = binding with { ImageIndex = 1 },
            ClearcoatNormalTexture = binding with { ImageIndex = 2 }
        };
        var document = Single(materials: [material], images:
        [
            new SceneImage("weight", BlendTestPng.Create(32, 64, 128)),
            new SceneImage("roughness", BlendTestPng.Create(64, 128, 32)),
            new SceneImage("normal", BlendTestPng.Create(128, 64, 255))
        ], samplers: [new SceneSampler()]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(18, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(2, package.Root.GetProperty("constructionVersion").GetInt32());
        var row = Assert.Single(package.Root.GetProperty("materials").EnumerateArray());
        Assert.Equal(.75f, row.GetProperty("clearcoatFactor").GetSingle());
        Assert.Equal(.375f, row.GetProperty("clearcoatRoughnessFactor").GetSingle());
        Assert.Equal(-.5f, row.GetProperty("clearcoatNormalScale").GetSingle());
        Assert.Equal(0, row.GetProperty("clearcoatTexture").GetProperty("image").GetInt32());
        Assert.Equal(1, row.GetProperty("clearcoatRoughnessTexture").GetProperty("image").GetInt32());
        Assert.Equal(2, row.GetProperty("clearcoatNormalTexture").GetProperty("image").GetInt32());
        Assert.Equal(.375f,
            row.GetProperty("clearcoatNormalTexture").GetProperty("transform").GetProperty("rotation").GetSingle());
        Assert.All(package.Root.GetProperty("images").EnumerateArray(),
            image => Assert.Equal("Non-Color", image.GetProperty("colorSpace").GetString()));
        var plan = Plan(document);
        Assert.Equal(ModelFidelityOutcome.Converted, Assert.Single(plan.Fidelity.Rows,
            item => item.FeatureId == "clearcoat").Outcome);
        Assert.Null(material.NormalTexture);
    }

    /// <summary>Source occurrences preserve even explicit zero factors; repeated layer algebra is refused.</summary>
    [Fact]
    public async Task SourceCoatRetainsItsDeclarationAndRejectsRepeatedPrograms()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.ClearcoatRoughness, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One);
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [layer], clearcoatFactor: 0, clearcoatRoughnessFactor: .5f, clearcoatNormalScale: 1);
        var material = SceneMaterial.FromSource("source coat", source);
        Assert.Null(BlendClearcoat.Limitation(material));
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Single(materials: [material],
            images: [new SceneImage("roughness", BlendTestPng.Create(128, 64, 32))], samplers: [new SceneSampler()]));
        var stored = package.Root.GetProperty("materials")[0].GetProperty("source");
        Assert.Equal(0, stored.GetProperty("clearcoatFactor").GetSingle());
        Assert.Equal(.5f, stored.GetProperty("clearcoatRoughnessFactor").GetSingle());
        Assert.Equal("ClearcoatRoughness", stored.GetProperty("layers")[0].GetProperty("role").GetString());
        var duplicate = SceneMaterial.FromSource("repeated", new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness, [layer, layer], clearcoatFactor: .5f));
        Assert.NotNull(BlendClearcoat.Limitation(duplicate));
        Assert.Throws<NotSupportedException>(() => BlendClearcoat.RequireSupported(Single(materials: [duplicate]),
            TestContext.Current.CancellationToken));
        Assert.Same(source, material.Source);
    }

    /// <summary>Absent coats leave historical protocol selection unchanged; unsupported closures cannot silently drop them.</summary>
    [Fact]
    public void DefaultAndUnsupportedClosureRemainDistinct()
    {
        var ordinary = new SceneMaterial("plain", Vector4.One, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness };
        var plan = Plan(Single(materials: [ordinary]));
        var manifest = BlenderPackageManifestBuilder.Build(
            BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking),
            TestContext.Current.CancellationToken).Manifest;
        Assert.Equal(2, manifest.PackageVersion);
        Assert.Null(manifest.ConstructionVersion);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "clearcoat");
        Assert.NotNull(BlendClearcoat.Limitation(new SceneMaterial("unlit", Vector4.One)
            { ClearcoatFactor = .5f, LightingModel = SceneLightingModel.MetallicRoughness }));
        Assert.NotNull(BlendClearcoat.Limitation(new SceneMaterial("blended", Vector4.One,
                alphaMode: SceneAlphaMode.Blend, unlit: false)
            { ClearcoatFactor = .5f, LightingModel = SceneLightingModel.MetallicRoughness }));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            BlendClearcoat.RequireSupported(plan.Document, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }
}
