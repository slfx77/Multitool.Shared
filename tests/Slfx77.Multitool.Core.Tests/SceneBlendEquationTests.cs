using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable blend algebra against independently written expected colors without a graphics backend.</summary>
public sealed class SceneBlendEquationTests
{
    private static readonly Vector4 Source = new(0.2f, 0.4f, 0.6f, 0.25f);
    private static readonly Vector4 Destination = new(0.8f, 0.5f, 0.1f, 0.75f);

    /// <summary>Every input expression feeds independent signed component constants and scales without clamping.</summary>
    /// <param name="input">The expression selected by the factor.</param>
    /// <param name="red">The independently calculated red result.</param>
    /// <param name="green">The independently calculated green result.</param>
    /// <param name="blue">The independently calculated blue result.</param>
    /// <param name="alpha">The independently calculated alpha result.</param>
    [Theory]
    [InlineData(SceneBlendInput.Zero, -1, 2, 4, 0)]
    [InlineData(SceneBlendInput.SourceColor, -0.6f, 1.2f, 4.3f, 0.75f)]
    [InlineData(SceneBlendInput.DestinationColor, 0.6f, 1, 4.05f, 2.25f)]
    [InlineData(SceneBlendInput.SourceAlpha, -0.5f, 1.5f, 4.125f, 0.75f)]
    [InlineData(SceneBlendInput.DestinationAlpha, 0.5f, 0.5f, 4.375f, 2.25f)]
    [InlineData(SceneBlendInput.SourceAlphaSaturate, -0.5f, 1.5f, 4.125f, 3)]
    public void InputExpressionsPreserveAffineComponentFactors(SceneBlendInput input,
        float red, float green, float blue, float alpha)
    {
        var term = new SceneBlendTerm(new Vector4(-1, 2, 4, 0), new Vector4(2, -2, 0.5f, 3), input);
        AssertColor(new Vector4(red, green, blue, alpha), term.Evaluate(Source, Destination));
    }

    /// <summary>All eleven blend pairs measured in the retained FNV inventory reproduce hand-calculated RGBA outputs.</summary>
    /// <param name="sourceFactor">The symbolic source multiplier.</param>
    /// <param name="destinationFactor">The symbolic destination multiplier.</param>
    /// <param name="red">The independently calculated red result.</param>
    /// <param name="green">The independently calculated green result.</param>
    /// <param name="blue">The independently calculated blue result.</param>
    /// <param name="alpha">The independently calculated alpha result.</param>
    [Theory]
    [InlineData("source-alpha", "inverse-source-alpha", 0.65f, 0.475f, 0.225f, 0.625f)]
    [InlineData("source-alpha", "one", 0.85f, 0.6f, 0.25f, 0.8125f)]
    [InlineData("zero", "source-color", 0.16f, 0.2f, 0.06f, 0.1875f)]
    [InlineData("one", "one", 1, 0.9f, 0.7f, 1)]
    [InlineData("one", "zero", 0.2f, 0.4f, 0.6f, 0.25f)]
    [InlineData("source-color", "one", 0.84f, 0.66f, 0.46f, 0.8125f)]
    [InlineData("zero", "inverse-source-alpha", 0.6f, 0.375f, 0.075f, 0.5625f)]
    [InlineData("source-color", "source-color", 0.2f, 0.36f, 0.42f, 0.25f)]
    [InlineData("source-alpha", "source-color", 0.21f, 0.3f, 0.21f, 0.25f)]
    [InlineData("source-color", "zero", 0.04f, 0.16f, 0.36f, 0.0625f)]
    [InlineData("zero", "zero", 0, 0, 0, 0)]
    public void RetainedNifBlendPairsMatchAnalyticColor(string sourceFactor, string destinationFactor,
        float red, float green, float blue, float alpha)
    {
        var equation = new SceneBlendEquation(Factor(sourceFactor), Factor(destinationFactor), clamp: false);
        AssertColor(new Vector4(red, green, blue, alpha), equation.Evaluate(Source, Destination));
    }

    /// <summary>Affine factors encode the GS form (source - destination) times alpha + destination without an approximation.</summary>
    /// <param name="alpha">The independently declared multiplier, including values outside [0, 1].</param>
    [Theory]
    [InlineData(0)]
    [InlineData(0.25f)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(-0.5f)]
    public void GsDifferenceTimesAlphaPlusDestinationRetainsAffineAlgebra(float alpha)
    {
        var source = new Vector4(Source.X, Source.Y, Source.Z, alpha);
        var equation = new SceneBlendEquation(Factor("source-alpha"), Factor("inverse-source-alpha"), clamp: false);
        var expected = (source - Destination) * alpha + Destination;
        AssertColor(expected, equation.Evaluate(source, Destination));
    }

