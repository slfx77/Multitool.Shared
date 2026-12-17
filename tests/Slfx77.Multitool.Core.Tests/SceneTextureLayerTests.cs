using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source texture combination against independent numeric examples without a graphics backend.</summary>
public sealed class SceneTextureLayerTests
{
    /// <summary>Diffuse modulation multiplies both inputs without changing their declarations.</summary>
    [Fact]
    public void DiffuseModulationMatchesIndependentProducts()
    {
        var modulation = Modulation();
        var layer = Layer(SceneTextureLayerRole.BaseColor, modulation, modulation);
        AssertColor(new Vector4(0.4f, 0.1f, 0.2f, 0.3f),
            layer.Evaluate(new Vector4(0.5f, 0.25f, 0.8f, 0.5f), new Vector4(0.8f, 0.4f, 0.25f, 0.6f)));
    }

    /// <summary>
    ///     Two-times detail scaling affects RGB while the independently declared alpha equation retains destination
    ///     alpha.
    /// </summary>
    [Fact]
    public void DetailScalingPreservesIndependentAlpha()
    {
        var layer = Layer(SceneTextureLayerRole.Detail, Modulation(), Destination(),
            new Vector4(2, 2, 2, 1));
        AssertColor(new Vector4(0.8f, 0.2f, 0.4f, 0.6f),
            layer.Evaluate(new Vector4(0.5f, 0.25f, 0.8f, 0.5f), new Vector4(0.8f, 0.4f, 0.25f, 0.6f)));
    }

