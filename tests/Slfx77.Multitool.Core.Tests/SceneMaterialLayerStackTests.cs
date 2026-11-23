// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks every intrinsic layer-stack invariant at its boundary, each beside a near miss that passes.</summary>
public sealed class SceneMaterialLayerStackTests
{
    /// <summary>Sixteen layers and blends are retained and the seventeenth is refused; 256 untyped features likewise.</summary>
    [Fact]
    public void ListBoundsAcceptTheLimitAndRejectOneMore()
    {
        var layers = Enumerable.Range(0, SceneMaterialLayerStack.MaximumLayers)
            .Select(_ => ColorLayer(1, 1, 1)).ToArray();
        var blends = Enumerable.Range(0, SceneMaterialLayerStack.MaximumBlends)
            .Select(_ => Blend(1, Maskless(), Channel(SceneMaterialLayerChannel.BaseColor))).ToArray();
        var features = Enumerable.Range(0, SceneMaterialLayerStack.MaximumUntypedFeatures)
            .Select(index => new SceneMaterialSummaryIssue("feature" + index, "untyped")).ToArray();

        var stack = new SceneMaterialLayerStack(layers, blends, Rule(), untypedFeatures: features);

        Assert.Equal(16, stack.Layers.Count);
        Assert.Equal(16, stack.Blends.Count);
        Assert.Equal(256, stack.UntypedFeatures.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => Stack([.. layers, ColorLayer(1, 1, 1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stack(layers, [.. blends, blends[0]]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialLayerStack(layers, [], Rule(),
            untypedFeatures: [.. features, features[0]]));
    }

    /// <summary>A stack needs a layer and a blend needs a channel; one of each passes.</summary>
    [Fact]
    public void EmptyLayerAndChannelListsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Stack([]));
        Assert.Throws<ArgumentException>(() => new SceneMaterialLayerBlend(1, Maskless(), [], Rule()));
        Assert.Single(Stack([ColorLayer(1, 1, 1)]).Layers);
        Assert.Single(Blend(1, Maskless(), Channel(SceneMaterialLayerChannel.BaseColor)).Channels);
    }

    /// <summary>A blend mixes an upper layer: index 0 and the layer limit are refused, 1 and 15 pass.</summary>
    /// <param name="layerIndex">The candidate index.</param>
    /// <param name="valid">Whether the constructor admits it.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void BlendLayerIndexStartsAtOne(int layerIndex, bool valid)
    {
        var channels = new[] { Channel(SceneMaterialLayerChannel.BaseColor) };
        if (valid)
        {
            Assert.Equal(layerIndex, new SceneMaterialLayerBlend(layerIndex, Maskless(), channels, Rule()).LayerIndex);
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new SceneMaterialLayerBlend(layerIndex, Maskless(), channels, Rule()));
        }
    }

    /// <summary>
    ///     Every window needs a finite low bound and a finite positive width; the narrowest admitted width (the smallest
    ///     positive single) passes, and a mask is unsaturated unless it says otherwise.
    /// </summary>
    [Fact]
    public void WindowsRequireAPositiveWidth()
    {
        var narrow = new SceneMaterialLayerMaskRemap(0.999f, float.Epsilon);
        Assert.Equal(narrow, new SceneMaterialLayerMask(1, narrow).Remap);
        Assert.False(new SceneMaterialLayerMask(1, narrow).Saturate);
        Assert.True(new SceneMaterialLayerMask(1, narrow) { Saturate = true }.Saturate);
        foreach (var invalid in new[]
                 {
                     new SceneMaterialLayerMaskRemap(0.5f, 0), new SceneMaterialLayerMaskRemap(0.75f, -0.25f),
                     new SceneMaterialLayerMaskRemap(float.NaN, 1),
                     new SceneMaterialLayerMaskRemap(0, float.PositiveInfinity), default
                 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialLayerMask(1, invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialLayerMask(1, narrow)
            {
                VertexShift = invalid
            });
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialLayerOpacity(0, Rule())
            {
                Remap = invalid
            });
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialLayerMask(float.NaN, narrow));
    }

    /// <summary>A layer holds one input per role, except Other, which may repeat.</summary>
    [Fact]
    public void RolesAreUniqueExceptOther()
    {
        Assert.Throws<ArgumentException>(() => Layer(Input(SceneMaterialLayerInputRole.BaseColor, Linear(1)),
            Input(SceneMaterialLayerInputRole.BaseColor, Linear(0))));
        var others = Layer(Input(SceneMaterialLayerInputRole.Other, Linear(1)) with { SourceSlot = 9 },
            Input(SceneMaterialLayerInputRole.Other, Linear(0)) with { SourceSlot = 10 });
        Assert.Equal(2, others.Inputs.Count);
        Assert.Equal(9, others.Find(SceneMaterialLayerInputRole.Other)!.SourceSlot);
        Assert.Null(others.Find(SceneMaterialLayerInputRole.BaseColor));
    }

    /// <summary>A tint acts on the base color input, so a layer without one rejects it.</summary>
    [Fact]
    public void TintRequiresABaseColorInput()
    {
        var tint = new SceneMaterialLayerTint(new Vector4(0.5f), SceneMaterialLayerTintOperation.Multiply);
        Assert.Throws<ArgumentException>(() =>
            new SceneMaterialLayer([Input(SceneMaterialLayerInputRole.Normal, Linear(0.5f, 0.5f, 1))], tint));
        Assert.Same(tint,
            new SceneMaterialLayer([Input(SceneMaterialLayerInputRole.BaseColor, Linear(0))], tint).Tint);
    }

    /// <summary>
    ///     Reoriented normal blending belongs to the Normal channel and has no clamp; the scalar operators may act on the
    ///     Normal channel's X and Y; a scale is defined only for Multiply.
    /// </summary>
    [Fact]
    public void OperatorsAreBoundToTheirChannelsAndParameters()
    {
        Assert.Throws<ArgumentException>(() => Channel(SceneMaterialLayerChannel.BaseColor,
            SceneMaterialLayerBlendOperation.NormalReoriented));
        Assert.Throws<ArgumentException>(() => Channel(SceneMaterialLayerChannel.Normal,
            SceneMaterialLayerBlendOperation.NormalReoriented, clamp: true));
        Assert.Throws<ArgumentException>(() => Channel(SceneMaterialLayerChannel.Roughness,
            SceneMaterialLayerBlendOperation.Lerp, 2));
        Assert.Throws<ArgumentException>(() => Channel(SceneMaterialLayerChannel.Roughness,
            SceneMaterialLayerBlendOperation.LerpSaturated, 2));
        Assert.Equal(SceneMaterialLayerBlendOperation.LerpSaturated, Channel(SceneMaterialLayerChannel.Normal,
            SceneMaterialLayerBlendOperation.LerpSaturated).Operation);
        Assert.Throws<ArgumentException>(() => Channel(SceneMaterialLayerChannel.Normal,
            SceneMaterialLayerBlendOperation.NormalReoriented, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Channel(SceneMaterialLayerChannel.Roughness,
            SceneMaterialLayerBlendOperation.Multiply, float.NaN));
        Assert.Equal(SceneMaterialLayerBlendOperation.NormalReoriented, Channel(SceneMaterialLayerChannel.Normal,
            SceneMaterialLayerBlendOperation.NormalReoriented).Operation);
        Assert.Equal(SceneMaterialLayerChannel.Normal, Channel(SceneMaterialLayerChannel.Normal,
            SceneMaterialLayerBlendOperation.Multiply, 2, true).Channel);
        Assert.Equal(2f, Channel(SceneMaterialLayerChannel.BaseColor, SceneMaterialLayerBlendOperation.Multiply, 2,
            true).Scale);
    }

    /// <summary>A blend lists each channel once; two different channels pass.</summary>
    [Fact]
    public void ChannelListedTwiceIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Blend(1, Maskless(), Channel(SceneMaterialLayerChannel.Roughness),
            Channel(SceneMaterialLayerChannel.Roughness, SceneMaterialLayerBlendOperation.Add)));
        Assert.Equal(2, Blend(1, Maskless(), Channel(SceneMaterialLayerChannel.Roughness),
            Channel(SceneMaterialLayerChannel.Metalness)).Channels.Count);
    }

