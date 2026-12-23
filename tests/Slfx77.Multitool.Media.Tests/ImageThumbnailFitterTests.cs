// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the extracted gallery policy against independently specified pixels and ownership boundaries.</summary>
public sealed class ImageThumbnailFitterTests
{
    [Theory]
    [InlineData(8, 32)]
    [InlineData(32, 8)]
    [InlineData(96, 96)]
    [InlineData(208, 208)]
    public void GalleryDefersEnlargementToTheRealizedTile(int width, int height)
    {
        var image = new DecodedImage(width, height, new byte[width * height * 4]);
        Assert.Same(image, ImageThumbnailFitter.FitForGallery(image, 208, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void GalleryPreservesReductionAndChecksCancellationOnTheFastPath()
    {
        var image = new DecodedImage(2, 1, new byte[] { 255, 0, 0, 0, 0, 80, 160, 255 });
        var reduced = ImageThumbnailFitter.FitForGallery(image, 1, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([0, 80, 160, 127], reduced.Pixels.ToArray());
        Assert.Throws<OperationCanceledException>(() =>
            ImageThumbnailFitter.FitForGallery(image, 208, new CancellationToken(canceled: true)));
    }

    /// <summary>Uneven boxes cover every source pixel once and preserve the original integer averaging.</summary>
    [Fact]
    public void UnevenWideReductionUsesDisjointIntegerBoxes()
    {
        var pixels = GrayPixels(0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140);
        var original = pixels.ToArray();
        var result = ImageThumbnailFitter.Fit(new DecodedImage(5, 3, pixels), 4, TestContext.Current.CancellationToken);

        Assert.Equal(4, result.Width);
        Assert.Equal(2, result.Height);
        Assert.Equal(GrayPixels(0, 10, 20, 35, 75, 85, 95, 110), result.Pixels.ToArray());
        Assert.Equal(original, pixels);
        pixels[0] = 255;
        Assert.Equal(0, result.Pixels.Span[0]);
    }

    /// <summary>Both aspect orientations reduce to literal averages without dropping the final uneven box.</summary>
    [Theory]
    [InlineData(5, 3, 2, 1, 55, 80)]
    [InlineData(3, 5, 1, 2, 25, 100)]
    public void NonsquareReductionRetainsAllSourceRowsAndColumns(int width, int height, int expectedWidth,
        int expectedHeight, byte first, byte second)
    {
        var image = new DecodedImage(width, height,
            GrayPixels(0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140));

        var result = ImageThumbnailFitter.Fit(image, 2, TestContext.Current.CancellationToken);

        Assert.Equal(expectedWidth, result.Width);
        Assert.Equal(expectedHeight, result.Height);
        Assert.Equal(GrayPixels(first, second), result.Pixels.ToArray());
    }

    /// <summary>A half-pixel smaller dimension rounds to the nearest even integer.</summary>
    [Theory]
    [InlineData(8, 5, 4, 2)]
    [InlineData(5, 8, 2, 4)]
    public void ReductionDimensionsUseRoundToEven(int width, int height, int expectedWidth, int expectedHeight)
    {
        var image = new DecodedImage(width, height, new byte[width * height * 4]);

        var result = ImageThumbnailFitter.Fit(image, 4, TestContext.Current.CancellationToken);

        Assert.Equal(expectedWidth, result.Width);
        Assert.Equal(expectedHeight, result.Height);
    }

    /// <summary>Encoded RGB is weighted by alpha while alpha itself averages over every source pixel.</summary>
    [Fact]
    public void HalfAlphaAndHiddenRgbKeepTheExactEncodedChannelQuotients()
    {
        byte[] pixels = [255, 0, 0, 0, 100, 50, 200, 128, 0, 200, 0, 255, 0, 0, 255, 0];
        var original = pixels.ToArray();

        var result = ImageThumbnailFitter.Fit(new DecodedImage(4, 1, pixels), 1, TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 33, 149, 66, 95 }, result.Pixels.ToArray());
        Assert.Equal(original, pixels);
    }

    /// <summary>A fully transparent reduced box discards hidden source RGB.</summary>
    [Fact]
    public void TransparentReductionReturnsTransparentBlack()
    {
        var image = new DecodedImage(2, 1, new byte[] { 255, 0, 255, 0, 10, 200, 30, 0 });

        var result = ImageThumbnailFitter.Fit(image, 1, TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 0, 0, 0, 0 }, result.Pixels.ToArray());
    }

    /// <summary>Enlargement uses a whole factor and retains hidden RGB and straight alpha exactly.</summary>
    [Fact]
    public void WholeFactorEnlargementReplicatesEachPixelAndRow()
    {
        byte[] pixels = [10, 20, 30, 0, 200, 150, 100, 128];
        var original = pixels.ToArray();

        var result = ImageThumbnailFitter.Fit(new DecodedImage(2, 1, pixels), 5, TestContext.Current.CancellationToken);

        byte[] expectedRow = [10, 20, 30, 0, 10, 20, 30, 0, 200, 150, 100, 128, 200, 150, 100, 128];
        Assert.Equal(4, result.Width);
        Assert.Equal(2, result.Height);
        Assert.Equal(expectedRow.Concat(expectedRow).ToArray(), result.Pixels.ToArray());
        Assert.Equal(original, pixels);
        pixels[0] = 255;
        Assert.Equal(10, result.Pixels.Span[0]);
    }

    /// <summary>An exact fit or insufficient whole enlargement returns the original image without pixel access.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void NoResizeRetainsTheOriginalImageAndMemory(int cellPixels)
    {
        using var memory = new VideoPosterTestMemory(8);
        var image = new DecodedImage(2, 1, memory.Pixels);

        Assert.Same(image, ImageThumbnailFitter.Fit(image, cellPixels, TestContext.Current.CancellationToken));
        Assert.Equal(0, memory.AccessCount);
    }

    /// <summary>Checked output sizes reject both byte-count and dimension-product overflow before allocation or pixel access.</summary>
    [Theory]
    [InlineData(32768)]
    [InlineData(int.MaxValue)]
    public void OutputOverflowIsRejectedBeforeReadingPixels(int cellPixels)
    {
        using var memory = new VideoPosterTestMemory(4);
        var image = new DecodedImage(1, 1, memory.Pixels);

        Assert.Throws<OverflowException>(() => ImageThumbnailFitter.Fit(image, cellPixels,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, memory.AccessCount);
    }

    /// <summary>Pre-cancellation rejects reduction, enlargement and identity results without touching input memory.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PreCancellationPreventsEveryResultPath(int cellPixels)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var memory = new VideoPosterTestMemory(8);
        var image = new DecodedImage(2, 1, memory.Pixels);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageThumbnailFitter.Fit(image, cellPixels, cancellation.Token));
        Assert.Equal(0, memory.AccessCount);
    }

    /// <summary>Cancellation triggered by borrowed pixel access prevents a reduced or enlarged result from publishing.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void CancellationDuringInputAccessPreventsPublication(int cellPixels)
    {
        using var cancellation = new CancellationTokenSource();
        using var memory = new VideoPosterTestMemory(8, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, cancellation.Cancel);
        var image = new DecodedImage(2, 1, memory.Pixels);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            ImageThumbnailFitter.Fit(image, cellPixels, cancellation.Token));
        Assert.Equal(1, memory.AccessCount);
    }

    /// <summary>The public boundary validates the required image and positive cell edge.</summary>
    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        var image = new DecodedImage(1, 1, new byte[4]);
        Assert.Throws<ArgumentNullException>(() =>
            ImageThumbnailFitter.Fit(null!, 1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImageThumbnailFitter.Fit(image, 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImageThumbnailFitter.Fit(image, -1, TestContext.Current.CancellationToken));
    }

    /// <summary>Expands literal grayscale fixture values into opaque RGBA without implementing fitting arithmetic.</summary>
    /// <param name="values">Independently specified source or expected grayscale channel values.</param>
    /// <returns>One opaque RGBA pixel per literal fixture value.</returns>
    private static byte[] GrayPixels(params byte[] values)
    {
        var pixels = new byte[values.Length * 4];
        for (var index = 0; index < values.Length; index++)
        {
            var offset = index * 4;
            pixels[offset] = pixels[offset + 1] = pixels[offset + 2] = values[index];
            pixels[offset + 3] = 255;
        }

        return pixels;
    }
}
