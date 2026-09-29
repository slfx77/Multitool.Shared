using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks final resource ownership, complete binding compaction and invalid/canceled input handling.</summary>
public sealed class ModelGltfResourcesTests
{
    /// <summary>
    ///     Unused original normal images disappear while all seven bindings, independent sampling and immutable image
    ///     identity survive.
    /// </summary>
    [Fact]
    public void CompactionRetainsUsedIdentitiesAndAllSevenBindingPolicies()
    {
        SceneImage[] images =
        [
            new("orphan original normal", new byte[] { 1 }), new("duplicate", new byte[] { 2 }),
            new("unused", new byte[] { 3 }), new("prepared normal", new byte[] { 4 }),
            new("duplicate", new byte[] { 2 })
        ];
        SceneSampler[] samplers =
        [
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
            new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.Repeat),
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
            new(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.Repeat)
        ];
        var normal = new SceneTextureBinding(3, 2)
        {
            TextureCoordinateSet = 1,
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, 3), .75f)
        };
        var specular = new SceneTextureBinding(3, 0)
        {
            TextureCoordinateSet = 2,
            Transform = new SceneTextureTransform(new Vector2(.5f, .75f), new Vector2(3, 4), .5f)
        };
        var material = new SceneMaterial("complete", new Vector4(.1f, .2f, .3f, .4f), new SceneTextureBinding(4, 2),
            SceneAlphaMode.Mask, .375f, true, false)
        {
            NormalTexture = normal, NormalScale = .25f,
            MetallicRoughnessTexture = new SceneTextureBinding(1, 0), MetallicFactor = .5f, RoughnessFactor = .75f,
            SpecularTexture = specular, SpecularFactor = .625f, SpecularColorTexture = new SceneTextureBinding(4, 2),
            SpecularColorFactor = new Vector3(1, 2, 3),
            OcclusionTexture = new SceneTextureBinding(1, 2), OcclusionStrength = .875f,
            EmissiveTexture = new SceneTextureBinding(4, 0), EmissiveFactor = new Vector3(.1f, .2f, .3f),
            EmissiveStrength = 9, IndexOfRefraction = 1.75f
        };

        var result = ModelGltfResources.Compact([material], images, samplers, TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Images.Count);
        Assert.Same(images[1], result.Images[0]);
        Assert.Same(images[3], result.Images[1]);
        Assert.Same(images[4], result.Images[2]);
        Assert.Equal(new[] { samplers[0], samplers[2] }, result.Samplers);
        Assert.Equal(2, result.Samplers.Count); // Equal sampler values retain their distinct original identities.
        var output = Assert.Single(result.Materials);
        Assert.Equal(new SceneTextureBinding(2, 1), output.Texture);
        Assert.Equal(normal with { ImageIndex = 1, SamplerIndex = 1 }, output.NormalTexture);
        Assert.Equal(new SceneTextureBinding(0, 0), output.MetallicRoughnessTexture);
        Assert.Equal(specular with { ImageIndex = 1, SamplerIndex = 0 }, output.SpecularTexture);
        Assert.Equal(new SceneTextureBinding(2, 1), output.SpecularColorTexture);
        Assert.Equal(new SceneTextureBinding(0, 1), output.OcclusionTexture);
        Assert.Equal(new SceneTextureBinding(2, 0), output.EmissiveTexture);
        Assert.Equal(material.BaseColor, output.BaseColor);
        Assert.Equal(material.AlphaMode, output.AlphaMode);
        Assert.Equal(material.AlphaCutoff, output.AlphaCutoff);
        Assert.Equal(material.DoubleSided, output.DoubleSided);
        Assert.Equal(material.NormalScale, output.NormalScale);
        Assert.Equal(material.MetallicFactor, output.MetallicFactor);
        Assert.Equal(material.RoughnessFactor, output.RoughnessFactor);
        Assert.Equal(material.SpecularFactor, output.SpecularFactor);
        Assert.Equal(material.SpecularColorFactor, output.SpecularColorFactor);
        Assert.Equal(material.OcclusionStrength, output.OcclusionStrength);
        Assert.Equal(material.EmissiveFactor, output.EmissiveFactor);
        Assert.Equal(material.EmissiveStrength, output.EmissiveStrength);
        Assert.Equal(material.IndexOfRefraction, output.IndexOfRefraction);
        Assert.Equal(normal, material.NormalTexture);
        Assert.Equal(specular, material.SpecularTexture);
    }

    /// <summary>
    ///     Invalid indices and cancellation fail without changing source lists; a material with no sampled maps produces
    ///     empty domains.
    /// </summary>
    [Fact]
    public void InvalidOrCanceledCompactionCannotReturnMisboundResources()
    {
        SceneImage[] images = [new("source", new byte[] { 1 })];
        SceneSampler[] samplers = [new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)];
        foreach (var binding in new[]
                 {
                     new SceneTextureBinding(-1, 0), new SceneTextureBinding(1, 0), new SceneTextureBinding(0, -1),
                     new SceneTextureBinding(0, 1)
                 })
        {
            var invalid = new SceneMaterial("invalid", Vector4.One, binding);
            Assert.Throws<ArgumentException>(() =>
                ModelGltfResources.Compact([invalid], images, samplers, TestContext.Current.CancellationToken));
            Assert.Equal(binding, invalid.Texture);
        }

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfResources.Compact([], images, samplers, cancellation.Token));
        var source = new SceneMaterial("no maps", Vector4.One);
        var empty = ModelGltfResources.Compact([source], images, samplers, TestContext.Current.CancellationToken);
        Assert.Empty(empty.Images);
        Assert.Empty(empty.Samplers);
        Assert.Equal(source.Name, Assert.Single(empty.Materials).Name);
        Assert.Single(images);
        Assert.Single(samplers);
    }
}
