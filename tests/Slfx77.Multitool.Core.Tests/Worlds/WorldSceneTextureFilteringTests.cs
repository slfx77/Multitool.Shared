// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>
///     Checks the world view's faithful texture filtering: every sampler is point sampled at the top level, its wraps and
///     order are kept, every material binding and the rest of the model are shared, and a model with nothing to change is
///     returned as the same instance.
/// </summary>
public sealed class WorldSceneTextureFilteringTests
{
    private static readonly byte[] RedPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00,
        0x00, 0x01,
        0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00, 0x0D, 0x49,
        0x44, 0x41,
        0x54, 0x78, 0xDA, 0x63, 0xF8, 0xCF, 0xC0, 0xF0, 0x1F, 0x00, 0x05, 0x00, 0x01, 0xFF, 0x56, 0xC7, 0x2F, 0x0D,
        0x00, 0x00,
        0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    private static readonly (SceneTextureWrap U, SceneTextureWrap V)[] Wraps =
    [
        (SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge),
        (SceneTextureWrap.MirroredRepeat, SceneTextureWrap.Repeat),
        (SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
        (SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat)
    ];

    /// <summary>
    ///     A trilinear, an automatic, an already point-sampled and a nearest-mipmap sampler all become Nearest/Nearest
    ///     without mip levels, in the same order with the same wraps; materials, images, meshes and nodes are the same
    ///     instances, so every binding still names its own sampler.
    /// </summary>
    [Fact]
    public void EverySamplerIsPointSampledAndNothingElseChanges()
    {
        var token = TestContext.Current.CancellationToken;
        SceneSampler[] samplers =
        [
            new(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge, SceneTextureFilter.LinearMipmapLinear,
                SceneTextureFilter.Linear),
            new(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.Repeat),
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest),
            new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.MirroredRepeat, SceneTextureFilter.NearestMipmapNearest)
        ];
        var source = Textured(samplers);

        var shown = WorldSceneTextureFiltering.PointSample(source, token);

        Assert.NotSame(source, shown);
        Assert.Equal(Wraps, shown.Samplers.Select(static sampler => (sampler.WrapU, sampler.WrapV)));
        Assert.All(shown.Samplers, static sampler =>
        {
            Assert.Equal(SceneTextureFilter.Nearest, sampler.MinFilter);
            Assert.Equal(SceneTextureFilter.Nearest, sampler.MagFilter);
            Assert.False(sampler.UsesMipmaps);
            Assert.True(WorldSceneTextureFiltering.IsPointSampled(sampler));
        });
        // Control: the source keeps its filters, so the rewrite is a copy and not a mutation.
        Assert.Equal(samplers, source.Samplers);
        Assert.False(WorldSceneTextureFiltering.IsPointSampled(samplers[0]));
        Assert.True(source.Samplers[0].UsesMipmaps);
        for (var material = 0; material < source.Materials.Count; material++)
        {
            Assert.Same(source.Materials[material], shown.Materials[material]);
        }

        Assert.Same(source.Images[0], shown.Images[0]);
        Assert.Same(source.Meshes[0], shown.Meshes[0]);
        Assert.Same(source.Nodes[0], shown.Nodes[0]);
        Assert.Equal(source.SourceIdentity, shown.SourceIdentity);
        Assert.Same(source.Units, shown.Units);
    }

    /// <summary>A model without samplers, or whose samplers are all point sampled already, is returned unchanged.</summary>
    [Fact]
    public void ModelsWithNothingToChangeAreReturnedUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var none = Textured([]);
        Assert.Same(none, WorldSceneTextureFiltering.PointSample(none, token));

        var pointed = Textured(
        [
            new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest),
            new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest)
        ]);
        Assert.Same(pointed, WorldSceneTextureFiltering.PointSample(pointed, token));

        // Control: one sampler whose magnification alone is linear is enough to copy the model.
        var mixed = Textured(
        [
            new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                SceneTextureFilter.Linear)
        ]);
        Assert.NotSame(mixed, WorldSceneTextureFiltering.PointSample(mixed, token));
    }

    /// <summary>A null document and cancellation are rejected.</summary>
    [Fact]
    public void ArgumentsAndCancellationAreChecked()
    {
        Assert.Throws<ArgumentNullException>(() =>
            WorldSceneTextureFiltering.PointSample(null!, TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() =>
            WorldSceneTextureFiltering.PointSample(Textured([]), new CancellationToken(true)));
    }

    /// <summary>One textured triangle with one material per sampler, each bound to its own sampler.</summary>
    /// <param name="samplers">The samplers.</param>
    /// <returns>The document.</returns>
    private static ModelDocument Textured(SceneSampler[] samplers)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(0, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        int[] indices = [0, 1, 2];
        SceneMaterial[] materials = samplers.Length == 0
            ? [new SceneMaterial("plain", Vector4.One)]
            :
            [
                .. Enumerable.Range(0, samplers.Length)
                    .Select(static index =>
                        new SceneMaterial("m" + index, Vector4.One, new SceneTextureBinding(0, index)))
            ];
        return new ModelDocument("fixture", "filtering", [new SceneDefinition("main", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, indices, 0)])], materials,
            [new SceneImage("texture", RedPng)], samplers, sourceIdentity: "fixture:filtering",
            units: SceneUnits.Unknown);
    }
}