    /// <summary>Subtract, reverse-subtract, minimum and maximum use factored terms in the documented order.</summary>
    /// <param name="operation">The operation between the two weighted inputs.</param>
    /// <param name="expected">The independently calculated scalar replicated to RGBA.</param>
    [Theory]
    [InlineData(SceneBlendOperation.Add, -0.5f)]
    [InlineData(SceneBlendOperation.Subtract, 1.5f)]
    [InlineData(SceneBlendOperation.ReverseSubtract, -1.5f)]
    [InlineData(SceneBlendOperation.Min, -1)]
    [InlineData(SceneBlendOperation.Max, 0.5f)]
    public void OperationsCombineFactoredTermsWithoutImplicitUnitFactors(SceneBlendOperation operation, float expected)
    {
        var equation = new SceneBlendEquation(new SceneBlendTerm(new Vector4(2), Vector4.Zero),
            new SceneBlendTerm(new Vector4(-2), Vector4.Zero), operation, false);
        AssertColor(new Vector4(expected), equation.Evaluate(new Vector4(0.25f), new Vector4(0.5f)));
    }

    /// <summary>Only the final result is clamped, while a disabled clamp retains negative and HDR components.</summary>
    [Fact]
    public void ClampingIsExplicitAndDoesNotClampInputsOrFactors()
    {
        var source = new Vector4(-2, 3, 2, -1);
        var destination = new Vector4(1, -1, -1, 3);
        var sourceFactor = new SceneBlendTerm(new Vector4(2), Vector4.Zero);
        var unclamped = new SceneBlendEquation(sourceFactor, SceneBlendTerm.One, clamp: false);
        var clamped = new SceneBlendEquation(sourceFactor, SceneBlendTerm.One);
        AssertColor(new Vector4(-3, 5, 3, 1), unclamped.Evaluate(source, destination));
        AssertColor(new Vector4(0, 1, 1, 1), clamped.Evaluate(source, destination));
    }