    /// <summary>Selections read one to four components inside sixteen stream components, or four vertex-color ones.</summary>
    /// <param name="name">The stream name, or null for the vertex color.</param>
    /// <param name="first">The first component.</param>
    /// <param name="count">The component count.</param>
    /// <param name="valid">Whether the constructor admits it.</param>
    [Theory]
    [InlineData(ColorStream, 0, 4, true)]
    [InlineData(ColorStream, 15, 1, true)]
    [InlineData(ColorStream, 15, 2, false)]
    [InlineData(ColorStream, 0, 0, false)]
    [InlineData(ColorStream, 0, 5, false)]
    [InlineData(ColorStream, -1, 1, false)]
    [InlineData(ColorStream, 16, 1, false)]
    [InlineData(null, 3, 1, true)]
    [InlineData(null, 3, 2, false)]
    [InlineData(null, 0, 4, true)]
    public void SelectionComponentDomain(string? name, int first, int count, bool valid)
    {
        if (valid)
        {
            Assert.Equal(count, new SceneVertexAttributeSelection(name, first, count).ComponentCount);
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexAttributeSelection(name, first, count));
        }
    }

    /// <summary>Selection names are null or text, and scales are finite.</summary>
    [Fact]
    public void SelectionNamesAndScalesAreChecked()
    {
        Assert.Throws<ArgumentException>(() => new SceneVertexAttributeSelection(" ", 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexAttributeSelection(
            new string('a', SceneVertexAttributeSelection.MaximumAttributeNameCharacters + 1), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexAttributeSelection(ColorStream, 0, 1,
            float.PositiveInfinity));
        Assert.Equal(1f / 128, new SceneVertexAttributeSelection(FactorStream, 0, 3, 1f / 128).Scale);
    }

    /// <summary>Rule and parameter text is nonblank and bounded; the exact limits pass.</summary>
    [Fact]
    public void RuleAndParameterTextIsBounded()
    {
        Assert.Throws<ArgumentException>(() => new SceneMaterialRule(" ", SceneValueProvenance.Assumed));
        Assert.Throws<ArgumentException>(() => new SceneMaterialRule("rule", SceneValueProvenance.Assumed, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneMaterialRule(new string('r', SceneMaterialRule.MaximumIdCharacters + 1),
                SceneValueProvenance.Assumed));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialRule("rule", SceneValueProvenance.Assumed,
            new string('e', SceneMaterialRule.MaximumEvidenceCharacters + 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialRule("rule", (SceneValueProvenance)9));
        var rule = new SceneMaterialRule(new string('r', SceneMaterialRule.MaximumIdCharacters),
            SceneValueProvenance.ReverseEngineered, new string('e', SceneMaterialRule.MaximumEvidenceCharacters));
        Assert.Equal(SceneValueProvenance.ReverseEngineered, rule.Provenance);
        Assert.Null(new SceneMaterialRule("rule", SceneValueProvenance.Unknown).Evidence);

        Assert.Throws<ArgumentException>(() => new SceneMaterialSourceParameter("", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneMaterialSourceParameter(new string('p', SceneMaterialSourceParameter.MaximumNameCharacters + 1),
                1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSourceParameter("floatParam4", double.NaN));
        var parameter = new SceneMaterialSourceParameter(
            new string('p', SceneMaterialSourceParameter.MaximumNameCharacters), 0.765, SceneValueProvenance.Authored);
        Assert.Equal(0.765, parameter.Value);
        Assert.Equal(SceneValueProvenance.Unknown, new SceneMaterialSourceParameter("bool5", 1).Provenance);
    }

    /// <summary>The factories are the only construction path, so a sample holds exactly one of its two forms.</summary>
    [Fact]
    public void SamplesHoldExactlyOneForm()
    {
        Assert.Empty(typeof(SceneMaterialLayerSample).GetConstructors());
        var texture = Texture(1, Select(SceneTextureChannel.Green), 1);
        Assert.NotNull(texture.Binding);
        Assert.NotNull(texture.Swizzle);
        Assert.Null(texture.Value);
        Assert.Equal(SceneColorSpace.Unknown, texture.ValueSpace);
        var constant = SceneMaterialLayerSample.Constant(new Vector4(0.502f, 0.502f, 1, 1), SceneColorSpace.Unknown);
        Assert.Null(constant.Binding);
        Assert.Null(constant.Swizzle);
        Assert.Equal(new Vector4(0.502f, 0.502f, 1, 1), constant.Value);
        Assert.Equal(SceneColorSpace.Unknown, constant.ValueSpace);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneMaterialLayerSample.Constant(new Vector4(float.NaN), SceneColorSpace.Linear));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneMaterialLayerSample.Constant(Vector4.One, (SceneColorSpace)7));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneMaterialLayerSample.Texture(new SceneTextureBinding(-1, 0), SceneTextureSwizzle.Identity));
        Assert.Throws<ArgumentNullException>(() =>
            SceneMaterialLayerSample.Texture(new SceneTextureBinding(0, 0), null!));
    }

    /// <summary>Nonfinite tints, normal scales and intensities are refused; finite values pass.</summary>
    [Fact]
    public void NonfiniteNumbersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneMaterialLayerTint(new Vector4(float.NaN), SceneMaterialLayerTintOperation.Lerp));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialLayer([]) { NormalScale = float.NaN });
        Assert.Equal(0.825f, new SceneMaterialLayer([]) { NormalScale = 0.825f }.NormalScale);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneMaterialLayerMask(float.NegativeInfinity, SceneMaterialLayerMaskRemap.Identity));
    }

    /// <summary>Mask and coverage vertex terms read exactly one component; a tint may read four.</summary>
    [Fact]
    public void MaskAndCoverageVertexTermsReadOneComponent()
    {
        var two = new SceneVertexAttributeSelection(ColorStream, 0, 2);
        var one = new SceneVertexAttributeSelection(ColorStream, 2, 1);
        Assert.Throws<ArgumentException>(() => new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity)
        {
            Vertex = two
        });
        Assert.Throws<ArgumentException>(() => new SceneMaterialLayerOpacity(0, Rule()) { Vertex = two });
        Assert.Same(one, new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity) { Vertex = one }.Vertex);
        Assert.Same(one, new SceneMaterialLayerOpacity(0, Rule()) { Vertex = one }.Vertex);
        var tint = new SceneMaterialLayerTint(Vector4.One, SceneMaterialLayerTintOperation.Multiply,
            new SceneVertexAttributeSelection(ColorStream, 0, 4) { DecodeSrgb = true });
        Assert.True(tint.VertexColor!.DecodeSrgb);
    }

    /// <summary>Only a Normal input declares an encoding and only a non-normal input takes a mask.</summary>
    [Fact]
    public void NormalInputsDeclareEncodingsAndRejectMasks()
    {
        Assert.Throws<ArgumentException>(() => Input(SceneMaterialLayerInputRole.BaseColor, Linear(1)) with
        {
            NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ
        });
        Assert.Equal(SceneNormalEncoding.SignedXyReconstructZ,
            (Input(SceneMaterialLayerInputRole.Normal, Linear(0)) with
            {
                NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ
            }).NormalEncoding);
        Assert.Throws<ArgumentException>(() => Input(SceneMaterialLayerInputRole.Normal, Linear(0)) with
        {
            Mask = Maskless()
        });
        Assert.NotNull((Input(SceneMaterialLayerInputRole.Emissive, Linear(1)) with { Mask = Maskless() }).Mask);
        Assert.Throws<ArgumentOutOfRangeException>(() => Input(SceneMaterialLayerInputRole.Other, Linear(1)) with
        {
            SourceSlot = -1
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => Input((SceneMaterialLayerInputRole)99, Linear(1)));
    }

    /// <summary>A coordinate generator refuses a zero texel size and nonfinite constants; the BoS constants pass.</summary>
    [Fact]
    public void GeneratorConstantsAreChecked()
    {
        var generator = BosPs2Generator();
        Assert.Equal(new Vector2(128, 128), generator.TexelSize);
        Assert.Equal(SceneGeneratorVectorSpace.NodeLocalNormal, generator.VectorSpace);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureCoordinateGenerator(
            SceneTextureCoordinateGeneratorKind.ViewSphereScreen, NormalStream, Vector2.Zero, 1, Vector2.One,
            Vector2.One, new Vector2(128, 0), SceneTextureCoordinateInterpolation.ScreenLinear, Rule()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureCoordinateGenerator(
            SceneTextureCoordinateGeneratorKind.ViewSphereScreen, NormalStream, Vector2.Zero, float.NaN, Vector2.One,
            Vector2.One, Vector2.One, SceneTextureCoordinateInterpolation.ScreenLinear, Rule()));
        Assert.Throws<ArgumentException>(() => new SceneTextureCoordinateGenerator(
            SceneTextureCoordinateGeneratorKind.ViewSphereScreen, " ", Vector2.Zero, 1, Vector2.One, Vector2.One,
            Vector2.One, SceneTextureCoordinateInterpolation.ScreenLinear, Rule()));
        Assert.Throws<ArgumentOutOfRangeException>(() => generator with
        {
            StaticAverageSample = new Vector3(float.NaN)
        });
    }
}
