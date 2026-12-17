// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks immutable alpha coverage, compact packing, bounded admission and cancellation.</summary>
public sealed class MapRasterCoverageTests
{
    /// <summary>All 256 authored alpha values retain their exact transparency class independently of color bytes.</summary>
    [Fact]
    public void ClassifiesEveryAlphaValue()
    {
        var pixels = new byte[256 * 4];
        for (var alpha = 0; alpha < 256; alpha++)
        {
            pixels[alpha * 4] = (byte)(255 - alpha);
            pixels[alpha * 4 + 1] = (byte)alpha;
            pixels[alpha * 4 + 2] = 127;
            pixels[alpha * 4 + 3] = (byte)alpha;
        }

        var coverage = MapRasterCoverage.Create(new DecodedImage(16, 16, pixels),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(64, coverage.StorageBytes);
        for (var alpha = 0; alpha < 256; alpha++)
        {
            Assert.Equal(alpha == 0 ? RasterPixelCoverage.Transparent :
                alpha == 255 ? RasterPixelCoverage.Opaque : RasterPixelCoverage.Translucent,
                coverage.GetPixel(alpha % 16, alpha / 16));
        }
    }

    /// <summary>Packing crosses both byte and row boundaries without adding per-row padding or changing coordinate order.</summary>
    /// <param name="width">The source width, including widths that cross a byte boundary between rows.</param>
    /// <param name="height">The source height.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 1)]
    [InlineData(3, 3)]
    [InlineData(17, 2)]
    public void PreservesPackingAndRowBoundaries(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var index = 0; index < width * height; index++)
        {
            pixels[index * 4 + 3] = (byte)(index % 3 == 0 ? 0 : index % 3 == 1 ? 127 : 255);
        }

        var coverage = MapRasterCoverage.Create(new DecodedImage(width, height, pixels),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(width, coverage.Width);
        Assert.Equal(height, coverage.Height);
        Assert.Equal((width * height + 3L) / 4, coverage.StorageBytes);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            Assert.Equal((RasterPixelCoverage)((y * width + x) % 3), coverage.GetPixel(x, y));
        }
    }

    /// <summary>The mask owns its classes and never observes later changes to the borrowed source pixels.</summary>
    [Fact]
    public void LaterSourceMutationCannotChangeCoverage()
    {
        byte[] pixels = [255, 255, 255, 0, 0, 0, 0, 1, 0, 0, 0, 255];
        var coverage = MapRasterCoverage.Create(new DecodedImage(3, 1, pixels),
            cancellationToken: TestContext.Current.CancellationToken);
        Array.Fill(pixels, (byte)255);
        Assert.Equal(RasterPixelCoverage.Transparent, coverage.GetPixel(0, 0));
        Assert.Equal(RasterPixelCoverage.Translucent, coverage.GetPixel(1, 0));
        Assert.Equal(RasterPixelCoverage.Opaque, coverage.GetPixel(2, 0));
    }

    /// <summary>The packed-byte budget is inclusive and does not allocate its unused capacity.</summary>
    [Fact]
    public void HonorsPackedBudgetIncludingPartialFinalByte()
    {
        var image = new DecodedImage(3, 2, new byte[24]);
        Assert.Equal(2, MapRasterCoverage.Create(image, 2, TestContext.Current.CancellationToken).StorageBytes);
        Assert.Equal(2,
            MapRasterCoverage.Create(image, long.MaxValue, TestContext.Current.CancellationToken).StorageBytes);
        Assert.Equal("image",
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MapRasterCoverage.Create(image, 1, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("maximumBytes",
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MapRasterCoverage.Create(image, 0, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("maximumBytes",
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MapRasterCoverage.Create(image, -1, TestContext.Current.CancellationToken)).ParamName);
        Assert.Throws<ArgumentNullException>(() =>
            MapRasterCoverage.Create(null!, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A near-maximum valid RGBA extent is rejected by its mask budget before pixel access or coverage allocation.</summary>
    [Fact]
    public void OversizedCoverageIsRejectedBeforePixelAccess()
    {
        const int width = int.MaxValue / 4;
        using var memory = new MapRasterCoverageTestMemory(width * 4);
        var image = new DecodedImage(width, 1, memory.Memory);
        Assert.Equal("image", Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapRasterCoverage.Create(image, cancellationToken: TestContext.Current.CancellationToken)).ParamName);
    }

    /// <summary>Both coordinate bounds are checked independently, including values whose arithmetic would overflow.</summary>
    /// <param name="x">The candidate pixel column.</param>
    /// <param name="y">The candidate pixel row.</param>
    /// <param name="parameter">The coordinate expected to fail admission.</param>
    [Theory]
    [InlineData(-1, 0, "x")]
    [InlineData(3, 0, "x")]
    [InlineData(int.MaxValue, 0, "x")]
    [InlineData(0, -1, "y")]
    [InlineData(0, 2, "y")]
    [InlineData(0, int.MaxValue, "y")]
    public void RejectsOutOfRangeCoordinates(int x, int y, string parameter)
    {
        var coverage = MapRasterCoverage.Create(new DecodedImage(3, 2, new byte[24]),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(parameter, Assert.Throws<ArgumentOutOfRangeException>(() => coverage.GetPixel(x, y)).ParamName);
    }

    /// <summary>An already canceled request does not access the image's borrowed storage.</summary>
    [Fact]
    public void PreCanceledRequestDoesNotReadPixels()
    {
        using var memory = new MapRasterCoverageTestMemory(4);
        var image = new DecodedImage(1, 1, memory.Memory);
        Assert.ThrowsAny<OperationCanceledException>(() => MapRasterCoverage.Create(image,
            cancellationToken: new CancellationToken(true)));
    }

    /// <summary>Cancellation after budget admission but before the first packed block prevents publication.</summary>
    [Fact]
    public void CancellationDuringPixelAccessPreventsPublication()
    {
        using var canceled = new CancellationTokenSource();
        using var memory = new MapRasterCoverageTestMemory(4, [0, 0, 0, 255], canceled.Cancel);
        var image = new DecodedImage(1, 1, memory.Memory);
        Assert.ThrowsAny<OperationCanceledException>(() =>
            MapRasterCoverage.Create(image, cancellationToken: canceled.Token));
    }
}
