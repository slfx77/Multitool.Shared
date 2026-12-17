using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Portable policy inputs to the GPU graph; actual GPU readbacks belong to WorldViewerProbeSceneSampling.</summary>
/// <remarks>These tests allocate no GPU and are not evidence of native rendering acceptance.</remarks>
public sealed class SceneDisplayFilteringGpuTests
{
    /// <summary>A vertex-one coverage target does not describe even finite in-range nonunit mask alpha.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(.5f)]
    [InlineData(.75f)]
    public void NonunitMaskVertexAlphaDoesNotClaimCoverage(float vertexAlpha)
    {
        var document = Document([Material(0, 0, SceneAlphaMode.Mask)], vertexAlpha);
        Assert.True(128 / 255f >= .5f);
        Assert.True(vertexAlpha * (128 / 255f) < .5f);
        var use = SceneDisplaySampler.ClassifyColor(document, [(0, 0)], [0],
            TestContext.Current.CancellationToken)[0];
        Assert.Equal(SceneDisplaySampler.DisplayAlpha.Plain, use.Alpha);
        Assert.Equal(0, use.HiddenAlpha);
        Assert.True(use.Mixed);
    }

    /// <summary>Negative material alpha at cutoff zero passes only alpha zero, not an increasing byte threshold.</summary>
    [Fact]
    public void NegativeMaterialAtZeroCutoffCannotUseMonotoneCoverage()
    {
        var material = new SceneMaterial("negative", new Vector4(1, 1, 1, -1), new SceneTextureBinding(0, 0),
            SceneAlphaMode.Mask, 0);
        Assert.True(-1f * 0 >= 0);
        Assert.True(-1f * (1 / 255f) < 0);
        var use = SceneDisplaySampler.ClassifyColor(Document([material]), [(0, 0)], [0],
            TestContext.Current.CancellationToken)[0];
        Assert.Equal(SceneDisplaySampler.DisplayAlpha.Plain, use.Alpha);
        Assert.Equal(0, use.HiddenAlpha);
    }

