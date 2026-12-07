// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneDeclaredAlphaFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the blended-draw-with-cutoff reading of a blend declared with an enabled alpha test.</summary>
public sealed class SceneNativeAlphaRuleTests
{
    /// <summary>Exact source-over with an exactly representable GreaterEqual reference is an exact Blend cutoff.</summary>
    [Fact]
    public void GreaterEqualOverSourceOverIsAnExactBlendCutoff()
    {
        var state = new SceneRenderState(Over(), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5));

        var rule = SceneNativeAlphaRule.Derive(state);

        Assert.Equal(SceneAlphaMode.Blend, rule.Mode);
        Assert.Equal(.5f, rule.Cutoff);
        Assert.True(rule.IsExact);
        Assert.False(rule.RequiresConversion);
        // The existing summary is unchanged: it still gives the pair no single portable mode.
        Assert.Null(SceneMaterialAlphaSummary.Derive(state).Mode);
    }

    /// <summary>An exact additive blend keeps its mode under the same cutoff reading.</summary>
    [Fact]
    public void ExactAdditiveBlendKeepsItsMode()
    {
        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(Add(),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .25)));

        Assert.Equal(SceneAlphaMode.Additive, rule.Mode);
        Assert.Equal(.25f, rule.Cutoff);
        Assert.True(rule.IsExact);
    }

    /// <summary>An exact subtractive blend keeps its mode under the same cutoff reading.</summary>
    [Fact]
    public void ExactSubtractiveBlendKeepsItsMode()
    {
        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(Subtract(),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .25)));

        Assert.Equal(SceneAlphaMode.Subtractive, rule.Mode);
        Assert.Equal(.25f, rule.Cutoff);
        Assert.True(rule.IsExact);
    }

    /// <summary>
    ///     A byte reference that no single represents, and every strict Greater test, take Core's conversion: the first
    ///     single at or above (strictly above for Greater) the reference, the same cutoff a mask draws.
    /// </summary>
    /// <param name="compare">GreaterEqual or Greater.</param>
    /// <param name="raw">The raw eight-bit reference, or a negative value for none.</param>
    /// <param name="reference">The normalized reference.</param>
    [Theory]
    [InlineData(SceneCompareFunction.GreaterEqual, 16, 16 / 255d)]
    [InlineData(SceneCompareFunction.GreaterEqual, 32, 32 / 255d)]
    [InlineData(SceneCompareFunction.Greater, 128, 128 / 255d)]
    [InlineData(SceneCompareFunction.Greater, -1, .5)]
    public void ConvertedReferencesUseCoresRule(SceneCompareFunction compare, int raw, double reference)
    {
        var test = new SceneAlphaTest(compare, reference, raw < 0 ? null : (ulong)raw);
        var mask = SceneMaterialAlphaSummary.Derive(new SceneRenderState(Over(false), test));

        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(Over(), test));

        Assert.Equal(SceneAlphaMode.Blend, rule.Mode);
        Assert.NotNull(mask.Cutoff);
        Assert.Equal(BitConverter.SingleToInt32Bits(mask.Cutoff!.Value),
            BitConverter.SingleToInt32Bits(rule.Cutoff!.Value));
        Assert.False(rule.IsExact);
        Assert.True(rule.RequiresConversion);
        Assert.True(rule.Cutoff >= reference);
        if (compare == SceneCompareFunction.Greater)
        {
            Assert.True(rule.Cutoff > reference);
        }
    }

    /// <summary>Greater at zero converts to the smallest subnormal single, which the rule documents rather than special-cases.</summary>
    [Fact]
    public void GreaterAtZeroIsTheSmallestSubnormal()
    {
        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(Over(),
            new SceneAlphaTest(SceneCompareFunction.Greater, 0, 0)));

        Assert.Equal(SceneAlphaMode.Blend, rule.Mode);
        Assert.Equal(float.Epsilon, rule.Cutoff);
    }

    /// <summary>A recognizable RGB blend whose separate alpha equation differs from the profile is not exact and has no reading.</summary>
    [Fact]
    public void InexactBlendPartHasNoReading()
    {
        var over = new SceneBlendEquation(SourceAlpha, InverseSourceAlpha);
        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(new SceneBlendState(over, over),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5)));

        Assert.Null(rule.Mode);
        Assert.Null(rule.Cutoff);
        Assert.False(rule.IsExact);
        Assert.False(rule.RequiresConversion);
        Assert.Contains("blend part", rule.Reason, StringComparison.Ordinal);
    }

    /// <summary>Unrecognized blend algebra and an opaque replacement blend have no blended reading.</summary>
    /// <param name="replace">Whether the blend is ONE/ZERO replacement instead of a Min operation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonBlendingAlgebraHasNoReading(bool replace)
    {
        var equation = replace
            ? new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero)
            : new SceneBlendEquation(SourceAlpha, InverseSourceAlpha, SceneBlendOperation.Min);
        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(new SceneBlendState(equation, equation),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5)));

        Assert.Null(rule.Mode);
    }

    /// <summary>A reference outside [0,1] or a compare the mask cannot express has no cutoff.</summary>
    /// <param name="compare">The source compare.</param>
    /// <param name="reference">The source reference.</param>
    [Theory]
    [InlineData(SceneCompareFunction.GreaterEqual, -.25)]
    [InlineData(SceneCompareFunction.GreaterEqual, 1.5)]
    [InlineData(SceneCompareFunction.Greater, 1)]
    [InlineData(SceneCompareFunction.Less, .5)]
    [InlineData(SceneCompareFunction.Equal, .5)]
    [InlineData(SceneCompareFunction.Always, 0)]
    public void TestPartWithoutAMaskCutoffHasNoReading(SceneCompareFunction compare, double reference)
    {
        var rule = SceneNativeAlphaRule.Derive(new SceneRenderState(Over(), new SceneAlphaTest(compare, reference)));

        Assert.Null(rule.Mode);
        Assert.Contains("test part", rule.Reason, StringComparison.Ordinal);
    }

    /// <summary>The rule reads only a pair with both halves declared and enabled.</summary>
    [Fact]
    public void OnlyAnEnabledPairApplies()
    {
        var test = new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5);
        var disabledTest = new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5, enabled: false);

        Assert.Null(SceneNativeAlphaRule.Derive(null).Mode);
        Assert.Null(SceneNativeAlphaRule.Derive(new SceneRenderState()).Mode);
        Assert.Null(SceneNativeAlphaRule.Derive(new SceneRenderState(Over())).Mode);
        Assert.Null(SceneNativeAlphaRule.Derive(new SceneRenderState(alphaTest: test)).Mode);
        Assert.Null(SceneNativeAlphaRule.Derive(new SceneRenderState(Over(false), test)).Mode);
        Assert.Null(SceneNativeAlphaRule.Derive(new SceneRenderState(Over(), disabledTest)).Mode);
    }

    /// <summary>Deriving leaves the declared state and its parts exactly as they were.</summary>
    [Fact]
    public void TheDeclaredStateIsNotChanged()
    {
        var blend = Over();
        var test = new SceneAlphaTest(SceneCompareFunction.Greater, 16 / 255d, 16);
        var state = new SceneRenderState(blend, test);

        _ = SceneNativeAlphaRule.Derive(state);

        Assert.Same(blend, state.Blend);
        Assert.Same(test, state.AlphaTest);
        Assert.True(blend.Enabled);
        Assert.True(test.Enabled);
        Assert.Equal(SceneCompareFunction.Greater, test.Compare);
        Assert.Equal(16UL, test.RawReference);
        Assert.Equal(Vector4.One, blend.ColorEquation.DestinationFactor.Constant);
    }
}
