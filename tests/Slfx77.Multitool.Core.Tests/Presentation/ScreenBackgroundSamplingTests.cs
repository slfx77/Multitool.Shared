// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Pins the integer map from viewport pixels to screen background texels that the renderer's shader evaluates.</summary>
/// <remarks>
///     Every pinned value is worked from the definition, texel = floor((2p + 1) I / 2V), and checked by hand or by a
///     separate script, never by calling the map twice. The controls show the map is the pixel-center rule: the corner
///     rule floor(p I / V) gives a different texel on the cases pinned here.
/// </remarks>
public sealed class ScreenBackgroundSamplingTests
{
    private static readonly int[] ImageLengths = [1, 2, 3, 63, 64, 320, 426, 4095, 4096];
    private static readonly int[] ViewportLengths = [1, 2, 3, 17, 1080, 1919, 1920, 4096, 16383, 16384];

    /// <summary>
    ///     An image of the viewport's own length maps texel for pixel, which an image computed at the viewport's size relies
    ///     on.
    /// </summary>
    /// <param name="length">The shared length.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(17)]
    [InlineData(1080)]
    [InlineData(1920)]
    [InlineData(4096)]
    public void EqualLengthsMapTexelForPixel(int length)
    {
        for (var pixel = 0; pixel < length; pixel++)
        {
            Assert.Equal(pixel, ScreenBackgroundSampling.SourceIndex(pixel, length, length));
        }
    }

    /// <summary>320 texels over 1,920 pixels repeat every texel exactly six times.</summary>
    [Fact]
    public void IntegerUpscaleRepeatsEveryTexelSixTimes()
    {
        for (var pixel = 0; pixel < 1920; pixel++)
        {
            Assert.Equal(pixel / 6, ScreenBackgroundSampling.SourceIndex(pixel, 1920, 320));
        }
    }

    /// <summary>400 rows over 1,080 pixels give 120 runs of two pixels and 280 runs of three, never one or four.</summary>
    [Fact]
    public void FractionalUpscaleRunsAreTwoOrThreePixels()
    {
        var runs = new int[400];
        for (var pixel = 0; pixel < 1080; pixel++)
        {
            runs[ScreenBackgroundSampling.SourceIndex(pixel, 1080, 400)]++;
        }

        Assert.Equal(120, runs.Count(static run => run == 2));
        Assert.Equal(280, runs.Count(static run => run == 3));
        Assert.Equal(3, runs[0]);
    }

    /// <summary>First, last and middle pixels land on the texels the definition gives.</summary>
    /// <param name="viewport">The viewport length.</param>
    /// <param name="image">The image length.</param>
    /// <param name="pixel">The pixel.</param>
    /// <param name="texel">The texel worked from the definition.</param>
    [Theory]
    [InlineData(1920, 426, 0, 0)]
    [InlineData(1920, 426, 1919, 425)]
    [InlineData(1080, 400, 1079, 399)]
    [InlineData(3840, 4096, 0, 0)]
    [InlineData(3840, 4096, 3839, 4095)]
    [InlineData(17, 3, 8, 1)]
    [InlineData(17, 3, 16, 2)]
    [InlineData(1, 3, 0, 1)]
    [InlineData(1, 2, 0, 1)]
    public void PixelsLandOnTheirWorkedTexels(int viewport, int image, int pixel, int texel)
    {
        Assert.Equal(texel, ScreenBackgroundSampling.SourceIndex(pixel, viewport, image));
    }

    /// <summary>
    ///     Two texels over three pixels give 0, 1, 1: the middle pixel's center lies on the texel boundary and takes the
    ///     second texel.
    /// </summary>
    /// <remarks>Control: the corner rule floor(p I / V) gives 0, 0, 1, so this case separates the two.</remarks>
    [Fact]
    public void PixelCentersDecideAndDifferFromTheCornerRule()
    {
        int[] expected = [0, 1, 1];
        int[] corner = [0, 0, 1];
        var actual = Enumerable.Range(0, 3).Select(static pixel => ScreenBackgroundSampling.SourceIndex(pixel, 3, 2))
            .ToArray();
        Assert.Equal(expected, actual);
        Assert.NotEqual(corner, actual);
    }

    /// <summary>
    ///     Over a grid of image lengths 1 to 4,096 and viewport lengths 1 to 16,384, every pixel maps inside the image, the
    ///     map never decreases, an enlargement shows every texel and a reduction never shows a texel twice.
    /// </summary>
    [Fact]
    public void MapStaysInsideTheImageAndKeepsOrder()
    {
        foreach (var image in ImageLengths)
        {
            foreach (var viewport in ViewportLengths)
            {
                var seen = new bool[image];
                var previous = -1;
                for (var pixel = 0; pixel < viewport; pixel++)
                {
                    var texel = ScreenBackgroundSampling.SourceIndex(pixel, viewport, image);
                    Assert.InRange(texel, 0, image - 1);
                    Assert.True(texel >= previous, "The map must never decrease.");
                    Assert.True(viewport > image || texel > previous || viewport == image,
                        "A reduction must never show a texel twice.");
                    seen[texel] = true;
                    previous = texel;
                }

                Assert.True(viewport < image || seen.All(static shown => shown),
                    "An enlargement must show every texel.");
            }
        }
    }

    /// <summary>
    ///     The shader evaluates the map in 32-bit unsigned integers; at the largest admitted lengths the product stays below
    ///     2^27 and the unsigned result equals the 64-bit one.
    /// </summary>
    [Fact]
    public void UnsignedShaderArithmeticCannotOverflow()
    {
        foreach (var image in ImageLengths)
        {
            foreach (var viewport in ViewportLengths)
            {
                var pixel = viewport - 1;
                var product = (2UL * (ulong)pixel + 1) * (ulong)image;
                Assert.True(product < 1UL << 27, "The shader's product must stay below 2^27.");
                var unsigned = unchecked((2u * (uint)pixel + 1u) * (uint)image / (2u * (uint)viewport));
                Assert.Equal((int)unsigned, ScreenBackgroundSampling.SourceIndex(pixel, viewport, image));
            }
        }
    }

    /// <summary>Pixels outside the viewport and lengths outside the limits are refused.</summary>
    /// <param name="pixel">The pixel.</param>
    /// <param name="viewport">The viewport length.</param>
    /// <param name="image">The image length.</param>
    [Theory]
    [InlineData(-1, 10, 10)]
    [InlineData(10, 10, 10)]
    [InlineData(0, 0, 10)]
    [InlineData(0, ScreenBackgroundRequest.MaximumViewportDimension + 1, 10)]
    [InlineData(0, 10, 0)]
    [InlineData(0, 10, ScreenBackgroundImage.MaximumDimension + 1)]
    public void ArgumentsOutsideTheLimitsAreRefused(int pixel, int viewport, int image)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScreenBackgroundSampling.SourceIndex(pixel, viewport, image));
    }
}
