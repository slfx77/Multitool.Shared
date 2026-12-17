// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     The structural pass (E and T terms, the affine, non-affine and destination-alpha classes) and the display
///     recipe every affine state receives.
/// </summary>
/// <remarks>
///     The display-space fits and bounds themselves are pinned in <see cref="BlendDisplayApproximationTests" />; the
///     grid-measured values here come from the numpy mirror of the bound routine over every untabulated candidate
///     (TestOutput/gap-impl-20260927/display-blend/derive/review_fixes_mirror.py, which uses csharp_mirror.py).
/// </remarks>
public sealed class BlendGraphCompilerTests
{
    private static readonly SceneBlendTerm Zero = Term(0, 0, SceneBlendInput.Zero);
    private static readonly SceneBlendTerm One = Term(1, 0, SceneBlendInput.Zero);
    private static readonly SceneBlendTerm SourceAlpha = Term(0, 1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm InverseSourceAlpha = Term(1, -1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm SourceColor = Term(0, 1, SceneBlendInput.SourceColor);
    private static readonly SceneBlendTerm DestinationColor = Term(0, 1, SceneBlendInput.DestinationColor);

    /// <summary>The eleven FNV pairs.</summary>
    public static TheoryData<SceneBlendTerm, SceneBlendTerm> ElevenPairs => new()
    {
        { SourceAlpha, InverseSourceAlpha }, { SourceAlpha, One }, { Zero, SourceColor }, { One, One }, { One, Zero },
        { SourceColor, One }, { Zero, InverseSourceAlpha }, { SourceColor, SourceColor }, { SourceAlpha, SourceColor },
        { SourceColor, Zero }, { Zero, Zero }
    };

    /// <summary>Each FNV pair is affine and receives a tabulated display recipe (pinned or exact, never grid-measured).</summary>
    /// <param name="source">The source factor.</param>
    /// <param name="destination">The destination factor.</param>
    [Theory]
    [MemberData(nameof(ElevenPairs))]
    public void ElevenPairsAreAffineAndTabulated(SceneBlendTerm source, SceneBlendTerm destination)
    {
        var recipe = BlendGraphCompiler.Compile(Pair(source, destination, clamp: true));
        Assert.Equal(BlendGraphClass.Affine, recipe.Class);
        Assert.NotNull(recipe.Display);
        Assert.NotEqual(BlendDisplayBoundKind.GridMeasured, recipe.Display.BoundKind);
    }

    /// <summary>
    ///     Subtract and ReverseSubtract keep the affine class; the sign reaches the terms. ONE/ZERO subtract is still
    ///     exact (T = -0), while ONE/ONE subtract (T = -1) and reverse subtract (E = -S) leave every family and take their
    ///     best
    ///     candidate: set A's two-node fit at 229.1675/255 and the over fit at 51.2791/255 in the numpy mirror.
    /// </summary>
    [Fact]
    public void SubtractFamilyIsAffine()
    {
        var replace = BlendGraphCompiler.Compile(Pair(One, Zero, SceneBlendOperation.Subtract, true));
        Assert.Equal(BlendGraphClass.Affine, replace.Class);
        Assert.Equal(BlendDisplayBoundKind.Exact, replace.Display!.BoundKind);
        var subtract = BlendGraphCompiler.Compile(Pair(One, One, SceneBlendOperation.Subtract, true));
        Assert.Equal(new BlendGraphTerm(-1, 0, 0, 0, 0), subtract.Transmission[0]);
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, subtract.Display!.BoundKind);
        Assert.InRange(subtract.Display.Bound * 255, 229.1675 - 1e-3, 229.1675 + 1e-3);
        var reverse = BlendGraphCompiler.Compile(Pair(One, One, SceneBlendOperation.ReverseSubtract, true));
        Assert.Equal(new BlendGraphTerm(0, -1, 0, 0, 0), reverse.Emission[0]);
        Assert.Equal(BlendDisplayConstants.UntabulatedTwoNode, subtract.Display.Fit);
        Assert.InRange(reverse.Display!.Bound * 255, 51.2791 - 1e-3, 51.2791 + 1e-3);
        Assert.Equal(BlendDisplayConstants.Over.Fit, reverse.Display.Fit);
    }

    /// <summary>Min and Max are not affine in the destination and have no display recipe.</summary>
    /// <param name="operation">A nonaffine operation.</param>
    [Theory]
    [InlineData(SceneBlendOperation.Min)]
    [InlineData(SceneBlendOperation.Max)]
    public void MinMaxAreNonAffine(SceneBlendOperation operation)
    {
        var recipe = BlendGraphCompiler.Compile(Pair(One, One, operation));
        Assert.Equal(BlendGraphClass.NonAffine, recipe.Class);
        Assert.Null(recipe.Display);
    }

    /// <summary>A destination factor reading destination color squares the destination.</summary>
    [Fact]
    public void DestinationColorOnDestinationIsNonAffine()
    {
        Assert.Equal(BlendGraphClass.NonAffine, BlendGraphCompiler.Compile(Pair(Zero, DestinationColor)).Class);
    }

    /// <summary>
    ///     A source factor reading destination color moves into the transmission (T = S, E = 0): the multiplicative
    ///     family.
    /// </summary>
    [Fact]
    public void DestinationColorOnSourceIsTransmission()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(DestinationColor, Zero));
        Assert.Equal(BlendGraphClass.Affine, recipe.Class);
        Assert.Equal(1, recipe.Transmission[0].SourceColor);
        Assert.Equal(BlendDisplayFamily.Multiplicative, recipe.Display!.Family);
    }

    /// <summary>Destination alpha and saturate inputs on color components cannot be evaluated at plan time.</summary>
    /// <param name="input">A destination-reading input.</param>
    [Theory]
    [InlineData(SceneBlendInput.DestinationAlpha)]
    [InlineData(SceneBlendInput.SourceAlphaSaturate)]
    public void DestinationAlphaReadersAreDegraded(SceneBlendInput input)
    {
        var term = Term(0, 1, input);
        Assert.Equal(BlendGraphClass.DestinationAlpha, BlendGraphCompiler.Compile(Pair(term, Zero)).Class);
        Assert.Equal(BlendGraphClass.DestinationAlpha, BlendGraphCompiler.Compile(Pair(Zero, term)).Class);
        Assert.Null(BlendGraphCompiler.Compile(Pair(term, Zero)).Display);
    }

    /// <summary>A zero scale leaves a destination-reading input inactive: the replace equation, exact.</summary>
    [Fact]
    public void ZeroScaleIgnoresTheInput()
    {
        var inactive = Term(1, 0, SceneBlendInput.DestinationAlpha);
        var recipe = BlendGraphCompiler.Compile(Pair(inactive, Zero));
        Assert.Equal(BlendGraphClass.Affine, recipe.Class);
        Assert.Equal(BlendDisplayFamily.Exact, recipe.Display!.Family);
    }

    /// <summary>
    ///     A constant transmission above one leaves the multiplicative family (its bound covers k1 in [0, 1] only)
    ///     and is grid-measured: the additive candidate (T up to 8) wins at 11.2790/255 in the numpy mirror, where set A's
    ///     two-node fit (T at most 1) measured 121.1966/255. Degraded.
    /// </summary>
    [Fact]
    public void TransmissionAboveOneIsGridMeasured()
    {
        var display = BlendGraphCompiler.Compile(Pair(Zero, Term(2, 0, SceneBlendInput.Zero))).Display!;
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, display.BoundKind);
        Assert.Equal(ModelFidelityOutcome.Degraded, display.Outcome);
        Assert.Equal(BlendDisplayConstants.AdditiveSetBFit, display.Fit);
        Assert.InRange(display.Bound * 255, 11.2790 - 1e-3, 11.2790 + 1e-3);
    }

    /// <summary>
    ///     A small deviation from a pass-through lands within one eight-bit step: grid-measured 0.0743/255 with the
    ///     additive candidate (numpy mirror; set A's two-node fit measured 0.5436), Approximated with the approximated reason
    ///     code.
    /// </summary>
    [Fact]
    public void SmallDeviationIsApproximated()
    {
        var display = BlendGraphCompiler.Compile(Pair(Zero, Term(1 + 1f / 512, 0, SceneBlendInput.Zero))).Display!;
        Assert.Equal(ModelFidelityOutcome.Approximated, display.Outcome);
        Assert.Equal(BlendReasonCodes.BlendDisplayApproximated, display.ReasonCode);
        Assert.InRange(display.Bound * 255, 0.0743 - 1e-3, 0.0743 + 1e-3);
    }

    /// <summary>
    ///     A grid-measured bound contains the error at every point of an independent grid (it is the grid maximum
    ///     plus the margin), here for a signed source factor with an interior negative emission extremum, drawn by its best
    ///     candidate (the over fit, 11.7015/255 in the numpy mirror; its 21 x 21 maximum is 11.4515).
    /// </summary>
    [Fact]
    public void GridMeasuredBoundContainsGridValues()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(Term(-0.25f, 1, SceneBlendInput.SourceColor),
            Term(0.25f, 0, SceneBlendInput.Zero), clamp: true));
        var display = recipe.Display!;
        Assert.Equal(BlendDisplayBoundKind.GridMeasured, display.BoundKind);
        Assert.InRange(display.Bound * 255, 11.7015 - 1e-3, 11.7015 + 1e-3);
        for (var sourceIndex = 0; sourceIndex <= 20; sourceIndex++)
        for (var destinationIndex = 0; destinationIndex <= 20; destinationIndex++)
        {
            var point = new BlendDisplayPoint(sourceIndex / 20d, 1, destinationIndex / 20d);
            Assert.True(BlendDisplayBound.FitError(display.Fit, recipe.Emission[0], recipe.Transmission[0], point) <=
                        display.Bound);
        }
    }

    /// <summary>The compiled terms name the graph: E = Sa*S, T = 1 - Sa for source-alpha blending.</summary>
    [Fact]
    public void CompiledTermsMatchTheGraph()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(SourceAlpha, InverseSourceAlpha));
        Assert.Equal(new BlendGraphTerm(0, 0, 0, 0, 1), recipe.Emission[0]);
        Assert.Equal(new BlendGraphTerm(1, 0, -1, 0, 0), recipe.Transmission[0]);
        Assert.Equal(new BlendGraphTerm(0, 0, 0, 0, 1), recipe.Emission[3]);
    }

    /// <summary>The term range covers both alpha endpoints and an interior stationary point of the source quadratic.</summary>
    [Fact]
    public void TermRangeFindsInteriorExtrema()
    {
        var interior = new BlendGraphTerm(0, -0.25, 0, 1, 0).ColorRange();
        Assert.Equal(-1d / 64, interior.Minimum);
        Assert.Equal(0.75, interior.Maximum);
        var inverseAlpha = new BlendGraphTerm(1, 0, -1, 0, 0).ColorRange();
        Assert.Equal(0d, inverseAlpha.Minimum);
        Assert.Equal(1d, inverseAlpha.Maximum);
        var scaled = new BlendGraphTerm(0, 0.5, 0, 0, 0).ColorRange();
        Assert.Equal(0d, scaled.Minimum);
        Assert.Equal(0.5, scaled.Maximum);
    }
}
