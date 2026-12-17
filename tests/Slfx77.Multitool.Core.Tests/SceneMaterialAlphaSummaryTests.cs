using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable alpha derivation without erasing independent source state or inventing defaults.</summary>
public sealed class SceneMaterialAlphaSummaryTests
{
    /// <summary>Absent declarations keep an opaque candidate conditional rather than inventing disabled engine state.</summary>
    [Fact]
    public void AbsentDeclarationsNeverProduceAnExactSummary()
    {
        var missing = SceneMaterialAlphaSummary.Derive(null);
        var empty = SceneMaterialAlphaSummary.Derive(new SceneRenderState());
        Assert.Equal(SceneAlphaMode.Opaque, missing.Mode);
        Assert.Equal(missing.Reason, empty.Reason);
        Assert.False(missing.IsExact);
        Assert.False(empty.IsExact);
        Assert.False(missing.RequiresConversion);
        Assert.Null(missing.Cutoff);
        Assert.Contains("undeclared", missing.Reason, StringComparison.Ordinal);
    }

    /// <summary>Explicit disablement ignores retained active-looking equations and thresholds without changing them.</summary>
    [Fact]
    public void DisabledDeclarationsProduceOpaqueAndPreserveSourceState()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One,
            SceneBlendOperation.ReverseSubtract, false);
        var blend = new SceneBlendState(equation, equation, false);
        var test = new SceneAlphaTest(SceneCompareFunction.Never, 999, 999, false);
        var state = new SceneRenderState(blend, test);
        var summary = SceneMaterialAlphaSummary.Derive(state);
        Assert.Equal(SceneAlphaMode.Opaque, summary.Mode);
        Assert.True(summary.IsExact);
        Assert.False(summary.RequiresConversion);
        Assert.Null(summary.Cutoff);
        Assert.Same(equation, state.Blend!.ColorEquation);
        Assert.Same(test, state.AlphaTest);
        Assert.Equal(999d, test.Reference);
        Assert.False(blend.Enabled);
    }

    /// <summary>Enabled ONE/ZERO replacement is opaque in the normalized visibility summary.</summary>
    /// <param name="clamp">Whether both source equations declare final clamping.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IdentityReplacementIsOpaque(bool clamp)
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: clamp);
        var summary = Derive(new SceneBlendState(equation, equation));
        Assert.Equal(SceneAlphaMode.Opaque, summary.Mode);
        Assert.True(summary.IsExact);
        Assert.Null(summary.Cutoff);
    }

    /// <summary>Standard transparency uses source alpha for RGB and ONE for the separate source-alpha factor.</summary>
    /// <param name="clamp">Whether both source equations declare final clamping.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandardBlendMatchesBothEquations(bool clamp)
    {
        var blend = StandardBlend(clamp);
        var summary = Derive(blend);
        Assert.Equal(SceneAlphaMode.Blend, summary.Mode);
        Assert.True(summary.IsExact);
        Assert.False(summary.RequiresConversion);
        var source = new Vector4(.2f, .4f, .6f, .5f);
        var destination = new Vector4(.8f, .2f, .4f, .25f);
        Assert.Equal(new Vector4(.5f, .3f, .5f, .625f), blend.Evaluate(source, destination));
    }

    /// <summary>Using source alpha in both channels squares the alpha term and cannot pass as the standard profile.</summary>
    [Fact]
    public void FamiliarRgbDoesNotHideAnIncompatibleAlphaEquation()
    {
        var rgb = StandardBlend().ColorEquation;
        var summary = Derive(new SceneBlendState(rgb, rgb));
        Assert.Equal(SceneAlphaMode.Blend, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.True(summary.RequiresConversion);
        Assert.Contains("separate alpha equation", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Source-alpha/ONE RGB with ONE/ONE alpha matches the nonpremultiplied additive profile.</summary>
    [Fact]
    public void AdditiveBlendMatchesSeparateAlphaSemantics()
    {
        var blend = new SceneBlendState(new SceneBlendEquation(SourceAlpha(), SceneBlendTerm.One),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One));
        var summary = Derive(blend);
        Assert.Equal(SceneAlphaMode.Additive, summary.Mode);
        Assert.True(summary.IsExact);
        Assert.False(summary.RequiresConversion);
        Assert.Equal(new Vector4(.6f, .6f, .6f, 1),
            blend.Evaluate(new Vector4(.8f, .8f, .8f, .5f), new Vector4(.2f, .2f, .2f, .75f)));
    }

    /// <summary>ONE/ONE remains an additive candidate but cannot silently gain the legacy source-alpha multiplier.</summary>
    [Fact]
    public void OneOneRequiresExplicitAlphaOrPremultiplicationLowering()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One);
        var summary = Derive(new SceneBlendState(equation, equation));
        Assert.Equal(SceneAlphaMode.Additive, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.True(summary.RequiresConversion);
        Assert.Contains("ignores source alpha", summary.Reason, StringComparison.Ordinal);
        Assert.Contains("premultiplied", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Unclamped additive outputs retain their HDR limitation instead of being admitted to the normalized profile.</summary>
    [Fact]
    public void AdditiveWithoutFinalClampingIsInexact()
    {
        var summary = Derive(new SceneBlendState(
            new SceneBlendEquation(SourceAlpha(), SceneBlendTerm.One, clamp: false),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, clamp: false)));
        Assert.Equal(SceneAlphaMode.Additive, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.Contains("Unclamped", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Source-alpha/ONE RGB under reverse subtraction, with a ZERO/ONE alpha equation that keeps destination alpha,
    ///     matches the nonpremultiplied subtractive profile; final clamping holds the result at zero.
    /// </summary>
    /// <param name="alphaOperation">Addition or reverse subtraction of ZERO/ONE alpha; both give destination alpha.</param>
    [Theory]
    [InlineData(SceneBlendOperation.Add)]
    [InlineData(SceneBlendOperation.ReverseSubtract)]
    public void SubtractiveBlendMatchesSeparateAlphaSemantics(SceneBlendOperation alphaOperation)
    {
        var blend = SubtractiveBlend(new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One, alphaOperation));
        var summary = Derive(blend);
        Assert.Equal(SceneAlphaMode.Subtractive, summary.Mode);
        Assert.True(summary.IsExact);
        Assert.False(summary.RequiresConversion);
        Assert.Null(summary.Cutoff);
        Assert.Equal(new Vector4(.875f, .5f, .125f, .25f),
            blend.Evaluate(new Vector4(.25f, .5f, .75f, .5f), new Vector4(1, .75f, .5f, .25f)));
        Assert.Equal(new Vector4(0, 0, 0, .5f), blend.Evaluate(Vector4.One, new Vector4(.25f, .25f, .25f, .5f)));
    }

    /// <summary>Subtractive RGB with ONE/ONE alpha keeps its candidate but cannot claim the profile's kept alpha.</summary>
    [Fact]
    public void SubtractiveRgbDoesNotHideAnIncompatibleAlphaEquation()
    {
        var summary = Derive(SubtractiveBlend(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One)));
        Assert.Equal(SceneAlphaMode.Subtractive, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.True(summary.RequiresConversion);
        Assert.Contains("separate alpha equation", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Unclamped subtractive output keeps its own limitation instead of the additive text.</summary>
    [Fact]
    public void SubtractiveWithoutFinalClampingIsInexact()
    {
        var summary = Derive(new SceneBlendState(
            new SceneBlendEquation(SourceAlpha(), SceneBlendTerm.One, SceneBlendOperation.ReverseSubtract, false),
            new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One, clamp: false)));
        Assert.Equal(SceneAlphaMode.Subtractive, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.Contains("Unclamped subtractive", summary.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("additive", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>ONE/ONE reverse subtraction is a subtractive candidate that cannot silently gain the alpha multiplier.</summary>
    [Fact]
    public void OneOneReverseSubtractionRequiresExplicitAlphaLowering()
    {
        var summary = Derive(new SceneBlendState(
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, SceneBlendOperation.ReverseSubtract),
            new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One)));
        Assert.Equal(SceneAlphaMode.Subtractive, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.True(summary.RequiresConversion);
        Assert.Contains("ONE/ONE ignores source alpha", summary.Reason, StringComparison.Ordinal);
        Assert.Contains("portable Subtractive profile", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Forward subtraction takes the destination from the source, so it is not the subtractive profile.</summary>
    [Fact]
    public void ForwardSubtractionHasNoSubtractiveMode()
    {
        var summary = Derive(new SceneBlendState(
            new SceneBlendEquation(SourceAlpha(), SceneBlendTerm.One, SceneBlendOperation.Subtract),
            new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One)));
        Assert.Null(summary.Mode);
        Assert.False(summary.IsExact);
    }

    /// <summary>A common mode does not preserve independently declared RGB and alpha clamping.</summary>
    [Fact]
    public void DifferentChannelClampDeclarationsAreExplicitlyInexact()
    {
        var standard = StandardBlend();
        var summary = Derive(new SceneBlendState(standard.ColorEquation,
            new SceneBlendEquation(SceneBlendTerm.One, InverseSourceAlpha(), clamp: false)));
        Assert.Equal(SceneAlphaMode.Blend, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.Contains("different final clamping", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>A nonstandard RGB channel prevents a false match even when the other two channels match.</summary>
    [Fact]
    public void PerChannelRgbDisagreementHasNoPortableMode()
    {
        var source = new SceneBlendTerm(Vector4.Zero, new Vector4(1, .5f, 1, 7), SceneBlendInput.SourceAlpha);
        var standard = StandardBlend();
        var summary = Derive(new SceneBlendState(new SceneBlendEquation(source, InverseSourceAlpha()),
            standard.AlphaEquation));
        Assert.Null(summary.Mode);
        Assert.False(summary.IsExact);
        Assert.Null(summary.Cutoff);
    }

    /// <summary>Destination-dependent RGB factors cannot be inferred from a few convenient test colors.</summary>
    /// <param name="input">The active destination or component-dependent source input.</param>
    [Theory]
    [InlineData(SceneBlendInput.DestinationAlpha)]
    [InlineData(SceneBlendInput.DestinationColor)]
    [InlineData(SceneBlendInput.SourceColor)]
    [InlineData(SceneBlendInput.SourceAlphaSaturate)]
    public void UnrecognizedActiveFactorsHaveNoPortableMode(SceneBlendInput input)
    {
        var factor = new SceneBlendTerm(Vector4.Zero, Vector4.One, input);
        var summary = Derive(new SceneBlendState(new SceneBlendEquation(factor, InverseSourceAlpha()),
            StandardBlend().AlphaEquation));
        Assert.Null(summary.Mode);
        Assert.False(summary.IsExact);
        Assert.Contains("destination-dependent", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Non-addition operations cannot acquire a blend mode from otherwise familiar factors.</summary>
    /// <param name="operation">The retained source operation outside the recognized portable profiles.</param>
    [Theory]
    [InlineData(SceneBlendOperation.Subtract)]
    [InlineData(SceneBlendOperation.ReverseSubtract)]
    [InlineData(SceneBlendOperation.Min)]
    [InlineData(SceneBlendOperation.Max)]
    public void OtherOperationsHaveNoInventedMode(SceneBlendOperation operation)
    {
        var summary = Derive(new SceneBlendState(
            new SceneBlendEquation(SourceAlpha(), InverseSourceAlpha(), operation),
            StandardBlend().AlphaEquation));
        Assert.Null(summary.Mode);
        Assert.False(summary.IsExact);
    }

    /// <summary>DestinationColor's alpha is destination alpha and must not be mistaken for SourceColor's alpha alias.</summary>
    [Fact]
    public void DestinationAlphaFactorsCannotMasqueradeAsSourceAlpha()
    {
        var inverse = new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.DestinationColor);
        var summary = Derive(new SceneBlendState(StandardBlend().ColorEquation,
            new SceneBlendEquation(SceneBlendTerm.One, inverse)));
        Assert.Equal(SceneAlphaMode.Blend, summary.Mode);
        Assert.False(summary.IsExact);
        Assert.Contains("separate alpha equation", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Constants remain constants when selector scales are zero, regardless of their retained input selector.</summary>
    /// <param name="input">An inactive selector whose declaration must survive recognition.</param>
    [Theory]
    [InlineData(SceneBlendInput.Zero)]
    [InlineData(SceneBlendInput.SourceColor)]
    [InlineData(SceneBlendInput.DestinationColor)]
    [InlineData(SceneBlendInput.SourceAlpha)]
    [InlineData(SceneBlendInput.DestinationAlpha)]
    [InlineData(SceneBlendInput.SourceAlphaSaturate)]
    public void ZeroScaleConstantFactorsIgnoreRetainedSelectors(SceneBlendInput input)
    {
        var one = new SceneBlendTerm(Vector4.One, Vector4.Zero, input);
        var zero = new SceneBlendTerm(Vector4.Zero, Vector4.Zero, input);
        var equation = new SceneBlendEquation(one, zero);
        Assert.True(Derive(new SceneBlendState(equation, equation)).IsExact);
        Assert.Equal(input, one.Input);
    }

    /// <summary>The Zero selector discards scales, and unused RGB/alpha vector components do not contaminate recognition.</summary>
    [Fact]
    public void UnusedComponentsAndZeroSelectorScalesRemainUninterpreted()
    {
        var rgbOne = new SceneBlendTerm(new Vector4(1, 1, 1, -31), new Vector4(9, 8, 7, 6));
        var rgbZero = new SceneBlendTerm(new Vector4(0, 0, 0, 400), new Vector4(4, 3, 2, 1));
        var alphaOne = new SceneBlendTerm(new Vector4(500, 600, 700, -1),
            new Vector4(-3, -4, -5, 2), SceneBlendInput.SourceAlphaSaturate);
        var alphaZero = new SceneBlendTerm(new Vector4(900, 800, 700, 0), Vector4.Zero,
            SceneBlendInput.DestinationColor);
        var summary = Derive(new SceneBlendState(new SceneBlendEquation(rgbOne, rgbZero),
            new SceneBlendEquation(alphaOne, alphaZero)));
        Assert.Equal(SceneAlphaMode.Opaque, summary.Mode);
        Assert.True(summary.IsExact);
    }

    /// <summary>SourceColor's alpha component is source alpha, while RGB components are not interchangeable.</summary>
    [Fact]
    public void AlphaSourceColorAliasIsRecognized()
    {
        var inverse = new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceColor);
        var summary = Derive(new SceneBlendState(StandardBlend().ColorEquation,
            new SceneBlendEquation(SceneBlendTerm.One, inverse)));
        Assert.Equal(SceneAlphaMode.Blend, summary.Mode);
        Assert.True(summary.IsExact);
    }

    /// <summary>A representable greater-than-or-equal reference maps to an exact mask without a fabricated cutoff.</summary>
    /// <param name="reference">An exactly representable normalized source reference.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(.5d)]
    [InlineData(1d)]
    public void GreaterEqualHasAnExactMaskWhenThresholdIsRepresentable(double reference)
    {
        var summary = DeriveTest(new SceneAlphaTest(SceneCompareFunction.GreaterEqual, reference));
        Assert.Equal(SceneAlphaMode.Mask, summary.Mode);
        Assert.Equal((float)reference, summary.Cutoff);
        Assert.True(summary.IsExact);
        Assert.False(summary.RequiresConversion);
    }

    /// <summary>A source double threshold that cannot survive the portable float field is explicitly converted.</summary>
    [Fact]
    public void NonRepresentableGreaterEqualThresholdIsConvertedUpward()
    {
        const double reference = .1;
        var summary = DeriveTest(new SceneAlphaTest(SceneCompareFunction.GreaterEqual, reference));
        var cutoff = Assert.IsType<float>(summary.Cutoff);
        Assert.False(summary.IsExact);
        Assert.True(summary.RequiresConversion);
        Assert.True(cutoff >= reference);
        Assert.True(float.BitDecrement(cutoff) < reference);
        Assert.Contains("Converted", summary.Reason, StringComparison.Ordinal);
    }

    /// <summary>Strict testing advances to the next single and explicitly limits equivalence to single-precision inputs.</summary>
    [Fact]
    public void GreaterUsesAnExplicitlyConvertedStrictCutoff()
    {
        var test = new SceneAlphaTest(SceneCompareFunction.Greater, .5, 128);
        var summary = DeriveTest(test);
        Assert.Equal(SceneAlphaMode.Mask, summary.Mode);
        Assert.Equal(float.BitIncrement(.5f), summary.Cutoff);
        Assert.False(summary.IsExact);
        Assert.True(summary.RequiresConversion);
        Assert.Contains("single-precision", summary.Reason, StringComparison.Ordinal);
        Assert.Equal(.5, test.Reference);
        Assert.Equal(128UL, test.RawReference);
    }

    /// <summary>Strict comparison beyond the last portable alpha value has no substitute threshold.</summary>
    [Fact]
    public void GreaterThanOneDoesNotInventAMaskCutoff()
    {
        var summary = DeriveTest(new SceneAlphaTest(SceneCompareFunction.Greater, 1));
        Assert.Null(summary.Mode);
        Assert.Null(summary.Cutoff);
        Assert.False(summary.IsExact);
    }

    /// <summary>Other comparisons retain an unavailable result rather than silently becoming a greater-than-or-equal test.</summary>
    /// <param name="compare">A comparison not expressible by the portable mask.</param>
    [Theory]
    [InlineData(SceneCompareFunction.Never)]
    [InlineData(SceneCompareFunction.Less)]
    [InlineData(SceneCompareFunction.Equal)]
    [InlineData(SceneCompareFunction.LessEqual)]
    [InlineData(SceneCompareFunction.NotEqual)]
    [InlineData(SceneCompareFunction.Always)]
    public void OtherComparisonsHaveNoInventedCutoff(SceneCompareFunction compare)
    {
        var summary = DeriveTest(new SceneAlphaTest(compare, .5));
        Assert.Null(summary.Mode);
        Assert.Null(summary.Cutoff);
        Assert.False(summary.IsExact);
    }

    /// <summary>Non-normalized references remain source data rather than being clamped into the portable mask domain.</summary>
    /// <param name="reference">The source threshold outside the portable range.</param>
    [Theory]
    [InlineData(-.01)]
    [InlineData(1.01)]
    [InlineData(128d)]
    public void OutOfRangeReferencesHaveNoInventedCutoff(double reference)
    {
        var summary = DeriveTest(new SceneAlphaTest(SceneCompareFunction.GreaterEqual, reference));
        Assert.Null(summary.Mode);
        Assert.Null(summary.Cutoff);
        Assert.False(summary.IsExact);
    }

    /// <summary>Enabled test and blend remain combined behavior, even for an otherwise recognizable blend.</summary>
    [Fact]
    public void BlendAndTestAreNeverCollapsedIntoOneMode()
    {
        var blend = StandardBlend();
        var test = new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5);
        var state = new SceneRenderState(blend, test);
        var summary = SceneMaterialAlphaSummary.Derive(state);
        Assert.Null(summary.Mode);
        Assert.Null(summary.Cutoff);
        Assert.False(summary.IsExact);
        Assert.Contains("both enabled", summary.Reason, StringComparison.Ordinal);
        Assert.Same(blend, state.Blend);
        Assert.Same(test, state.AlphaTest);
    }

    /// <summary>Recognizable partial declarations retain candidates while identifying the missing independent state.</summary>
    [Fact]
    public void PartialStateCannotClaimAnExactMapping()
    {
        var mask = SceneMaterialAlphaSummary.Derive(new SceneRenderState(
            alphaTest: new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .25)));
        var blend = SceneMaterialAlphaSummary.Derive(new SceneRenderState(StandardBlend()));
        Assert.Equal(SceneAlphaMode.Mask, mask.Mode);
        Assert.Equal(.25f, mask.Cutoff);
        Assert.False(mask.IsExact);
        Assert.Contains("Blend state is undeclared", mask.Reason, StringComparison.Ordinal);
        Assert.Equal(SceneAlphaMode.Blend, blend.Mode);
        Assert.False(blend.IsExact);
        Assert.Contains("Alpha-test state is undeclared", blend.Reason, StringComparison.Ordinal);
    }

    /// <summary>Builds a blend-only source declaration with an explicitly disabled independent alpha test.</summary>
    /// <param name="blend">The source blend declaration under test.</param>
    /// <returns>The alpha summary without any missing declaration.</returns>
    private static SceneMaterialAlphaSummary Derive(SceneBlendState blend)
    {
        return SceneMaterialAlphaSummary.Derive(new SceneRenderState(blend,
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false)));
    }

    /// <summary>Builds a test-only declaration with explicitly disabled blending.</summary>
    /// <param name="test">The independent alpha comparison under test.</param>
    /// <returns>The alpha summary without any missing declaration.</returns>
    private static SceneMaterialAlphaSummary DeriveTest(SceneAlphaTest test)
    {
        return SceneMaterialAlphaSummary.Derive(new SceneRenderState(
            new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
                new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false), test));
    }

    /// <summary>Constructs separate RGB and alpha equations for standard nonpremultiplied transparency.</summary>
    /// <param name="clamp">Whether both equations explicitly clamp their final outputs.</param>
    /// <returns>The normalized standard blend profile.</returns>
    private static SceneBlendState StandardBlend(bool clamp = true)
    {
        return new SceneBlendState(new SceneBlendEquation(SourceAlpha(), InverseSourceAlpha(), clamp: clamp),
            new SceneBlendEquation(SceneBlendTerm.One, InverseSourceAlpha(), clamp: clamp));
    }

    /// <summary>Constructs source-alpha/ONE reverse subtraction for RGB beside the supplied alpha equation.</summary>
    /// <param name="alpha">The separate alpha-channel equation.</param>
    /// <returns>The subtractive RGB profile with that alpha equation.</returns>
    private static SceneBlendState SubtractiveBlend(SceneBlendEquation alpha)
    {
        return new SceneBlendState(
            new SceneBlendEquation(SourceAlpha(), SceneBlendTerm.One, SceneBlendOperation.ReverseSubtract), alpha);
    }

    /// <summary>Creates a factor equal to the source alpha in every used component.</summary>
    /// <returns>The exact affine source-alpha factor.</returns>
    private static SceneBlendTerm SourceAlpha()
    {
        return new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
    }

    /// <summary>Creates a factor equal to one minus source alpha in every used component.</summary>
    /// <returns>The exact affine inverse-source-alpha factor.</returns>
    private static SceneBlendTerm InverseSourceAlpha()
    {
        return new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);
    }
}
