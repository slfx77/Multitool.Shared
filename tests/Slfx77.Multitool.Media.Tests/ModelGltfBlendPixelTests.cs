// SPDX-License-Identifier: 0BSD

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks actual encoded blend pixels, independent transfer-function evidence and bounded source ownership.</summary>
public sealed class ModelGltfBlendPixelTests
{
    /// <summary>
    ///     Asymmetric RGB and alpha expose gamma-space multiplication, alpha-channel swaps and accidental
    ///     premultiplication.
    /// </summary>
    /// <param name="recipeValue">The internal recipe's stable numeric value for the public test signature.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RecipesEncodeExpectedPixelsAndMeasureTheirStoredLinearError(int recipeValue)
    {
        byte[] original = [128, 64, 255, 128, 255, 128, 0, 0, 0, 255, 128, 255];
        var pixels = original.ToArray();
        var recipe = (ModelGltfBlendPixelRecipe)recipeValue;
        byte[] expected = recipe switch
        {
            ModelGltfBlendPixelRecipe.SourceColorSquared => [61, 9, 255, 255, 255, 61, 0, 255, 0, 255, 61, 255],
            ModelGltfBlendPixelRecipe.SourceColorTimesAlpha => [93, 45, 188, 255, 0, 0, 0, 255, 0, 255, 128, 255],
            _ => [224, 224, 224, 255, 255, 255, 255, 255, 188, 188, 188, 255]
        };

        var result = ModelGltfBlendPixels.Apply(new DecodedImage(3, 1, pixels), recipe, .5f,
            cancellationToken: TestContext.Current.CancellationToken);
        using var decoded = Image.Load<Rgba32>(result.Png);
        var actual = new byte[original.Length];
        decoded.CopyPixelDataTo(actual);

        Assert.Equal(3, decoded.Width);
        Assert.Equal(1, decoded.Height);
        Assert.Equal(expected, actual);
        Assert.Equal(original, pixels);
        var independentlyMeasured = 0d;
        for (var offset = 0; offset < original.Length; offset += 4)
        for (var channel = 0; channel < 3; channel++)
        {
            var linear = Linear(original[offset + channel]);
            var target = recipe switch
            {
                ModelGltfBlendPixelRecipe.SourceColorSquared => linear * linear,
                ModelGltfBlendPixelRecipe.SourceColorTimesAlpha => linear * original[offset + 3] / 255,
                _ => 1 - original[offset + 3] / 255d * .5
            };
            independentlyMeasured =
                Math.Max(independentlyMeasured, Math.Abs(Linear(actual[offset + channel]) - target));
        }

        Assert.InRange(result.MaximumLinearError, 0, 1d / 255);
        Assert.InRange(Math.Abs(independentlyMeasured - result.MaximumLinearError), 0, 0.0000002);
        var encodedSnapshot = result.Png.ToArray();
        Array.Fill(pixels, (byte)7);
        Assert.Equal(encodedSnapshot, result.Png);
    }

    /// <summary>Inverse-alpha endpoints ignore source RGB and preserve alpha as a linear fraction.</summary>
    /// <param name="factor">The independently supplied inverse-alpha multiplier.</param>
    /// <param name="expected">The expected byte for an originally opaque source pixel.</param>
    [Theory]
    [InlineData(0f, 255)]
    [InlineData(1f, 0)]
    public void InverseAlphaFactorEndpointsAreExact(float factor, byte expected)
    {
        byte[] pixels = [5, 77, 199, 0, 211, 89, 1, 255];
        var result = ModelGltfBlendPixels.Apply(new DecodedImage(1, 2, pixels),
            ModelGltfBlendPixelRecipe.OneMinusAlpha, factor, cancellationToken: TestContext.Current.CancellationToken);
        using var decoded = Image.Load<Rgba32>(result.Png);

        Assert.Equal(new Rgba32(255, 255, 255, 255), decoded[0, 0]);
        Assert.Equal(new Rgba32(expected, expected, expected, 255), decoded[0, 1]);
        Assert.Equal(0d, result.MaximumLinearError);
    }

    /// <summary>The inverse equation cannot silently clamp invalid caller factors.</summary>
    /// <param name="factor">A nonfinite or out-of-range alpha multiplier.</param>
    [Theory]
    [InlineData(-float.Epsilon)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidInverseAlphaFactorsFailBeforeConversion(float factor)
    {
        byte[] pixels = [1, 2, 3, 4];
        var source = new DecodedImage(1, 1, pixels);

        var failure = Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfBlendPixels.Apply(source,
            ModelGltfBlendPixelRecipe.OneMinusAlpha, factor, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("alphaFactor", failure.ParamName);
        Assert.Equal([1, 2, 3, 4], source.Pixels.ToArray());
    }

    /// <summary>Admission covers simultaneous source, output and encoding buffers before allocating a derived image.</summary>
    [Fact]
    public void WorkingBudgetIsInclusiveAndIncludesEncodedOutput()
    {
        byte[] pixels = [20, 40, 80, 160];
        var source = new DecodedImage(1, 1, pixels);
        var required = ModelGltfBlendPixels.RequiredWorkingBytes(1, 1);

        Assert.Throws<InvalidDataException>(() => ModelGltfBlendPixels.Apply(source,
            ModelGltfBlendPixelRecipe.SourceColorSquared, maximumWorkingBytes: required - 1,
            cancellationToken: TestContext.Current.CancellationToken));
        var result = ModelGltfBlendPixels.Apply(source, ModelGltfBlendPixelRecipe.SourceColorSquared,
            maximumWorkingBytes: required, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(required, result.RequiredWorkingBytes);
        Assert.True(required > source.Pixels.Length * 2L + result.Png.Length);
        Assert.Equal([20, 40, 80, 160], source.Pixels.ToArray());
    }

    /// <summary>A pre-canceled operation preserves the exact caller token and source contents.</summary>
    [Fact]
    public void CancellationPreventsConversion()
    {
        byte[] pixels = [128, 64, 32, 0];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var failure = Assert.Throws<OperationCanceledException>(() => ModelGltfBlendPixels.Apply(
            new DecodedImage(1, 1, pixels),
            ModelGltfBlendPixelRecipe.SourceColorTimesAlpha, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal([128, 64, 32, 0], pixels);
    }

    /// <summary>Invalid recipes and allocation domains fail without producing a placeholder image.</summary>
    [Fact]
    public void InvalidRecipeAndAllocationArgumentsAreRejected()
    {
        var source = new DecodedImage(1, 1, new byte[4]);

        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfBlendPixels.Apply(source,
            (ModelGltfBlendPixelRecipe)99, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfBlendPixels.Apply(source,
            ModelGltfBlendPixelRecipe.SourceColorSquared, maximumWorkingBytes: 0,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfBlendPixels.RequiredWorkingBytes(0, 1));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfBlendPixels.RequiredWorkingBytes(int.MaxValue, int.MaxValue));
    }

    /// <summary>Independently evaluates the standard double-precision sRGB decoding equation for measurement checks.</summary>
    /// <param name="stored">An encoded eight-bit channel; alpha is never passed through this function.</param>
    /// <returns>The source component in linear light.</returns>
    private static double Linear(byte stored)
    {
        var sample = stored / 255d;
        return sample <= .04045 ? sample / 12.92 : Math.Pow((sample + .055) / 1.055, 2.4);
    }
}