    /// <summary>A decal can interpolate color by texture alpha while using a separate coverage equation.</summary>
    [Fact]
    public void AlphaDecalUsesIndependentColorAndCoverageEquations()
    {
        var sourceAlpha = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
        var inverseAlpha = new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);
        var color = new SceneBlendEquation(sourceAlpha, inverseAlpha, clamp: false);
        var alpha = new SceneBlendEquation(SceneBlendTerm.One, inverseAlpha, clamp: false);
        var layer = Layer(SceneTextureLayerRole.Decal, color, alpha);
        AssertColor(new Vector4(0.3f, 0.5f, 0.7f, 0.8125f),
            layer.Evaluate(new Vector4(0.9f, 0.2f, 0.4f, 0.25f), new Vector4(0.1f, 0.6f, 0.8f, 0.75f)));
    }

    /// <summary>The same scalar role retains distinct red and alpha channel interpretations.</summary>
    [Fact]
    public void RedAndAlphaMasksAreExplicitlyDifferentLayers()
    {
        var red = new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Red,
            SceneTextureChannel.Red, SceneTextureChannel.Red);
        var alpha = new SceneTextureSwizzle(SceneTextureChannel.Alpha, SceneTextureChannel.Alpha,
            SceneTextureChannel.Alpha, SceneTextureChannel.Alpha);
        var modulation = Modulation();
        var redLayer = Layer(SceneTextureLayerRole.Specular, modulation, modulation, swizzle: red);
        var alphaLayer = Layer(SceneTextureLayerRole.Specular, modulation, modulation, swizzle: alpha);
        var sampled = new Vector4(0.2f, 0.4f, 0.6f, 0.8f);
        var previous = new Vector4(2, 3, 4, 0.5f);
        AssertColor(new Vector4(0.4f, 0.6f, 0.8f, 0.1f), redLayer.Evaluate(sampled, previous));
        AssertColor(new Vector4(1.6f, 2.4f, 3.2f, 0.4f), alphaLayer.Evaluate(sampled, previous));
        Assert.NotEqual(redLayer, alphaLayer);
    }

    /// <summary>Channel swizzle runs before per-component constant multiplication, including explicit zero and one.</summary>
    [Fact]
    public void SwizzlePrecedesConstantMultiplication()
    {
        var swizzle = new SceneTextureSwizzle(SceneTextureChannel.Blue, SceneTextureChannel.Red,
            SceneTextureChannel.Alpha, SceneTextureChannel.One);
        var layer = Layer(SceneTextureLayerRole.Glow, Source(), Source(),
            constant: new Vector4(2, -3, 0.5f, 0.25f), swizzle: swizzle);
        AssertColor(new Vector4(1.2f, -0.6f, 0.4f, 0.25f),
            layer.Evaluate(new Vector4(0.2f, 0.4f, 0.6f, 0.8f), Vector4.Zero));
        var constants = new SceneTextureSwizzle(SceneTextureChannel.Zero, SceneTextureChannel.One,
            SceneTextureChannel.Green, SceneTextureChannel.Blue);
        Assert.Equal(new Vector4(0, 1, -3, 4), constants.Evaluate(new Vector4(2, -3, 4, 5)));
    }

    /// <summary>Alpha-dependent blend factors see alpha after swizzle and constant multiplication.</summary>
    [Fact]
    public void EquationFactorsUseThePreparedTextureSample()
    {
        var factor = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
        var equation = new SceneBlendEquation(factor, SceneBlendTerm.Zero, clamp: false);
        var swizzle = new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green,
            SceneTextureChannel.Blue, SceneTextureChannel.Red);
        var layer = Layer(SceneTextureLayerRole.BaseColor, equation, equation,
            constant: new Vector4(1, 1, 1, 2), swizzle: swizzle);
        AssertColor(new Vector4(0.125f, 0.25f, 0.375f, 0.25f),
            layer.Evaluate(new Vector4(0.25f, 0.5f, 0.75f, 0.9f), Vector4.Zero));
    }

    /// <summary>Signed and HDR values remain unchanged unless the separately declared final clamp is enabled.</summary>
    [Fact]
    public void FinalClampingIsExplicitAndDoesNotNormalizeInputs()
    {
        var scale = new Vector4(2, -1, 4, 0.5f);
        var unclamped = Layer(SceneTextureLayerRole.Glow, Source(), Source(), scale);
        var clamped = Layer(SceneTextureLayerRole.Glow, Source(), Source(), scale, clampResult: true);
        var sampled = new Vector4(-2, 3, 0.5f, 4);
        Assert.Equal(new Vector4(-4, -3, 2, 2), unclamped.Evaluate(sampled, Vector4.Zero));
        Assert.Equal(new Vector4(0, 0, 1, 1), clamped.Evaluate(sampled, Vector4.Zero));
    }

    /// <summary>Equation clamping occurs before result scaling and remains distinct from the optional final clamp.</summary>
    [Fact]
    public void EquationClampAndFinalClampHaveDistinctPositions()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: true);
        var preScale = Layer(SceneTextureLayerRole.Detail, equation, equation, new Vector4(2));
        var final = Layer(SceneTextureLayerRole.Detail, equation, equation, new Vector4(2), clampResult: true);
        var neither = Layer(SceneTextureLayerRole.Detail, Source(), Source(), new Vector4(2));
        Assert.Equal(new Vector4(2), preScale.Evaluate(new Vector4(2), Vector4.Zero));
        Assert.Equal(Vector4.One, final.Evaluate(new Vector4(2), Vector4.Zero));
        Assert.Equal(new Vector4(4), neither.Evaluate(new Vector4(2), Vector4.Zero));
    }

    /// <summary>Ordering is a caller-owned sequence: modulation followed by glow differs from the reverse order.</summary>
    [Fact]
    public void SequentialAccumulationRetainsLayerOrder()
    {
        var modulation = Layer(SceneTextureLayerRole.Dark, Modulation(), Modulation());
        var add = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One, clamp: false);
        var glow = Layer(SceneTextureLayerRole.Glow, add, add);
        var darkThenGlow = glow.Evaluate(new Vector4(0.25f), modulation.Evaluate(new Vector4(0.5f), Vector4.One));
        var glowThenDark = modulation.Evaluate(new Vector4(0.5f), glow.Evaluate(new Vector4(0.25f), Vector4.One));
        Assert.Equal(new Vector4(0.75f), darkThenGlow);
        Assert.Equal(new Vector4(0.625f), glowThenDark);
    }

    /// <summary>Huge finite intermediate values remain usable when an explicit later scale makes the output representable.</summary>
    [Fact]
    public void ResultScalingCanReduceAnIntermediateBeyondTheSingleRange()
    {
        var layer = Layer(SceneTextureLayerRole.Glow, Source(), Source(),
            constant: new Vector4(2), resultScale: new Vector4(0.25f));
        Assert.Equal(new Vector4(float.MaxValue / 2), layer.Evaluate(new Vector4(float.MaxValue), Vector4.Zero));
    }

    /// <summary>Double intermediates preserve cancellation even when the multiplied terms exceed the single-precision range.</summary>
    [Fact]
    public void LargePreparedSamplesCanCancelInsideTheEquation()
    {
        var destinationColor = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor);
        var sourceColor = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceColor);
        var subtract = new SceneBlendEquation(destinationColor, sourceColor, SceneBlendOperation.Subtract, false);
        var layer = Layer(SceneTextureLayerRole.Detail, subtract, subtract, constant: new Vector4(float.MaxValue));
        Assert.Equal(Vector4.Zero, layer.Evaluate(new Vector4(float.MaxValue), new Vector4(float.MaxValue)));
    }

    /// <summary>Large unused equation outputs are not evaluated, and zero factors do not force intermediate float conversion.</summary>
    [Fact]
    public void UnusedEquationChannelsDoNotCauseOverflow()
    {
        var colorFactor = new SceneBlendTerm(new Vector4(1, 1, 1, float.MaxValue), Vector4.Zero);
        var alphaFactor =
            new SceneBlendTerm(new Vector4(float.MaxValue, float.MaxValue, float.MaxValue, 1), Vector4.Zero);
        var color = new SceneBlendEquation(colorFactor, SceneBlendTerm.Zero, clamp: false);
        var alpha = new SceneBlendEquation(alphaFactor, SceneBlendTerm.Zero, clamp: false);
        var layer = Layer(SceneTextureLayerRole.Environment, color, alpha);
        Assert.Equal(new Vector4(2), layer.Evaluate(new Vector4(2), Vector4.Zero));
        var ignored = Layer(SceneTextureLayerRole.EnvironmentMask, Destination(), Destination(),
            constant: new Vector4(float.MaxValue));
        Assert.Equal(new Vector4(0.5f), ignored.Evaluate(new Vector4(float.MaxValue), new Vector4(0.5f)));
    }

    /// <summary>An unrepresentable final result fails explicitly while a declared final clamp remains effective.</summary>
    [Fact]
    public void OnlyAnExplicitClampCanAdmitUnrepresentableFinalComponents()
    {
        var unclamped = Layer(SceneTextureLayerRole.Glow, Source(), Source(), constant: new Vector4(float.MaxValue));
        var clamped = Layer(SceneTextureLayerRole.Glow, Source(), Source(),
            constant: new Vector4(float.MaxValue), clampResult: true);
        Assert.Throws<InvalidDataException>(() => unclamped.Evaluate(new Vector4(float.MaxValue), Vector4.Zero));
        Assert.Equal(Vector4.One, clamped.Evaluate(new Vector4(float.MaxValue), Vector4.Zero));
    }

    /// <summary>A caller can retain exact UV occurrence state, including zero or negative scale and a coordinate override.</summary>
    [Fact]
    public void BindingStateIsCopiedWithoutBakingUvTransforms()
    {
        var transform = new SceneTextureTransform(new Vector2(-2, 4), new Vector2(0, -3), 7)
        {
            TextureCoordinateOverride = 5
        };
        var binding = new SceneTextureBinding(7, 8) { TextureCoordinateSet = 2, Transform = transform };
        var layer = new SceneTextureLayer(SceneTextureLayerRole.Normal, binding, SceneTextureSwizzle.Identity,
            Source(), Destination(), Vector4.One, Vector4.One);
        binding = binding with { ImageIndex = 99 };
        Assert.Equal(7, layer.Binding.ImageIndex);
        Assert.Equal(8, layer.Binding.SamplerIndex);
        Assert.Equal(2, layer.Binding.TextureCoordinateSet);
        Assert.Equal(5, layer.Binding.EffectiveTextureCoordinateSet);
        Assert.Equal(transform, layer.Binding.Transform);
        Assert.Equal(99, binding.ImageIndex);
    }

    /// <summary>Every role retains the explicitly declared equations rather than selecting hidden role defaults.</summary>
    [Fact]
    public void RolesDoNotAlterTheCombinationMath()
    {
        foreach (var role in Enum.GetValues<SceneTextureLayerRole>())
        {
            var layer = Layer(role, Source(), Destination());
            Assert.Equal(new Vector4(2, -3, 4, 0.75f),
                layer.Evaluate(new Vector4(2, -3, 4, 9), new Vector4(5, 6, 7, 0.75f)));
            Assert.Equal(role, layer.Role);
        }
    }

    /// <summary>Layer declarations and swizzles expose no mutable setters and retain authored constants exactly.</summary>
    [Fact]
    public void DeclarationsAreImmutableAndCompareRetainedState()
    {
        var constant = new Vector4(-0.0f, -2, 4, 7);
        var layer = Layer(SceneTextureLayerRole.SpecularColor, Source(), Destination(), constant: constant);
        var equal = Layer(SceneTextureLayerRole.SpecularColor, Source(), Destination(), constant: constant);
        Assert.Equal(layer, equal);
        Assert.Equal(constant, layer.Constant);
        Assert.Equal(BitConverter.SingleToInt32Bits(constant.X), BitConverter.SingleToInt32Bits(layer.Constant.X));
        Assert.NotEqual(layer, Layer(SceneTextureLayerRole.SpecularColor, Source(), Destination()));
        Assert.All(typeof(SceneTextureLayer).GetProperties(), property => Assert.Null(property.SetMethod));
        Assert.All(typeof(SceneTextureSwizzle).GetProperties(), property => Assert.Null(property.SetMethod));
    }

    /// <summary>Undefined roles or selectors and absent equations cannot enter an immutable layer.</summary>
    [Fact]
    public void InvalidSelectorsAndNullDeclarationsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Layer((SceneTextureLayerRole)(-1), Source(), Source()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureSwizzle((SceneTextureChannel)99,
            SceneTextureChannel.Green, SceneTextureChannel.Blue, SceneTextureChannel.Alpha));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureSwizzle(SceneTextureChannel.Red,
            (SceneTextureChannel)99, SceneTextureChannel.Blue, SceneTextureChannel.Alpha));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureSwizzle(SceneTextureChannel.Red,
            SceneTextureChannel.Green, (SceneTextureChannel)99, SceneTextureChannel.Alpha));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureSwizzle(SceneTextureChannel.Red,
            SceneTextureChannel.Green, SceneTextureChannel.Blue, (SceneTextureChannel)99));
        Assert.Throws<ArgumentNullException>(() => new SceneTextureLayer(SceneTextureLayerRole.BaseColor,
            new SceneTextureBinding(0, 0), null!, Source(), Source(), Vector4.One, Vector4.One));
        Assert.Throws<ArgumentNullException>(() => Layer(SceneTextureLayerRole.BaseColor, null!, Source()));
        Assert.Throws<ArgumentNullException>(() => Layer(SceneTextureLayerRole.BaseColor, Source(), null!));
    }

    /// <summary>Negative image, sampler, base UV, and override UV indices are intrinsically invalid.</summary>
    [Fact]
    public void NegativeBindingIndicesAreRejected()
    {
        AssertInvalidBinding(new SceneTextureBinding(-1, 0));
        AssertInvalidBinding(new SceneTextureBinding(0, -1));
        AssertInvalidBinding(new SceneTextureBinding(0, 0) { TextureCoordinateSet = -1 });
        AssertInvalidBinding(new SceneTextureBinding(0, 0)
        {
            TextureCoordinateSet = -1,
            Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 2 }
        });
        AssertInvalidBinding(new SceneTextureBinding(0, 0)
        {
            Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = -1 }
        });
    }

    /// <summary>Nonfinite declarations and sample data are rejected even when an equation or swizzle would ignore them.</summary>
    /// <param name="invalid">A nonfinite value to inject independently into public boundaries.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteDataIsRejectedAtPublicBoundaries(float invalid)
    {
        var color = new Vector4(0, invalid, 0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Layer(SceneTextureLayerRole.BaseColor, Source(), Source(), constant: color));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Layer(SceneTextureLayerRole.BaseColor, Source(), Source(), color));
        var swizzle = new SceneTextureSwizzle(SceneTextureChannel.Zero, SceneTextureChannel.Zero,
            SceneTextureChannel.Zero, SceneTextureChannel.One);
        var layer = Layer(SceneTextureLayerRole.BaseColor, Source(), Source(), swizzle: swizzle);
        Assert.Throws<ArgumentOutOfRangeException>(() => swizzle.Evaluate(color));
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.Evaluate(color, Vector4.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.Evaluate(Vector4.Zero, color));
        AssertInvalidBinding(new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(invalid, 0), Vector2.One)
        });
        AssertInvalidBinding(new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(Vector2.Zero, new Vector2(1, invalid))
        });
        AssertInvalidBinding(new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(Vector2.Zero, Vector2.One, invalid)
        });
    }

    /// <summary>Creates a test layer with all optional choices explicit in the helper's implementation.</summary>
    /// <param name="role">The source role under test.</param>
    /// <param name="color">The RGB equation under test.</param>
    /// <param name="alpha">The alpha equation under test.</param>
    /// <param name="resultScale">Optional output multiplier; omitted cases use an explicit unit vector.</param>
    /// <param name="constant">Optional input multiplier; omitted cases use an explicit unit vector.</param>
    /// <param name="swizzle">Optional channel map; omitted cases explicitly select RGBA.</param>
    /// <param name="clampResult">Whether to enable the separate final clamp.</param>
    /// <returns>The immutable layer used by a test.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneBlendEquation color,
        SceneBlendEquation alpha, Vector4? resultScale = null, Vector4? constant = null,
        SceneTextureSwizzle? swizzle = null, bool clampResult = false)
    {
        return new SceneTextureLayer(role,
            new SceneTextureBinding(0, 0), swizzle ?? SceneTextureSwizzle.Identity, color, alpha,
            resultScale ?? Vector4.One, constant ?? Vector4.One, clampResult);
    }

    /// <summary>Creates an unclamped equation that copies the transformed sample.</summary>
    /// <returns>The source-copy equation.</returns>
    private static SceneBlendEquation Source()
    {
        return new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
    }

    /// <summary>Creates an unclamped equation that copies the previous accumulation.</summary>
    /// <returns>The destination-copy equation.</returns>
    private static SceneBlendEquation Destination()
    {
        return new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One, clamp: false);
    }

    /// <summary>Creates an unclamped source-times-destination equation.</summary>
    /// <returns>The componentwise modulation equation.</returns>
    private static SceneBlendEquation Modulation()
    {
        return new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
    }

    /// <summary>Verifies that an intrinsically invalid texture occurrence cannot enter a layer.</summary>
    /// <param name="binding">The invalid occurrence to submit to the constructor.</param>
    private static void AssertInvalidBinding(SceneTextureBinding binding)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureLayer(SceneTextureLayerRole.BaseColor,
            binding, SceneTextureSwizzle.Identity, Source(), Source(), Vector4.One, Vector4.One));
    }

    /// <summary>Compares hand-calculated RGBA values with allowance for single-precision input representation.</summary>
    /// <param name="expected">The independently calculated output.</param>
    /// <param name="actual">The layer's analytic result.</param>
    private static void AssertColor(Vector4 expected, Vector4 actual)
    {
        Assert.InRange(Math.Abs(expected.X - actual.X), 0, 0.000001f);
        Assert.InRange(Math.Abs(expected.Y - actual.Y), 0, 0.000001f);
        Assert.InRange(Math.Abs(expected.Z - actual.Z), 0, 0.000001f);
        Assert.InRange(Math.Abs(expected.W - actual.W), 0, 0.000001f);
    }
}
