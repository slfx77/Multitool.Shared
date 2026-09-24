// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Scores the emission plus transparent graph against the declared equations.</summary>
public sealed class BlendGraphCompilerTests
{
    private static readonly SceneBlendTerm Zero = Term(0, 0, SceneBlendInput.Zero);
    private static readonly SceneBlendTerm One = Term(1, 0, SceneBlendInput.Zero);
    private static readonly SceneBlendTerm SourceAlpha = Term(0, 1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm InverseSourceAlpha = Term(1, -1, SceneBlendInput.SourceAlpha);
    private static readonly SceneBlendTerm SourceColor = Term(0, 1, SceneBlendInput.SourceColor);
    private static readonly SceneBlendTerm DestinationAlpha = Term(0, 1, SceneBlendInput.DestinationAlpha);
    private static readonly SceneBlendTerm DestinationColor = Term(0, 1, SceneBlendInput.DestinationColor);
    private static readonly SceneBlendTerm Saturate = Term(0, 1, SceneBlendInput.SourceAlphaSaturate);

    /// <summary>The eleven FNV pairs, unclamped, are reproduced with zero sampled error.</summary>
    public static TheoryData<SceneBlendTerm, SceneBlendTerm> ElevenPairs => new()
    {
        { SourceAlpha, InverseSourceAlpha }, { SourceAlpha, One }, { Zero, SourceColor }, { One, One }, { One, Zero },
        { SourceColor, One }, { Zero, InverseSourceAlpha }, { SourceColor, SourceColor }, { SourceAlpha, SourceColor },
        { SourceColor, Zero }, { Zero, Zero }
    };

    /// <summary>Each FNV pair compiles to an exact graph.</summary>
    /// <param name="source">The source factor.</param>
    /// <param name="destination">The destination factor.</param>
    [Theory]
    [MemberData(nameof(ElevenPairs))]
    public void ElevenPairsAreExact(SceneBlendTerm source, SceneBlendTerm destination)
    {
        var recipe = BlendGraphCompiler.Compile(Pair(source, destination));
        Assert.Equal(BlendGraphClass.Exact, recipe.Class);
        Assert.Equal(0, recipe.ObservedError);
    }

    /// <summary>Clamped ONE/ONE saturates where the graph keeps adding, so the graph is out of bound.</summary>
    [Fact]
    public void ClampedAdditiveIsOutOfBound()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(One, One, clamp: true));
        Assert.Equal(BlendGraphClass.OutOfBound, recipe.Class);
        Assert.Equal(1, recipe.ObservedError);
    }

    /// <summary>Clamped source-alpha blending never exceeds one, so the clamp changes nothing.</summary>
    [Fact]
    public void ClampedSourceAlphaBlendStaysExact()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(SourceAlpha, InverseSourceAlpha, clamp: true));
        Assert.Equal(BlendGraphClass.Exact, recipe.Class);
    }

    /// <summary>Subtract and ReverseSubtract share the affine class; a negative transmission is clamped away.</summary>
    [Fact]
    public void SubtractFamilyIsScoredAffinely()
    {
        Assert.Equal(BlendGraphClass.Exact, BlendGraphCompiler.Compile(Pair(One, Zero, SceneBlendOperation.Subtract)).Class);
        Assert.Equal(BlendGraphClass.OutOfBound, BlendGraphCompiler.Compile(Pair(One, One, SceneBlendOperation.Subtract)).Class);
        Assert.Equal(BlendGraphClass.OutOfBound, BlendGraphCompiler.Compile(Pair(One, One, SceneBlendOperation.ReverseSubtract)).Class);
    }

    /// <summary>Min and Max are not affine in the destination.</summary>
    /// <param name="operation">A nonaffine operation.</param>
    [Theory]
    [InlineData(SceneBlendOperation.Min)]
    [InlineData(SceneBlendOperation.Max)]
    public void MinMaxAreNonAffine(SceneBlendOperation operation) =>
        Assert.Equal(BlendGraphClass.NonAffine, BlendGraphCompiler.Compile(Pair(One, One, operation)).Class);

    /// <summary>A destination factor reading destination color squares the destination.</summary>
    [Fact]
    public void DestinationColorOnDestinationIsNonAffine() =>
        Assert.Equal(BlendGraphClass.NonAffine, BlendGraphCompiler.Compile(Pair(Zero, DestinationColor)).Class);

    /// <summary>A source factor reading destination color moves into the transmission and stays exact.</summary>
    [Fact]
    public void DestinationColorOnSourceIsTransmission()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(DestinationColor, Zero));
        Assert.Equal(BlendGraphClass.Exact, recipe.Class);
        Assert.Equal(1, recipe.Transmission[0].SourceColor);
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
    }

    /// <summary>A zero scale leaves a destination-reading input inactive.</summary>
    [Fact]
    public void ZeroScaleIgnoresTheInput()
    {
        var inactive = Term(1, 0, SceneBlendInput.DestinationAlpha);
        Assert.Equal(BlendGraphClass.Exact, BlendGraphCompiler.Compile(Pair(inactive, Zero)).Class);
    }

    /// <summary>A transmission above one is clamped and scored as out of bound.</summary>
    [Fact]
    public void TransmissionAboveOneIsOutOfBound()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(Zero, Term(2, 0, SceneBlendInput.Zero)));
        Assert.Equal(BlendGraphClass.OutOfBound, recipe.Class);
        Assert.Equal(1, recipe.ObservedError);
    }

    /// <summary>A small deviation lands within the color bound as Approximated.</summary>
    [Fact]
    public void SmallDeviationIsApproximated()
    {
        var recipe = BlendGraphCompiler.Compile(Pair(Zero, Term(1 + 1f / 512, 0, SceneBlendInput.Zero)));
        Assert.Equal(BlendGraphClass.Approximated, recipe.Class);
        Assert.InRange(recipe.ObservedError!.Value, 1d / 513, 1d / 511);
    }

    /// <summary>An interior negative-emission extremum cannot pass as exact merely because 0, 0.5 and 1 agree.</summary>
    [Fact]
    public void InteriorEmissionClampErrorIsBounded()
    {
        var blend = Pair(Term(-0.25f, 1, SceneBlendInput.SourceColor), Term(0.25f, 0, SceneBlendInput.Zero), clamp: true);
        var recipe = BlendGraphCompiler.Compile(blend);
        Assert.Equal(BlendGraphClass.OutOfBound, recipe.Class);
        var reference = blend.ColorEquation.Evaluate(new System.Numerics.Vector4(0.125f), System.Numerics.Vector4.One).X;
        var graph = 0.25;
        var error = Math.Abs(graph - reference);
        Assert.Equal(1d / 64, error);
        Assert.True(recipe.ObservedError!.Value >= error);
    }

    /// <summary>The algebraic bound contains interior values for signed factors and both final-clamp policies.</summary>
    /// <param name="clamp">Whether the source equation clamps its output.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EstablishedBoundContainsInteriorValues(bool clamp)
    {
        var blend = Pair(Term(-0.25f, 1, SceneBlendInput.SourceColor), Term(0.25f, 0, SceneBlendInput.Zero), clamp: clamp);
        var recipe = BlendGraphCompiler.Compile(blend);
        for (var sourceIndex = 0; sourceIndex <= 16; sourceIndex++)
        {
            var source = sourceIndex / 16f;
            for (var destinationIndex = 0; destinationIndex <= 16; destinationIndex++)
            {
                var destination = destinationIndex / 16f;
                var reference = blend.ColorEquation.Evaluate(new System.Numerics.Vector4(source), new System.Numerics.Vector4(destination)).X;
                var graph = Math.Max(recipe.Emission[0].Evaluate(source, source), 0)
                    + Math.Clamp(recipe.Transmission[0].Evaluate(source, source), 0, 1) * destination;
                Assert.True(Math.Abs(graph - reference) <= recipe.ObservedError!.Value);
            }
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
}
