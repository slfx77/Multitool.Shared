using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks exact RGBA nearest sampling, aspect fitting and wide integer products with synthetic frame coordinates.</summary>
public sealed class VideoPosterSamplingTests
{
    /// <summary>Checks floor-rounded dimensions and independently specified source coordinates in either orientation.</summary>
    /// <param name="width">The synthetic source width.</param>
    /// <param name="height">The synthetic source height.</param>
    /// <param name="expectedWidth">The independently expected poster width.</param>
    /// <param name="expectedHeight">The independently expected poster height.</param>
    [Theory]
    [InlineData(8, 4, 3, 1)]
    [InlineData(4, 8, 1, 3)]
    public async Task AspectFitSamplesExactTopLeftCoordinates(int width, int height, int expectedWidth,
        int expectedHeight)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var offset = (y * width + x) * 4;
            pixels[offset] = (byte)x;
            pixels[offset + 1] = (byte)y;
            pixels[offset + 2] = 112;
            pixels[offset + 3] = (byte)(31 + x + y);
        }

        var source =
            new VideoPosterTestSource(_ => VideoPosterTestSource.Frame(new DecodedImage(width, height, pixels)));

        var poster = Assert.IsType<DecodedImage>(await VideoPoster.ReadFirstAsync(source, 3, 3));

        byte[] expected = width == 8
            ? [0, 0, 112, 31, 2, 0, 112, 33, 5, 0, 112, 36]
            : [0, 0, 112, 31, 0, 2, 112, 33, 0, 5, 112, 36];
        Assert.Equal(expectedWidth, poster.Width);
        Assert.Equal(expectedHeight, poster.Height);
        Assert.Equal(expected, poster.Pixels.ToArray());
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks minimum-one-pixel fitting and coordinate products exceeding Int32 in both extreme orientations.</summary>
    /// <param name="portrait">Whether the long source dimension is vertical.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExtremeAspectUsesWideProductsAndKeepsOnePixelMinimum(bool portrait)
    {
        const int longDimension = 1_050_000;
        var pixels = new byte[longDimension * 4];
        new byte[] { 9, 8, 7, 6 }.CopyTo(pixels, 0);
        new byte[] { 13, 12, 11, 10 }.CopyTo(pixels, 525_000 * 4);
        new byte[] { 5, 4, 3, 2 }.CopyTo(pixels, 1_049_487 * 4);
        var image = new DecodedImage(portrait ? 1 : longDimension, portrait ? longDimension : 1, pixels);
        var source = new VideoPosterTestSource(_ => VideoPosterTestSource.Frame(image));

        var poster = Assert.IsType<DecodedImage>(await VideoPoster.ReadFirstAsync(source, 2048, 2048));

        Assert.Equal(portrait ? 1 : 2048, poster.Width);
        Assert.Equal(portrait ? 2048 : 1, poster.Height);
        Assert.Equal(new byte[] { 9, 8, 7, 6 }, poster.Pixels.Slice(0, 4).ToArray());
        Assert.Equal(new byte[] { 13, 12, 11, 10 }, poster.Pixels.Slice(1024 * 4, 4).ToArray());
        Assert.Equal(new byte[] { 5, 4, 3, 2 }, poster.Pixels.Slice(2047 * 4, 4).ToArray());
    }
}
