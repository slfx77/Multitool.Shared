// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks reusable source-factor algebra independently of a fixed material rest value.</summary>
public sealed class SceneTextureLayerProjectionTests
{
    /// <summary>RGB modulation and independent alpha replacement retain signed coefficients and source participation.</summary>
    [Fact]
    public void MixedEquationsMatchIndependentLayerEvaluation()
    {
        var layer = Layer(Multiply(), Replace(), new Vector4(.5f, -.25f, .75f, .5f),
            new Vector4(2, 4, .5f, 2));
        Assert.True(SceneTextureLayerProjection.TryCreate(layer, 15, out var projection));
        Assert.Equal(15, projection.ConsumedChannels);
        Assert.Equal(new SceneTextureLayerComponentProjection(true, 1), projection.GetComponent(0));
        Assert.Equal(new SceneTextureLayerComponentProjection(true, -1), projection.GetComponent(1));
        Assert.Equal(new SceneTextureLayerComponentProjection(true, .375), projection.GetComponent(2));
        Assert.Equal(new SceneTextureLayerComponentProjection(false, 1), projection.GetComponent(3));
        Assert.Equal(0, projection.GetComponent(3).SourceMultiplier);
        Assert.Equal(1, projection.GetComponent(3).Constant);
        var sample = new Vector4(.125f, .5f, .75f, .25f);
        var source = new Vector4(.25f, -.5f, 2, -3);
        var expected = new Vector4(sample.X * source.X, -sample.Y * source.Y,
            sample.Z * source.Z * .375f, sample.W);
        Assert.Equal(expected, layer.Evaluate(sample, source));
    }

    /// <summary>Equivalent destination-side modulation and alpha aliases use the same source participation.</summary>
    [Fact]
    public void EquivalentModulationSpellingsRemainRecognized()
    {
        var color = new SceneBlendEquation(SceneBlendTerm.Zero,
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceColor), clamp: false);
        var alpha = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationAlpha),
            SceneBlendTerm.Zero, clamp: false);
        Assert.True(SceneTextureLayerProjection.TryCreate(Layer(color, alpha), 15, out var projection));
        for (var component = 0; component < 4; component++)
        {
            Assert.Equal(new SceneTextureLayerComponentProjection(true, 1), projection.GetComponent(component));
        }
    }

    /// <summary>Products preserve tiny and large Float32 coefficients in binary64 before curve conversion.</summary>
    [Fact]
    public void CoefficientMultiplicationDoesNotRoundToFloat32()
    {
        var layer = Layer(Multiply(), Multiply(), new Vector4(float.Epsilon, float.MaxValue, 1, 1),
            new Vector4(float.Epsilon, float.MaxValue, 1, 1));
        Assert.True(SceneTextureLayerProjection.TryCreate(layer, 3, out var projection));
        Assert.Equal((double)float.Epsilon * float.Epsilon, projection.GetComponent(0).Multiplier);
        Assert.True(projection.GetComponent(0).Multiplier > 0);
        Assert.Equal((double)float.MaxValue * float.MaxValue, projection.GetComponent(1).Multiplier);
        Assert.True(double.IsFinite(projection.GetComponent(1).Multiplier));
        Assert.Throws<ArgumentOutOfRangeException>(() => projection.GetComponent(2));
    }

    /// <summary>Only consumed equations and selectors participate; a final clamp applies to every channel.</summary>
    [Fact]
    public void ConsumedMaskSeparatesIndependentAlphaAndColor()
    {
        var swizzle = new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green,
            SceneTextureChannel.Blue, SceneTextureChannel.Red);
        var alphaClamped = Layer(Multiply(), Multiply(true), swizzle: swizzle);
        Assert.True(SceneTextureLayerProjection.TryCreate(alphaClamped, 7, out var projection));
        Assert.Equal(7, projection.ConsumedChannels);
        Assert.False(SceneTextureLayerProjection.TryCreate(alphaClamped, 8, out _));
        Assert.False(SceneTextureLayerProjection.TryCreate(Layer(Multiply(), Multiply(), clampResult: true), 1, out _));
        var additive = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, clamp: false);
        Assert.False(SceneTextureLayerProjection.TryCreate(Layer(additive, Multiply()), 1, out _));
        Assert.True(SceneTextureLayerProjection.TryCreate(Layer(additive, Multiply()), 8, out _));
    }

    /// <summary>Static rest-specific clamp admission is preserved while the dynamic proof remains conservative.</summary>
    [Fact]
    public void StaticSummaryStillAdmitsOnlyInactiveRestClamps()
    {
        var layer = Layer(Multiply(true), Multiply(true), clampResult: true);
        var replace = Replace();
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var safe = SceneMaterialSummary.Derive("safe", new SceneMaterialSource(new Vector4(.5f), true,
            SceneLightingModel.Lambert, [layer]), state);
        Assert.Equal(layer.Binding, safe.Material.Texture);
        Assert.Equal(new Vector4(.5f), safe.Material.BaseColor);
        Assert.DoesNotContain(safe.Issues, issue => issue.Feature.StartsWith("layers/", StringComparison.Ordinal));
        Assert.False(SceneTextureLayerProjection.TryCreate(layer, 15, out _));
        var active = SceneMaterialSummary.Derive("active", new SceneMaterialSource(new Vector4(2), true,
            SceneLightingModel.Lambert, [layer]), state);
        Assert.Null(active.Material.Texture);
        Assert.Contains(active.Issues, issue => issue.Feature == "layers/0");
    }

    /// <summary>Neither identity nor layer proof invents a coefficient for an invalid channel mask.</summary>
    [Fact]
    public void IdentityAndMasksAreExplicit()
    {
        var identity = SceneTextureLayerProjection.Identity(8);
        Assert.Equal(new SceneTextureLayerComponentProjection(true, 1), identity.GetComponent(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => identity.GetComponent(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneTextureLayerProjection.Identity(0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneTextureLayerProjection.TryCreate(Layer(Multiply(), Multiply()), 16, out _));
    }

    /// <summary>Builds one exact sampled-channel modulation equation.</summary>
    /// <param name="clamp">Whether the equation declares a clamp before layer result scaling.</param>
    /// <returns>An immutable source-times-prior equation.</returns>
    private static SceneBlendEquation Multiply(bool clamp = false)
    {
        return new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: clamp);
    }

    /// <summary>Builds an unclamped sampled-channel replacement equation.</summary>
    /// <returns>An equation independent of the previous material factor.</returns>
    private static SceneBlendEquation Replace()
    {
        return new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
    }

    /// <summary>Creates a base occurrence with independently selected algebra and channel parameters.</summary>
    /// <param name="color">The RGB equation.</param>
    /// <param name="alpha">The independent alpha equation.</param>
    /// <param name="constant">Optional sampled-channel tint.</param>
    /// <param name="scale">Optional result multiplier.</param>
    /// <param name="swizzle">Optional channel selectors.</param>
    /// <param name="clampResult">Whether the final layer result is clamped.</param>
    /// <returns>An immutable source layer.</returns>
    private static SceneTextureLayer Layer(SceneBlendEquation color, SceneBlendEquation alpha,
        Vector4? constant = null, Vector4? scale = null, SceneTextureSwizzle? swizzle = null, bool clampResult = false)
    {
        return new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0),
            swizzle ?? SceneTextureSwizzle.Identity, color, alpha,
            scale ?? Vector4.One, constant ?? Vector4.One, clampResult);
    }
}