    /// <summary>Defensive classifier controls for amplified/signed input; full pose admission rejects nonunit-range vertices.</summary>
    [Theory]
    [InlineData(2f, 1f)]
    [InlineData(-2f, -1f)]
    [InlineData(1f, 2f)]
    public void OutOfUnitAlphaUsesRemainPlainAndPreserveShownRgb(float vertexAlpha, float materialAlpha)
    {
        var material = new SceneMaterial("source alpha", new Vector4(1, 1, 1, materialAlpha),
            new SceneTextureBinding(0, 0), SceneAlphaMode.Mask, .5f);
        var document = Document([material], vertexAlpha);
        Assert.True(vertexAlpha * materialAlpha * (64 / 255f) >= .5f);
        var use = SceneDisplaySampler.ClassifyColor(document, [(0, 0)], [0],
            TestContext.Current.CancellationToken)[0];
        Assert.Equal(SceneDisplaySampler.DisplayAlpha.Plain, use.Alpha);
        Assert.Equal(0, use.HiddenAlpha);
        Assert.True(use.Mixed);
        byte[] original = [255, 0, 0, 255, 0, 0, 255, 64];
        var source = new DecodedImage(2, 1, original);
        var kept = RgbaDisplayMipChain.FillHiddenColor(source, use.HiddenAlpha, true,
            TestContext.Current.CancellationToken);
        Assert.Equal(original, kept.Pixels.ToArray());
        var wrong = RgbaDisplayMipChain.FillHiddenColor(source, 128, true,
            TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 255, 0, 0, 64 }, wrong.Pixels.Slice(4, 4).ToArray());
    }

    /// <summary>The first coverage target must not authorize recoloring a texel shown by a later mask material.</summary>
    [Theory]
    [InlineData(.75f, .25f, 192)]
    [InlineData(.25f, .75f, 64)]
    public void DifferentMaskCutoffsKeepEveryPotentiallyShownBaseTexel(float first, float second, int coverage)
    {
        var document = Document([
            Material(0, 0, SceneAlphaMode.Mask, first), Material(0, 0, SceneAlphaMode.Mask, second)
        ]);
        var use = SceneDisplaySampler.ClassifyColor(document, [(0, 0), (0, 1)], [0],
            TestContext.Current.CancellationToken)[0];
        Assert.Equal(SceneDisplaySampler.DisplayAlpha.Coverage, use.Alpha);
        Assert.Equal(coverage, use.ShownAlpha);
        Assert.Equal(64, use.HiddenAlpha);
        Assert.True(use.MultipleCutoffs);
        byte[] original = [255, 0, 255, 0, 0, 0, 255, 128];
        var source = new DecodedImage(2, 1, original);
        var filled = RgbaDisplayMipChain.FillHiddenColor(source, use.HiddenAlpha, true,
            TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 0, 0, 255, 128 }, filled.Pixels.Slice(4, 4).ToArray());
        Assert.Equal(new byte[] { 0, 0, 255, 0 }, filled.Pixels.Slice(0, 4).ToArray());
        Assert.Equal(new byte[] { 255, 0, 255, 0, 0, 0, 255, 128 }, source.Pixels.ToArray());
    }

    /// <summary>Opaque and conflicting alpha uses retain hidden-looking RGB because some use displays it.</summary>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, SceneAlphaMode.Mask)]
    [InlineData(SceneAlphaMode.Opaque, SceneAlphaMode.Blend)]
    [InlineData(SceneAlphaMode.Mask, SceneAlphaMode.Blend)]
    public void MixedUsesRemainPlain(SceneAlphaMode first, SceneAlphaMode second)
    {
        var document = Document([Material(0, 0, first), Material(0, 0, second)]);
        var use = SceneDisplaySampler.ClassifyColor(document, [(0, 0), (0, 1)], [0],
            TestContext.Current.CancellationToken)[0];
        Assert.Equal(SceneDisplaySampler.DisplayAlpha.Plain, use.Alpha);
        Assert.Equal(0, use.HiddenAlpha);
        Assert.True(use.Mixed);
    }

    /// <summary>Material alpha zero and cutoff zero are distinguished from an unreachable positive cutoff.</summary>
    [Theory]
    [InlineData(0f, 0)]
    [InlineData(.5f, 256)]
    public void EffectiveCutoffUsesTheShaderProduct(float cutoff, int threshold)
    {
        var material = new SceneMaterial("zero alpha", new Vector4(1, 1, 1, 0), new SceneTextureBinding(0, 0),
            SceneAlphaMode.Mask, cutoff);
        var use = SceneDisplaySampler.ClassifyColor(Document([material]), [(0, 0)], [0],
            TestContext.Current.CancellationToken)[0];
        Assert.Equal(threshold, use.ShownAlpha);
        Assert.Equal(threshold, use.HiddenAlpha);
    }

    /// <summary>A high-precision image blocks its sampler identity, while independent identities remain eligible.</summary>
    [Fact]
    public void FloatAndRgbaSharingOneSamplerDoNotBlockAnIndependentSampler()
    {
        var document = Document([Material(0, 0), Material(1, 0), Material(2, 1)]);
        var fallback = SceneDisplaySampler.FindPrecisionFallback(document, [0, 1, 2, 1], new HashSet<int> { 0 },
            TestContext.Current.CancellationToken);
        Assert.Equal(0, Assert.Single(fallback.Samplers));
        Assert.Equal(1, Assert.Single(fallback.Images));
        Assert.Equal(1, fallback.BindingCount);
        Assert.Empty(fallback.PartialImages);
        Assert.DoesNotContain(2, fallback.Images);
    }

    /// <summary>The same RGBA8 image can have both blocked and eligible bindings and must be reported as partial.</summary>
    [Fact]
    public void MixedSamplerUseIsExplicitlyPartial()
    {
        var document = Document([Material(0, 0), Material(1, 0), Material(1, 1)]);
        var fallback = SceneDisplaySampler.FindPrecisionFallback(document, [0, 1, 2], new HashSet<int> { 0 },
            TestContext.Current.CancellationToken);
        Assert.Equal(1, Assert.Single(fallback.Images));
        Assert.Equal(1, Assert.Single(fallback.PartialImages));
        Assert.Equal(1, fallback.BindingCount);
        Assert.Equal(0, Assert.Single(fallback.Samplers));
    }

    /// <summary>Equal-valued sampler objects keep separate identity domains for precision fallback.</summary>
    [Fact]
    public void EqualSamplerValuesDoNotMergePrecisionIdentity()
    {
        var document = Document([Material(0, 0), Material(1, 1)]);
        Assert.Equal(document.Samplers[0], document.Samplers[1]);
        var fallback = SceneDisplaySampler.FindPrecisionFallback(document, [0, 1], new HashSet<int> { 0 },
            TestContext.Current.CancellationToken);
        Assert.Empty(fallback.Images);
        Assert.Empty(fallback.PartialImages);
        Assert.Equal(0, fallback.BindingCount);
    }

    /// <summary>Precision fallback enumerates all roles, including data maps and clearcoat.</summary>
    [Fact]
    public void AFloatClearcoatNormalBlocksTheSharedBaseSampler()
    {
        var material = new SceneMaterial("coat", Vector4.One, new SceneTextureBinding(1, 0))
            { ClearcoatNormalTexture = new SceneTextureBinding(0, 0) };
        var fallback = SceneDisplaySampler.FindPrecisionFallback(Document([material]), [0], new HashSet<int> { 0 },
            TestContext.Current.CancellationToken);
        Assert.Equal(1, Assert.Single(fallback.Images));
        Assert.Equal(1, fallback.BindingCount);
    }

    /// <summary>Creates a distinct material occurrence for the exact binding identity under test.</summary>
    private static SceneMaterial Material(int image, int sampler, SceneAlphaMode mode = SceneAlphaMode.Opaque,
        float cutoff = .5f)
    {
        return new SceneMaterial("source", Vector4.One, new SceneTextureBinding(image, sampler), mode,
            cutoff);
    }

    /// <summary>Provides real immutable model structures without deriving any expected result from renderer code.</summary>
    private static ModelDocument Document(SceneMaterial[] materials, float vertexAlpha = 1)
    {
        var color = new Vector4(1, 1, 1, vertexAlpha);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, color, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, color, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, color, Vector2.UnitY)
        ];
        var primitives = materials.Select((_, index) => new ScenePrimitive("triangle", vertices, [0, 1, 2], index));
        var png = PngExporter.WritePngToMemory(1, 1, [255, 255, 255, 255]);
        return new ModelDocument("test", "policy", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", primitives)], materials,
            [
                new SceneImage("float identity", png), new SceneImage("rgba identity", png),
                new SceneImage("independent", png)
            ],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            ]);
    }
}