    /// <summary>Color and alpha equations can use different factors, operations and clamping rules.</summary>
    [Fact]
    public void ColorAndAlphaEquationsRemainIndependent()
    {
        var color = new SceneBlendEquation(Factor("source-alpha"), SceneBlendTerm.One, clamp: false);
        var alpha = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One,
            SceneBlendOperation.ReverseSubtract, false);
        var state = new SceneBlendState(color, alpha);
        AssertColor(new Vector4(0.85f, 0.6f, 0.25f, 0.5f), state.Evaluate(Source, Destination));
        Assert.Same(color, state.ColorEquation);
        Assert.Same(alpha, state.AlphaEquation);
        Assert.True(state.Enabled);
    }

    /// <summary>Disabled blending preserves authored equations but returns even signed/HDR source components unchanged.</summary>
    [Fact]
    public void DisabledStateRetainsDeclarationsWithoutEvaluatingThem()
    {
        var large = new SceneBlendTerm(new Vector4(float.MaxValue), Vector4.Zero);
        var equation = new SceneBlendEquation(large, large, clamp: false);
        var disabled = new SceneBlendState(equation, equation, false);
        var source = new Vector4(-2, 4, float.MaxValue, 2);
        Assert.Equal(source, disabled.Evaluate(source, Destination));
        Assert.False(disabled.Enabled);
        Assert.Same(equation, disabled.ColorEquation);
        Assert.Same(equation, disabled.AlphaEquation);
        Assert.Throws<ArgumentOutOfRangeException>(() => disabled.Evaluate(source, new Vector4(float.NaN)));
    }

    /// <summary>Only RGB from the color equation and alpha from the alpha equation are evaluated.</summary>
    [Fact]
    public void UnusedEquationChannelsCannotCreateSpuriousOverflow()
    {
        var colorFactor = new SceneBlendTerm(new Vector4(1, 1, 1, float.MaxValue), Vector4.Zero);
        var alphaFactor =
            new SceneBlendTerm(new Vector4(float.MaxValue, float.MaxValue, float.MaxValue, 1), Vector4.Zero);
        var color = new SceneBlendEquation(colorFactor, SceneBlendTerm.Zero, clamp: false);
        var alpha = new SceneBlendEquation(alphaFactor, SceneBlendTerm.Zero, clamp: false);
        var state = new SceneBlendState(color, alpha);
        Assert.Equal(new Vector4(2), state.Evaluate(new Vector4(2), Vector4.Zero));
        Assert.Throws<InvalidDataException>(() => color.Evaluate(new Vector4(2), Vector4.Zero));
        Assert.Throws<InvalidDataException>(() => alpha.Evaluate(new Vector4(2), Vector4.Zero));
    }

    /// <summary>The saturate expression selects the lesser RGB factor and always uses a unit alpha factor.</summary>
    [Fact]
    public void SourceAlphaSaturateRetainsItsDistinctAlphaRule()
    {
        var factor = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlphaSaturate);
        AssertColor(new Vector4(0.1f, 0.1f, 0.1f, 1),
            factor.Evaluate(new Vector4(0, 0, 0, 0.8f), new Vector4(0, 0, 0, 0.9f)));
        AssertColor(new Vector4(-1, -1, -1, 1), factor.Evaluate(new Vector4(2), new Vector4(2)));
    }

    /// <summary>
    ///     Constants and scales are retained exactly, including inactive scale and signed zero, without exposed mutable
    ///     setters.
    /// </summary>
    [Fact]
    public void DeclarationsAreImmutableAndHaveStructuralEquality()
    {
        var constant = new Vector4(-0.0f, -2, 4, 7);
        var scale = new Vector4(3, -5, 9, 11);
        var term = new SceneBlendTerm(constant, scale);
        var equal = new SceneBlendTerm(constant, scale);
        var equation = new SceneBlendEquation(term, SceneBlendTerm.One, clamp: false);
        var state = new SceneBlendState(equation, equation);
        Assert.Equal(term, equal);
        Assert.Equal(constant, term.Constant);
        Assert.Equal(scale, term.Scale);
        Assert.Equal(BitConverter.SingleToInt32Bits(constant.X), BitConverter.SingleToInt32Bits(term.Constant.X));
        Assert.NotEqual(term, new SceneBlendTerm(constant, Vector4.Zero));
        Assert.Equal(equation, new SceneBlendEquation(equal, SceneBlendTerm.One, clamp: false));
        Assert.Equal(state, new SceneBlendState(equation, equation));
        Assert.NotEqual(state, new SceneBlendState(equation, equation, false));
        Assert.All(typeof(SceneBlendTerm).GetProperties(), property => Assert.Null(property.SetMethod));
        Assert.All(typeof(SceneBlendEquation).GetProperties(), property => Assert.Null(property.SetMethod));
        Assert.All(typeof(SceneBlendState).GetProperties(), property => Assert.Null(property.SetMethod));
    }

    /// <summary>Undefined selectors and missing equations cannot enter an otherwise immutable blend declaration.</summary>
    [Fact]
    public void InvalidEnumsAndNullDeclarationsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneBlendTerm(Vector4.Zero, Vector4.One, (SceneBlendInput)int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, (SceneBlendOperation)(-1)));
        Assert.Throws<ArgumentNullException>(() => new SceneBlendEquation(null!, SceneBlendTerm.One));
        Assert.Throws<ArgumentNullException>(() => new SceneBlendEquation(SceneBlendTerm.One, null!));
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        Assert.Throws<ArgumentNullException>(() => new SceneBlendState(null!, equation));
        Assert.Throws<ArgumentNullException>(() => new SceneBlendState(equation, null!));
    }

    /// <summary>Nonfinite declarations and colors are rejected even when a zero factor would hide them.</summary>
    /// <param name="invalid">The nonfinite component tested in every public evaluation boundary.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteComponentsAreRejectedAtTheBoundary(float invalid)
    {
        var color = new Vector4(0, invalid, 0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBlendTerm(color, Vector4.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneBlendTerm(Vector4.Zero, color));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneBlendTerm.Zero.Evaluate(color, Destination));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneBlendTerm.Zero.Evaluate(Source, color));
        var equation = new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => equation.Evaluate(color, Destination));
        Assert.Throws<ArgumentOutOfRangeException>(() => equation.Evaluate(Source, color));
        var state = new SceneBlendState(equation, equation);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Evaluate(color, Destination));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Evaluate(Source, color));
    }

    /// <summary>
    ///     Unrepresentable unclamped outputs fail explicitly, while double intermediates retain valid cancellation and
    ///     clamping.
    /// </summary>
    [Fact]
    public void OverflowDoesNotSilentlyProduceInfinityOrNan()
    {
        var large = new SceneBlendTerm(Vector4.Zero, new Vector4(float.MaxValue), SceneBlendInput.SourceColor);
        var input = new Vector4(float.MaxValue);
        Assert.Throws<InvalidDataException>(() => large.Evaluate(input, input));
        var unclamped = new SceneBlendEquation(large, SceneBlendTerm.Zero, clamp: false);
        Assert.Throws<InvalidDataException>(() => unclamped.Evaluate(input, input));
        var cancellation = new SceneBlendEquation(large, large, SceneBlendOperation.Subtract, false);
        Assert.Equal(Vector4.Zero, cancellation.Evaluate(input, input));
        var clamped = new SceneBlendEquation(large, SceneBlendTerm.Zero);
        Assert.Equal(Vector4.One, clamped.Evaluate(input, input));
    }

    /// <summary>Builds the symbolic test factor without deriving any expected output through production evaluation.</summary>
    /// <param name="name">The factor name used by the measured-pair test data.</param>
    /// <returns>The corresponding affine declaration.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The test data names an unknown factor.</exception>
    private static SceneBlendTerm Factor(string name)
    {
        return name switch
        {
            "zero" => SceneBlendTerm.Zero,
            "one" => SceneBlendTerm.One,
            "source-color" => new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceColor),
            "source-alpha" => new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha),
            "inverse-source-alpha" => new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha),
            _ => throw new ArgumentOutOfRangeException(nameof(name))
        };
    }

    /// <summary>Compares RGBA against independent analytic values with a fixed tolerance for float32 rounding.</summary>
    /// <param name="expected">The independent expected components.</param>
    /// <param name="actual">The production result being checked.</param>
    private static void AssertColor(Vector4 expected, Vector4 actual)
    {
        Assert.InRange(MathF.Abs(expected.X - actual.X), 0, 0.000001f);
        Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0, 0.000001f);
        Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0, 0.000001f);
        Assert.InRange(MathF.Abs(expected.W - actual.W), 0, 0.000001f);
    }
}
